using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.Ai;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

/// <summary>
/// Resilient Gemini embedding provider using HttpClient + embedContent / batchEmbedContents
/// coordinated with GeminiRequestGate and bounded timeouts.
/// Never throws on network, timeout, quota, or configuration errors so Hybrid retrieval degrades cleanly to BM25.
/// </summary>
public sealed class GeminiEmbeddingProvider(
    HttpClient http,
    AiOptions options,
    ILogger<GeminiEmbeddingProvider>? logger = null,
    GeminiRequestGate? gate = null,
    TimeProvider? clock = null) : ITextEmbeddingProvider
{
    private const int MaxBatchSize = 50;

    public async Task<float[]?> GenerateEmbeddingAsync(
        string text,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default)
    {
        if (!CanEmbed() || string.IsNullOrWhiteSpace(text))
            return null;

        var taskType = MapTaskType(task);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(options.EmbeddingTimeoutSeconds));

        var entered = false;
        try
        {
            if (gate is not null)
            {
                gate.Enter();
                entered = true;
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"models/{options.EmbeddingModel}:embedContent")
            {
                Content = JsonContent.Create(new
                {
                    model = $"models/{options.EmbeddingModel}",
                    content = new { parts = new[] { new { text } } },
                    taskType,
                    outputDimensionality = options.Dimensions
                })
            };
            request.Headers.Add("x-goog-api-key", options.ApiKey!.Trim());

            using var response = await http.SendAsync(request, timeoutCts.Token);
            DeferGateIfRateLimited(response);
            if (!response.IsSuccessStatusCode)
            {
                logger?.LogWarning(
                    "Gemini embedding request returned HTTP {StatusCode}; falling back to lexical BM25 retrieval.",
                    (int)response.StatusCode);
                return null;
            }

            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: timeoutCts.Token);
            if (document is null)
                return null;

            return ExtractNormalizedVector(document.RootElement.GetProperty("embedding"));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            logger?.LogWarning(
                "Gemini embedding timed out after {TimeoutSeconds}s; falling back to lexical BM25 retrieval.",
                options.EmbeddingTimeoutSeconds);
            return null;
        }
        catch (AiException ex)
        {
            logger?.LogWarning(
                "Gemini embedding skipped due to gate ({Code}); falling back to lexical BM25 retrieval.",
                ex.Code);
            return null;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                "Gemini embedding failed ({ErrorType}); falling back to lexical BM25 retrieval.",
                ex.GetBaseException().GetType().Name);
            return null;
        }
        finally
        {
            if (entered)
                gate!.Exit();
        }
    }

    public async Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default)
    {
        if (texts.Count == 0)
            return [];

        if (texts.Count == 1)
            return [await GenerateEmbeddingAsync(texts[0], task, cancellationToken)];

        var results = new float[]?[texts.Count];
        if (!CanEmbed())
            return results;

        var taskType = MapTaskType(task);
        var batchTimeout = TimeSpan.FromSeconds(Math.Max(options.EmbeddingTimeoutSeconds * 3, 12));

        for (var offset = 0; offset < texts.Count; offset += MaxBatchSize)
        {
            var chunkCount = Math.Min(MaxBatchSize, texts.Count - offset);
            var batchRequests = new object[chunkCount];
            for (var i = 0; i < chunkCount; i++)
            {
                batchRequests[i] = new
                {
                    model = $"models/{options.EmbeddingModel}",
                    content = new { parts = new[] { new { text = texts[offset + i] } } },
                    taskType,
                    outputDimensionality = options.Dimensions
                };
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(batchTimeout);

            var entered = false;
            try
            {
                if (gate is not null)
                {
                    gate.Enter();
                    entered = true;
                }

                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"models/{options.EmbeddingModel}:batchEmbedContents")
                {
                    Content = JsonContent.Create(new { requests = batchRequests })
                };
                request.Headers.Add("x-goog-api-key", options.ApiKey!.Trim());

                using var response = await http.SendAsync(request, timeoutCts.Token);
                DeferGateIfRateLimited(response);
                if (!response.IsSuccessStatusCode)
                {
                    logger?.LogWarning(
                        "Gemini batch embedding returned HTTP {StatusCode}; falling back to lexical BM25 retrieval.",
                        (int)response.StatusCode);
                    break;
                }

                using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: timeoutCts.Token);
                if (document is null || !document.RootElement.TryGetProperty("embeddings", out var embeddings) ||
                    embeddings.ValueKind != JsonValueKind.Array)
                {
                    break;
                }

                var idx = 0;
                foreach (var item in embeddings.EnumerateArray())
                {
                    if (idx >= chunkCount) break;
                    results[offset + idx] = ExtractNormalizedVector(item);
                    idx++;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                logger?.LogWarning(
                    "Gemini batch embedding timed out after {TimeoutSeconds}s; falling back to lexical BM25 retrieval.",
                    (int)batchTimeout.TotalSeconds);
                break;
            }
            catch (AiException ex)
            {
                logger?.LogWarning(
                    "Gemini batch embedding skipped due to gate ({Code}); falling back to lexical BM25 retrieval.",
                    ex.Code);
                break;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    "Gemini batch embedding failed ({ErrorType}); falling back to lexical BM25 retrieval.",
                    ex.GetBaseException().GetType().Name);
                break;
            }
            finally
            {
                if (entered)
                    gate!.Exit();
            }
        }

        return results;
    }

    private float[]? ExtractNormalizedVector(JsonElement embeddingElement)
    {
        if (!embeddingElement.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Array)
            return null;

        var vector = values.EnumerateArray().Select(value => value.GetSingle()).ToArray();
        return KnowledgeVectors.IsValid(vector, options.Dimensions) ? NormalizeUnit(vector) : null;
    }

    private void DeferGateIfRateLimited(HttpResponseMessage response)
    {
        if (gate is null)
            return;

        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var retryAfter = response.Headers.RetryAfter;
            var now = (clock ?? TimeProvider.System).GetUtcNow();
            var defaultDelay = response.StatusCode == HttpStatusCode.ServiceUnavailable
                ? TimeSpan.FromSeconds(10)
                : TimeSpan.FromMinutes(1);
            var delay = retryAfter?.Delta ?? (retryAfter?.Date is { } date ? date - now : defaultDelay);
            if (delay <= TimeSpan.Zero)
                delay = defaultDelay;
            gate.Defer(delay);
        }
    }

    private static string MapTaskType(EmbeddingTask task) => task switch
    {
        EmbeddingTask.Document => "RETRIEVAL_DOCUMENT",
        EmbeddingTask.Query => "RETRIEVAL_QUERY",
        _ => "RETRIEVAL_DOCUMENT"
    };

    private bool CanEmbed()
    {
        if (!options.EnableVectorSearch || !options.IsConfigured)
            return false;

        if (!string.Equals(options.Provider, "Gemini", StringComparison.Ordinal))
            return false;

        if (!options.FreeTierConfirmed)
            return false;

        var key = options.ApiKey!.Trim();
        return !key.Any(ch => !char.IsAscii(ch) || char.IsWhiteSpace(ch) || char.IsControl(ch));
    }

    private static float[] NormalizeUnit(float[] vector)
    {
        var norm = Math.Sqrt(vector.Sum(value => (double)value * value));
        if (norm <= 0 || !double.IsFinite(norm))
            return vector;

        var normalized = new float[vector.Length];
        for (var i = 0; i < vector.Length; i++)
            normalized[i] = (float)(vector[i] / norm);
        return normalized;
    }
}

public sealed class NullTextEmbeddingProvider : ITextEmbeddingProvider
{
    public Task<float[]?> GenerateEmbeddingAsync(
        string text,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<float[]?>(null);

    public Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<float[]?>>(new float[]?[texts.Count]);
}


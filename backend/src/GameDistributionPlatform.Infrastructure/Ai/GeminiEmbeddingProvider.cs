using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.Ai;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

/// <summary>
/// Resilient Gemini embedding provider using HttpClient + embedContent with a short bounded timeout.
/// Never throws on network, timeout, quota, or configuration errors so Hybrid retrieval degrades cleanly to BM25.
/// </summary>
public sealed class GeminiEmbeddingProvider(
    HttpClient http,
    AiOptions options,
    ILogger<GeminiEmbeddingProvider>? logger = null) : ITextEmbeddingProvider
{
    public async Task<float[]?> GenerateEmbeddingAsync(
        string text,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default)
    {
        if (!CanEmbed() || string.IsNullOrWhiteSpace(text))
            return null;

        var taskType = task switch
        {
            EmbeddingTask.Document => "RETRIEVAL_DOCUMENT",
            EmbeddingTask.Query => "RETRIEVAL_QUERY",
            _ => "RETRIEVAL_DOCUMENT"
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(options.EmbeddingTimeoutSeconds));

        try
        {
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

            var vector = document.RootElement
                .GetProperty("embedding")
                .GetProperty("values")
                .EnumerateArray()
                .Select(value => value.GetSingle())
                .ToArray();

            if (!KnowledgeVectors.IsValid(vector, options.Dimensions))
                return null;

            return NormalizeUnit(vector);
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
        catch (Exception ex)
        {
            logger?.LogWarning(
                "Gemini embedding failed ({ErrorType}); falling back to lexical BM25 retrieval.",
                ex.GetBaseException().GetType().Name);
            return null;
        }
    }

    public async Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default)
    {
        if (texts.Count == 0)
            return [];

        var results = new float[]?[texts.Count];
        if (!CanEmbed())
            return results;

        for (var i = 0; i < texts.Count; i++)
        {
            var vector = await GenerateEmbeddingAsync(texts[i], task, cancellationToken);
            results[i] = vector;
            if (vector is null)
            {
                // Short-circuit remaining documents on failure/timeout/quota so a single request never stalls.
                break;
            }
        }

        return results;
    }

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


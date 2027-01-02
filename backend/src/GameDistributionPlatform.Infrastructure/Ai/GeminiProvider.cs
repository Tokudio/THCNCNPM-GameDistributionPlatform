using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Diagnostics;
using GameDistributionPlatform.Application.Ai;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

// Shared by requests so quota cooldowns also apply to subsequent Chat and Reindex calls.
public sealed class GeminiRequestGate(TimeProvider clock)
{
    private readonly object sync = new();
    private DateTimeOffset blockedUntil;
    private int active;

    internal void Enter()
    {
        lock (sync)
        {
            if (active >= 2 || clock.GetUtcNow() < blockedUntil)
                throw RateLimited();
            active++;
        }
    }

    internal void Exit()
    {
        lock (sync) active--;
    }

    internal void Defer(TimeSpan delay)
    {
        lock (sync)
        {
            var until = clock.GetUtcNow() + delay;
            if (until > blockedUntil) blockedUntil = until;
        }
    }

    internal static AiException RateLimited() =>
        new(429, "ai_provider_rate_limit", "Nhà cung cấp AI đang giới hạn lượt gọi hoặc hạn mức.");
}

public sealed class GeminiProvider(HttpClient http, AiOptions options, GeminiRequestGate gate, TimeProvider clock,
    ILogger<GeminiProvider>? logger = null)
    : IEmbeddingService, IChatCompletionService
{
    private static readonly TimeSpan EmbeddingDeadline = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan BatchEmbeddingDeadline = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan GenerationDeadline = TimeSpan.FromSeconds(22);

    public async Task<float[][]> EmbedAsync(IReadOnlyList<string> input, EmbeddingTask task, CancellationToken cancellationToken)
    {
        options.RequireProvider();
        if (input.Count == 0)
            return [];

        var taskType = task switch
        {
            EmbeddingTask.Document => "RETRIEVAL_DOCUMENT",
            EmbeddingTask.Query => "RETRIEVAL_QUERY",
            _ => throw new ArgumentOutOfRangeException(nameof(task))
        };

        // Single text (e.g. query embedding) uses :embedContent for minimal payload & tight 12s deadline.
        if (input.Count == 1)
        {
            using var document = await PostAsync("embedContent", EmbeddingDeadline, $"models/{options.EmbeddingModel}:embedContent", new
            {
                model = $"models/{options.EmbeddingModel}",
                content = new { parts = new[] { new { text = input[0] } } },
                taskType,
                outputDimensionality = options.Dimensions
            }, cancellationToken);
            try
            {
                using var timing = new AiStageTiming(logger, "embedding_response_parse");
                return [ParseNormalizedVector(document.RootElement.GetProperty("embedding"))];
            }
            catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException or FormatException)
            {
                throw InvalidResponse();
            }
        }

        // Multiple texts use :batchEmbedContents in bounded chunks (up to EmbedBatchSize, default 50)
        // so indexing 1,000+ games needs ~20-30 HTTP calls instead of 1,000+ sequential requests.
        var vectors = new float[input.Count][];
        var batchSize = Math.Clamp(options.EmbedBatchSize, 1, 100);
        for (var offset = 0; offset < input.Count; offset += batchSize)
        {
            var chunkCount = Math.Min(batchSize, input.Count - offset);
            var batchRequests = new object[chunkCount];
            for (var i = 0; i < chunkCount; i++)
            {
                batchRequests[i] = new
                {
                    model = $"models/{options.EmbeddingModel}",
                    content = new { parts = new[] { new { text = input[offset + i] } } },
                    taskType,
                    outputDimensionality = options.Dimensions
                };
            }

            using var document = await PostAsync("batchEmbedContents", BatchEmbeddingDeadline,
                $"models/{options.EmbeddingModel}:batchEmbedContents", new { requests = batchRequests }, cancellationToken);
            try
            {
                using var timing = new AiStageTiming(logger, "batch_embedding_response_parse");
                var embeddingsElement = document.RootElement.GetProperty("embeddings");
                if (embeddingsElement.ValueKind != JsonValueKind.Array || embeddingsElement.GetArrayLength() != chunkCount)
                    throw InvalidResponse();

                var idx = 0;
                foreach (var item in embeddingsElement.EnumerateArray())
                {
                    vectors[offset + idx] = ParseNormalizedVector(item);
                    idx++;
                }
            }
            catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException or FormatException)
            {
                throw InvalidResponse();
            }
        }

        return vectors;
    }

    private float[] ParseNormalizedVector(JsonElement embeddingElement)
    {
        var vector = embeddingElement.GetProperty("values")
            .EnumerateArray().Select(value => value.GetSingle()).ToArray();
        if (!KnowledgeVectors.IsValid(vector, options.Dimensions))
            throw InvalidResponse();

        var norm = Math.Sqrt(vector.Sum(value => (double)value * value));
        for (var component = 0; component < vector.Length; component++)
            vector[component] = (float)(vector[component] / norm);
        return vector;
    }

    public async Task<ChatCompletion> CompleteAsync(string question, IReadOnlyList<KnowledgeContext> context,
        CancellationToken cancellationToken)
    {
        options.RequireProvider();
        if (context.Count == 0) return new(string.Empty, []);
        using var document = await PostAsync("generateContent", GenerationDeadline, $"models/{options.ChatModel}:generateContent", new
        {
            systemInstruction = new { parts = new[] { new { text = GroundedChatPrompt.Instructions } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = GroundedChatPrompt.Input(question, context) } } } },
            generationConfig = new
            {
                candidateCount = 1,
                maxOutputTokens = 2048,
                responseMimeType = "application/json",
                responseJsonSchema = GroundedChatPrompt.AnswerSchema
            }
        }, cancellationToken);
        try
        {
            using var timing = new AiStageTiming(logger, "chat_response_parse");
            var root = document.RootElement;
            if (root.TryGetProperty("promptFeedback", out var feedback) && feedback.TryGetProperty("blockReason", out _))
                return new(string.Empty, []);
            var candidates = root.GetProperty("candidates");
            if (candidates.GetArrayLength() != 1) throw InvalidResponse();
            var candidate = candidates[0];
            var finishReason = candidate.GetProperty("finishReason").GetString();
            if (finishReason is "SAFETY" or "BLOCKLIST" or "PROHIBITED_CONTENT" or "RECITATION")
                return new(string.Empty, []);
            if (finishReason != "STOP") throw InvalidResponse();
            var parts = candidate.GetProperty("content").GetProperty("parts").EnumerateArray();
            var answer = string.Concat(parts.Where(part => !part.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
                .Select(part => part.GetProperty("text").GetString()));
            using var parsed = JsonDocument.Parse(answer);
            return new(parsed.RootElement.GetProperty("answer").GetString() ?? string.Empty,
                parsed.RootElement.GetProperty("sourceIds").EnumerateArray().Select(id => id.GetInt32()).ToArray());
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw InvalidResponse();
        }
    }

    private async Task<JsonDocument> PostAsync(string operation, TimeSpan deadline, string path, object body,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var elapsed = Stopwatch.StartNew();
        var outcome = "success";
        int? providerStatus = null;
        var entered = false;
        try
        {
            gate.Enter();
            entered = true;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(deadline);
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
            request.Headers.Add("x-goog-api-key", options.ApiKey!.Trim());
            using var response = await http.SendAsync(request, timeout.Token);
            providerStatus = (int)response.StatusCode;
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            {
                var retryAfter = response.Headers.RetryAfter;
                var defaultDelay = response.StatusCode == HttpStatusCode.ServiceUnavailable
                    ? TimeSpan.FromSeconds(10)
                    : TimeSpan.FromMinutes(1);
                var delay = retryAfter?.Delta ?? (retryAfter?.Date is { } date ? date - clock.GetUtcNow() : defaultDelay);
                if (delay <= TimeSpan.Zero)
                    delay = defaultDelay;
                gate.Defer(delay);
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests) throw GeminiRequestGate.RateLimited();
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw Credentials();
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw AccessDenied();
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new AiException(503, "ai_provider_model", "Model AI chưa khả dụng.");
            if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
                throw TimedOut();
            if (response.StatusCode == HttpStatusCode.BadRequest)
                throw await BadRequestAsync(response, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw Unavailable();
            using var timing = new AiStageTiming(logger, operation + "_json_parse");
            return await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: timeout.Token) ?? throw InvalidResponse();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "client_deadline";
            throw TimedOut();
        }
        catch (OperationCanceledException)
        {
            outcome = "request_cancelled";
            throw;
        }
        catch (AiException error)
        {
            outcome = error.Code;
            throw;
        }
        catch (HttpRequestException)
        {
            outcome = "network_error";
            throw Unavailable();
        }
        catch (JsonException)
        {
            outcome = "invalid_json";
            throw InvalidResponse();
        }
        finally
        {
            if (entered) gate.Exit();
            logger?.LogInformation(
                "Gemini operation {Operation} outcome {Outcome} provider status {ProviderStatus} elapsed {ElapsedMs} ms deadline {DeadlineMs} ms trace {TraceId}",
                operation, outcome, providerStatus, elapsed.ElapsedMilliseconds, (long)deadline.TotalMilliseconds,
                Activity.Current?.TraceId.ToString());
        }
    }

    private static async Task<AiException> BadRequestAsync(HttpResponseMessage response, CancellationToken ct)
    {
        // Gemini can report invalid API keys and project restrictions with HTTP 400.
        // Inspect only structured reason codes and never return or log the raw response.
        try
        {
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct);
            if (document is not null && document.RootElement.TryGetProperty("error", out var error))
            {
                if (error.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array &&
                    details.EnumerateArray().Any(detail => detail.TryGetProperty("reason", out var reason) &&
                        reason.GetString() is "API_KEY_INVALID" or "API_KEY_EXPIRED"))
                    return Credentials();
                if (error.TryGetProperty("status", out var status) && status.GetString() == "FAILED_PRECONDITION")
                    return AccessDenied();
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException) { }
        return Unavailable();
    }

    private static AiException Credentials() => new(503, "ai_provider_credentials", "Cấu hình nhà cung cấp AI không được chấp nhận.");
    private static AiException AccessDenied() => new(503, "ai_provider_access", "Nhà cung cấp AI chưa cấp quyền truy cập.");
    private static AiException TimedOut() => new(504, "ai_provider_timeout", "Nhà cung cấp AI phản hồi quá lâu.");
    private static AiException Unavailable() => new(502, "ai_provider_unavailable", "Nhà cung cấp AI chưa phản hồi thành công.");
    private static AiException InvalidResponse() => new(502, "ai_provider_response", "Phản hồi của nhà cung cấp AI không hợp lệ.");
}

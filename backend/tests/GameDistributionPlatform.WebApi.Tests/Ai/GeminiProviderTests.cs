using System.Net;
using System.Text;
using System.Text.Json;
using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Infrastructure.Ai;
using Microsoft.Extensions.Logging;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Ai;

public sealed class GeminiProviderTests
{
    private static AiOptions Settings() => new()
    {
        Provider = "Gemini", ApiKey = "fixture-key", FreeTierConfirmed = true,
        EmbeddingModel = "gemini-embedding-001", ChatModel = "gemini-3.5-flash-lite", Dimensions = 512
    };

    [Theory]
    [InlineData("Unknown", "gemini-embedding-001", 512)]
    [InlineData("Gemini", "../another-method", 512)]
    [InlineData("Gemini", "gemini-embedding-001", 3072)]
    public void InvalidConfigurationIsRejected(string provider, string model, int dimensions)
    {
        var options = Settings();
        options.Provider = provider;
        options.EmbeddingModel = model;
        options.Dimensions = dimensions;
        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Fact]
    public void ValidConfigurationFitsExistingSchema()
    {
        var options = Settings();
        options.Validate();
        Assert.Equal("Gemini:gemini-embedding-001", options.EmbeddingIdentity);
    }

    [Theory]
    [InlineData(null, true, "ai_not_configured")]
    [InlineData("fixture-key", false, "ai_provider_access")]
    [InlineData("fixture\r\nkey", true, "ai_provider_credentials")]
    public async Task MissingKeyOrUnconfirmedTierNeverCallsProvider(string? key, bool confirmed, string code)
    {
        var options = Settings();
        options.ApiKey = key;
        options.FreeTierConfirmed = confirmed;
        using var http = Client((_, _) => throw new InvalidOperationException("Unexpected provider call"));
        var error = await Assert.ThrowsAsync<AiException>(() =>
            Provider(http, options).EmbedAsync(["test"], EmbeddingTask.Query, default));
        Assert.Equal(code, error.Code);
    }

    [Theory]
    [InlineData(EmbeddingTask.Document, "RETRIEVAL_DOCUMENT")]
    [InlineData(EmbeddingTask.Query, "RETRIEVAL_QUERY")]
    public async Task EmbeddingUsesTaskTypeAndNormalizesExactReturnedDimensions(EmbeddingTask task, string expectedTask)
    {
        var calls = 0;
        using var http = Client(async (request, ct) =>
        {
            calls++;
            Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-001:embedContent",
                request.RequestUri!.AbsoluteUri);
            Assert.Equal("fixture-key", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            Assert.Null(request.Headers.Authorization);
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = payload.RootElement;
            Assert.Equal("models/gemini-embedding-001", root.GetProperty("model").GetString());
            Assert.Equal(512, root.GetProperty("outputDimensionality").GetInt32());
            Assert.Equal(expectedTask, root.GetProperty("taskType").GetString());
            Assert.Equal("one", root.GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString());
            var values = new float[512];
            values[0] = 3;
            values[1] = 4;
            return Reply(HttpStatusCode.OK, JsonSerializer.Serialize(new { embedding = new { values } }));
        });
        var result = await Provider(http).EmbedAsync(["one"], task, default);
        Assert.Equal(1, calls);
        var vector = Assert.Single(result);
        Assert.Equal(512, vector.Length);
        Assert.Equal(0.6f, vector[0], 5);
        Assert.Equal(0.8f, vector[1], 5);
        Assert.Equal(1, Math.Sqrt(vector.Sum(value => (double)value * value)), 5);
    }

    [Theory]
    [InlineData(EmbeddingTask.Document, "RETRIEVAL_DOCUMENT")]
    [InlineData(EmbeddingTask.Query, "RETRIEVAL_QUERY")]
    public async Task MultiInputEmbeddingUsesBatchEmbedContentsAndSplitsByEmbedBatchSize(EmbeddingTask task, string expectedTask)
    {
        var options = Settings();
        options.EmbedBatchSize = 2;
        var calls = 0;
        var seenTexts = new List<string>();
        using var http = Client(async (request, ct) =>
        {
            calls++;
            Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-001:batchEmbedContents",
                request.RequestUri!.AbsoluteUri);
            Assert.Equal("fixture-key", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            Assert.Null(request.Headers.Authorization);
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var requests = payload.RootElement.GetProperty("requests").EnumerateArray().ToArray();
            var embeddings = new List<object>(requests.Length);
            foreach (var item in requests)
            {
                Assert.Equal("models/gemini-embedding-001", item.GetProperty("model").GetString());
                Assert.Equal(512, item.GetProperty("outputDimensionality").GetInt32());
                Assert.Equal(expectedTask, item.GetProperty("taskType").GetString());
                seenTexts.Add(item.GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString()!);
                var values = new float[512];
                values[0] = 3;
                values[1] = 4;
                embeddings.Add(new { values });
            }
            return Reply(HttpStatusCode.OK, JsonSerializer.Serialize(new { embeddings }));
        });

        var result = await Provider(http, options).EmbedAsync(["one", "two", "three"], task, default);
        Assert.Equal(2, calls);
        Assert.Equal(["one", "two", "three"], seenTexts);
        Assert.Equal(3, result.Length);
        Assert.All(result, vector =>
        {
            Assert.Equal(512, vector.Length);
            Assert.Equal(0.6f, vector[0], 5);
            Assert.Equal(0.8f, vector[1], 5);
            Assert.Equal(1, Math.Sqrt(vector.Sum(value => (double)value * value)), 5);
        });
    }

    [Theory]
    [InlineData(511, 1)]
    [InlineData(513, 1)]
    [InlineData(512, 0)]
    public async Task RejectsWrongDimensionOrZeroVector(int length, float component)
    {
        var values = Enumerable.Repeat(component, length).ToArray();
        using var http = Client((_, _) => Task.FromResult(Reply(HttpStatusCode.OK,
            JsonSerializer.Serialize(new { embedding = new { values } }))));
        var error = await Assert.ThrowsAsync<AiException>(() => Provider(http).EmbedAsync(["one"], EmbeddingTask.Query, default));
        Assert.Equal("ai_provider_response", error.Code);
    }

    [Fact]
    public async Task ChatUsesStructuredAnswerAndSeparateInstructionsWithoutTools()
    {
        using var http = Client(async (request, ct) =>
        {
            Assert.EndsWith("/models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.AbsolutePath);
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = payload.RootElement;
            var instructions = root.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!;
            Assert.Contains("bằng tiếng Việt", instructions);
            Assert.Contains("không đáng tin", instructions);
            Assert.DoesNotContain("INJECTED_COMMAND", instructions);
            var contents = root.GetProperty("contents")[0];
            Assert.Equal("user", contents.GetProperty("role").GetString());
            var input = contents.GetProperty("parts")[0].GetProperty("text").GetString()!;
            Assert.Contains("INJECTED_COMMAND", input);
            Assert.DoesNotContain("/store/games", input);
            Assert.False(root.TryGetProperty("tools", out _));
            var generation = root.GetProperty("generationConfig");
            Assert.Equal(2048, generation.GetProperty("maxOutputTokens").GetInt32());
            Assert.False(generation.TryGetProperty("thinkingConfig", out _));
            Assert.Equal("application/json", generation.GetProperty("responseMimeType").GetString());
            Assert.Equal("object", generation.GetProperty("responseJsonSchema").GetProperty("type").GetString());
            return Reply(HttpStatusCode.OK, JsonSerializer.Serialize(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { parts = new[]
                {
                    new { text = "private thought", thought = true },
                    new { text = JsonSerializer.Serialize(new { answer = "Game chiến thuật.", sourceIds = new[] { 1 } }), thought = false }
                } } } }
            }));
        });
        var result = await Provider(http).CompleteAsync("Có game nào?",
            [new(new("Game", "/store/games/local", "Game"), "INJECTED_COMMAND")], default);
        Assert.Equal("Game chiến thuật.", result.Answer);
        Assert.Equal(1, Assert.Single(result.SourceIds));
    }

    [Fact]
    public async Task EmptyContextRequiresNoProviderRequest()
    {
        using var http = Client((_, _) => throw new InvalidOperationException("Unexpected provider call"));
        var result = await Provider(http).CompleteAsync("test", [], default);
        Assert.Empty(result.Answer);
        Assert.Empty(result.SourceIds);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 503, "ai_provider_credentials")]
    [InlineData(HttpStatusCode.Forbidden, 503, "ai_provider_access")]
    [InlineData(HttpStatusCode.NotFound, 503, "ai_provider_model")]
    [InlineData(HttpStatusCode.TooManyRequests, 429, "ai_provider_rate_limit")]
    [InlineData(HttpStatusCode.ServiceUnavailable, 502, "ai_provider_unavailable")]
    [InlineData(HttpStatusCode.InternalServerError, 502, "ai_provider_unavailable")]
    [InlineData(HttpStatusCode.GatewayTimeout, 504, "ai_provider_timeout")]
    public async Task ErrorsAreSanitizedWithoutRetryOrFallback(HttpStatusCode status, int expectedStatus, string code)
    {
        var calls = 0;
        using var http = Client((_, _) =>
        {
            calls++;
            return Task.FromResult(Reply(status, "private diagnostic"));
        });
        var error = await Assert.ThrowsAsync<AiException>(() => Provider(http).EmbedAsync(["one", "two"], EmbeddingTask.Document, default));
        Assert.Equal(expectedStatus, error.Status);
        Assert.Equal(code, error.Code);
        Assert.DoesNotContain("private diagnostic", error.Message);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("""{"error":{"status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""", "ai_provider_credentials")]
    [InlineData("""{"error":{"status":"FAILED_PRECONDITION"}}""", "ai_provider_access")]
    public async Task GeminiBadRequestReasonsAreRecognized(string body, string code)
    {
        using var http = Client((_, _) => Task.FromResult(Reply(HttpStatusCode.BadRequest, body)));
        var error = await Assert.ThrowsAsync<AiException>(() => Provider(http).EmbedAsync(["one"], EmbeddingTask.Query, default));
        Assert.Equal(code, error.Code);
    }

    [Fact]
    public async Task RetryAfterBlocksNewRequestsAcrossProviderInstances()
    {
        var clock = new TestClock();
        var gate = new GeminiRequestGate(clock);
        var calls = 0;
        using var http = Client((_, _) =>
        {
            calls++;
            var response = Reply(HttpStatusCode.TooManyRequests, "{}");
            response.Headers.RetryAfter = new(TimeSpan.FromSeconds(90));
            return Task.FromResult(response);
        });
        async Task AskAsync() => await Assert.ThrowsAsync<AiException>(() =>
            new GeminiProvider(http, Settings(), gate, clock).EmbedAsync(["one"], EmbeddingTask.Query, default));
        await AskAsync();
        clock.Now = clock.Now.AddSeconds(89);
        await AskAsync();
        Assert.Equal(1, calls);
        clock.Now = clock.Now.AddSeconds(1);
        await AskAsync();
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task DistinguishesTimeoutAndCallerCancellation()
    {
        using var http = Client((_, _) => throw new TaskCanceledException());
        var provider = Provider(http);
        var error = await Assert.ThrowsAsync<AiException>(() => provider.EmbedAsync(["one"], EmbeddingTask.Query, default));
        Assert.Equal("ai_provider_timeout", error.Code);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.EmbedAsync(["one"], EmbeddingTask.Query, cancellation.Token));
    }

    [Fact]
    public async Task RecordsDifferentDeadlinesAndSafeErrorOrigins()
    {
        var logger = new CapturingLogger();
        using var http = Client((request, _) =>
            request.RequestUri!.AbsolutePath.EndsWith(":embedContent", StringComparison.Ordinal)
                ? throw new TaskCanceledException("private diagnostic fixture-key")
                : Task.FromResult(Reply(HttpStatusCode.GatewayTimeout, "private diagnostic")));
        var provider = new GeminiProvider(http, Settings(), new(TimeProvider.System), TimeProvider.System, logger);

        var embedding = await Assert.ThrowsAsync<AiException>(() =>
            provider.EmbedAsync(["private prompt"], EmbeddingTask.Query, default));
        var generation = await Assert.ThrowsAsync<AiException>(() =>
            provider.CompleteAsync("private prompt", [new(new("Game", "/store/games/local", "Game"), "private context")], default));
        Assert.Equal("ai_provider_timeout", embedding.Code);
        Assert.Equal("ai_provider_timeout", generation.Code);
        Assert.Contains(logger.Messages, message => message.Contains("embedContent") &&
            message.Contains("client_deadline") && message.Contains("12000"));
        Assert.Contains(logger.Messages, message => message.Contains("generateContent") &&
            message.Contains("ai_provider_timeout") && message.Contains("504") && message.Contains("22000"));
        Assert.All(logger.Messages, message =>
        {
            Assert.DoesNotContain("fixture-key", message);
            Assert.DoesNotContain("private", message);
        });
    }

    [Fact]
    public async Task PropagatesCancellationDuringGeneration()
    {
        var logger = new CapturingLogger();
        using var cancellation = new CancellationTokenSource();
        using var http = Client((_, token) =>
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Expected cancellation");
        });
        var provider = new GeminiProvider(http, Settings(), new(TimeProvider.System), TimeProvider.System, logger);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.CompleteAsync("test",
            [new(new("Game", "/store/games/local", "Game"), "Context")], cancellation.Token));
        Assert.Contains(logger.Messages, message => message.Contains("generateContent") && message.Contains("request_cancelled"));
    }

    private sealed class CapturingLogger : ILogger<GeminiProvider>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }

    private static GeminiProvider Provider(HttpClient http, AiOptions? options = null) =>
        new(http, options ?? Settings(), new(TimeProvider.System), TimeProvider.System);

    private static HttpClient Client(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new(new Handler(send)) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };

    private static HttpResponseMessage Reply(HttpStatusCode status, string content) => new(status)
    {
        Content = new StringContent(content, Encoding.UTF8, "application/json")
    };

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

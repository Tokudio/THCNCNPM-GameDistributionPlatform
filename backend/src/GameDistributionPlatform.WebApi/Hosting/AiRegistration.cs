using System.Threading.RateLimiting;
using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Infrastructure.Ai;
using Microsoft.AspNetCore.RateLimiting;

namespace GameDistributionPlatform.WebApi.Hosting;

internal static class AiRegistration
{
    public const string ChatPolicy = "ai-chat";

    public static void AddAiAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("Ai").Get<AiOptions>() ?? new();
        settings.Provider = configuration["Ai:Provider"] ?? "Gemini";
        if (settings.Provider == "Gemini")
        {
            var gemini = configuration.GetSection("Gemini");
            settings.ApiKey = gemini["ApiKey"];
            settings.EmbeddingModel = gemini["EmbeddingModel"] ?? "gemini-embedding-001";
            settings.EmbeddingModelVersion = gemini["EmbeddingModelVersion"] ?? settings.EmbeddingModelVersion;
            settings.ChatModel = gemini["ChatModel"] ?? "gemini-3.5-flash-lite";
            settings.Dimensions = gemini.GetValue("EmbeddingDimensions", 512);
            settings.FreeTierConfirmed = gemini.GetValue("FreeTierConfirmed", false);
        }
        else if (settings.Provider == "OpenAI")
            settings.ApiKey ??= configuration["OPENAI_API_KEY"] ?? configuration["OpenAI:ApiKey"];
        settings.Validate();
        services.AddMemoryCache();
        services.AddSingleton(settings);
        services.AddSingleton<IAiKnowledgeCacheInvalidator, AiKnowledgeCacheInvalidator>();
        services.AddSingleton<InMemoryEmbeddingIndex>();
        services.AddSingleton<AiRequestQuota>();
        services.AddSingleton<IAiChatQuota>(provider => provider.GetRequiredService<AiRequestQuota>());
        services.AddSingleton<KnowledgeIndexGate>();
        if (settings.Provider == "Gemini")
        {
            services.AddSingleton<GeminiRequestGate>();
            RegisterProvider<GeminiProvider>(services, "https://generativelanguage.googleapis.com/v1beta/");
            services.AddHttpClient<GeminiEmbeddingProvider>(http =>
            {
                http.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
                http.MaxResponseContentBufferSize = 1_500_000;
                http.Timeout = Timeout.InfiniteTimeSpan;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
            services.AddScoped<ITextEmbeddingProvider>(provider => provider.GetRequiredService<GeminiEmbeddingProvider>());
        }
        else
        {
            RegisterProvider<OpenAiProvider>(services, "https://api.openai.com/v1/");
            services.AddSingleton<ITextEmbeddingProvider, NullTextEmbeddingProvider>();
        }
        services.AddSingleton<IRagReranker, HybridRagReranker>();
        services.AddScoped<IKnowledgeVectorStore, KnowledgeVectorStoreService>();
        services.AddScoped<IKnowledgeIngestionService, KnowledgeIngestionService>();
        services.AddScoped<IKnowledgeRetrievalService, HybridKnowledgeRetrievalService>();
        services.AddScoped<AiContextResolver>();
        services.AddScoped<IAiGameDiscoveryService, AiGameDiscoveryService>();
        services.AddScoped<IRagChatService, RagChatService>();

        services.AddRateLimiter(rate =>
        {
            rate.AddPolicy(ChatPolicy, context =>
            {
                var address = context.Connection.RemoteIpAddress;
                if (address?.IsIPv4MappedToIPv6 == true) address = address.MapToIPv4();
                var bucket = (int)(unchecked((uint)HashCode.Combine(address)) % 4096);
                return RateLimitPartition.GetFixedWindowLimiter(
                    bucket,
                    _ => Window(settings.ChatRateLimitPerMinute, TimeSpan.FromSeconds(settings.ChatRateLimitWindowSeconds)));
            });
        });
    }

    private static void RegisterProvider<T>(IServiceCollection services, string baseAddress)
        where T : class, IEmbeddingService, IChatCompletionService
    {
        services.AddHttpClient<T>(http =>
        {
            http.BaseAddress = new Uri(baseAddress);
            http.MaxResponseContentBufferSize = 1_500_000;
            // GeminiProvider owns separate, bounded deadlines for embedding and generation.
            http.Timeout = typeof(T) == typeof(GeminiProvider) ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(13);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
        .RemoveAllLoggers();
        // Both interfaces resolve one provider instance in each request.
        services.AddScoped<IEmbeddingService>(provider => provider.GetRequiredService<T>());
        services.AddScoped<IChatCompletionService>(provider => (T)provider.GetRequiredService<IEmbeddingService>());
    }

    internal static FixedWindowRateLimiterOptions Window(int permits, TimeSpan duration) => new()
    {
        PermitLimit = permits,
        Window = duration,
        QueueLimit = 0,
        AutoReplenishment = true
    };
}

public sealed class AiRequestQuota(AiOptions options) : IAiChatQuota, IDisposable
{
    private readonly FixedWindowRateLimiter chat = new(new FixedWindowRateLimiterOptions
    {
        PermitLimit = options.ChatPerHour,
        Window = TimeSpan.FromHours(1),
        QueueLimit = 0,
        AutoReplenishment = true
    });
    private readonly FixedWindowRateLimiter index = new(new FixedWindowRateLimiterOptions
    {
        PermitLimit = 1,
        Window = TimeSpan.FromMinutes(5),
        QueueLimit = 0,
        AutoReplenishment = true
    });

    public void RequireChatPermit()
    {
        using var lease = chat.AttemptAcquire();
        if (!lease.IsAcquired) throw new AiException(429, "ai_chat_budget", "Đã đạt giới hạn lượt hỏi AI. Vui lòng thử lại sau.");
    }

    public void RequireIndexPermit()
    {
        using var lease = index.AttemptAcquire();
        if (!lease.IsAcquired) throw new AiException(429, "ai_index_budget", "Vui lòng chờ trước khi cập nhật chỉ mục AI.");
    }

    public void Dispose()
    {
        chat.Dispose();
        index.Dispose();
    }
}

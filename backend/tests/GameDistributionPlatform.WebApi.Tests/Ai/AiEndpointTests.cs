using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Infrastructure.Ai;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Ai;

public sealed class AiEndpointTests : IDisposable
{
    private readonly CustomWebApplicationFactory factory = new DisabledAiFactory();
    private const string Chat = "/api/v1/ai/chat";
    private const string Reindex = "/api/v1/ai/knowledge/reindex";

    private sealed class DisabledAiFactory : CustomWebApplicationFactory
    {
        protected override Dictionary<string, string?> GetTestSettings()
        {
            var settings = base.GetTestSettings();
            settings["Ai:Provider"] = "Gemini";
            settings["Gemini:ApiKey"] = "";
            settings["Ai:ApiKey"] = "old-openai-fixture";
            return settings;
        }
    }

    [Fact]
    public void GeminiSelectionUsesOnlyGeminiAndNeverUsesOpenAiKey()
    {
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var options = services.GetRequiredService<AiOptions>();
        Assert.Equal("Gemini", options.Provider);
        Assert.Equal("gemini-embedding-001", options.EmbeddingModel);
        Assert.Equal("gemini-3.5-flash-lite", options.ChatModel);
        Assert.Equal(512, options.Dimensions);
        Assert.False(options.IsConfigured);
        var embeddings = Assert.IsType<GeminiProvider>(services.GetRequiredService<IEmbeddingService>());
        Assert.Same(embeddings, services.GetRequiredService<IChatCompletionService>());
        Assert.Null(services.GetService<OpenAiProvider>());
    }

    [Fact]
    public async Task MissingProviderReturnsProblemDetailsAndLimitsGuestRequests()
    {
        using var guest = factory.CreateClient();
        for (var index = 0; index < 4; index++)
        {
            using var response = await guest.PostAsJsonAsync(Chat, new { message = "Gợi ý game chiến thuật" });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("ai_not_configured", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        using var blocked = await guest.PostAsJsonAsync(Chat, new { message = "Game miễn phí" });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
    }

    [Fact]
    public async Task ConfigurableHigherRateLimitSupportsConsecutiveLocalDemoQuestions()
    {
        using var demoFactory = new HighRateLimitDemoFactory();
        using var guest = demoFactory.CreateClient();

        // 15 consecutive questions must NOT hit 429 when ChatRateLimitPerMinute is set to 60 (as in Development/Local Demo)
        for (var index = 0; index < 15; index++)
        {
            using var response = await guest.PostAsJsonAsync(Chat, new { message = $"Gợi ý game số {index}" });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
    }

    private sealed class HighRateLimitDemoFactory : CustomWebApplicationFactory
    {
        protected override Dictionary<string, string?> GetTestSettings()
        {
            var settings = base.GetTestSettings();
            settings["Ai:Provider"] = "Gemini";
            settings["Gemini:ApiKey"] = "";
            settings["Ai:ChatRateLimitPerMinute"] = "60";
            settings["Ai:ChatPerHour"] = "120";
            return settings;
        }
    }

    [Fact]
    public async Task RejectsBlankOrOversizeRequestsAndRestrictsReindexToAdmin()
    {
        using var guest = factory.CreateClient();
        using var user = await AccountAsync("User");
        using var admin = await AccountAsync("Admin");
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync(Chat, new { message = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync(Chat, new { message = new string('a', 501) })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync(Reindex, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsync(Reindex, null)).StatusCode);
        using var response = await admin.PostAsync(Reindex, null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("ai_not_configured", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    private async Task<HttpClient> AccountAsync(string name)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new ApplicationUser { UserName = Guid.NewGuid().ToString("N") };
        db.Users.Add(user);
        var role = await db.Roles.SingleAsync(role => role.Name == name);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        await db.SaveChangesAsync();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", IntegrationTestHelper.CreateTestJwtToken(userId: user.Id));
        return client;
    }

    public void Dispose() => factory.Dispose();
}

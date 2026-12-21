using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.WebApi.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Route("api/v1/ai")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AiController : ControllerBase
{
    [HttpPost("chat")]
    [AllowAnonymous]
    [EnableRateLimiting(AiRegistration.ChatPolicy)]
    [RequestSizeLimit(16384)]
    public Task<ChatResponse> Chat(ChatRequest request, [FromServices] IRagChatService chat,
        [FromServices] AiOptions settings, CancellationToken cancellationToken)
    {
        settings.RequireProvider();
        return chat.AskAsync(request, cancellationToken);
    }

    [HttpPost("knowledge/reindex")]
    [Authorize(Roles = SeedConstants.AppRoles.Admin)]
    public Task<KnowledgeIndexResult> Reindex([FromServices] IKnowledgeIngestionService knowledge,
        [FromServices] AiOptions settings, [FromServices] AiRequestQuota quota, CancellationToken cancellationToken)
    {
        settings.RequireProvider();
        quota.RequireIndexPermit();
        return knowledge.ReindexAsync(cancellationToken);
    }
}

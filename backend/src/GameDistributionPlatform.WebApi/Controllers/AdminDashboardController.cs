using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize(Roles = SeedConstants.AppRoles.Admin)]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/admin/dashboard")]
public sealed class AdminDashboardController(IAdminReportingService reports) : ControllerBase
{
    [HttpGet]
    [HttpGet("summary")]
    public Task<DashboardSummaryResponse> GetSummary([FromQuery] int days = 7, CancellationToken cancellationToken = default) =>
        reports.GetDashboardAsync(days, cancellationToken);

    [HttpGet("/api/v1/admin/pending-counts")]
    public Task<AdminPendingCountsResponse> GetPendingCounts(CancellationToken cancellationToken = default) =>
        reports.GetPendingCountsAsync(cancellationToken);
}

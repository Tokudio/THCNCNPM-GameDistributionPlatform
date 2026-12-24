using GameDistributionPlatform.Application.DTOs;

namespace GameDistributionPlatform.Application.Interfaces;

public interface IAdminReportingService
{
    Task<DashboardSummaryResponse> GetDashboardAsync(CancellationToken cancellationToken);
    Task<DashboardSummaryResponse> GetDashboardAsync(int days, CancellationToken cancellationToken);
    Task<AdminPendingCountsResponse> GetPendingCountsAsync(CancellationToken cancellationToken = default);
    Task<PageResponse<AdminOrderSummaryResponse>> GetOrdersAsync(AdminOrderQuery query, CancellationToken cancellationToken);
    Task<AdminOrderDetailResponse> GetOrderAsync(Guid id, CancellationToken cancellationToken);
}

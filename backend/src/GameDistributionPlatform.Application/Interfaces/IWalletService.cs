using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Application.Interfaces;

public interface IWalletService
{
    Task<WalletSummary> GetAsync(Guid userId, CancellationToken cancellationToken);
    Task<WalletPage<WalletTransactionResponse>> GetTransactionsAsync(Guid userId, WalletPageQuery query,
        CancellationToken cancellationToken);
    Task<WalletPage<WalletTopupResponse>> GetTopupsAsync(Guid userId, WalletTopupStatus? status,
        WalletPageQuery query, CancellationToken cancellationToken);
    Task<WalletTopupResponse> GetTopupAsync(Guid userId, Guid id, CancellationToken cancellationToken);
    Task<WalletPage<AdminWalletTopupResponse>> GetAdminTopupsAsync(WalletTopupStatus? status,
        WalletPageQuery query, CancellationToken cancellationToken);
    Task<AdminWalletTopupResponse> GetAdminTopupAsync(Guid id, CancellationToken cancellationToken);
}

public interface IWalletTopupService
{
    Task<WalletOperationReceipt> CreateAsync(Guid userId, Guid key, CreateWalletTopupRequest request,
        CancellationToken cancellationToken);
    Task<WalletOperationReceipt> CreateDemoAsync(Guid userId, Guid key, CreateWalletTopupRequest request,
        CancellationToken cancellationToken);
    Task<WalletOperationReceipt> ReviewAsync(Guid adminId, Guid id, Guid key, ReviewWalletTopupRequest request,
        CancellationToken cancellationToken);
}

public interface IWalletVnPayTopupService
{
    Task<CreateWalletVnPayTopupResponse> CreateAsync(
        Guid userId,
        CreateWalletTopupRequest request,
        string? clientIp,
        CancellationToken cancellationToken);

    Task<WalletVnPayConfirmResponse> ConfirmReturnAsync(
        Guid userId,
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken);

    Task<VnPayIpnResponse> ProcessIpnAsync(
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken);
}

public interface IWalletOperationReader
{
    Task<WalletOperationReceipt> GetAsync(Guid actorId, WalletOperationType operation, Guid key,
        CancellationToken cancellationToken);
    Task<WalletCheckoutReceipt> GetCheckoutAsync(Guid actorId, Guid key, CancellationToken cancellationToken);
}

public interface IWalletCheckoutService
{
    Task<WalletCheckoutReceipt> PayAsync(Guid userId, Guid orderId, Guid key, CancellationToken cancellationToken);
}

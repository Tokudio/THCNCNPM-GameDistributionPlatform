using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data.Wallets;

namespace GameDistributionPlatform.Infrastructure.Services;

// Keep Wallet dependencies out of Mock and free-claim requests.
public sealed class WalletCheckoutService(OrderService orders, WalletOperationService operations,
    IWalletBalanceWriter writer, TimeProvider clock) : IWalletCheckoutService
{
    public Task<WalletCheckoutReceipt> PayAsync(Guid userId, Guid orderId, Guid key, CancellationToken cancellationToken) =>
        orders.CompleteWalletPaymentAsync(userId, orderId, key, operations, writer, clock, cancellationToken);
}

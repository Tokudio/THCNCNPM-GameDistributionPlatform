using System.Data;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Orders;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Common;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Refunds;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class OrderService(
    AppDbContext db,
    CheckoutAvailability availability,
    NotificationService? notifications = null,
    TimeProvider? clock = null) : IOrderService
{
    private const string FailureMessage = "The simulated payment failed. No money was charged.";
    private const string SuccessMessage = "The simulated payment succeeded. No money was charged.";

    public Task<CreateOrderResult> CreateAsync(Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        if (gameId == Guid.Empty) throw new BadRequestException("A valid game ID is required.");

        return WriteAsync(userId, async () =>
        {
            var game = await db.Games.AsNoTracking()
                .Include(game => game.GameCategories).ThenInclude(link => link.Category)
                .SingleOrDefaultAsync(game => game.Id == gameId && game.Status == GameStatus.Published, cancellationToken)
                ?? throw new NotFoundException("Published game was not found.");

            await EnsureNotOwnedAsync(userId, gameId, cancellationToken);
            var pending = await OrderDetails(userId)
                .Where(order => order.Status == OrderStatus.Pending && order.Items.Count == 1 &&
                    order.Items.Any(item => item.GameId == gameId))
                .OrderBy(order => order.CreatedAt).ThenBy(order => order.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (pending is not null) return new CreateOrderResult(ToResponse(pending), false);

            var total = OrderPricing.Total(game.Price, game.DiscountPercent);
            var now = DateTime.UtcNow;
            var order = new Order { UserId = userId, Currency = game.Currency, TotalAmount = total, CreatedAt = now };
            order.OrderCode = $"ORD-{order.Id:N}";
            var item = new OrderItem { GameId = game.Id, GameTitle = game.Title, UnitPrice = game.Price, CreatedAt = now };
            order.Items.Add(item);
            if (total == 0)
            {
                // A zero-total claim has a paid order and ownership, with no payment record.
                await MarkPaidAsync(order, item, now, cancellationToken);
                notifications?.StageEntitlement(order, item, NotificationType.FreeClaim, now);
            }

            db.Orders.Add(order);
            await db.SaveChangesAsync(cancellationToken);
            return new CreateOrderResult(ToResponse(order, game), true);
        }, cancellationToken);
    }

    public async Task<OrderResponse> GetAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await OrderDetails(userId).SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken)
            ?? throw new NotFoundException("Order was not found.");
        return ToResponse(order);
    }

    public async Task<PageResponse<OrderSummaryResponse>> GetMineAsync(
        Guid userId, OrderQuery query, CancellationToken cancellationToken)
    {
        CatalogInput.Validate(query);
        var orders = db.Orders.AsNoTracking().Where(order => order.UserId == userId);
        if (query.Status.HasValue)
        {
            var status = query.Status.Value;
            orders = orders.Where(order => order.Status == status);
        }

        var count = await orders.CountAsync(cancellationToken);
        var rows = await orders
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Include(order => order.Items).ThenInclude(item => item.Game)
            .Include(order => order.Payments)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var orderIds = rows.Select(order => order.Id).ToArray();
        var gameIds = rows
            .Select(order => order.Items.OrderBy(item => item.Id).FirstOrDefault()?.GameId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();

        var latestRefundByOrderId = orderIds.Length == 0
            ? new Dictionary<Guid, RefundRequest>()
            : (await db.RefundRequests.AsNoTracking()
                .Where(row => orderIds.Contains(row.OrderId))
                .ToListAsync(cancellationToken))
                .GroupBy(row => row.OrderId)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .OrderByDescending(row => row.Status == RefundRequestStatus.Approved)
                        .ThenByDescending(row => row.Status == RefundRequestStatus.Pending)
                        .ThenByDescending(row => row.CreatedAt)
                        .First());

        var ownedGameIds = gameIds.Length == 0
            ? new HashSet<Guid>()
            : (await db.UserLibraries.AsNoTracking()
                .Where(item => item.UserId == userId && gameIds.Contains(item.GameId))
                .Select(item => item.GameId)
                .ToListAsync(cancellationToken))
                .ToHashSet();

        var nowUtc = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;

        var items = rows.Select(order =>
        {
            var original = order.Items.Sum(item => item.UnitPrice);
            var discount = original - order.TotalAmount;
            var primaryItem = order.Items.OrderBy(item => item.Id).FirstOrDefault();
            var payment = order.Payments
                .OrderByDescending(p => p.Status == PaymentStatus.Succeeded)
                .ThenByDescending(p => p.AttemptNumber)
                .FirstOrDefault();

            latestRefundByOrderId.TryGetValue(order.Id, out var latestRefund);
            var refundStatus = latestRefund?.Status.ToString();
            var refundAdminNote = latestRefund?.AdminNote;
            var canRequestRefund = false;
            string? refundIneligibleReason = null;

            if (order.Status == OrderStatus.Paid)
            {
                if (latestRefund?.Status is RefundRequestStatus.Pending or RefundRequestStatus.Approved)
                {
                    canRequestRefund = false;
                }
                else if (order.TotalAmount <= 0)
                {
                    refundIneligibleReason = "Không hỗ trợ hoàn tiền cho trò chơi miễn phí.";
                }
                else if (primaryItem is null || !ownedGameIds.Contains(primaryItem.GameId))
                {
                    refundIneligibleReason = "Trò chơi không còn trong thư viện của bạn.";
                }
                else
                {
                    var purchaseTime = order.PaidAt ?? order.CreatedAt;
                    if (purchaseTime.Kind != DateTimeKind.Utc)
                        purchaseTime = DateTime.SpecifyKind(purchaseTime, DateTimeKind.Utc);

                    if (nowUtc - purchaseTime > RefundService.RefundWindow)
                        refundIneligibleReason = RefundService.ExpiredBadgeText;
                    else
                        canRequestRefund = true;
                }
            }

            return new OrderSummaryResponse(
                order.Id,
                order.OrderCode,
                order.Status,
                order.Currency,
                SpecifyUtc(order.CreatedAt),
                order.TotalAmount,
                payment?.Status,
                SpecifyUtc(order.PaidAt),
                original,
                discount,
                payment?.Method,
                primaryItem?.GameId,
                primaryItem?.GameTitle,
                primaryItem?.Game?.CoverImageUrl,
                canRequestRefund,
                refundIneligibleReason,
                refundStatus,
                refundAdminNote);
        }).ToList();

        return new PageResponse<OrderSummaryResponse>(query.PageNumber, query.PageSize, count,
            (int)Math.Ceiling((decimal)count / query.PageSize), items);
    }

    public Task<MockPaymentResponse> CompleteMockPaymentAsync(
        Guid userId, Guid orderId, MockPaymentOutcome outcome, CancellationToken cancellationToken)
    {
        EnsureCheckoutAvailable();
        if (!Enum.IsDefined(outcome)) throw new BadRequestException("Choose a valid mock payment outcome.");

        return WriteAsync(userId, async () =>
        {
            var order = await LoadPaymentOrderAsync(userId, orderId, cancellationToken)
                ?? throw new NotFoundException("Order was not found.");
            var success = outcome == MockPaymentOutcome.Success;
            var orderStatus = success ? OrderStatus.Paid : OrderStatus.Cancelled;
            var paymentStatus = success ? PaymentStatus.Succeeded : PaymentStatus.Failed;
            var key = $"mock:{order.Id:N}";

            // The server assigns one immutable mock attempt per order. An identical replay gets its saved result.
            var existing = order.Payments.SingleOrDefault(payment => payment.IdempotencyKey == key);
            if (existing is not null && existing.Status == paymentStatus && order.Status == orderStatus)
            {
                return ToPaymentResponse(order, existing);
            }

            if (order.Status == OrderStatus.Paid || order.Payments.Any(payment => payment.Status == PaymentStatus.Succeeded))
            {
                throw new ConflictException("Đơn hàng này đã được thanh toán trước đó.");
            }

            if (order.Status == OrderStatus.Refunded)
            {
                throw new ConflictException("Đơn hàng này đã được hoàn tiền, không thể thanh toán lại.");
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                throw new ConflictException("Đơn hàng này đã bị hủy. Vui lòng tạo đơn hàng mới.");
            }

            if (order.Status != OrderStatus.Pending ||
                order.TotalAmount <= 0 || order.Items.Count != 1 ||
                order.Payments.Any(payment => payment.Method == PaymentMethod.Mock))
            {
                throw new ConflictException("Đơn hàng này không thể thực hiện thanh toán mô phỏng mới.");
            }

            var item = order.Items.Single();
            if (success && item.Game.Status != GameStatus.Published)
            {
                throw new ConflictException("Trò chơi này không còn khả dụng. Đơn hàng chưa bị trừ tiền.");
            }

            var now = DateTime.UtcNow;
            foreach (var pendingAttempt in order.Payments.Where(row => row.Status == PaymentStatus.Pending))
            {
                pendingAttempt.Status = PaymentStatus.Failed;
                pendingAttempt.CompletedAt = now;
                pendingAttempt.FailureReason = "Đã chuyển sang thanh toán mô phỏng.";
            }

            var attemptNumber = order.Payments.Count == 0
                ? 1
                : order.Payments.Max(row => row.AttemptNumber) + 1;
            var payment = new Payment
            {
                OrderId = order.Id, Amount = order.TotalAmount, Currency = order.Currency,
                Method = PaymentMethod.Mock, Status = paymentStatus, AttemptNumber = attemptNumber, IdempotencyKey = key,
                TransactionReference = success ? key : null, FailureReason = success ? null : FailureMessage,
                CreatedAt = now, CompletedAt = now
            };
            if (success)
            {
                await EnsureNotOwnedAsync(userId, item.GameId, cancellationToken);
                db.UserLibraries.Add(await MarkPaidAsync(order, item, now, cancellationToken));
                notifications?.StageEntitlement(order, item, NotificationType.MockPurchase, now);
            }
            else
            {
                order.Status = OrderStatus.Cancelled;
                order.UpdatedAt = now;
            }

            db.Payments.Add(payment);
            await db.SaveChangesAsync(cancellationToken);
            return ToPaymentResponse(order, payment);
        }, cancellationToken);
    }

    internal Task<WalletCheckoutReceipt> CompleteWalletPaymentAsync(Guid userId, Guid orderId, Guid key,
        WalletOperationService operations, IWalletBalanceWriter writer, TimeProvider clock, CancellationToken token)
    {
        if (orderId == Guid.Empty)
            throw WalletException.Invalid("wallet_invalid_order_id", "A valid order ID is required.");

        var fingerprint = WalletRequestFingerprint.Checkout(orderId);
        return operations.ExecuteCheckoutAsync(userId, key, fingerprint, async cancellationToken =>
        {
            var order = await LoadPaymentOrderAsync(userId, orderId, cancellationToken)
                ?? throw WalletException.NotFound("wallet_order_not_found", "Order was not found.");
            if (order.Status == OrderStatus.Paid)
                throw WalletException.Conflict("wallet_order_paid", "This order is already paid.");
            if (order.Status == OrderStatus.Refunded)
                throw WalletException.Conflict("wallet_order_refunded", "This order was refunded.");
            if (order.Status == OrderStatus.Cancelled)
                throw WalletException.Conflict("wallet_order_cancelled", "This order was cancelled.");
            if (order.Status != OrderStatus.Pending || order.TotalAmount <= 0 ||
                order.Items.Count != 1 || order.Payments.Any(row => row.Status == PaymentStatus.Succeeded))
                throw WalletException.Conflict("wallet_order_ineligible", "This order cannot accept wallet payment.");
            if (order.Currency != Wallet.Vnd)
                throw WalletException.Conflict("wallet_currency_unsupported", "Wallet supports VND only.");

            var item = order.Items.Single();
            if (item.Game.Status != GameStatus.Published)
                throw WalletException.Conflict("wallet_game_unavailable", "This game is no longer available.");
            await EnsureNotOwnedAsync(userId, item.GameId, cancellationToken);

            var walletId = await db.Wallets.AsNoTracking()
                .Where(wallet => wallet.UserId == userId && wallet.Currency == Wallet.Vnd)
                .Select(wallet => (Guid?)wallet.Id).SingleOrDefaultAsync(cancellationToken)
                ?? throw WalletException.NotFound("wallet_not_found", "Wallet was not found.");
            var now = clock.GetUtcNow().UtcDateTime;
            var posted = await writer.DebitAsync(db, walletId, userId, order.TotalAmount, now, cancellationToken);
            foreach (var pendingAttempt in order.Payments.Where(row => row.Status == PaymentStatus.Pending))
            {
                pendingAttempt.Status = PaymentStatus.Failed;
                pendingAttempt.CompletedAt = now;
                pendingAttempt.FailureReason = "Đã chuyển sang thanh toán bằng Ví.";
            }

            var attemptNumber = order.Payments.Count == 0
                ? 1
                : order.Payments.Max(row => row.AttemptNumber) + 1;
            var payment = new Payment
            {
                OrderId = order.Id, Amount = order.TotalAmount, Currency = order.Currency,
                Method = PaymentMethod.Wallet, Status = PaymentStatus.Succeeded, AttemptNumber = attemptNumber,
                IdempotencyKey = $"wallet:{key:N}", CreatedAt = now, CompletedAt = now,
            };
            var operation = WalletOperationService.Complete(userId, WalletOperationType.WalletCheckout, key, fingerprint,
                payment.Id, 200, WalletOperationService.CheckoutPaid, now);
            var ledger = new WalletTransaction(walletId, operation.Id, WalletTransactionType.PurchaseDebit, order.TotalAmount,
                posted.Before, posted.After, posted.Sequence, null, payment.Id, posted.UpdatedAtUtc);
            db.Payments.Add(payment);
            db.UserLibraries.Add(await MarkPaidAsync(order, item, now, cancellationToken));
            notifications?.StageEntitlement(order, item, NotificationType.MockPurchase, now);
            db.WalletOperations.Add(operation);
            db.WalletTransactions.Add(ledger);
            return WalletOperationService.ToCheckoutReceipt(operation, order.Id, payment.Id, ledger.Id,
                payment.Amount, payment.Currency, posted.After, item.GameId);
        }, token);
    }

    private Task<Order?> LoadPaymentOrderAsync(Guid userId, Guid orderId, CancellationToken token) =>
        db.Orders.Where(order => order.UserId == userId && order.Id == orderId)
            .Include(order => order.Items).ThenInclude(item => item.Game)
            .Include(order => order.Payments).AsSplitQuery().SingleOrDefaultAsync(token);

    private void EnsureCheckoutAvailable()
    {
        if (!availability.MockPaymentAvailable) throw new CheckoutUnavailableException();
    }

    private async Task<T> WriteAsync<T>(Guid userId, Func<Task<T>> write, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (!await CheckoutAccountLock.IsActiveAsync(db, userId, cancellationToken))
                throw new UnauthorizedException("User account not found or is inactive.");

            var result = await write();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (Exception error) when (error.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            throw new ConflictException("The order changed during this operation. Reload and try again.");
        }
    }

    private async Task EnsureNotOwnedAsync(Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        if (await db.UserLibraries.AnyAsync(item => item.UserId == userId && item.GameId == gameId, cancellationToken))
            throw new GameAlreadyOwnedException();
    }

    private async Task<UserLibrary> MarkPaidAsync(Order order, OrderItem item, DateTime now, CancellationToken cancellationToken)
    {
        order.Status = OrderStatus.Paid;
        order.PaidAt = now;
        order.UpdatedAt = now;
        var licenseKey = await GenerateUniqueLicenseKeyAsync(cancellationToken);
        return item.UserLibrary = new UserLibrary
        {
            UserId = order.UserId, GameId = item.GameId, OrderItemId = item.Id,
            AcquiredAt = now, CreatedAt = now, LicenseKey = licenseKey
        };
    }

    private async Task<string> GenerateUniqueLicenseKeyAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var candidate = LicenseKeyGenerator.Generate();
            if (!await db.UserLibraries.AnyAsync(ul => ul.LicenseKey == candidate, cancellationToken))
            {
                return candidate;
            }
        }

        throw new ConflictException("Không thể cấp mã bản quyền duy nhất lúc này. Vui lòng thử lại.");
    }

    private IQueryable<Order> OrderDetails(Guid userId) => db.Orders.AsNoTracking()
        .Where(order => order.UserId == userId)
        .Include(order => order.Items).ThenInclude(item => item.Game).ThenInclude(game => game.GameCategories).ThenInclude(link => link.Category)
        .Include(order => order.Items).ThenInclude(item => item.UserLibrary)
        .Include(order => order.Payments)
        .AsSingleQuery();

    private OrderResponse ToResponse(Order order, Game? newGame = null)
    {
        var original = order.Items.Sum(item => item.UnitPrice);
        var payment = order.Payments
            .OrderByDescending(payment => payment.Status == PaymentStatus.Succeeded)
            .ThenByDescending(payment => payment.AttemptNumber)
            .FirstOrDefault();
        var items = order.Items.OrderBy(item => item.Id).Select(item =>
        {
            var game = newGame ?? item.Game;
            return new OrderItemResponse(item.GameId, item.GameTitle, game.CoverImageUrl,
                game.GameCategories.Where(link => link.Category.IsActive).Select(link => link.Category.Name)
                    .OrderBy(name => name).ToArray(), item.UnitPrice);
        }).ToArray();
        return new OrderResponse(order.Id, order.OrderCode, order.Status, order.Currency,
            SpecifyUtc(order.CreatedAt), SpecifyUtc(order.PaidAt),
            original, original - order.TotalAmount, order.TotalAmount, items, payment?.Status, payment?.FailureReason,
            order.Items.Count > 0 && order.Items.All(item => item.UserLibrary is not null), availability.MockPaymentAvailable,
            payment?.Method);
    }

    private static DateTime SpecifyUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? SpecifyUtc(DateTime? value) =>
        value.HasValue ? SpecifyUtc(value.Value) : null;

    private static MockPaymentResponse ToPaymentResponse(Order order, Payment payment) =>
        new(order.Id, order.Status, payment.Status, payment.Currency, payment.Amount,
            payment.Status == PaymentStatus.Succeeded ? SuccessMessage : FailureMessage);
}

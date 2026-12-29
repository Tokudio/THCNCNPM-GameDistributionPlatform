using System.Data;
using System.Globalization;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Domain.Common;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameDistributionPlatform.Infrastructure.Payments;

public sealed class VnPayService(
    AppDbContext db,
    IOptions<VnPayOptions> optionsAccessor,
    TimeProvider clock,
    ILogger<VnPayService> logger,
    NotificationService? notifications = null) : IVnPayService
{
    private const int MaxAttemptsPerOrder = 10;

    public async Task<CreateVnPayPaymentResponse> CreatePaymentUrlAsync(
        Guid userId,
        Guid orderId,
        string? clientIp,
        CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty)
        {
            throw new BadRequestException("A valid order ID is required.");
        }

        var options = optionsAccessor.Value;
        if (!options.IsConfigured)
        {
            throw new BadRequestException("VNPay chưa được cấu hình (thiếu VnPay:TmnCode hoặc VnPay:HashSecret).");
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (!await CheckoutAccountLock.IsActiveAsync(db, userId, cancellationToken))
            {
                throw new UnauthorizedException("User account not found or is inactive.");
            }

            var order = await db.Orders
                .Where(row => row.UserId == userId && row.Id == orderId)
                .Include(row => row.Items).ThenInclude(item => item.Game)
                .Include(row => row.Payments)
                .AsSplitQuery()
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("Order was not found.");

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
                throw new ConflictException("Đơn hàng này đã bị hủy.");
            }

            if (order.Status != OrderStatus.Pending || order.TotalAmount <= 0 || order.Items.Count != 1)
            {
                throw new ConflictException("Đơn hàng này không thể thanh toán qua VNPay.");
            }

            if (!string.Equals(order.Currency, "VND", StringComparison.OrdinalIgnoreCase))
            {
                throw new ConflictException("VNPay supports VND orders only.");
            }

            var item = order.Items.Single();
            if (item.Game.Status != GameStatus.Published)
            {
                throw new ConflictException("This game is no longer available. The order was not charged.");
            }

            if (await db.UserLibraries.AnyAsync(
                owned => owned.UserId == userId && owned.GameId == item.GameId,
                cancellationToken))
            {
                throw new GameAlreadyOwnedException();
            }

            if (order.Payments.Count >= MaxAttemptsPerOrder)
            {
                throw new ConflictException("This order has reached the maximum number of payment attempts.");
            }

            var nowOffset = clock.GetUtcNow();
            var nowUtc = nowOffset.UtcDateTime;
            foreach (var pendingAttempt in order.Payments.Where(row => row.Status == PaymentStatus.Pending))
            {
                pendingAttempt.Status = PaymentStatus.Failed;
                pendingAttempt.CompletedAt = nowUtc;
                pendingAttempt.FailureReason = "Đã thay thế bằng phiên thanh toán VNPay mới.";
            }

            var attemptNumber = order.Payments.Count == 0
                ? 1
                : order.Payments.Max(payment => payment.AttemptNumber) + 1;
            var paymentId = Guid.NewGuid();
            var txnRef = paymentId.ToString("N");

            var payment = new Payment
            {
                Id = paymentId,
                OrderId = order.Id,
                Amount = order.TotalAmount,
                Currency = "VND",
                Method = PaymentMethod.VnPay,
                Status = PaymentStatus.Pending,
                AttemptNumber = attemptNumber,
                IdempotencyKey = $"vnpay:{txnRef}",
                CreatedAt = nowUtc,
            };

            var built = VnPayProtocol.BuildPaymentUrl(
                options,
                txnRef,
                order.TotalAmount,
                $"Thanh toan don hang {order.OrderCode}",
                clientIp,
                nowOffset);

            db.Payments.Add(payment);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new CreateVnPayPaymentResponse(order.Id, payment.Id, built.PaymentUrl, built.ExpiresAtUtc);
        }
        catch (Exception error) when (error.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            throw new ConflictException("The order changed during this operation. Reload and try again.");
        }
    }

    public async Task<VnPayConfirmResponse> ConfirmReturnAsync(
        Guid userId,
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken)
    {
        var options = optionsAccessor.Value;
        if (!options.IsConfigured)
        {
            throw new BadRequestException("VNPay chưa được cấu hình (thiếu VnPay:TmnCode hoặc VnPay:HashSecret).");
        }

        if (queryParameters is null || queryParameters.Count == 0)
        {
            throw new BadRequestException("Thiếu tham số phản hồi từ VNPay.");
        }

        if (!VnPayProtocol.VerifySignature(queryParameters, options.HashSecret))
        {
            throw new BadRequestException("Chữ ký phản hồi VNPay không hợp lệ.");
        }

        var tmnCode = ReadParam(queryParameters, "vnp_TmnCode");
        if (!string.Equals(tmnCode, options.TmnCode.Trim(), StringComparison.Ordinal))
        {
            throw new BadRequestException("Mã website VNPay (vnp_TmnCode) không khớp.");
        }

        var txnRef = ReadParam(queryParameters, "vnp_TxnRef");
        if (string.IsNullOrWhiteSpace(txnRef) || !Guid.TryParseExact(txnRef, "N", out var paymentId))
        {
            throw new BadRequestException("Mã tham chiếu giao dịch VNPay (vnp_TxnRef) không hợp lệ.");
        }

        var amountRaw = ReadParam(queryParameters, "vnp_Amount");
        if (string.IsNullOrWhiteSpace(amountRaw) ||
            !long.TryParse(amountRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var receivedAmount))
        {
            throw new BadRequestException("Số tiền phản hồi VNPay (vnp_Amount) không hợp lệ.");
        }

        var responseCode = ReadParam(queryParameters, "vnp_ResponseCode") ?? string.Empty;
        var transactionStatus = ReadParam(queryParameters, "vnp_TransactionStatus");
        var transactionNo = TrimOrNull(ReadParam(queryParameters, "vnp_TransactionNo"), 100);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (!await CheckoutAccountLock.IsActiveAsync(db, userId, cancellationToken))
            {
                throw new UnauthorizedException("User account not found or is inactive.");
            }

            var payment = await LoadVnPayPaymentAsync(paymentId, cancellationToken);
            if (payment is null || payment.Order.UserId != userId)
            {
                throw new NotFoundException("Không tìm thấy giao dịch VNPay tương ứng.");
            }

            if (receivedAmount != VnPayProtocol.ToVnPayAmount(payment.Amount))
            {
                throw new BadRequestException("Số tiền từ VNPay không khớp với giá trị đơn hàng.");
            }

            var outcome = await SettlePaymentAsync(
                payment,
                responseCode,
                transactionStatus,
                transactionNo,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return outcome.Response;
        }
        catch (Exception error) when (error.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            throw new ConflictException("Giao dịch đang được cập nhật đồng thời. Vui lòng kiểm tra lại trạng thái đơn hàng.");
        }
    }

    public async Task<VnPayIpnResponse> ProcessIpnAsync(
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken)
    {
        var options = optionsAccessor.Value;
        if (!options.IsConfigured)
        {
            return new VnPayIpnResponse("99", "VNPay configuration missing");
        }

        if (queryParameters is null ||
            queryParameters.Count == 0 ||
            !VnPayProtocol.VerifySignature(queryParameters, options.HashSecret))
        {
            return new VnPayIpnResponse("97", "Invalid signature");
        }

        var tmnCode = ReadParam(queryParameters, "vnp_TmnCode");
        if (!string.Equals(tmnCode, options.TmnCode.Trim(), StringComparison.Ordinal))
        {
            return new VnPayIpnResponse("97", "Invalid signature");
        }

        var txnRef = ReadParam(queryParameters, "vnp_TxnRef");
        if (string.IsNullOrWhiteSpace(txnRef) || !Guid.TryParseExact(txnRef, "N", out var paymentId))
        {
            return new VnPayIpnResponse("01", "Order not found");
        }

        var amountRaw = ReadParam(queryParameters, "vnp_Amount");
        if (string.IsNullOrWhiteSpace(amountRaw) ||
            !long.TryParse(amountRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var receivedAmount))
        {
            return new VnPayIpnResponse("04", "Invalid amount");
        }

        var responseCode = ReadParam(queryParameters, "vnp_ResponseCode") ?? string.Empty;
        var transactionStatus = ReadParam(queryParameters, "vnp_TransactionStatus");
        var transactionNo = TrimOrNull(ReadParam(queryParameters, "vnp_TransactionNo"), 100);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var payment = await LoadVnPayPaymentAsync(paymentId, cancellationToken);
            if (payment is null)
            {
                return new VnPayIpnResponse("01", "Order not found");
            }

            if (receivedAmount != VnPayProtocol.ToVnPayAmount(payment.Amount))
            {
                return new VnPayIpnResponse("04", "Invalid amount");
            }

            var outcome = await SettlePaymentAsync(
                payment,
                responseCode,
                transactionStatus,
                transactionNo,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return outcome.AlreadyProcessed
                ? new VnPayIpnResponse("02", "Order already confirmed")
                : new VnPayIpnResponse("00", "Confirm Success");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError("VNPay IPN processing failed ({ErrorType}).", ex.GetType().Name);
            return new VnPayIpnResponse("99", "Unknown error");
        }
    }

    private Task<Payment?> LoadVnPayPaymentAsync(Guid paymentId, CancellationToken cancellationToken) =>
        db.Payments
            .Where(payment => payment.Id == paymentId && payment.Method == PaymentMethod.VnPay)
            .Include(payment => payment.Order).ThenInclude(order => order.Items).ThenInclude(item => item.Game)
            .Include(payment => payment.Order).ThenInclude(order => order.Items).ThenInclude(item => item.UserLibrary)
            .Include(payment => payment.Order).ThenInclude(order => order.Payments)
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<(VnPayConfirmResponse Response, bool AlreadyProcessed)> SettlePaymentAsync(
        Payment payment,
        string responseCode,
        string? transactionStatus,
        string? transactionNo,
        CancellationToken cancellationToken)
    {
        var order = payment.Order;
        var item = order.Items.SingleOrDefault();
        var nowUtc = clock.GetUtcNow().UtcDateTime;

        var isSuccess = string.Equals(responseCode, "00", StringComparison.Ordinal) &&
                        (string.IsNullOrEmpty(transactionStatus) || string.Equals(transactionStatus, "00", StringComparison.Ordinal));

        if (payment.Status == PaymentStatus.Succeeded)
        {
            var owned = item is not null && await IsOwnedAsync(order.UserId, item.GameId, cancellationToken);
            return (BuildConfirmResponse(order, payment, owned, alreadyProcessed: true, responseCode,
                payment.TransactionReference ?? transactionNo, VnPayProtocol.MapResponseMessage("00")), true);
        }

        // If a prior superseded VNPay attempt was marked Failed only because the user opened a newer payment link,
        // but VNPay later confirms real payment success while the order is still Pending (and unpaid),
        // settle the order instead of dropping captured funds.
        var canRecoverSupersededPaidAttempt =
            payment.Status == PaymentStatus.Failed &&
            isSuccess &&
            order.Status == OrderStatus.Pending &&
            !order.Payments.Any(row => row.Status == PaymentStatus.Succeeded);

        if (payment.Status == PaymentStatus.Failed && !canRecoverSupersededPaidAttempt)
        {
            var owned = item is not null && await IsOwnedAsync(order.UserId, item.GameId, cancellationToken);
            return (BuildConfirmResponse(order, payment, owned, alreadyProcessed: true, responseCode,
                payment.TransactionReference ?? transactionNo,
                payment.FailureReason ?? VnPayProtocol.MapResponseMessage(responseCode)), true);
        }

        if (order.Status != OrderStatus.Pending)
        {
            payment.Status = PaymentStatus.Failed;
            payment.TransactionReference ??= transactionNo;
            payment.CompletedAt = nowUtc;
            payment.FailureReason = "Đơn hàng đã được xử lý trước đó.";
            await db.SaveChangesAsync(cancellationToken);

            var owned = item is not null && await IsOwnedAsync(order.UserId, item.GameId, cancellationToken);
            return (BuildConfirmResponse(order, payment, owned, alreadyProcessed: true, responseCode,
                payment.TransactionReference, payment.FailureReason), true);
        }

        if (!isSuccess)
        {
            var failureMessage = VnPayProtocol.MapResponseMessage(responseCode);
            payment.Status = PaymentStatus.Failed;
            payment.TransactionReference = transactionNo;
            payment.CompletedAt = nowUtc;
            payment.FailureReason = failureMessage;
            await db.SaveChangesAsync(cancellationToken);

            return (BuildConfirmResponse(order, payment, ownershipGranted: false, alreadyProcessed: false,
                responseCode, transactionNo, failureMessage), false);
        }

        payment.Status = PaymentStatus.Succeeded;
        payment.TransactionReference = transactionNo;
        payment.CompletedAt = nowUtc;
        payment.FailureReason = null;

        foreach (var other in order.Payments)
        {
            if (other.Id != payment.Id && other.Status == PaymentStatus.Pending)
            {
                other.Status = PaymentStatus.Failed;
                other.CompletedAt = nowUtc;
                other.FailureReason = "Đã được thay thế bởi giao dịch thành công khác.";
            }
        }

        order.Status = OrderStatus.Paid;
        order.PaidAt = nowUtc;
        order.UpdatedAt = nowUtc;

        var ownershipGranted = false;
        if (item is not null)
        {
            var alreadyOwned = await IsOwnedAsync(order.UserId, item.GameId, cancellationToken);
            if (!alreadyOwned)
            {
                var licenseKey = await GenerateUniqueLicenseKeyAsync(cancellationToken);
                item.UserLibrary = new UserLibrary
                {
                    UserId = order.UserId,
                    GameId = item.GameId,
                    OrderItemId = item.Id,
                    AcquiredAt = nowUtc,
                    CreatedAt = nowUtc,
                    LicenseKey = licenseKey,
                };
                db.UserLibraries.Add(item.UserLibrary);
            }

            ownershipGranted = true;

            if (notifications is not null)
            {
                var eventKey = $"order:{order.Id:N}:{(int)NotificationType.MockPurchase}";
                var notificationExists = await db.Notifications.AnyAsync(
                    row => row.UserId == order.UserId && row.EventKey == eventKey,
                    cancellationToken);
                if (!notificationExists)
                {
                    notifications.StageEntitlement(order, item, NotificationType.MockPurchase, nowUtc);
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return (BuildConfirmResponse(order, payment, ownershipGranted, alreadyProcessed: false,
            responseCode, transactionNo, VnPayProtocol.MapResponseMessage("00")), false);
    }

    private Task<bool> IsOwnedAsync(Guid userId, Guid gameId, CancellationToken cancellationToken) =>
        db.UserLibraries.AnyAsync(row => row.UserId == userId && row.GameId == gameId, cancellationToken);

    private async Task<string> GenerateUniqueLicenseKeyAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var candidate = LicenseKeyGenerator.Generate();
            if (!await db.UserLibraries.AnyAsync(row => row.LicenseKey == candidate, cancellationToken))
            {
                return candidate;
            }
        }

        throw new ConflictException("Không thể cấp mã bản quyền duy nhất lúc này. Vui lòng thử lại.");
    }

    private static VnPayConfirmResponse BuildConfirmResponse(
        Order order,
        Payment payment,
        bool ownershipGranted,
        bool alreadyProcessed,
        string responseCode,
        string? transactionNo,
        string message) =>
        new(
            order.Id,
            order.OrderCode,
            order.Status,
            payment.Status,
            payment.Currency,
            payment.Amount,
            ownershipGranted,
            alreadyProcessed,
            responseCode,
            transactionNo,
            message);

    private static string? ReadParam(IReadOnlyDictionary<string, string> queryParameters, string key)
    {
        if (queryParameters.TryGetValue(key, out var exact))
        {
            return exact;
        }

        foreach (var pair in queryParameters)
        {
            if (pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return null;
    }

    private static string? TrimOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}


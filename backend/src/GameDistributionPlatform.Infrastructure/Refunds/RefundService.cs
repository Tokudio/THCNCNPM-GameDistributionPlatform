using System.Data;
using System.Security.Cryptography;
using System.Text;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Refunds;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Refunds;

public sealed class RefundService(
    AppDbContext db,
    IWalletBalanceWriter walletBalanceWriter,
    TimeProvider? clock = null) : IRefundService
{
    public static readonly TimeSpan RefundWindow = TimeSpan.FromDays(2);
    public const string ExpiredMessage = "Đơn hàng đã quá thời hạn hoàn tiền (2 ngày kể từ lúc mua).";
    public const string ExpiredBadgeText = "Quá hạn hoàn tiền (2 ngày)";

    public async Task<RefundRequestDto> CreateAsync(
        Guid userId,
        Guid orderId,
        string reason,
        CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty)
            throw new BadRequestException("Mã đơn hàng không hợp lệ.");

        var trimmedReason = (reason ?? string.Empty).Trim();
        if (trimmedReason.Length is < 10 or > 500)
            throw new BadRequestException("Lý do hoàn tiền cần có từ 10 đến 500 ký tự.");

        var nowUtc = CurrentUtc();
        var order = await db.Orders.AsNoTracking()
            .Where(row => row.Id == orderId && row.UserId == userId)
            .Include(row => row.Items).ThenInclude(item => item.Game)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy đơn hàng.");

        if (order.Status == OrderStatus.Refunded)
            throw new ConflictException("Đơn hàng này đã được hoàn tiền trước đó.");

        if (order.Status != OrderStatus.Paid)
            throw new BadRequestException("Chỉ đơn hàng đã thanh toán mới có thể yêu cầu hoàn tiền.");

        if (order.TotalAmount <= 0)
            throw new BadRequestException("Không hỗ trợ hoàn tiền cho trò chơi miễn phí (0 ₫).");

        var primaryItem = order.Items.OrderBy(item => item.Id).FirstOrDefault()
            ?? throw new BadRequestException("Đơn hàng không có trò chơi hợp lệ để hoàn tiền.");

        var purchaseTime = EnsureUtc(order.PaidAt ?? order.CreatedAt);
        if (nowUtc - purchaseTime > RefundWindow)
            throw new BadRequestException(ExpiredMessage);

        var stillOwned = await db.UserLibraries.AsNoTracking()
            .AnyAsync(item => item.UserId == userId && item.GameId == primaryItem.GameId, cancellationToken);
        if (!stillOwned)
            throw new ConflictException("Bạn không còn sở hữu trò chơi này trong thư viện.");

        var hasActiveOrApproved = await db.RefundRequests.AsNoTracking()
            .AnyAsync(row => row.OrderId == order.Id &&
                (row.Status == RefundRequestStatus.Pending || row.Status == RefundRequestStatus.Approved),
                cancellationToken);
        if (hasActiveOrApproved)
            throw new ConflictException("Đơn hàng này đã có yêu cầu hoàn tiền đang chờ duyệt hoặc đã được xử lý.");

        var refund = new RefundRequest
        {
            OrderId = order.Id,
            UserId = userId,
            GameId = primaryItem.GameId,
            Amount = order.TotalAmount,
            Reason = trimmedReason,
            Status = RefundRequestStatus.Pending,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc,
        };

        db.RefundRequests.Add(refund);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            db.Entry(refund).State = EntityState.Detached;
            throw new ConflictException("Đơn hàng này đã có yêu cầu hoàn tiền đang chờ duyệt hoặc đã được xử lý.");
        }

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.DisplayName, u.Email })
            .SingleOrDefaultAsync(cancellationToken);

        return ToDto(
            refund,
            order.OrderCode,
            order.Currency,
            purchaseTime,
            user?.DisplayName ?? string.Empty,
            user?.Email ?? string.Empty,
            primaryItem.GameTitle,
            primaryItem.Game?.CoverImageUrl);
    }

    public async Task<PageResponse<RefundRequestDto>> GetMineAsync(
        Guid userId,
        RefundQuery query,
        CancellationToken cancellationToken)
    {
        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        var baseQuery = db.RefundRequests.AsNoTracking()
            .Where(row => row.UserId == userId);

        var total = await baseQuery.CountAsync(cancellationToken);
        var rows = await (
            from refund in baseQuery
            join order in db.Orders.AsNoTracking() on refund.OrderId equals order.Id
            join game in db.Games.AsNoTracking() on refund.GameId equals game.Id
            join user in db.Users.AsNoTracking() on refund.UserId equals user.Id
            orderby refund.CreatedAt descending, refund.Id descending
            select new
            {
                Refund = refund,
                order.OrderCode,
                order.Currency,
                PurchasedAt = order.PaidAt ?? order.CreatedAt,
                UserDisplayName = user.DisplayName,
                UserEmail = user.Email ?? string.Empty,
                GameTitle = game.Title,
                game.CoverImageUrl,
            })
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => ToDto(
            row.Refund,
            row.OrderCode,
            row.Currency,
            EnsureUtc(row.PurchasedAt),
            row.UserDisplayName,
            row.UserEmail,
            row.GameTitle,
            row.CoverImageUrl)).ToList();

        return new PageResponse<RefundRequestDto>(
            pageNumber,
            pageSize,
            total,
            (int)Math.Ceiling((decimal)total / pageSize),
            items);
    }

    public async Task<PageResponse<RefundRequestDto>> GetAdminListAsync(
        AdminRefundQuery query,
        CancellationToken cancellationToken)
    {
        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        var joined = from refund in db.RefundRequests.AsNoTracking()
                     join order in db.Orders.AsNoTracking() on refund.OrderId equals order.Id
                     join game in db.Games.AsNoTracking() on refund.GameId equals game.Id
                     join user in db.Users.AsNoTracking() on refund.UserId equals user.Id
                     select new
                     {
                         Refund = refund,
                         order.OrderCode,
                         order.Currency,
                         PurchasedAt = order.PaidAt ?? order.CreatedAt,
                         UserDisplayName = user.DisplayName,
                         UserEmail = user.Email ?? string.Empty,
                         GameTitle = game.Title,
                         game.CoverImageUrl,
                     };

        if (query.Status.HasValue)
        {
            var status = query.Status.Value;
            joined = joined.Where(row => row.Refund.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            joined = joined.Where(row =>
                row.OrderCode.ToLower().Contains(term) ||
                row.GameTitle.ToLower().Contains(term) ||
                row.UserEmail.ToLower().Contains(term) ||
                row.UserDisplayName.ToLower().Contains(term));
        }

        var total = await joined.CountAsync(cancellationToken);
        var rows = await joined
            .OrderByDescending(row => row.Refund.Status == RefundRequestStatus.Pending)
            .ThenByDescending(row => row.Refund.CreatedAt)
            .ThenByDescending(row => row.Refund.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => ToDto(
            row.Refund,
            row.OrderCode,
            row.Currency,
            EnsureUtc(row.PurchasedAt),
            row.UserDisplayName,
            row.UserEmail,
            row.GameTitle,
            row.CoverImageUrl)).ToList();

        return new PageResponse<RefundRequestDto>(
            pageNumber,
            pageSize,
            total,
            (int)Math.Ceiling((decimal)total / pageSize),
            items);
    }

    public async Task<RefundRequestDto> ApproveAsync(
        Guid adminUserId,
        Guid refundRequestId,
        string? adminNote,
        CancellationToken cancellationToken)
    {
        if (refundRequestId == Guid.Empty)
            throw new BadRequestException("Mã yêu cầu hoàn tiền không hợp lệ.");

        var normalizedNote = string.IsNullOrWhiteSpace(adminNote) ? null : adminNote.Trim();
        if (normalizedNote is { Length: > 500 })
            throw new BadRequestException("Ghi chú không được vượt quá 500 ký tự.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var refund = await db.RefundRequests
            .Include(row => row.Order).ThenInclude(order => order.Items)
            .Include(row => row.Game)
            .SingleOrDefaultAsync(row => row.Id == refundRequestId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy yêu cầu hoàn tiền.");

        if (refund.Status == RefundRequestStatus.Approved)
        {
            // Idempotent replay: already approved and credited.
            await transaction.CommitAsync(cancellationToken);
            return await BuildDtoAsync(refund, cancellationToken);
        }

        if (refund.Status == RefundRequestStatus.Rejected)
            throw new ConflictException("Yêu cầu hoàn tiền này đã bị từ chối trước đó.");

        if (refund.Order.Status == OrderStatus.Refunded)
            throw new ConflictException("Đơn hàng này đã được hoàn tiền trước đó.");

        if (refund.Order.Status != OrderStatus.Paid)
            throw new ConflictException("Đơn hàng không ở trạng thái đã thanh toán.");

        if (refund.Amount <= 0)
            throw new BadRequestException("Số tiền hoàn không hợp lệ.");

        var nowUtc = CurrentUtc();

        // 1. Ensure user has an active VND wallet, then atomically credit refund.Amount.
        var existingWallet = await db.Wallets.AsNoTracking()
            .SingleOrDefaultAsync(row => row.UserId == refund.UserId && row.Currency == Wallet.Vnd, cancellationToken);

        Guid walletId;
        if (existingWallet is null)
        {
            var createdWallet = new Wallet(refund.UserId, nowUtc);
            db.Wallets.Add(createdWallet);
            await db.SaveChangesAsync(cancellationToken);
            walletId = createdWallet.Id;
            db.Entry(createdWallet).State = EntityState.Detached;
        }
        else
        {
            if (existingWallet.Status != WalletStatus.Active)
                throw new ConflictException("Ví của người dùng đang bị khóa, chưa thể hoàn tiền.");
            walletId = existingWallet.Id;
        }

        WalletBalanceChange posted;
        if (db.Database.IsSqlServer())
        {
            posted = await walletBalanceWriter.CreditAsync(
                db, walletId, refund.UserId, refund.Amount, Wallet.MaximumAmount, nowUtc, cancellationToken);
        }
        else
        {
            posted = await CreditWalletNonSqlServerAsync(walletId, refund.UserId, refund.Amount, nowUtc, cancellationToken);
        }

        var requestHash = SHA256.HashData(Encoding.UTF8.GetBytes($"refund:{refund.Id:N}"));
        var operation = new WalletOperation(
            adminUserId,
            WalletOperationType.RefundCredit,
            refund.Id,
            requestHash,
            fingerprintVersion: 1,
            resourceId: refund.Id,
            outcomeCode: "refund_approved",
            httpStatus: 200,
            receiptVersion: 1,
            completedAtUtc: nowUtc);

        var ledger = WalletTransaction.CreateRefundCredit(
            walletId,
            operation.Id,
            refund.Amount,
            posted.Before,
            posted.After,
            posted.Sequence,
            refund.Id,
            posted.UpdatedAtUtc);

        db.WalletOperations.Add(operation);
        db.WalletTransactions.Add(ledger);

        // 2. Revoke game ownership from UserLibraries.
        var ownedRows = await db.UserLibraries
            .Where(item => item.UserId == refund.UserId && item.GameId == refund.GameId)
            .ToListAsync(cancellationToken);
        if (ownedRows.Count > 0)
            db.UserLibraries.RemoveRange(ownedRows);

        // 3. Update RefundRequest and Order status.
        refund.Status = RefundRequestStatus.Approved;
        refund.ReviewedByAdminId = adminUserId;
        refund.ReviewedAt = nowUtc;
        refund.AdminNote = normalizedNote;
        refund.UpdatedAt = nowUtc;

        refund.Order.Status = OrderStatus.Refunded;
        refund.Order.UpdatedAt = nowUtc;

        // 4. Stage user notification (deduplicated via EventKey).
        var gameTitle = refund.Game?.Title ?? refund.Order.Items.FirstOrDefault()?.GameTitle ?? "Trò chơi";
        var notification = Notification.CreateRefundDecision(
            refund.UserId, refund.Id, gameTitle, refund.Amount, approved: true, normalizedNote, nowUtc);
        if (!await db.Notifications.AsNoTracking().AnyAsync(n => n.EventKey == notification.EventKey, cancellationToken))
            db.Notifications.Add(notification);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await BuildDtoAsync(refund, cancellationToken);
    }

    public async Task<RefundRequestDto> RejectAsync(
        Guid adminUserId,
        Guid refundRequestId,
        string adminNote,
        CancellationToken cancellationToken)
    {
        if (refundRequestId == Guid.Empty)
            throw new BadRequestException("Mã yêu cầu hoàn tiền không hợp lệ.");

        var trimmedNote = (adminNote ?? string.Empty).Trim();
        if (trimmedNote.Length is < 5 or > 500)
            throw new BadRequestException("Vui lòng nhập lý do từ chối hoàn tiền (từ 5 đến 500 ký tự).");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var refund = await db.RefundRequests
            .Include(row => row.Order).ThenInclude(order => order.Items)
            .Include(row => row.Game)
            .SingleOrDefaultAsync(row => row.Id == refundRequestId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy yêu cầu hoàn tiền.");

        if (refund.Status == RefundRequestStatus.Approved)
            throw new ConflictException("Yêu cầu hoàn tiền này đã được duyệt, không thể từ chối.");

        if (refund.Status == RefundRequestStatus.Rejected)
        {
            await transaction.CommitAsync(cancellationToken);
            return await BuildDtoAsync(refund, cancellationToken);
        }

        var nowUtc = CurrentUtc();
        refund.Status = RefundRequestStatus.Rejected;
        refund.ReviewedByAdminId = adminUserId;
        refund.ReviewedAt = nowUtc;
        refund.AdminNote = trimmedNote;
        refund.UpdatedAt = nowUtc;

        var gameTitle = refund.Game?.Title ?? refund.Order.Items.FirstOrDefault()?.GameTitle ?? "Trò chơi";
        var notification = Notification.CreateRefundDecision(
            refund.UserId, refund.Id, gameTitle, refund.Amount, approved: false, trimmedNote, nowUtc);
        if (!await db.Notifications.AsNoTracking().AnyAsync(n => n.EventKey == notification.EventKey, cancellationToken))
            db.Notifications.Add(notification);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await BuildDtoAsync(refund, cancellationToken);
    }

    private async Task<WalletBalanceChange> CreditWalletNonSqlServerAsync(
        Guid walletId,
        Guid userId,
        decimal amount,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var snapshot = await db.Wallets.AsNoTracking()
            .Where(row => row.Id == walletId && row.UserId == userId && row.Currency == Wallet.Vnd)
            .Select(row => new { row.Balance, row.LastSequence, row.Status })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ConflictException("Không tìm thấy ví người dùng.");

        if (snapshot.Status != WalletStatus.Active)
            throw new ConflictException("Ví của người dùng đang bị khóa, chưa thể hoàn tiền.");

        if (snapshot.Balance > Wallet.MaximumAmount - amount)
            throw new ConflictException("Số dư ví vượt giới hạn cho phép.");

        var after = snapshot.Balance + amount;
        var nextSequence = snapshot.LastSequence + 1;
        var updated = await db.Wallets
            .Where(row => row.Id == walletId && row.UserId == userId &&
                row.LastSequence == snapshot.LastSequence && row.Status == WalletStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Balance, after)
                .SetProperty(row => row.LastSequence, nextSequence)
                .SetProperty(row => row.UpdatedAtUtc, nowUtc), cancellationToken);

        if (updated != 1)
            throw new ConflictException("Số dư ví đã thay đổi trong quá trình hoàn tiền. Vui lòng thử lại.");

        return new WalletBalanceChange(snapshot.Balance, after, nextSequence, nowUtc);
    }

    private async Task<RefundRequestDto> BuildDtoAsync(RefundRequest refund, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == refund.UserId)
            .Select(u => new { u.DisplayName, u.Email })
            .SingleOrDefaultAsync(cancellationToken);

        var gameTitle = refund.Game?.Title ?? refund.Order.Items.FirstOrDefault()?.GameTitle ?? string.Empty;
        return ToDto(
            refund,
            refund.Order.OrderCode,
            refund.Order.Currency,
            EnsureUtc(refund.Order.PaidAt ?? refund.Order.CreatedAt),
            user?.DisplayName ?? string.Empty,
            user?.Email ?? string.Empty,
            gameTitle,
            refund.Game?.CoverImageUrl);
    }

    private static RefundRequestDto ToDto(
        RefundRequest refund,
        string orderCode,
        string currency,
        DateTime purchasedAt,
        string userDisplayName,
        string userEmail,
        string gameTitle,
        string? coverImageUrl) =>
        new(
            refund.Id,
            refund.OrderId,
            orderCode,
            refund.UserId,
            userDisplayName,
            userEmail,
            refund.GameId,
            gameTitle,
            coverImageUrl,
            refund.Amount,
            currency,
            refund.Reason,
            refund.Status,
            refund.AdminNote,
            refund.ReviewedByAdminId,
            refund.ReviewedAt.HasValue ? EnsureUtc(refund.ReviewedAt.Value) : null,
            EnsureUtc(purchasedAt),
            EnsureUtc(refund.CreatedAt),
            EnsureUtc(refund.UpdatedAt));

    private DateTime CurrentUtc() => (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
            return true;

        var message = ex.GetBaseException().Message;
        return message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase);
    }
}


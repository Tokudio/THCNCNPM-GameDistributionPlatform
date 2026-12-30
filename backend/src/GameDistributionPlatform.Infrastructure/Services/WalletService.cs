using System.Globalization;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class WalletService(AppDbContext db) : IWalletService
{
    public async Task<WalletSummary> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var wallet = await db.Wallets.AsNoTracking().SingleOrDefaultAsync(
            row => row.UserId == userId && row.Currency == Wallet.Vnd, cancellationToken);
        return wallet is null
            ? new(false, null, WalletMoneyPolicy.Format(0), Wallet.Vnd, null, null)
            : new(true, wallet.Id, WalletMoneyPolicy.Format(wallet.Balance), wallet.Currency, wallet.Status, Utc(wallet.UpdatedAtUtc));
    }

    public async Task<WalletPage<WalletTransactionResponse>> GetTransactionsAsync(Guid userId, WalletPageQuery query,
        CancellationToken cancellationToken)
    {
        ValidateLimit(query.Limit);
        var rows = from entry in db.WalletTransactions.AsNoTracking()
                   join wallet in db.Wallets.AsNoTracking() on entry.WalletId equals wallet.Id
                   where wallet.UserId == userId && wallet.Currency == Wallet.Vnd
                   select entry;
        if (query.Cursor is { } cursor)
        {
            if (!long.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out var sequence) || sequence <= 0)
                throw InvalidCursor();
            rows = rows.Where(row => row.Sequence < sequence);
        }

        var page = await rows.OrderByDescending(row => row.Sequence).Take(query.Limit + 1).ToListAsync(cancellationToken);
        var items = page.Take(query.Limit).Select(row => new WalletTransactionResponse(row.Id,
            row.Sequence.ToString(CultureInfo.InvariantCulture), row.Type, WalletMoneyPolicy.Format(row.Amount),
            WalletMoneyPolicy.Format(row.BalanceBefore), WalletMoneyPolicy.Format(row.BalanceAfter), row.TopupRequestId,
            row.PaymentId, Utc(row.PostedAtUtc), row.VnPayTopupId)).ToArray();
        return new(items, page.Count > query.Limit ? items[^1].Sequence : null);
    }

    public async Task<WalletPage<WalletTopupResponse>> GetTopupsAsync(Guid userId, WalletTopupStatus? status,
        WalletPageQuery query, CancellationToken cancellationToken)
    {
        ValidateLimit(query.Limit);
        if (status is { } value && !Enum.IsDefined(value))
            throw WalletException.Invalid("wallet_invalid_topup_status", "Choose a valid top-up status.");

        DateTime? cursorTime = null;
        Guid? cursorId = null;
        if (query.Cursor is { } cursor)
        {
            var (parsedTime, parsedId) = ParseCursor(cursor);
            cursorTime = parsedTime;
            cursorId = parsedId;
        }

        var manualQuery = Topups().Where(row => row.UserId == userId);
        if (status is { } manualStatus)
            manualQuery = manualQuery.Where(row => row.Topup.Status == manualStatus);
        if (cursorTime.HasValue && cursorId.HasValue)
        {
            var time = cursorTime.Value;
            var lastId = cursorId.Value;
            manualQuery = manualQuery.Where(row => row.Topup.RequestedAtUtc < time ||
                (row.Topup.RequestedAtUtc == time && row.Topup.Id.CompareTo(lastId) < 0));
        }

        var vnPayQuery = db.VnPayTopups.AsNoTracking().Where(row => row.UserId == userId && row.Currency == Wallet.Vnd);
        if (status is { } vnpayFilter)
        {
            var mappedStatus = vnpayFilter switch
            {
                WalletTopupStatus.Pending => VnPayTopupStatus.Pending,
                WalletTopupStatus.Approved => VnPayTopupStatus.Credited,
                WalletTopupStatus.Rejected => VnPayTopupStatus.Failed,
                _ => VnPayTopupStatus.Pending,
            };
            vnPayQuery = vnPayQuery.Where(row => row.Status == mappedStatus);
        }
        if (cursorTime.HasValue && cursorId.HasValue)
        {
            var time = cursorTime.Value;
            var lastId = cursorId.Value;
            vnPayQuery = vnPayQuery.Where(row => row.CreatedAtUtc < time ||
                (row.CreatedAtUtc == time && row.Id.CompareTo(lastId) < 0));
        }

        var manualRows = await manualQuery
            .OrderByDescending(row => row.Topup.RequestedAtUtc).ThenByDescending(row => row.Topup.Id)
            .Take(query.Limit + 1)
            .ToListAsync(cancellationToken);
        var vnPayRows = await vnPayQuery
            .OrderByDescending(row => row.CreatedAtUtc).ThenByDescending(row => row.Id)
            .Take(query.Limit + 1)
            .ToListAsync(cancellationToken);

        var combined = manualRows.Select(ToResponse)
            .Concat(vnPayRows.Select(ToVnPayResponse))
            .OrderByDescending(row => row.RequestedAtUtc)
            .ThenByDescending(row => row.Id)
            .Take(query.Limit + 1)
            .ToArray();

        var items = combined.Take(query.Limit).ToArray();
        var next = combined.Length > query.Limit
            ? string.Create(CultureInfo.InvariantCulture, $"{items[^1].RequestedAtUtc.Ticks}.{items[^1].Id:N}")
            : null;
        return new(items, next);
    }

    public async Task<WalletTopupResponse> GetTopupAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ToResponse(await FindTopupAsync(Topups().Where(row => row.UserId == userId), id, cancellationToken));

    public async Task<WalletPage<AdminWalletTopupResponse>> GetAdminTopupsAsync(WalletTopupStatus? status,
        WalletPageQuery query, CancellationToken cancellationToken)
    {
        var result = await ReadTopupsAsync(Topups(), status, query, cancellationToken);
        return new(result.Items.Select(ToAdminResponse).ToArray(), result.NextCursor);
    }

    public async Task<AdminWalletTopupResponse> GetAdminTopupAsync(Guid id, CancellationToken cancellationToken) =>
        ToAdminResponse(await FindTopupAsync(Topups(), id, cancellationToken));

    internal static WalletTopupResponse ToTopupResponse(WalletTopupRequest row, bool asCreated = false) =>
        new(row.Id, WalletMoneyPolicy.Format(row.Amount), Wallet.Vnd,
            asCreated ? WalletTopupStatus.Pending : row.Status,
            Utc(row.RequestedAtUtc), !asCreated && row.ReviewedAtUtc is { } time ? Utc(time) : null,
            asCreated ? null : row.RejectionReason);

    internal static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    internal static WalletException TopupNotFound() =>
        WalletException.NotFound("wallet_topup_not_found", "Wallet top-up was not found.");

    internal static void ValidateTopupId(Guid id)
    {
        if (id == Guid.Empty)
            throw WalletException.Invalid("wallet_invalid_topup_id", "A valid top-up ID is required.");
    }

    private IQueryable<TopupRow> Topups() =>
        from topup in db.WalletTopupRequests.AsNoTracking()
        join wallet in db.Wallets.AsNoTracking() on topup.WalletId equals wallet.Id
        where wallet.Currency == Wallet.Vnd
        select new TopupRow { Topup = topup, UserId = wallet.UserId };

    private static async Task<TopupRow> FindTopupAsync(IQueryable<TopupRow> rows, Guid id, CancellationToken token)
    {
        ValidateTopupId(id);
        return await rows.SingleOrDefaultAsync(row => row.Topup.Id == id, token) ?? throw TopupNotFound();
    }

    private static async Task<WalletPage<TopupRow>> ReadTopupsAsync(IQueryable<TopupRow> rows,
        WalletTopupStatus? status, WalletPageQuery query, CancellationToken token)
    {
        ValidateLimit(query.Limit);
        if (status is { } value)
        {
            if (!Enum.IsDefined(value))
                throw WalletException.Invalid("wallet_invalid_topup_status", "Choose a valid top-up status.");
            rows = rows.Where(row => row.Topup.Status == value);
        }

        if (query.Cursor is { } cursor)
        {
            var (time, lastId) = ParseCursor(cursor);
            rows = rows.Where(row => row.Topup.RequestedAtUtc < time ||
                (row.Topup.RequestedAtUtc == time && row.Topup.Id.CompareTo(lastId) < 0));
        }

        var page = await rows.OrderByDescending(row => row.Topup.RequestedAtUtc).ThenByDescending(row => row.Topup.Id)
            .Take(query.Limit + 1).ToListAsync(token);
        var items = page.Take(query.Limit).ToArray();
        var next = page.Count > query.Limit
            ? string.Create(CultureInfo.InvariantCulture, $"{items[^1].Topup.RequestedAtUtc.Ticks}.{items[^1].Topup.Id:N}")
            : null;
        return new(items, next);
    }

    private static void ValidateLimit(int limit)
    {
        if (limit is < 1 or > 50)
            throw WalletException.Invalid("wallet_invalid_limit", "Page size must be between 1 and 50.");
    }

    private static WalletException InvalidCursor() =>
        WalletException.Invalid("wallet_invalid_cursor", "The wallet pagination cursor is invalid.");

    private static (DateTime Time, Guid LastId) ParseCursor(string cursor)
    {
        var parts = cursor.Split('.', 2);
        if (parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks ||
            !Guid.TryParseExact(parts[1], "N", out var lastId) || lastId == Guid.Empty)
            throw InvalidCursor();
        return (new DateTime(ticks, DateTimeKind.Utc), lastId);
    }

    private static WalletTopupResponse ToVnPayResponse(VnPayTopup row)
    {
        var mappedStatus = row.Status switch
        {
            VnPayTopupStatus.Credited => WalletTopupStatus.Approved,
            VnPayTopupStatus.Failed => WalletTopupStatus.Rejected,
            _ => WalletTopupStatus.Pending,
        };
        return new WalletTopupResponse(
            row.Id,
            WalletMoneyPolicy.Format(row.Amount),
            row.Currency,
            mappedStatus,
            Utc(row.CreatedAtUtc),
            row.CompletedAtUtc is { } completed ? Utc(completed) : null,
            RejectionReason: null,
            Channel: "Vnpay",
            ProviderTransactionNo: row.ProviderTransactionNo,
            TxnRef: row.TxnRef);
    }

    private static WalletTopupResponse ToResponse(TopupRow row) => ToTopupResponse(row.Topup);
    private static AdminWalletTopupResponse ToAdminResponse(TopupRow row) =>
        new(row.UserId, row.Topup.ReviewedByUserId, ToTopupResponse(row.Topup));

    private sealed class TopupRow
    {
        public required WalletTopupRequest Topup { get; init; }
        public Guid UserId { get; init; }
    }
}

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Application.DTOs;

public sealed class WalletPageQuery
{
    [Range(1, 50)]
    public int Limit { get; init; } = 20;

    [StringLength(80)]
    public string? Cursor { get; init; }
}

public sealed record WalletPage<T>(IReadOnlyList<T> Items, string? NextCursor);
public sealed record WalletSummary(bool Exists, Guid? Id, string Balance, string Currency,
    WalletStatus? Status, DateTime? UpdatedAtUtc)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DemoInstantTopupAvailable { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool VnPayTopupAvailable { get; init; }
}
public sealed record WalletTransactionResponse(Guid Id, string Sequence, WalletTransactionType Type, string Amount,
    string BalanceBefore, string BalanceAfter, Guid? TopupRequestId, Guid? PaymentId, DateTime PostedAtUtc,
    Guid? VnPayTopupId = null);
public sealed record WalletTopupResponse(Guid Id, string Amount, string Currency, WalletTopupStatus Status,
    DateTime RequestedAtUtc, DateTime? ReviewedAtUtc, string? RejectionReason,
    string Channel = "Manual", string? ProviderTransactionNo = null, string? TxnRef = null);
public sealed record AdminWalletTopupResponse(
    Guid UserId,
    Guid? ReviewedByUserId,
    WalletTopupResponse Topup,
    bool CanReview = true,
    bool AllowSelfReview = false);
public sealed record WalletOperationReceipt(Guid Id, int HttpStatus, string OutcomeCode,
    DateTime CompletedAtUtc, WalletTopupResponse Topup);

public sealed record CreateWalletVnPayTopupResponse(
    Guid TopupId,
    string TxnRef,
    string Amount,
    string Currency,
    string PaymentUrl,
    DateTime ExpiresAtUtc);

public sealed record WalletVnPayConfirmResponse(
    Guid TopupId,
    string TxnRef,
    VnPayTopupStatus Status,
    string Amount,
    string Currency,
    string? BalanceAfter,
    bool AlreadyProcessed,
    string ResponseCode,
    string? TransactionNo,
    string Message);

public sealed record WalletCheckoutReceipt(Guid Id, Guid OrderId, Guid PaymentId, Guid WalletTransactionId,
    string Amount, string Currency, string BalanceAfter, OrderStatus OrderStatus, PaymentStatus PaymentStatus,
    Guid OwnedGameId, DateTime CompletedAtUtc);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateWalletTopupRequest(
    [Required, StringLength(32)] string Amount,
    [Required, StringLength(3)] string Currency);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReviewWalletTopupRequest(
    [Required, StringLength(7)] string Decision,
    [StringLength(500)] string? RejectionReason);

using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using Xunit;

namespace GameDistributionPlatform.Infrastructure.Tests.WalletTests;

public sealed class WalletDomainTests
{
    [Theory]
    [InlineData("-10000")]
    [InlineData("0")]
    [InlineData("10000.50")]
    [InlineData("10000.00")]
    [InlineData("10000000000000000")]
    [InlineData("1e5")]
    [InlineData(" 10000")]
    [InlineData("10,000")]
    [InlineData("１０000")]
    public void InvalidAmountIsRejected(string amount) =>
        Assert.Equal("wallet_invalid_amount",
            Assert.Throws<WalletException>(() => WalletMoneyPolicy.ParseTopup(amount, "VND")).Code);

    [Theory]
    [InlineData("USD")]
    [InlineData("vnd")]
    [InlineData("VND ")]
    public void OnlyCanonicalVndIsAccepted(string currency) =>
        Assert.Equal("wallet_currency_unsupported",
            Assert.Throws<WalletException>(() => WalletMoneyPolicy.ParseTopup("10000", currency)).Code);

    [Theory]
    [InlineData(9999)]
    [InlineData(5000001)]
    public void ConfiguredTopupLimitsAreEnforced(int amount) =>
        Assert.Equal("wallet_topup_limits", Assert.Throws<WalletException>(() =>
            WalletMoneyPolicy.CheckTopupLimits(amount, WalletLimits.Recommended)).Code);

    [Fact]
    public void AmountsAreCanonicalAndLimitsMustBeApproved()
    {
        Assert.Equal("125000.50", WalletMoneyPolicy.Format(125000.50m));
        Assert.Equal("0.00", WalletMoneyPolicy.Format(0m));
        Assert.Equal(WalletLimits.Recommended.MinimumTopup, WalletMoneyPolicy.ParseTopup("10000", "VND"));
        Assert.Throws<WalletException>(() => new WalletOptions().GetApprovedLimits());
        Assert.Throws<WalletException>(() => new WalletOptions
        {
            LimitsApproved = true, MinimumTopup = 100m, MaximumTopup = 500m,
            MaximumCredit24Hours = 400m, MaximumBalance = 1000m
        }.GetApprovedLimits());
    }

    [Theory]
    [InlineData("12345678-1234-1234-8234-123456789012")]
    [InlineData("12345678-1234-4234-1234-123456789012")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("12345678123442348234123456789012")]
    [InlineData("12345678-1234-4234-8234-123456789012,00000000-0000-0000-0000-000000000000")]
    public void RejectsNonV4Keys(string key) =>
        Assert.Equal("wallet_invalid_idempotency_key",
            Assert.Throws<WalletException>(() => WalletRequestFingerprint.ParseKey(key)).Code);

    [Fact]
    public void FingerprintUsesCanonicalAmountOperationResourceAndDecision()
    {
        Assert.Equal(Guid.Parse("12345678-1234-4234-8234-123456789012"),
            WalletRequestFingerprint.ParseKey("12345678-1234-4234-8234-123456789012"));
        Assert.Equal(WalletRequestFingerprint.CreateTopup(10000m),
            WalletRequestFingerprint.CreateTopup(WalletMoneyPolicy.ParseTopup("00010000", "VND")));
        Assert.NotEqual(WalletRequestFingerprint.CreateTopup(10000m), WalletRequestFingerprint.CreateTopup(10001m));

        var id = Guid.NewGuid();
        var reason = WalletRequestFingerprint.NormalizeReview("reject", "  Test reason ");
        Assert.Equal(WalletRequestFingerprint.ReviewTopup(id, false, "Test reason"),
            WalletRequestFingerprint.ReviewTopup(id, false, reason));
        Assert.NotEqual(WalletRequestFingerprint.ReviewTopup(id, true, null),
            WalletRequestFingerprint.ReviewTopup(id, false, reason));
        Assert.NotEqual(WalletRequestFingerprint.ReviewTopup(id, false, reason),
            WalletRequestFingerprint.ReviewTopup(Guid.NewGuid(), false, reason));
    }

    [Fact]
    public void WalletStartsEmptyAndTopupDecisionIsTerminal()
    {
        var now = DateTime.UtcNow;
        var wallet = new Wallet(Guid.NewGuid(), now);
        Assert.Equal(WalletStatus.Active, wallet.Status);
        Assert.Equal(0m, wallet.Balance);
        Assert.Equal(0L, wallet.LastSequence);

        var reviewer = Guid.NewGuid();
        var approved = new WalletTopupRequest(wallet.Id, 10_000m, now);
        approved.Approve(reviewer, now);
        Assert.Equal(reviewer, approved.ReviewedByUserId);
        Assert.Throws<InvalidOperationException>(() => approved.Reject(reviewer, now, "Test reason"));

        var rejected = new WalletTopupRequest(wallet.Id, 10_000m, now);
        rejected.Reject(reviewer, now, "Test reason");
        Assert.Equal(WalletTopupStatus.Rejected, rejected.Status);
        Assert.Throws<InvalidOperationException>(() => rejected.Approve(reviewer, now));
    }

    [Fact]
    public void LedgerRequiresCorrectAmountDirectionAndSource()
    {
        var wallet = Guid.NewGuid();
        var operation = Guid.NewGuid();
        var topup = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var entry = new WalletTransaction(wallet, operation, WalletTransactionType.TopupCredit,
            10_000m, 0m, 10_000m, 1, topup, null, now);
        Assert.Equal(10_000m, entry.BalanceAfter);
        Assert.Throws<ArgumentException>(() => new WalletTransaction(wallet, operation, WalletTransactionType.TopupCredit,
            10_000m, 0m, 5_000m, 1, topup, null, now));
        Assert.Throws<ArgumentException>(() => new WalletTransaction(wallet, operation, WalletTransactionType.PurchaseDebit,
            100m, 500m, 400m, 1, topup, null, now));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WalletTransaction(wallet, operation, WalletTransactionType.PurchaseDebit,
            1m, 0m, -1m, 1, null, Guid.NewGuid(), now));
    }

    [Fact]
    public void VnPayTopupTxnRefAndStateTransitionsAndLedgerEnforceInvariants()
    {
        var now = DateTime.UtcNow;
        var userId = Guid.NewGuid();
        var walletId = Guid.NewGuid();
        var topup = new VnPayTopup(userId, walletId, 200_000m, "TEST_TMN_EXTRA", "127.0.0.1", now, now.AddMinutes(15));

        Assert.Equal("TEST_TMN", topup.Merchant);
        Assert.StartsWith("WTP-", topup.TxnRef);
        Assert.True(VnPayTopup.TryParseTxnRef(topup.TxnRef, out var parsedId));
        Assert.Equal(topup.Id, parsedId);
        Assert.False(VnPayTopup.TryParseTxnRef(topup.Id.ToString("N"), out _));
        Assert.False(VnPayTopup.TryParseTxnRef("ORD-12345", out _));
        Assert.Equal(VnPayTopupStatus.Pending, topup.Status);

        var opId = Guid.NewGuid();
        topup.MarkCredited("14422574", opId, now.AddMinutes(1));
        Assert.Equal(VnPayTopupStatus.Credited, topup.Status);
        Assert.Equal("14422574", topup.ProviderTransactionNo);
        Assert.Equal(opId, topup.CreditOperationId);
        Assert.Throws<InvalidOperationException>(() => topup.MarkFailed(now.AddMinutes(2)));

        var failed = new VnPayTopup(userId, walletId, 50_000m, "TESTTMN1", "127.0.0.1", now, now.AddMinutes(15));
        failed.MarkFailed(now.AddMinutes(1));
        Assert.Equal(VnPayTopupStatus.Failed, failed.Status);
        Assert.Null(failed.ProviderTransactionNo);
        Assert.Null(failed.CreditOperationId);
        Assert.Throws<InvalidOperationException>(() => failed.MarkCredited("999", Guid.NewGuid(), now.AddMinutes(2)));

        var ledger = WalletTransaction.CreateVnPayCredit(walletId, opId, 200_000m, 10_000m, 210_000m, 2, topup.Id, now);
        Assert.Equal(WalletTransactionType.VnPayCredit, ledger.Type);
        Assert.Equal(topup.Id, ledger.VnPayTopupId);
        Assert.Equal(210_000m, ledger.BalanceAfter);
        Assert.Throws<ArgumentException>(() =>
            WalletTransaction.CreateVnPayCredit(walletId, opId, 200_000m, 10_000m, 100_000m, 2, topup.Id, now));
    }
}

using System.Net;
using System.Net.Http.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.WalletTests;

public sealed class WalletDemoTopupTests
{
    private const string My = "/api/v1/wallet/my";

    [Fact]
    public async Task CreditHasSystemDecisionAndReplaysWithoutAnotherLedgerEntry()
    {
        using var host = new WalletTestHost();
        var owner = await host.CreateAccountAsync();
        var other = await host.CreateAccountAsync();
        var key = Guid.NewGuid();
        var original = await Credit(host, owner, key);
        Assert.Equal(WalletTopupStatus.Approved, original.Topup.Status);
        Assert.Equal("demo_topup_credited", original.OutcomeCode);
        Assert.Equal(original, await Credit(host, owner, key, "050000"));
        var mismatch = await Assert.ThrowsAsync<WalletException>(() => Credit(host, owner, key, "60000"));
        Assert.Equal("idempotency_key_reused", mismatch.Code);

        using var ownerClient = host.For(owner);
        using var otherClient = host.For(other);
        using var request = new HttpRequestMessage(HttpMethod.Get, My + "/operations/create-topup");
        request.Headers.Add("Idempotency-Key", key.ToString("D"));
        using var result = await ownerClient.SendAsync(request);
        Assert.Equal(original, await result.Content.ReadFromJsonAsync<WalletOperationReceipt>());
        using var otherRequest = new HttpRequestMessage(HttpMethod.Get, My + "/operations/create-topup");
        otherRequest.Headers.Add("Idempotency-Key", key.ToString("D"));
        using var outside = await otherClient.SendAsync(otherRequest);
        Assert.Equal(HttpStatusCode.NotFound, outside.StatusCode);

        await host.WithDb(async db =>
        {
            var wallet = Assert.Single(await db.Wallets.ToListAsync());
            Assert.Equal(owner, wallet.UserId);
            Assert.Equal(50000m, wallet.Balance);
            Assert.Equal(1, wallet.LastSequence);
            var credit = Assert.Single(await db.WalletTransactions.ToListAsync());
            Assert.Equal(WalletTransactionType.TopupCredit, credit.Type);
            Assert.Equal(wallet.Balance, credit.BalanceAfter);
            Assert.Equal(0m, credit.BalanceBefore);
            var topup = await db.WalletTopupRequests.SingleAsync(row => row.Id == credit.TopupRequestId);
            var decision = await db.WalletOperations.SingleAsync(row => row.Id == credit.WalletOperationId);
            Assert.NotEqual(owner, topup.ReviewedByUserId);
            Assert.Equal(topup.ReviewedByUserId, decision.ActorUserId);
            Assert.Equal("demo_topup_auto_approved", decision.OutcomeCode);
            var automation = await db.Users.SingleAsync(row => row.Id == decision.ActorUserId);
            Assert.False(automation.IsActive);
            Assert.Null(automation.PasswordHash);
            Assert.Null(automation.Email);
            Assert.False(await db.UserRoles.AnyAsync(row => row.UserId == automation.Id));
            Assert.Equal(2, await db.WalletOperations.CountAsync());
        });
    }

    [Theory]
    [InlineData("-10000", "VND", "wallet_invalid_amount")]
    [InlineData("0", "VND", "wallet_invalid_amount")]
    [InlineData("5000001", "VND", "wallet_topup_limits")]
    [InlineData("50000", "USD", "wallet_currency_unsupported")]
    public async Task InvalidAmountsLeaveNoWalletOrLedger(string amount, string currency, string code)
    {
        using var host = new WalletTestHost();
        var owner = await host.CreateAccountAsync();
        var error = await Assert.ThrowsAsync<WalletException>(() => Credit(host, owner, Guid.NewGuid(), amount, currency));
        Assert.Equal(code, error.Code);
        await host.WithDb(async db =>
        {
            Assert.False(await db.Wallets.AnyAsync());
            Assert.False(await db.WalletTransactions.AnyAsync());
            Assert.False(await db.WalletOperations.AnyAsync());
        });
    }

    [Fact]
    public async Task LedgerFailureRollsBackCreditWalletAndSystemIdentity()
    {
        using var host = new WalletTestHost();
        var owner = await host.CreateAccountAsync();
        host.WriteFault.Table = "WalletTransactions";
        var key = Guid.NewGuid();
        await Assert.ThrowsAsync<DbUpdateException>(() => Credit(host, owner, key));
        Assert.Null(host.WriteFault.Table);
        await host.WithDb(async db =>
        {
            Assert.False(await db.Wallets.AnyAsync());
            Assert.False(await db.WalletTopupRequests.AnyAsync());
            Assert.False(await db.WalletTransactions.AnyAsync());
            Assert.False(await db.WalletOperations.AnyAsync());
            Assert.False(await db.Users.AnyAsync(row => row.DisplayName == "Wallet Demo System"));
        });
        Assert.Equal("demo_topup_credited", (await Credit(host, owner, key)).OutcomeCode);
    }

    [Fact]
    public async Task DemoEndpointRequiresAuthAndIsAbsentFromOrdinaryWalletMode()
    {
        using var host = new WalletTestHost();
        using var guest = host.CreateClient();
        using var owner = host.For(await host.CreateAccountAsync());
        var body = new CreateWalletTopupRequest("50000", "VND");
        owner.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        using var unauthorized = await guest.PostAsJsonAsync(My + "/demo-topup", body);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using var unavailable = await owner.PostAsJsonAsync(My + "/demo-topup", body);
        Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
        var summary = await owner.GetFromJsonAsync<WalletSummary>(My);
        Assert.NotNull(summary);
        Assert.False(summary.DemoInstantTopupAvailable);
        Assert.False(summary.Exists);
    }

    private static async Task<WalletOperationReceipt> Credit(WalletTestHost host, Guid owner, Guid key,
        string amount = "50000", string currency = "VND")
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IWalletTopupService>()
            .CreateDemoAsync(owner, key, new CreateWalletTopupRequest(amount, currency), CancellationToken.None);
    }
}

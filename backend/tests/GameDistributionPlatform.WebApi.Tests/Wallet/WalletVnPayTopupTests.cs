using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Payments;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.WalletTests;

public sealed class WalletVnPayTopupTests
{
    private const string TestTmnCode = "WALTMN01";
    private const string TestHashSecret = "TEST_WALLET_VNPAY_SECRET_KEY_1234567890ABCDEF";
    private const string My = "/api/v1/wallet/my";

    [Fact]
    public async Task CreateVnPayTopup_ReturnsSignedUrl_CreatesPendingRecord_AndStaysOutOfAdminApprovalQueue()
    {
        using var host = new VnPayWalletTestHost();
        var userId = await host.CreateAccountAsync("User");
        var adminId = await host.CreateAccountAsync("Admin");
        using var user = host.For(userId);
        using var admin = host.For(adminId);

        var summary = await user.GetFromJsonAsync<WalletSummary>(My);
        Assert.NotNull(summary);
        Assert.True(summary!.VnPayTopupAvailable);

        using var createResp = await user.PostAsJsonAsync(My + "/topups/vnpay", new { amount = "200000", currency = "VND" });
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<CreateWalletVnPayTopupResponse>();
        Assert.NotNull(created);
        Assert.StartsWith("WTP-", created!.TxnRef);
        Assert.Equal("200000.00", created.Amount);
        Assert.Equal("VND", created.Currency);

        var uri = new Uri(created.PaymentUrl);
        var query = QueryHelpers.ParseQuery(uri.Query)
            .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
        Assert.Equal("20000000", query["vnp_Amount"]);
        Assert.Equal(created.TxnRef, query["vnp_TxnRef"]);
        Assert.Equal("http://localhost:4200/wallet/vnpay-return", query["vnp_ReturnUrl"]);
        Assert.True(VnPayProtocol.VerifySignature(query, TestHashSecret));

        // Admin pending queue and notifications remain strictly unaffected by VNPay top-ups.
        var pending = await admin.GetFromJsonAsync<AdminPendingCountsResponse>("/api/v1/admin/pending-counts");
        Assert.Equal(0, pending!.PendingTopupsCount);
        var adminQueue = await admin.GetFromJsonAsync<WalletPage<AdminWalletTopupResponse>>("/api/v1/admin/wallet/topups");
        Assert.Empty(adminQueue!.Items);
        var adminUnread = await admin.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count");
        Assert.Equal(0, adminUnread!.Count);

        // User's own top-up history displays the pending VNPay session with Channel = "Vnpay".
        var myTopups = await user.GetFromJsonAsync<WalletPage<WalletTopupResponse>>(My + "/topups");
        var row = Assert.Single(myTopups!.Items);
        Assert.Equal(created.TopupId, row.Id);
        Assert.Equal("Vnpay", row.Channel);
        Assert.Equal(created.TxnRef, row.TxnRef);
        Assert.Equal(WalletTopupStatus.Pending, row.Status);
    }

    [Fact]
    public async Task ConfirmReturn_ValidCallback_CreditsOnce_NotifiesUser_AndIsIdempotentOnReturnReplayAndIpn()
    {
        using var host = new VnPayWalletTestHost();
        var userId = await host.CreateAccountAsync("User");
        var adminId = await host.CreateAccountAsync("Admin");
        using var user = host.For(userId);
        using var admin = host.For(adminId);

        var created = await CreateVnPayAsync(user, "200000");
        var callback = SignCallback(created.TxnRef, 200_000m, "00", "00", "14422574");

        // 1. First Return confirmation credits wallet atomically.
        using var firstResp = await user.PostAsJsonAsync(My + "/topups/vnpay/return", callback);
        Assert.Equal(HttpStatusCode.OK, firstResp.StatusCode);
        var first = await firstResp.Content.ReadFromJsonAsync<WalletVnPayConfirmResponse>();
        Assert.NotNull(first);
        Assert.Equal(VnPayTopupStatus.Credited, first!.Status);
        Assert.False(first.AlreadyProcessed);
        Assert.Equal("200000.00", first.BalanceAfter);
        Assert.Equal("14422574", first.TransactionNo);

        // 2. Replaying Return (e.g., user hits F5) must NOT double-credit.
        using var replayResp = await user.PostAsJsonAsync(My + "/topups/vnpay/return", callback);
        Assert.Equal(HttpStatusCode.OK, replayResp.StatusCode);
        var replay = await replayResp.Content.ReadFromJsonAsync<WalletVnPayConfirmResponse>();
        Assert.True(replay!.AlreadyProcessed);
        Assert.Equal(VnPayTopupStatus.Credited, replay.Status);
        Assert.Equal("200000.00", replay.BalanceAfter);

        // 3. Replaying via shared IPN endpoint returns RspCode "02" and does NOT double-credit.
        using var guest = host.CreateClient();
        var ipnUrl = QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", callback!);
        var ipn = await guest.GetFromJsonAsync<VnPayIpnResponse>(ipnUrl);
        Assert.Equal("02", ipn!.RspCode);

        // Verify final wallet balance, single ledger entry, user notification, and 0 game revenue / 0 admin notifications.
        var summary = await user.GetFromJsonAsync<WalletSummary>(My);
        Assert.Equal("200000.00", summary!.Balance);

        var txs = await user.GetFromJsonAsync<WalletPage<WalletTransactionResponse>>(My + "/transactions");
        var tx = Assert.Single(txs!.Items);
        Assert.Equal(WalletTransactionType.VnPayCredit, tx.Type);
        Assert.Equal("200000.00", tx.Amount);
        Assert.Equal("200000.00", tx.BalanceAfter);
        Assert.Equal(created.TopupId, tx.VnPayTopupId);

        var userNotes = await user.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        var note = Assert.Single(userNotes!.Items);
        Assert.Equal(NotificationType.WalletVnPayTopupCredited, note.Type);
        Assert.Equal("/wallet", note.TargetUrl);
        Assert.Contains("200.000 ₫", note.Message);

        var adminNotes = await admin.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count");
        Assert.Equal(0, adminNotes!.Count);

        var dashboard = await admin.GetFromJsonAsync<DashboardSummaryResponse>("/api/v1/admin/dashboard?days=7");
        Assert.Empty(dashboard!.Revenue);
    }

    [Fact]
    public async Task SharedIpnFirst_CreditsWalletOnce_AndSubsequentReturnIsIdempotent()
    {
        using var host = new VnPayWalletTestHost();
        var userId = await host.CreateAccountAsync("User");
        using var user = host.For(userId);
        using var guest = host.CreateClient();

        var created = await CreateVnPayAsync(user, "100000");
        var callback = SignCallback(created.TxnRef, 100_000m, "00", "00", "14422999");

        // IPN arrives first from VNPay server (unauthenticated).
        var ipnUrl = QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", callback!);
        var ipn1 = await guest.GetFromJsonAsync<VnPayIpnResponse>(ipnUrl);
        Assert.Equal("00", ipn1!.RspCode);

        // Second IPN call returns "02".
        var ipn2 = await guest.GetFromJsonAsync<VnPayIpnResponse>(ipnUrl);
        Assert.Equal("02", ipn2!.RspCode);

        // Browser Return arrives after IPN -> returns AlreadyProcessed = true without double-crediting.
        using var returnResp = await user.PostAsJsonAsync(My + "/topups/vnpay/return", callback);
        Assert.Equal(HttpStatusCode.OK, returnResp.StatusCode);
        var confirmed = await returnResp.Content.ReadFromJsonAsync<WalletVnPayConfirmResponse>();
        Assert.Equal(VnPayTopupStatus.Credited, confirmed!.Status);
        Assert.True(confirmed.AlreadyProcessed);
        Assert.Equal("100000.00", confirmed.BalanceAfter);

        await host.WithDb(async db =>
        {
            var wallet = await db.Wallets.SingleAsync(w => w.UserId == userId);
            Assert.Equal(100_000m, wallet.Balance);
            Assert.Equal(1, await db.WalletTransactions.CountAsync(t => t.WalletId == wallet.Id));
        });
    }

    [Fact]
    public async Task InvalidSignature_AmountMismatch_AndCancelledCode_NeverCreditWallet()
    {
        using var host = new VnPayWalletTestHost();
        var userId = await host.CreateAccountAsync("User");
        using var user = host.For(userId);
        using var guest = host.CreateClient();

        var created = await CreateVnPayAsync(user, "200000");

        // 1. Tampered signature -> 400 on Return, "97" on IPN.
        var badSig = SignCallback(created.TxnRef, 200_000m, "00", "00", "14422001", secret: "WRONG_SECRET");
        using (var r = await user.PostAsJsonAsync(My + "/topups/vnpay/return", badSig))
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var ipnBadSig = await guest.GetFromJsonAsync<VnPayIpnResponse>(
            QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", badSig!));
        Assert.Equal("97", ipnBadSig!.RspCode);

        // 2. Valid signature but mismatched amount (100,000 instead of 200,000) -> 400 on Return, "04" on IPN.
        var wrongAmount = SignCallback(created.TxnRef, 100_000m, "00", "00", "14422002");
        using (var r = await user.PostAsJsonAsync(My + "/topups/vnpay/return", wrongAmount))
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var ipnWrongAmount = await guest.GetFromJsonAsync<VnPayIpnResponse>(
            QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", wrongAmount!));
        Assert.Equal("04", ipnWrongAmount!.RspCode);

        // 3. Valid signature & amount but user cancelled (responseCode "24") -> marks Failed, balance stays 0.
        var cancelled = SignCallback(created.TxnRef, 200_000m, "24", "02", "0");
        using var cancelResp = await user.PostAsJsonAsync(My + "/topups/vnpay/return", cancelled);
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var failed = await cancelResp.Content.ReadFromJsonAsync<WalletVnPayConfirmResponse>();
        Assert.Equal(VnPayTopupStatus.Failed, failed!.Status);
        Assert.Null(failed.BalanceAfter);

        await host.WithDb(async db =>
        {
            var wallet = await db.Wallets.SingleAsync(w => w.UserId == userId);
            Assert.Equal(0m, wallet.Balance);
            Assert.Equal(0, await db.WalletTransactions.CountAsync(t => t.WalletId == wallet.Id));
            Assert.Equal(0, await db.Notifications.CountAsync(n => n.UserId == userId));
            var row = await db.VnPayTopups.SingleAsync(t => t.Id == created.TopupId);
            Assert.Equal(VnPayTopupStatus.Failed, row.Status);
        });
    }

    [Fact]
    public async Task EnforcesTopupLimitsAndCoexistsCleanlyWithManualTopupFlow()
    {
        using var host = new VnPayWalletTestHost();
        var userId = await host.CreateAccountAsync("User");
        var adminId = await host.CreateAccountAsync("Admin");
        using var user = host.For(userId);
        using var admin = host.For(adminId);

        // Below minimum (9,999 VND) and above maximum (5,000,001 VND) are rejected.
        using (var tooLow = await user.PostAsJsonAsync(My + "/topups/vnpay", new { amount = "9999", currency = "VND" }))
            Assert.Equal(HttpStatusCode.BadRequest, tooLow.StatusCode);
        using (var tooHigh = await user.PostAsJsonAsync(My + "/topups/vnpay", new { amount = "5000001", currency = "VND" }))
            Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);

        // Create 1 VNPay top-up + 1 Manual top-up.
        var vnPayCreated = await CreateVnPayAsync(user, "50000");
        using (var manualReq = new HttpRequestMessage(HttpMethod.Post, My + "/topups")
        {
            Content = JsonContent.Create(new { amount = "75000", currency = "VND" }),
        })
        {
            manualReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
            using var manualResp = await user.SendAsync(manualReq);
            Assert.Equal(HttpStatusCode.Created, manualResp.StatusCode);
        }

        // Admin queue & pending counts ONLY contain the 1 Manual request.
        var pending = await admin.GetFromJsonAsync<AdminPendingCountsResponse>("/api/v1/admin/pending-counts");
        Assert.Equal(1, pending!.PendingTopupsCount);
        var adminList = await admin.GetFromJsonAsync<WalletPage<AdminWalletTopupResponse>>("/api/v1/admin/wallet/topups");
        var onlyManual = Assert.Single(adminList!.Items);
        Assert.Equal("Manual", onlyManual.Topup.Channel);
        Assert.Equal("75000.00", onlyManual.Topup.Amount);

        // User's top-up list contains both Manual and Vnpay with clear channel labels.
        var myTopups = await user.GetFromJsonAsync<WalletPage<WalletTopupResponse>>(My + "/topups");
        Assert.Equal(2, myTopups!.Items.Count);
        Assert.Contains(myTopups.Items, row => row.Channel == "Vnpay" && row.Id == vnPayCreated.TopupId);
        Assert.Contains(myTopups.Items, row => row.Channel == "Manual" && row.Amount == "75000.00");
    }

    private static async Task<CreateWalletVnPayTopupResponse> CreateVnPayAsync(HttpClient user, string amount)
    {
        using var resp = await user.PostAsJsonAsync(My + "/topups/vnpay", new { amount, currency = "VND" });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<CreateWalletVnPayTopupResponse>())!;
    }

    private static Dictionary<string, string> SignCallback(
        string txnRef,
        decimal amountVnd,
        string responseCode,
        string transactionStatus,
        string transactionNo,
        string secret = TestHashSecret)
    {
        var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Amount"] = VnPayProtocol.ToVnPayAmount(amountVnd).ToString(CultureInfo.InvariantCulture),
            ["vnp_BankCode"] = "NCB",
            ["vnp_CardType"] = "ATM",
            ["vnp_OrderInfo"] = $"Nap vi GameVault {txnRef}",
            ["vnp_PayDate"] = "20261230101500",
            ["vnp_ResponseCode"] = responseCode,
            ["vnp_TmnCode"] = TestTmnCode,
            ["vnp_TransactionNo"] = transactionNo,
            ["vnp_TransactionStatus"] = transactionStatus,
            ["vnp_TxnRef"] = txnRef,
        };
        var raw = VnPayProtocol.BuildEncodedQueryString(sorted);
        var hash = VnPayProtocol.ComputeHmacSha512(secret, raw);
        var result = new Dictionary<string, string>(sorted, StringComparer.Ordinal)
        {
            ["vnp_SecureHash"] = hash,
        };
        return result;
    }

    private sealed class VnPayWalletTestHost : CustomWebApplicationFactory
    {
        protected override bool IndependentConnections => true;

        protected override Dictionary<string, string?> GetTestSettings()
        {
            var settings = base.GetTestSettings();
            settings["Wallet:Enabled"] = "true";
            settings["Wallet:LimitsApproved"] = "true";
            settings["Wallet:MinimumTopup"] = "10000";
            settings["Wallet:MaximumTopup"] = "5000000";
            settings["Wallet:MaximumCredit24Hours"] = "10000000";
            settings["Wallet:MaximumBalance"] = "20000000";
            settings["Wallet:AllowedServer"] = "OfflineFixture";
            settings["Wallet:AllowedCatalog"] = "WalletOfflineFixture";
            settings["Wallet:SchemaMigrationId"] = "WalletOfflineFixture";
            settings["VnPay:TmnCode"] = TestTmnCode;
            settings["VnPay:HashSecret"] = TestHashSecret;
            settings["VnPay:BaseUrl"] = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
            settings["VnPay:ReturnUrl"] = "http://localhost:4200/checkout/vnpay-return";
            return settings;
        }

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services =>
            {
                services.Remove(services.Single(d => d.ServiceType == typeof(GameDistributionPlatform.Infrastructure.Data.Wallets.IWalletDatabaseGuard)));
                services.AddScoped<GameDistributionPlatform.Infrastructure.Data.Wallets.IWalletDatabaseGuard, SqliteWalletGuard>();
                services.Remove(services.Single(d => d.ServiceType == typeof(GameDistributionPlatform.Infrastructure.Data.Wallets.IWalletBalanceWriter)));
                services.AddScoped<GameDistributionPlatform.Infrastructure.Data.Wallets.IWalletBalanceWriter, SqliteWalletWriter>();
            });
        }

        public Task<Guid> CreateAccountAsync(string role = "User", bool active = true) =>
            CreateAccountCoreAsync(role, active);

        public HttpClient For(Guid userId)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",
                GameDistributionPlatform.WebApi.Tests.Fixtures.IntegrationTestHelper.CreateTestJwtToken(userId: userId));
            return client;
        }

        public async Task WithDb(Func<GameDistributionPlatform.Infrastructure.Data.AppDbContext, Task> action)
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GameDistributionPlatform.Infrastructure.Data.AppDbContext>();
            await action(db);
        }

        private async Task<Guid> CreateAccountCoreAsync(string role, bool active)
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GameDistributionPlatform.Infrastructure.Data.AppDbContext>();
            var user = new GameDistributionPlatform.Infrastructure.Identity.ApplicationUser
            {
                UserName = $"vnpay-wallet-{Guid.NewGuid():N}",
                DisplayName = $"User {role}",
                IsActive = active,
            };
            db.Users.Add(user);
            var roleId = await db.Roles.Where(r => r.Name == role).Select(r => r.Id).SingleAsync();
            db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid> { UserId = user.Id, RoleId = roleId });
            await db.SaveChangesAsync();
            return user.Id;
        }

        private sealed class SqliteWalletGuard : GameDistributionPlatform.Infrastructure.Data.Wallets.IWalletDatabaseGuard
        {
            public Task VerifyAsync(GameDistributionPlatform.Infrastructure.Data.AppDbContext db, CancellationToken cancellationToken) =>
                Task.CompletedTask;

            public Task VerifyCheckoutAsync(GameDistributionPlatform.Infrastructure.Data.AppDbContext db, CancellationToken cancellationToken) =>
                Task.CompletedTask;
        }

        private sealed class SqliteWalletWriter : GameDistributionPlatform.Infrastructure.Data.Wallets.IWalletBalanceWriter
        {
            public async Task<GameDistributionPlatform.Infrastructure.Data.Wallets.WalletBalanceChange> CreditAsync(
                GameDistributionPlatform.Infrastructure.Data.AppDbContext db, Guid walletId, Guid userId,
                decimal amount, decimal maximumBalance, DateTime nowUtc, CancellationToken cancellationToken)
            {
                Assert.Empty(db.ChangeTracker.Entries<Wallet>());
                var wallet = await db.Wallets.AsNoTracking().SingleAsync(
                    row => row.Id == walletId && row.UserId == userId && row.Status == WalletStatus.Active, cancellationToken);
                var after = wallet.Balance + amount;
                if (after > maximumBalance)
                    throw GameDistributionPlatform.Application.Exceptions.WalletException.Conflict("wallet_balance_limit", "Exceeds balance limit.");
                var sequence = wallet.LastSequence + 1;
                var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE "Wallets" SET "Balance" = {after}, "LastSequence" = {sequence}, "UpdatedAtUtc" = {nowUtc}
                    WHERE "Id" = {wallet.Id}
                    """, cancellationToken);
                Assert.Equal(1, affected);
                return new(wallet.Balance, after, sequence, nowUtc);
            }

            public Task<GameDistributionPlatform.Infrastructure.Data.Wallets.WalletBalanceChange> DebitAsync(
                GameDistributionPlatform.Infrastructure.Data.AppDbContext db, Guid walletId, Guid userId,
                decimal amount, DateTime nowUtc, CancellationToken cancellationToken) =>
                throw new NotSupportedException();
        }
    }
}

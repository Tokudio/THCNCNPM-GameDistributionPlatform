using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.Infrastructure.Payments;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Payments;

public sealed class VnPayTests : IDisposable
{
    private const string TestTmnCode = "DEMO_TMN_01";
    private const string TestHashSecret = "TEST_VNPAY_HASH_SECRET_KEY_FOR_UNIT_TESTS_1234567890";

    private readonly VnPayFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public void BuildPaymentUrl_SortsAsciiOrdinal_MultipliesAmountBy100_AndUsesVietnamUtcPlus7Time()
    {
        var options = CreateOptions();
        var utcNow = new DateTimeOffset(2026, 12, 21, 17, 30, 45, TimeSpan.Zero); // 2026-12-22 00:30:45 UTC+7
        var built = VnPayProtocol.BuildPaymentUrl(
            options,
            txnRef: "0123456789abcdef0123456789abcdef",
            amount: 150_000m,
            orderInfo: "Thanh toan don hang ORD-001",
            clientIp: "::1",
            utcNow: utcNow);

        Assert.StartsWith("https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?", built.PaymentUrl);
        Assert.Equal(utcNow.AddMinutes(15).UtcDateTime, built.ExpiresAtUtc);

        var uri = new Uri(built.PaymentUrl);
        var rawPairs = uri.Query.TrimStart('?').Split('&');
        var keysWithoutHash = rawPairs
            .Select(segment => segment.Split('=')[0])
            .Take(rawPairs.Length - 1)
            .ToArray();

        Assert.Equal(keysWithoutHash.OrderBy(key => key, StringComparer.Ordinal), keysWithoutHash);
        Assert.Equal("vnp_SecureHash", rawPairs[^1].Split('=')[0]);

        var parsed = QueryHelpers.ParseQuery(uri.Query)
            .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);

        Assert.Equal("15000000", parsed["vnp_Amount"]);
        Assert.DoesNotContain(".", parsed["vnp_Amount"]);
        Assert.Equal("20261222003045", parsed["vnp_CreateDate"]);
        Assert.Equal("20261222004545", parsed["vnp_ExpireDate"]);
        Assert.Equal("127.0.0.1", parsed["vnp_IpAddr"]);
        Assert.Equal(TestTmnCode, parsed["vnp_TmnCode"]);
        Assert.Equal("VND", parsed["vnp_CurrCode"]);
        Assert.True(VnPayProtocol.VerifySignature(parsed, TestHashSecret));
    }

    [Theory]
    [InlineData(null, "127.0.0.1")]
    [InlineData("", "127.0.0.1")]
    [InlineData("::1", "127.0.0.1")]
    [InlineData("2001:db8::1", "127.0.0.1")]
    [InlineData("::ffff:203.0.113.10", "203.0.113.10")]
    [InlineData("198.51.100.7", "198.51.100.7")]
    [InlineData("not-an-ip", "127.0.0.1")]
    public void NormalizeClientIp_HandlesIpv6LoopbackAndIpv4MappedSafely(string? rawIp, string expected)
    {
        Assert.Equal(expected, VnPayProtocol.NormalizeClientIp(rawIp));
    }

    [Fact]
    public void ToVnPayAmount_RejectsNonPositiveAndFractionalSubMinorUnits()
    {
        Assert.Equal(25_000_000L, VnPayProtocol.ToVnPayAmount(250_000m));
        Assert.Equal(12_500_050L, VnPayProtocol.ToVnPayAmount(125_000.50m));
        Assert.Throws<ArgumentOutOfRangeException>(() => VnPayProtocol.ToVnPayAmount(0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => VnPayProtocol.ToVnPayAmount(-1000m));
        Assert.Throws<ArgumentException>(() => VnPayProtocol.ToVnPayAmount(100.125m));
    }

    [Fact]
    public void VerifySignature_HandlesValidUppercaseIgnoresHashTypeAndRejectsTampering()
    {
        var signed = SignCallbackParams(
            txnRef: "0123456789abcdef0123456789abcdef",
            amountVnd: 199_000m,
            responseCode: "00",
            transactionStatus: "00",
            transactionNo: "14567890",
            hashSecret: TestHashSecret);

        signed["vnp_SecureHashType"] = "HMACSHA512";
        signed["extra_param"] = "ignored";
        Assert.True(VnPayProtocol.VerifySignature(signed, TestHashSecret));

        var uppercaseHash = new Dictionary<string, string>(signed, StringComparer.Ordinal)
        {
            ["vnp_SecureHash"] = signed["vnp_SecureHash"].ToUpperInvariant()
        };
        Assert.True(VnPayProtocol.VerifySignature(uppercaseHash, TestHashSecret));

        Assert.False(VnPayProtocol.VerifySignature(signed, "WRONG_SECRET_KEY"));

        var tamperedAmount = new Dictionary<string, string>(signed, StringComparer.Ordinal)
        {
            ["vnp_Amount"] = "100"
        };
        Assert.False(VnPayProtocol.VerifySignature(tamperedAmount, TestHashSecret));

        var tamperedHash = new Dictionary<string, string>(signed, StringComparer.Ordinal)
        {
            ["vnp_SecureHash"] = "not-valid-hex"
        };
        Assert.False(VnPayProtocol.VerifySignature(tamperedHash, TestHashSecret));
    }

    [Fact]
    public async Task CreatePaymentUrl_PersistsPendingVnPayAttempt_AndReturnsSignedUrl()
    {
        var userId = await SeedUserAsync(_factory);
        var gameId = await SeedGameAsync(_factory, price: 250_000m);
        using var client = CreateAuthedClient(_factory, userId);

        var order = await CreateOrderAsync(client, gameId);
        using var response = await client.PostAsync($"/api/v1/orders/{order.Id}/vnpay-payment", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<CreateVnPayPaymentResponse>();
        Assert.NotNull(created);
        Assert.Equal(order.Id, created!.OrderId);
        Assert.NotEqual(Guid.Empty, created.PaymentId);
        Assert.StartsWith("https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?", created.PaymentUrl);

        var query = QueryHelpers.ParseQuery(new Uri(created.PaymentUrl).Query)
            .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
        Assert.Equal("25000000", query["vnp_Amount"]);
        Assert.Equal(created.PaymentId.ToString("N"), query["vnp_TxnRef"]);
        Assert.Equal("127.0.0.1", query["vnp_IpAddr"]);
        Assert.True(VnPayProtocol.VerifySignature(query, TestHashSecret));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var payment = await db.Payments.AsNoTracking().SingleAsync(row => row.Id == created.PaymentId);
        Assert.Equal(PaymentMethod.VnPay, payment.Method);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Equal(1, payment.AttemptNumber);
        Assert.Equal(250_000m, payment.Amount);
    }

    [Fact]
    public async Task ConfirmReturn_Success_SettlesOrderGrantsLibrary_AndIsIdempotentOnReplayAndIpn()
    {
        var userId = await SeedUserAsync(_factory);
        var gameId = await SeedGameAsync(_factory, price: 320_000m);
        using var client = CreateAuthedClient(_factory, userId);
        using var anonymous = _factory.CreateClient();

        var order = await CreateOrderAsync(client, gameId);
        var created = await CreateVnPayAsync(client, order.Id);
        var callbackParams = SignCallbackParams(
            created.PaymentId.ToString("N"), 320_000m, "00", "00", "14567890", TestHashSecret);

        using var firstReturn = await client.PostAsJsonAsync("/api/v1/payments/vnpay/return", callbackParams);
        Assert.Equal(HttpStatusCode.OK, firstReturn.StatusCode);
        var firstBody = await firstReturn.Content.ReadFromJsonAsync<VnPayConfirmResponse>();
        Assert.NotNull(firstBody);
        Assert.Equal(OrderStatus.Paid, firstBody!.OrderStatus);
        Assert.Equal(PaymentStatus.Succeeded, firstBody.PaymentStatus);
        Assert.True(firstBody.OwnershipGranted);
        Assert.False(firstBody.AlreadyProcessed);
        Assert.Equal("14567890", firstBody.TransactionNo);

        // Replay ReturnUrl a second time: must remain idempotent with zero duplicate library/notification rows.
        using var replayReturn = await client.PostAsJsonAsync("/api/v1/payments/vnpay/return", callbackParams);
        Assert.Equal(HttpStatusCode.OK, replayReturn.StatusCode);
        var replayBody = await replayReturn.Content.ReadFromJsonAsync<VnPayConfirmResponse>();
        Assert.NotNull(replayBody);
        Assert.True(replayBody!.AlreadyProcessed);
        Assert.True(replayBody.OwnershipGranted);
        Assert.Equal(OrderStatus.Paid, replayBody.OrderStatus);

        // Subsequent IPN call from VNPay server: must return RspCode = "02" (Order already confirmed).
        var ipnUrl = QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", callbackParams!);
        using var ipnResponse = await anonymous.GetAsync(ipnUrl);
        Assert.Equal(HttpStatusCode.OK, ipnResponse.StatusCode);
        using var ipnJson = JsonDocument.Parse(await ipnResponse.Content.ReadAsStringAsync());
        Assert.Equal("02", ipnJson.RootElement.GetProperty("RspCode").GetString());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.UserLibraries.CountAsync(row => row.UserId == userId && row.GameId == gameId));
        Assert.Equal(1, await db.Notifications.CountAsync(row => row.UserId == userId));
    }

    [Fact]
    public async Task Ipn_Success_SettlesOrder_AndSubsequentReturnUrlIsIdempotent()
    {
        var userId = await SeedUserAsync(_factory);
        var gameId = await SeedGameAsync(_factory, price: 180_000m);
        using var client = CreateAuthedClient(_factory, userId);
        using var anonymous = _factory.CreateClient();

        var order = await CreateOrderAsync(client, gameId);
        var created = await CreateVnPayAsync(client, order.Id);
        var callbackParams = SignCallbackParams(
            created.PaymentId.ToString("N"), 180_000m, "00", "00", "99887766", TestHashSecret);

        var ipnUrl = QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", callbackParams!);
        using var ipnResponse = await anonymous.GetAsync(ipnUrl);
        Assert.Equal(HttpStatusCode.OK, ipnResponse.StatusCode);
        using var ipnJson = JsonDocument.Parse(await ipnResponse.Content.ReadAsStringAsync());
        Assert.Equal("00", ipnJson.RootElement.GetProperty("RspCode").GetString());
        Assert.Equal("Confirm Success", ipnJson.RootElement.GetProperty("Message").GetString());

        using var returnResponse = await client.PostAsJsonAsync("/api/v1/payments/vnpay/return", callbackParams);
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);
        var returnBody = await returnResponse.Content.ReadFromJsonAsync<VnPayConfirmResponse>();
        Assert.NotNull(returnBody);
        Assert.True(returnBody!.AlreadyProcessed);
        Assert.True(returnBody.OwnershipGranted);
        Assert.Equal(OrderStatus.Paid, returnBody.OrderStatus);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.UserLibraries.CountAsync(row => row.UserId == userId && row.GameId == gameId));
    }

    [Fact]
    public async Task Ipn_SuccessOnSupersededAttempt_SettlesStillPendingOrderWithoutDroppingPayment()
    {
        var userId = await SeedUserAsync(_factory);
        var gameId = await SeedGameAsync(_factory, price: 210_000m);
        using var client = CreateAuthedClient(_factory, userId);
        using var anonymous = _factory.CreateClient();

        var order = await CreateOrderAsync(client, gameId);
        var attempt1 = await CreateVnPayAsync(client, order.Id);
        // Creating attempt #2 marks attempt #1 as Failed (superseded) while the Order stays Pending
        var attempt2 = await CreateVnPayAsync(client, order.Id);
        Assert.NotEqual(attempt1.PaymentId, attempt2.PaymentId);

        // Customer completes payment on attempt #1's VNPay tab -> IPN reports 00
        var attempt1Params = SignCallbackParams(
            attempt1.PaymentId.ToString("N"), 210_000m, "00", "00", "55667788", TestHashSecret);
        var ipnUrl = QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", attempt1Params!);
        using var ipnResponse = await anonymous.GetAsync(ipnUrl);
        Assert.Equal(HttpStatusCode.OK, ipnResponse.StatusCode);
        using var ipnJson = JsonDocument.Parse(await ipnResponse.Content.ReadAsStringAsync());
        Assert.Equal("00", ipnJson.RootElement.GetProperty("RspCode").GetString());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var savedOrder = await db.Orders.SingleAsync(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Paid, savedOrder.Status);
        Assert.Equal(1, await db.UserLibraries.CountAsync(row => row.UserId == userId && row.GameId == gameId));
    }

    [Fact]
    public async Task Callbacks_RejectInvalidSignature_AmountMismatch_UnknownTxn_AndWrongOwner()
    {
        var ownerId = await SeedUserAsync(_factory);
        var otherUserId = await SeedUserAsync(_factory);
        var gameId = await SeedGameAsync(_factory, price: 200_000m);
        using var owner = CreateAuthedClient(_factory, ownerId);
        using var other = CreateAuthedClient(_factory, otherUserId);
        using var anonymous = _factory.CreateClient();

        var order = await CreateOrderAsync(owner, gameId);
        var created = await CreateVnPayAsync(owner, order.Id);
        var txnRef = created.PaymentId.ToString("N");

        // 1. Invalid signature
        var badSig = SignCallbackParams(txnRef, 200_000m, "00", "00", "111", TestHashSecret);
        badSig["vnp_Amount"] = "100";
        using (var retBadSig = await owner.PostAsJsonAsync("/api/v1/payments/vnpay/return", badSig))
            Assert.Equal(HttpStatusCode.BadRequest, retBadSig.StatusCode);
        using (var ipnBadSig = await anonymous.GetAsync(QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", badSig!)))
        using (var json = JsonDocument.Parse(await ipnBadSig.Content.ReadAsStringAsync()))
            Assert.Equal("97", json.RootElement.GetProperty("RspCode").GetString());

        // 2. Valid signature but wrong amount
        var wrongAmount = SignCallbackParams(txnRef, 100_000m, "00", "00", "222", TestHashSecret);
        using (var retWrongAmt = await owner.PostAsJsonAsync("/api/v1/payments/vnpay/return", wrongAmount))
            Assert.Equal(HttpStatusCode.BadRequest, retWrongAmt.StatusCode);
        using (var ipnWrongAmt = await anonymous.GetAsync(QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", wrongAmount!)))
        using (var json = JsonDocument.Parse(await ipnWrongAmt.Content.ReadAsStringAsync()))
            Assert.Equal("04", json.RootElement.GetProperty("RspCode").GetString());

        // 3. Unknown txnRef
        var unknownTxn = SignCallbackParams(Guid.NewGuid().ToString("N"), 200_000m, "00", "00", "333", TestHashSecret);
        using (var retUnknown = await owner.PostAsJsonAsync("/api/v1/payments/vnpay/return", unknownTxn))
            Assert.Equal(HttpStatusCode.NotFound, retUnknown.StatusCode);
        using (var ipnUnknown = await anonymous.GetAsync(QueryHelpers.AddQueryString("/api/v1/payments/vnpay/ipn", unknownTxn!)))
        using (var json = JsonDocument.Parse(await ipnUnknown.Content.ReadAsStringAsync()))
            Assert.Equal("01", json.RootElement.GetProperty("RspCode").GetString());

        // 4. Another authenticated user trying to settle owner's ReturnUrl
        var validParams = SignCallbackParams(txnRef, 200_000m, "00", "00", "444", TestHashSecret);
        using (var retOtherUser = await other.PostAsJsonAsync("/api/v1/payments/vnpay/return", validParams))
            Assert.Equal(HttpStatusCode.NotFound, retOtherUser.StatusCode);

        // Order must still be Pending and no library entry granted.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var savedOrder = await db.Orders.AsNoTracking().SingleAsync(row => row.Id == order.Id);
        Assert.Equal(OrderStatus.Pending, savedOrder.Status);
        Assert.Equal(0, await db.UserLibraries.CountAsync(row => row.GameId == gameId));
    }

    [Fact]
    public async Task CancelledVnPayAttempt_MarksPaymentFailed_KeepsOrderPending_AndAllowsRetryToSucceed()
    {
        var userId = await SeedUserAsync(_factory);
        var gameId = await SeedGameAsync(_factory, price: 150_000m);
        using var client = CreateAuthedClient(_factory, userId);

        var order = await CreateOrderAsync(client, gameId);
        var attempt1 = await CreateVnPayAsync(client, order.Id);
        var cancelParams = SignCallbackParams(
            attempt1.PaymentId.ToString("N"), 150_000m, "24", "02", "555", TestHashSecret);

        using var cancelResp = await client.PostAsJsonAsync("/api/v1/payments/vnpay/return", cancelParams);
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var cancelBody = await cancelResp.Content.ReadFromJsonAsync<VnPayConfirmResponse>();
        Assert.NotNull(cancelBody);
        Assert.Equal(OrderStatus.Pending, cancelBody!.OrderStatus);
        Assert.Equal(PaymentStatus.Failed, cancelBody.PaymentStatus);
        Assert.False(cancelBody.OwnershipGranted);
        Assert.Equal("24", cancelBody.ResponseCode);

        // Retry with Attempt #2
        var attempt2 = await CreateVnPayAsync(client, order.Id);
        Assert.NotEqual(attempt1.PaymentId, attempt2.PaymentId);
        var successParams = SignCallbackParams(
            attempt2.PaymentId.ToString("N"), 150_000m, "00", "00", "666", TestHashSecret);

        using var successResp = await client.PostAsJsonAsync("/api/v1/payments/vnpay/return", successParams);
        Assert.Equal(HttpStatusCode.OK, successResp.StatusCode);
        var successBody = await successResp.Content.ReadFromJsonAsync<VnPayConfirmResponse>();
        Assert.NotNull(successBody);
        Assert.Equal(OrderStatus.Paid, successBody!.OrderStatus);
        Assert.Equal(PaymentStatus.Succeeded, successBody.PaymentStatus);
        Assert.True(successBody.OwnershipGranted);

        var fetchedOrder = await client.GetFromJsonAsync<OrderResponse>($"/api/v1/orders/{order.Id}");
        Assert.NotNull(fetchedOrder);
        Assert.Equal(OrderStatus.Paid, fetchedOrder!.Status);
        Assert.Equal(PaymentStatus.Succeeded, fetchedOrder.PaymentStatus);
        Assert.Equal(PaymentMethod.VnPay, fetchedOrder.PaymentMethod);
        Assert.True(fetchedOrder.OwnershipGranted);
    }

    [Fact]
    public async Task CreatePaymentUrl_WhenNotConfigured_ReturnsBadRequest()
    {
        using var unconfiguredFactory = new VnPayFactory(configureVnPay: false);
        var userId = await SeedUserAsync(unconfiguredFactory);
        var gameId = await SeedGameAsync(unconfiguredFactory, price: 100_000m);
        using var client = CreateAuthedClient(unconfiguredFactory, userId);

        var order = await CreateOrderAsync(client, gameId);
        using var response = await client.PostAsync($"/api/v1/orders/{order.Id}/vnpay-payment", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static VnPayOptions CreateOptions() => new()
    {
        TmnCode = TestTmnCode,
        HashSecret = TestHashSecret,
        BaseUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
        ReturnUrl = "http://localhost:4200/checkout/vnpay-return",
        Version = "2.1.0",
        Command = "pay",
        CurrCode = "VND",
        Locale = "vn",
        OrderType = "other",
        ExpireMinutes = 15,
    };

    private static Dictionary<string, string> SignCallbackParams(
        string txnRef,
        decimal amountVnd,
        string responseCode,
        string transactionStatus,
        string transactionNo,
        string hashSecret)
    {
        var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Amount"] = VnPayProtocol.ToVnPayAmount(amountVnd).ToString(CultureInfo.InvariantCulture),
            ["vnp_BankCode"] = "NCB",
            ["vnp_CardType"] = "ATM",
            ["vnp_OrderInfo"] = $"Thanh toan don hang {txnRef}",
            ["vnp_PayDate"] = "20261222003500",
            ["vnp_ResponseCode"] = responseCode,
            ["vnp_TmnCode"] = TestTmnCode,
            ["vnp_TransactionNo"] = transactionNo,
            ["vnp_TransactionStatus"] = transactionStatus,
            ["vnp_TxnRef"] = txnRef,
        };

        var signData = VnPayProtocol.BuildEncodedQueryString(sorted);
        var hash = VnPayProtocol.ComputeHmacSha512(hashSecret, signData);

        var result = new Dictionary<string, string>(sorted, StringComparer.Ordinal)
        {
            ["vnp_SecureHash"] = hash
        };
        return result;
    }

    private static async Task<OrderResponse> CreateOrderAsync(HttpClient client, Guid gameId)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/orders", new { gameId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    private static async Task<CreateVnPayPaymentResponse> CreateVnPayAsync(HttpClient client, Guid orderId)
    {
        using var response = await client.PostAsync($"/api/v1/orders/{orderId}/vnpay-payment", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreateVnPayPaymentResponse>())!;
    }

    private static HttpClient CreateAuthedClient(CustomWebApplicationFactory factory, Guid userId)
    {
        var client = factory.CreateClient();
        var token = IntegrationTestHelper.CreateTestJwtToken(userId: userId, email: $"{userId:N}@example.test", role: "User");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<Guid> SeedUserAsync(CustomWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var id = Guid.NewGuid();
        var user = new ApplicationUser
        {
            Id = id,
            UserName = $"vnpay_{id:N}",
            Email = $"vnpay_{id:N}@example.test",
            DisplayName = "VNPay Buyer",
            IsActive = true,
            EmailConfirmed = true,
        };
        var created = await userManager.CreateAsync(user, "ValidPass123!");
        Assert.True(created.Succeeded);
        await userManager.AddToRoleAsync(user, "User");
        return id;
    }

    private static async Task<Guid> SeedGameAsync(CustomWebApplicationFactory factory, decimal price)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.NewGuid();
        db.Games.Add(new Game
        {
            Id = id,
            Title = "VNPay Test Game",
            Slug = $"vnpay-test-{id:N}",
            Description = "Game for VNPay integration testing.",
            Price = price,
            DiscountPercent = 0,
            Currency = "VND",
            Status = GameStatus.Published,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private sealed class VnPayFactory(bool configureVnPay = true) : CustomWebApplicationFactory
    {
        protected override Dictionary<string, string?> GetTestSettings()
        {
            var settings = base.GetTestSettings();
            settings["VnPay:TmnCode"] = configureVnPay ? TestTmnCode : string.Empty;
            settings["VnPay:HashSecret"] = configureVnPay ? TestHashSecret : string.Empty;
            settings["VnPay:BaseUrl"] = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
            settings["VnPay:ReturnUrl"] = "http://localhost:4200/checkout/vnpay-return";
            settings["VnPay:ExpireMinutes"] = "15";
            return settings;
        }
    }
}


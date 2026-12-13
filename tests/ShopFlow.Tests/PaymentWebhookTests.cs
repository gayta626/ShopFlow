using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PayOS;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Exceptions;
using ShopFlow.Api.Repositories;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class PaymentWebhookTests
{
    private const string TestKey = "fixture-webhook-checksum-key";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ManualPaid_AlwaysRejected(bool hasPayment)
    {
        await using var fixture = new PurchaseTestData();
        await fixture.SeedAsync();
        var orderId = await fixture.CheckoutAsync();
        await using var db = fixture.Open();
        if (hasPayment)
        {
            db.Payments.Add(new Payment { OrderId = orderId, Amount = 200000,
                PaymentCode = Random.Shared.NextInt64(1, 8_000_000_000_000_000), Status = PaymentStatus.Pending });
            await db.SaveChangesAsync();
        }
        try
        {
            var service = PurchaseTestData.Orders(db);
            var request = new ShopFlow.Api.Dtos.Orders.UpdateOrderStatusRequest { Status = OrderStatus.Paid };
            var error = await Assert.ThrowsAsync<OrderRuleException>(() => service.UpdateStatusForAdminAsync(orderId, request));
            Assert.Equal("MANUAL_PAYMENT_NOT_ALLOWED", error.Code);
            var order = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId);
            Assert.Equal(OrderStatus.Pending, order.Status);
            Assert.Null(order.PaidAt);
        }
        finally { await db.Payments.Where(p => p.OrderId == orderId).ExecuteDeleteAsync(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessfulNotification_RespectsStoredState(bool alreadyCancelled)
    {
        await using var fixture = new PurchaseTestData();
        await fixture.SeedAsync();
        var orderId = await fixture.CheckoutAsync();
        await using var setup = fixture.Open();
        var order = await setup.Orders.SingleAsync(o => o.Id == orderId);
        var payment = new Payment
        {
            OrderId = orderId, Amount = order.TotalAmount, Status = PaymentStatus.Pending,
            PaymentCode = Random.Shared.NextInt64(1, 8_000_000_000_000_000),
            PaymentLinkId = Guid.NewGuid().ToString("N")
        };
        if (alreadyCancelled)
            await PurchaseTestData.Orders(setup).CancelForUserAsync(orderId, fixture.Users[0].Id);
        setup.Payments.Add(payment);
        await setup.SaveChangesAsync();
        try
        {
            var body = SignedBody(payment);
            if (alreadyCancelled)
            {
                await using var handler = fixture.Open();
                var error = await Assert.ThrowsAsync<OrderRuleException>(() => Service(handler).HandleWebhookAsync(body));
                Assert.Equal("PAYMENT_RECONCILIATION_REQUIRED", error.Code);
            }
            else
            {
                var gate = new PurchaseSaveGate(2);
                await using var first = fixture.Open(gate);
                await using var second = fixture.Open(gate);
                await Task.WhenAll(Service(first).HandleWebhookAsync(body), Service(second).HandleWebhookAsync(body));
                Assert.Equal(2, gate.Arrivals);
            }

            await using var verify = fixture.Open();
            var stored = await verify.Payments.Include(p => p.Order).SingleAsync(p => p.Id == payment.Id);
            Assert.Equal(alreadyCancelled ? OrderStatus.Cancelled : OrderStatus.Paid, stored.Order.Status);
            Assert.Equal(alreadyCancelled ? PaymentStatus.Pending : PaymentStatus.Paid, stored.Status);
            Assert.Equal(!alreadyCancelled, stored.PaidAt.HasValue);
            Assert.Equal(stored.PaidAt, stored.Order.PaidAt);
        }
        finally
        {
            await setup.Payments.Where(p => p.Id == payment.Id).ExecuteDeleteAsync();
        }
    }

    [Theory]
    [InlineData(null, 200)]
    [InlineData("INVALID_WEBHOOK", 400)]
    [InlineData("PAYMENT_NOT_FOUND", 404)]
    [InlineData("PAYMENT_DATA_MISMATCH", 409)]
    [InlineData("PAYMENT_RECONCILIATION_REQUIRED", 409)]
    public async Task AnonymousPost_ReturnsExpectedResultAndPreservesRejectedPayments(string? errorCode, int status)
    {
        var host = new PurchaseApiHost { UseFakePayOsCredentials = true };
        try
        {
            await host.InitializeAsync();
            await using var fixture = new PurchaseTestData();
            await fixture.SeedAsync();
            var orderId = await fixture.CheckoutAsync();
            await using var db = fixture.Open();
            var payment = new Payment
            {
                OrderId = orderId, Amount = await db.Orders.Where(o => o.Id == orderId).Select(o => o.TotalAmount).SingleAsync(),
                Status = PaymentStatus.Pending, PaymentCode = Random.Shared.NextInt64(1, 8_000_000_000_000_000),
                PaymentLinkId = Guid.NewGuid().ToString("N")
            };
            var cancelled = errorCode == "PAYMENT_RECONCILIATION_REQUIRED";
            if (cancelled)
                await PurchaseTestData.Orders(db).CancelForUserAsync(orderId, fixture.Users[0].Id);
            db.Payments.Add(payment);
            await db.SaveChangesAsync();
            try
            {

                var notification = new Payment
                {
                    PaymentCode = errorCode == "PAYMENT_NOT_FOUND" ? payment.PaymentCode + 1 : payment.PaymentCode,
                    PaymentLinkId = payment.PaymentLinkId,
                    Amount = errorCode == "PAYMENT_DATA_MISMATCH" ? payment.Amount - 1 : payment.Amount
                };
                var key = errorCode == "INVALID_WEBHOOK" ? "wrong-fixture-key" : "test-checksum-key";
                using var content = new StringContent(SignedBody(notification, key), Encoding.UTF8, "application/json");
                using var response = await host.Client.PostAsync("/api/webhooks/payos", content);
                Assert.Equal(status, (int)response.StatusCode);
                if (errorCode != null)
                {
                    using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    Assert.Equal(errorCode, problem.RootElement.GetProperty("code").GetString());
                }
                var stored = await db.Payments.AsNoTracking().Include(p => p.Order).SingleAsync(p => p.Id == payment.Id);
                Assert.Equal(errorCode == null ? PaymentStatus.Paid : PaymentStatus.Pending, stored.Status);
                Assert.Equal(cancelled ? OrderStatus.Cancelled :
                    errorCode == null ? OrderStatus.Paid : OrderStatus.Pending, stored.Order.Status);
                Assert.Equal(errorCode == null, stored.PaidAt.HasValue);
                Assert.Equal(stored.PaidAt, stored.Order.PaidAt);
            }
            finally { await db.Payments.Where(p => p.Id == payment.Id).ExecuteDeleteAsync(); }
        }
        finally { await host.DisposeAsync(); }
    }

    private static PaymentService Service(ShopFlowDbContext db) => new(new PaymentRepository(db),
        new PayOsService(new PayOSClient("test-client", "test-api", TestKey)));

    private static string SignedBody(Payment payment, string key = TestKey)
    {
        var data = new SortedDictionary<string, object>(StringComparer.Ordinal)
        {
            ["orderCode"] = payment.PaymentCode, ["amount"] = (int)payment.Amount,
            ["currency"] = "VND", ["paymentLinkId"] = payment.PaymentLinkId!, ["code"] = "00",
            ["desc"] = "success", ["description"] = "test", ["accountNumber"] = "0000",
            ["reference"] = "fixture", ["transactionDateTime"] = "2026-12-09 10:00:00"
        };
        var content = string.Join("&", data.Select(pair => $"{pair.Key}={pair.Value}"));
        var signature = Convert.ToHexStringLower(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(content)));
        return JsonSerializer.Serialize(new { code = "00", desc = "success", success = true, data, signature });
    }
}

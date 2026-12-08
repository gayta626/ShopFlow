using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopFlow.Api.Entities;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class PaymentReadHttpTests
{
    [Fact]
    public async Task GetPayment_EnforcesOwnershipAndReturnsLatestWithoutChangingState()
    {
        var host = new PurchaseApiHost { UseFakePayOsCredentials = true };
        try
        {
            await host.InitializeAsync();
            await using var data = new PurchaseTestData();
            await data.SeedAsync(customers: 2);
            var orderId = await data.CheckoutAsync();
            var path = $"/api/orders/{orderId}/payment";
            var owner = host.Token(data.Users[0].Id);

            using var anonymous = await host.Send(HttpMethod.Get, path);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            using var admin = await host.Send(HttpMethod.Get, path, host.Token(data.Users[0].Id, "Admin"));
            Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
            using var invalidUserId = await host.Send(HttpMethod.Get, path, host.Token(0));
            Assert.Equal(HttpStatusCode.Unauthorized, invalidUserId.StatusCode);
            using var noPayment = await host.Send(HttpMethod.Get, path, owner);
            Assert.Equal(HttpStatusCode.NotFound, noPayment.StatusCode);
            using var missingOrder = await host.Send(HttpMethod.Get, "/api/orders/2147483647/payment", owner);
            Assert.Equal(HttpStatusCode.NotFound, missingOrder.StatusCode);

            try
            {
                var createdAt = DateTimeOffset.UtcNow;
                var paymentCode = Random.Shared.NextInt64(1, 8_000_000_000_000_000);
                int latestId;
                await using (var db = data.Open())
                {
                    db.Payments.Add(new Payment
                    {
                        OrderId = orderId, PaymentCode = paymentCode, Amount = 200000m,
                        Status = PaymentStatus.Failed, CreatedAt = createdAt
                    });
                    await db.SaveChangesAsync();
                    var latest = new Payment
                    {
                        OrderId = orderId, PaymentCode = paymentCode + 1, Amount = 200000m,
                        Status = PaymentStatus.Pending, CreatedAt = createdAt,
                        PaymentLinkId = Guid.NewGuid().ToString("N"),
                        CheckoutUrl = "https://example.invalid/payment-test",
                        ExpiresAt = createdAt.AddMinutes(15)
                    };
                    db.Payments.Add(latest);
                    await db.SaveChangesAsync();
                    latestId = latest.Id;
                }

                using var other = await host.Send(HttpMethod.Get, path, host.Token(data.Users[1].Id));
                Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
                using var fetched = await host.Send(HttpMethod.Get, path, owner);
                Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
                var json = await fetched.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(orderId, json.GetProperty("orderId").GetInt32());
                Assert.Equal(paymentCode + 1, json.GetProperty("paymentCode").GetInt64());
                Assert.Equal(200000m, json.GetProperty("amount").GetDecimal());
                Assert.Equal("VND", json.GetProperty("currency").GetString());
                Assert.Equal("Pending", json.GetProperty("status").GetString());
                Assert.Equal("https://example.invalid/payment-test", json.GetProperty("checkoutUrl").GetString());
                Assert.Equal(createdAt.AddMinutes(15).ToUnixTimeSeconds(),
                    json.GetProperty("expiresAt").GetDateTimeOffset().ToUnixTimeSeconds());
                Assert.Equal(JsonValueKind.Null, json.GetProperty("paidAt").ValueKind);
                Assert.False(json.TryGetProperty("expireAt", out _));

                await using var verify = data.Open();
                Assert.Equal(OrderStatus.Pending, (await verify.Orders.SingleAsync(o => o.Id == orderId)).Status);
                Assert.Equal(PaymentStatus.Pending, (await verify.Payments.SingleAsync(p => p.Id == latestId)).Status);
                Assert.Equal(2, await verify.Payments.CountAsync(p => p.OrderId == orderId));
            }
            finally
            {
                await using var cleanup = data.Open();
                await cleanup.Payments.Where(p => p.OrderId == orderId).ExecuteDeleteAsync();
            }
        }
        finally { await host.DisposeAsync(); }
    }
}

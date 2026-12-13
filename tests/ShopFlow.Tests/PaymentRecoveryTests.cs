using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PayOS;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Exceptions;
using ShopFlow.Api.Repositories;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class PaymentRecoveryTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task RetryCreating_RecoversOnlyAnUnpaidPendingLink(int amountPaid)
    {
        await using var fixture = new PurchaseTestData();
        await fixture.SeedAsync();
        var orderId = await fixture.CheckoutAsync();
        await using var setup = fixture.Open();
        var payment = new Payment
        {
            OrderId = orderId, PaymentCode = Random.Shared.NextInt64(1, 8_000_000_000_000_000),
            Amount = await setup.Orders.Where(o => o.Id == orderId).Select(o => o.TotalAmount).SingleAsync(),
            Status = PaymentStatus.Creating
        };
        setup.Payments.Add(payment);
        await setup.SaveChangesAsync();
        try
        {
            var id = Guid.NewGuid().ToString("N");
            using var http = new HttpClient(new Lookup(payment, id, amountPaid));
            var provider = new PayOsService(new PayOSClient(new PayOSOptions
            {
                ClientId = "test", ApiKey = "test", ChecksumKey = "test", HttpClient = http
            }));
            Task<ShopFlow.Api.Dtos.Payments.PaymentResponse?> Retry(ShopFlowDbContext db) =>
                new PaymentService(new PaymentRepository(db), provider)
                    .CreateForOrderAsync(orderId, fixture.Users[0].Id, "", "");

            if (amountPaid == 0)
            {
                var gate = new PurchaseSaveGate(2);
                await using var first = fixture.Open(gate);
                await using var second = fixture.Open(gate);
                var results = await Task.WhenAll(Retry(first), Retry(second));
                Assert.All(results, r => Assert.Equal($"https://pay.payos.vn/web/{id}", r!.CheckoutUrl));
                Assert.Equal(2, gate.Arrivals);
            }
            else
            {
                var error = await Assert.ThrowsAsync<OrderRuleException>(() => Retry(setup));
                Assert.Equal("PAYMENT_RECONCILIATION_REQUIRED", error.Code);
            }
            var stored = await setup.Payments.AsNoTracking().SingleAsync(p => p.OrderId == orderId);
            Assert.Equal(payment.PaymentCode, stored.PaymentCode);
            Assert.Equal(amountPaid == 0 ? PaymentStatus.Pending : PaymentStatus.Creating, stored.Status);
            Assert.Equal(amountPaid == 0 ? id : null, stored.PaymentLinkId);
        }
        finally { await setup.Payments.Where(p => p.Id == payment.Id).ExecuteDeleteAsync(); }
    }

    private sealed class Lookup(Payment payment, string id, int amountPaid) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.EndsWith($"/payment-requests/{payment.PaymentCode}", request.RequestUri!.AbsolutePath);
            var data = new {
                    id, orderCode = payment.PaymentCode, amount = (int)payment.Amount, amountPaid,
                    amountRemaining = (int)payment.Amount - amountPaid, status = "PENDING",
                    createdAt = "2026-12-09T00:00:00Z", transactions = Array.Empty<object>()
            };
            var model = new PayOS.Models.V2.PaymentRequests.PaymentLink
            {
                Id = id, OrderCode = payment.PaymentCode, Amount = (long)payment.Amount,
                AmountPaid = amountPaid, AmountRemaining = (long)payment.Amount - amountPaid,
                Status = PayOS.Models.V2.PaymentRequests.PaymentLinkStatus.Pending,
                CreatedAt = data.createdAt, Transactions = []
            };
            var signature = new PayOSClient("test", "test", "test").Crypto.CreateSignatureFromObject(model, "test");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { code = "00", desc = "success", data, signature })
            });
        }
    }
}

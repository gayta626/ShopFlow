using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using PayOS;
using ShopFlow.Api.Dtos.Orders;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Exceptions;
using ShopFlow.Api.Repositories;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class PaymentCancellationTests
{
    [Theory]
    [InlineData(PaymentStatus.Pending, false)]
    [InlineData(PaymentStatus.Pending, true)]
    [InlineData(PaymentStatus.Paid, true)]
    [InlineData(PaymentStatus.Expired, false)]
    public async Task CancellationChecksStoredPayment(PaymentStatus status, bool admin)
    {
        await using var fixture = new PurchaseTestData();
        await fixture.SeedAsync();
        var id = await fixture.CheckoutAsync();
        await using var db = fixture.Open();
        var order = await db.Orders.SingleAsync(o => o.Id == id);
        if (status == PaymentStatus.Paid)
        {
            order.Status = OrderStatus.Paid;
            order.PaidAt = DateTimeOffset.UtcNow;
        }
        db.Payments.Add(new Payment { OrderId = id, Amount = order.TotalAmount, Status = status,
            PaymentCode = Random.Shared.NextInt64(1, 8_000_000_000_000_000), PaidAt = order.PaidAt });
        await db.SaveChangesAsync();
        try
        {
            var service = PurchaseTestData.Orders(db);
            var error = await Record.ExceptionAsync(() => admin
                ? service.UpdateStatusForAdminAsync(id, new UpdateOrderStatusRequest { Status = OrderStatus.Cancelled })
                : service.CancelForUserAsync(id, fixture.Users[0].Id));
            var allowed = status == PaymentStatus.Expired;
            if (allowed) Assert.Null(error);
            else Assert.Equal("PAYMENT_RECONCILIATION_REQUIRED", Assert.IsType<OrderRuleException>(error).Code);
            var stored = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == id);
            Assert.Equal(allowed ? OrderStatus.Cancelled : status == PaymentStatus.Paid ? OrderStatus.Paid : OrderStatus.Pending, stored.Status);
            Assert.Equal(allowed, stored.CancelledAt.HasValue);
            Assert.Equal(allowed ? 10L : 8L, await db.Products.Where(p => p.Id == fixture.Products[0].Id).Select(p => p.Stock).SingleAsync());
        }
        finally { await db.Payments.Where(p => p.OrderId == id).ExecuteDeleteAsync(); }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task CancelAndCreate_SerializeOnOrder(bool cancelFirst, bool admin)
    {
        await using var fixture = new PurchaseTestData();
        await fixture.SeedAsync();
        var id = await fixture.CheckoutAsync();
        var owner = fixture.Users[0].Id;
        var gate = new PauseBeforeSave();
        await using var first = fixture.Open(gate);
        await using var second = fixture.Open();
        await using var verify = fixture.Open();
        await second.Database.OpenConnectionAsync();
        var pid = ((NpgsqlConnection)second.Database.GetDbConnection()).ProcessID;
        var orders = PurchaseTestData.Orders(cancelFirst ? first : second);
        var provider = new UnavailableProvider();
        using var http = new HttpClient(provider);
        var pay = new PaymentService(new PaymentRepository(cancelFirst ? second : first),
            new PayOsService(new PayOSClient(new PayOSOptions
            { ClientId = "test", ApiKey = "test", ChecksumKey = "test", HttpClient = http, MaxRetries = 0 })));
        Task Cancel() => admin ? orders.UpdateStatusForAdminAsync(id, new UpdateOrderStatusRequest { Status = OrderStatus.Cancelled })
            : orders.CancelForUserAsync(id, owner);
        Task Create() => pay.CreateForOrderAsync(id, owner, "https://example.invalid/return", "https://example.invalid/cancel");
        try
        {
            var winner = Record.ExceptionAsync(cancelFirst ? Cancel : Create);
            await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            var loser = Record.ExceptionAsync(cancelFirst ? Create : Cancel);
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                while (!await verify.Database.SqlQuery<bool>(
                    $"SELECT cardinality(pg_blocking_pids({pid})) > 0 AS \"Value\"").SingleAsync(timeout.Token))
                    await Task.Delay(20, timeout.Token);
            }
            finally { gate.Release.TrySetResult(); }
            var results = await Task.WhenAll(winner, loser);
            if (cancelFirst) Assert.Null(results[0]);
            else Assert.IsAssignableFrom<PayOS.Exceptions.PayOSException>(results[0]);
            Assert.Equal(cancelFirst ? "INVALID_ORDER_STATUS" : "PAYMENT_RECONCILIATION_REQUIRED",
                Assert.IsType<OrderRuleException>(results[1]).Code);
            Assert.Equal(cancelFirst ? 0 : 1, provider.Calls);
            var payments = await verify.Payments.Where(p => p.OrderId == id).ToListAsync();
            if (cancelFirst) Assert.Empty(payments);
            else Assert.Equal(PaymentStatus.Creating, Assert.Single(payments).Status);
            Assert.Equal(cancelFirst ? OrderStatus.Cancelled : OrderStatus.Pending,
                (await verify.Orders.SingleAsync(o => o.Id == id)).Status);
            Assert.Equal(cancelFirst ? 10L : 8L,
                (await verify.Products.SingleAsync(p => p.Id == fixture.Products[0].Id)).Stock);
        }
        finally { await verify.Payments.Where(p => p.OrderId == id).ExecuteDeleteAsync(); }
    }

    private sealed class PauseBeforeSave : SaveChangesInterceptor
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            return result;
        }
    }

    private sealed class UnavailableProvider : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Calls++;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
        }
    }
}

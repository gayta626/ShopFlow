using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class ChatTimeoutHttpTests
{
    [Fact]
    public async Task StalledProviderConnection_Returns504_AndKeepsConsumedQuota()
    {
        // Proxy chỉ nhận CONNECT rồi giữ kết nối; không chuyển tiếp ra Internet.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        await using var host = new PurchaseApiHost { StalledProviderProxy = new Uri($"http://127.0.0.1:{port}") };
        await host.InitializeAsync();
        await using var data = new PurchaseTestData();
        await data.SeedAsync(quantity: 0);
        var userId = data.Users[0].Id;
        try
        {
            var elapsed = Stopwatch.StartNew();
            var pending = host.Send(HttpMethod.Post, "/api/chat", host.Token(userId), new { message = "hello" });
            using var connection = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10));
            using var reader = new StreamReader(connection.GetStream());
            var line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.StartsWith("CONNECT ", line);
            using var response = await pending;
            await ProblemContract.AssertAsync(response, 504, "AI_TIMEOUT", "/api/chat");
            Assert.InRange(elapsed.Elapsed.TotalSeconds, 18, 35);
            await using var db = data.Open();
            var quota = await db.ChatQuotas.SingleAsync(q => q.UserId == userId);
            Assert.Equal(1, quota.MinuteCount);
            Assert.Equal(1, quota.DailyCount);
            using var catalog = await host.Send(HttpMethod.Get, "/api/products");
            Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        }
        finally
        {
            await using var db = data.Open();
            await db.ChatQuotas.Where(q => q.UserId == userId).ExecuteDeleteAsync();
        }
    }
}

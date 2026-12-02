using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class AuthRateLimitHttpTests(PurchaseApiHost host) : IClassFixture<PurchaseApiHost>
{
    [Fact]
    public async Task LoginAndRegister_ShareTenPermits_WithoutLimitingOtherEndpoints()
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        // Host riêng để không tiêu lượt của các bài kiểm thử đăng nhập khác.
        for (var i = 0; i < 10; i++)
        {
            var path = i % 2 == 0 ? "/api/auth/login" : "/api/auth/register";
            using var response = await host.Send(HttpMethod.Post, path, body: new { });
            await ProblemContract.AssertAsync(response, 400, "VALIDATION_ERROR", path);
        }

        foreach (var path in new[] { "/api/auth/login", "/api/auth/register" })
        {
            using var rejected = await host.Send(HttpMethod.Post, path, body: new { });
            await ProblemContract.AssertAsync(rejected, 429, "RATE_LIMITED", path);
            var seconds = int.Parse(rejected.Headers.GetValues("Retry-After").Single());
            Assert.InRange(seconds, 1, 60);
        }

        using var profile = await host.Send(HttpMethod.Get, "/api/auth/me");
        await ProblemContract.AssertAsync(profile, 401, "UNAUTHORIZED", "/api/auth/me");
        using var catalog = await host.Send(HttpMethod.Get, "/api/products");
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);

        using var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectCallback = async (context, token) =>
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    socket.Bind(new IPEndPoint(IPAddress.Parse("127.0.0.2"), 0));
                    await socket.ConnectAsync(context.DnsEndPoint, token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch { socket.Dispose(); throw; }
            }
        };
        using var otherIp = new HttpClient(handler) { BaseAddress = host.Client.BaseAddress };
        using var independent = await otherIp.PostAsJsonAsync("/api/auth/login", new { });
        await ProblemContract.AssertAsync(independent, 400, "VALIDATION_ERROR", "/api/auth/login");

        // Chờ hết cửa sổ thật, không thay giới hạn production hoặc bỏ qua middleware.
        while (started.Elapsed < TimeSpan.FromSeconds(61))
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(20, 61 - started.Elapsed.TotalSeconds)));
        using var replenished = await host.Send(HttpMethod.Post, "/api/auth/login", body: new { });
        await ProblemContract.AssertAsync(replenished, 400, "VALIDATION_ERROR", "/api/auth/login");
    }
}

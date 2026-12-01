using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
[Trait("Category", "SpecContract")]
public class AcceptanceSpecGapTests(PurchaseApiHost host) : IClassFixture<PurchaseApiHost>
{
    [Theory]
    [InlineData(7)]
    [InlineData(129)]
    public async Task Register_PasswordOutsideEightTo128Characters_IsRejected(int length)
    {
        await using var data = new PurchaseTestData();
        var email = $"password-boundary-{Guid.NewGuid():N}@example.com";
        try
        {
            using var response = await host.Send(HttpMethod.Post, "/api/auth/register", body:
                new { email, password = new string('a', length), fullName = "Boundary fixture" });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await using var db = data.Open();
            Assert.False(await db.Users.AnyAsync(u => u.Email == email));
        }
        finally
        {
            await using var db = data.Open();
            data.Users.AddRange(await db.Users.Where(u => u.Email == email).ToListAsync());
        }
    }

    [Fact]
    public async Task UnauthorizedResponse_UsesProblemDetailsContract()
    {
        using var response = await host.Send(HttpMethod.Get, "/api/orders/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var field in new[] { "type", "title", "status", "detail", "instance", "code", "traceId" })
            Assert.True(json.TryGetProperty(field, out _), $"Missing ProblemDetails field: {field}");
    }

    [Fact]
    public async Task UnavailableChat_UsesProblemDetailsContract()
    {
        await using var data = new PurchaseTestData();
        await data.SeedAsync(quantity: 0);
        var userId = data.Users[0].Id;
        try
        {
            using var response = await host.Send(HttpMethod.Post, "/api/chat", host.Token(userId), new { message = "hello" });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("AI_UNAVAILABLE", json.GetProperty("code").GetString());
            Assert.True(json.TryGetProperty("traceId", out _));
        }
        finally
        {
            await using var db = data.Open();
            await db.ChatQuotas.Where(q => q.UserId == userId).ExecuteDeleteAsync();
        }
    }
}

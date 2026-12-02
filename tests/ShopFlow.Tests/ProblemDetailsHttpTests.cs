using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class ProblemDetailsHttpTests(PurchaseApiHost host) : IClassFixture<PurchaseApiHost>
{
    [Theory]
    [InlineData("missing")]
    [InlineData("invalid")]
    [InlineData("expired")]
    public async Task JwtFailure_KeepsChallengeHeaderAndProblemBody(string kind)
    {
        var token = kind == "missing" ? null : kind == "invalid" ? "invalid-token" : host.Token(1, expired: true);
        using var response = await host.Send(HttpMethod.Get, "/api/orders/me", token);
        await ProblemContract.AssertAsync(response, 401, "UNAUTHORIZED", "/api/orders/me");
        Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
    }

    [Fact]
    public async Task WrongRole_UsesForbiddenProblem()
    {
        using var response = await host.Send(HttpMethod.Get, "/api/admin/products", host.Token(1));
        await ProblemContract.AssertAsync(response, 403, "FORBIDDEN", "/api/admin/products");
    }

    [Theory]
    [InlineData("/api/no-such-route?private=do-not-echo", "/api/no-such-route")]
    [InlineData("/api/products/2147483647", "/api/products/2147483647")]
    public async Task MissingRouteOrResource_UsesProblemWithoutQueryString(string path, string instance)
    {
        using var response = await host.Send(HttpMethod.Get, path);
        await ProblemContract.AssertAsync(response, 404, "NOT_FOUND", instance);
        Assert.DoesNotContain("do-not-echo", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ModelValidation_ContainsFieldErrors()
    {
        using var response = await host.Send(HttpMethod.Post, "/api/auth/register", body:
            new { email = "invalid", password = "short", fullName = "A" });
        var json = await ProblemContract.AssertAsync(response, 400, "VALIDATION_ERROR", "/api/auth/register");
        foreach (var field in new[] { "Email", "Password", "FullName" })
            Assert.True(json.GetProperty("errors").GetProperty(field).GetArrayLength() > 0);
    }

    [Fact]
    public async Task InvalidJson_UsesValidationProblemWithoutEchoingInput()
    {
        using var content = new StringContent("{\"email\":\"private-marker\",\"password\":", Encoding.UTF8, "application/json");
        using var response = await host.Client.PostAsync("/api/auth/register", content);
        var json = await ProblemContract.AssertAsync(response, 400, "VALIDATION_ERROR", "/api/auth/register");
        Assert.True(json.GetProperty("errors").EnumerateObject().Any());
        Assert.DoesNotContain("private-marker", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(8)]
    [InlineData(128)]
    public async Task ValidPasswordBoundaries_AreAcceptedWithoutTrimming(int length)
    {
        await using var data = new PurchaseTestData();
        var email = $"valid-boundary-{Guid.NewGuid():N}@example.com";
        var password = " " + new string('a', length - 2) + " ";
        try
        {
            using var created = await host.Send(HttpMethod.Post, "/api/auth/register", body:
                new { email, password, fullName = "Boundary fixture" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            using var login = await host.Send(HttpMethod.Post, "/api/auth/login", body: new { email, password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            using var trimmed = await host.Send(HttpMethod.Post, "/api/auth/login", body: new { email, password = password.Trim() });
            await ProblemContract.AssertAsync(trimmed, 401, "INVALID_CREDENTIALS", "/api/auth/login");
        }
        finally
        {
            await using var db = data.Open();
            data.Users.AddRange(await db.Users.Where(u => u.Email == email).ToListAsync());
        }
    }
}

internal static class ProblemContract
{
    public static async Task<JsonElement> AssertAsync(HttpResponseMessage response, int status, string code, string instance)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("about:blank", json.GetProperty("type").GetString());
        Assert.Equal(status, json.GetProperty("status").GetInt32());
        Assert.Equal(code, json.GetProperty("code").GetString());
        Assert.Equal(instance, json.GetProperty("instance").GetString());
        foreach (var field in new[] { "title", "detail", "traceId" })
            Assert.False(string.IsNullOrWhiteSpace(json.GetProperty(field).GetString()));
        return json;
    }
}

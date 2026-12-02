using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopFlow.Api.Infrastructure;

namespace ShopFlow.Tests;

public class ApiExceptionHandlerTests
{
    [Theory]
    [InlineData(500, "INTERNAL_ERROR")]
    [InlineData(400, "VALIDATION_ERROR")]
    [InlineData(413, "PAYLOAD_TOO_LARGE")]
    public async Task Handler_PreservesSafeStatusAndDoesNotExposeException(int status, string code)
    {
        using var services = new ServiceCollection().AddOptions().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = "/api/test";
        context.Request.QueryString = new QueryString("?private=private-marker");
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var logger = new CapturingLogger();
        var handler = new ApiExceptionHandler(logger);
        const string privateMessage = "private-marker: SQL/password/provider payload";
        Exception failure = status == 500
            ? new InvalidOperationException(privateMessage)
            : new BadHttpRequestException(privateMessage, status);

        Assert.True(await handler.TryHandleAsync(context, failure, CancellationToken.None));
        Assert.Equal(status, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        body.Position = 0;
        var text = await new StreamReader(body).ReadToEndAsync();
        using var json = JsonDocument.Parse(text);
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("/api/test", json.RootElement.GetProperty("instance").GetString());
        var traceId = json.RootElement.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));
        Assert.Contains(traceId!, logger.Message);
        Assert.DoesNotContain("private-marker", text);
        Assert.DoesNotContain("private-marker", logger.Message);
        Assert.Null(logger.Exception);
    }

    private sealed class CapturingLogger : ILogger<ApiExceptionHandler>
    {
        public string Message { get; private set; } = "";
        public Exception? Exception { get; private set; }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Message = formatter(state, exception);
            Exception = exception;
        }
    }
}

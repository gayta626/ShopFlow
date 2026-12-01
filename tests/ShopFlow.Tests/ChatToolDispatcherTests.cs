using System.Text.Json;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

public class ChatToolDispatcherTests
{
    [Theory]
    [InlineData("CreateOrder", "{}")]
    [InlineData("ExecuteSql", "{\"sql\":\"SELECT * FROM Users\"}")]
    [InlineData("GetKeyboardDetails", "{\"productId\":0}")]
    [InlineData("GetKeyboardDetails", "{\"productId\":1,\"url\":\"https://example.com\"}")]
    [InlineData("GetStorePolicy", "{\"topic\":\"orders\"}")]
    [InlineData("SearchKeyboards", "{\"sql\":\"DELETE\"}")]
    [InlineData("SearchKeyboards", "{\"minPrice\":1,\"MinPrice\":2}")]
    public async Task RejectsToolsAndArgumentsOutsideAllowlistBeforeServices(string name, string json)
    {
        var dispatcher = new ChatToolDispatcher(null!,null!);
        await Assert.ThrowsAsync<ArgumentException>(()=>dispatcher.ExecuteAsync(name,JsonDocument.Parse(json).RootElement,default));
    }
}

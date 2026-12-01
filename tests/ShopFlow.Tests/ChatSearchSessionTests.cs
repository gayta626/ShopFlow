using System.Text.Json;
using ShopFlow.Api.Dtos.Chat;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

public class ChatSearchSessionTests
{
    [Theory]
    [InlineData("Chỉ lấy những mẫu không quá 1,5 triệu thôi.")]
    [InlineData("Trong số đó, chỉ chọn mẫu giá tối đa 1,5 triệu.")]
    [InlineData("chi lay nhung mau khong qua 1,5 trieu")]
    public void ModelCannotResetFiltersForExplicitRefinement(string message)
    {
        var session = new ChatSearchSession(new() { MinPrice=1000000, MaxPrice=2000000, Connectivity=Connectivity.Bluetooth });
        var next = session.Resolve(JsonDocument.Parse("""{"resetFilters":true,"maxPrice":1500000}""").RootElement,message);
        Assert.Equal(Connectivity.Bluetooth,next.Connectivity);
        Assert.Equal(1000000m,next.MinPrice);
        Assert.Equal(1500000m,next.MaxPrice);
    }

    private static SearchKeyboardsRequest Apply(ChatSearchSession session, string json)
    {
        var next = session.Resolve(JsonDocument.Parse(json).RootElement);
        session.Accept(next);
        return next;
    }

    [Fact]
    public void FollowUp_PreservesBluetoothAndLowerBoundAcrossRequests()
    {
        var initial = Apply(new(null), """{"resetFilters":true,"minPrice":1000000,"maxPrice":2000000}""");
        var bluetooth = Apply(new(initial), """{"resetFilters":false,"connectivity":2}""");
        var final = Apply(new(bluetooth), """{"resetFilters":false,"maxPrice":1500000}""");
        Assert.Equal(1000000m, final.MinPrice);
        Assert.Equal(1500000m, final.MaxPrice);
        Assert.Equal(Connectivity.Bluetooth, final.Connectivity);
    }

    [Fact]
    public void NewSearch_ResetsOldFiltersAndRemovesGenericKeyword()
    {
        var previous = new SearchKeyboardsRequest { MinPrice = 1000000, Connectivity = Connectivity.Bluetooth, Query = "Old SKU" };
        var next = Apply(new(previous), """{"resetFilters":true,"maxPrice":1000,"query":"bàn phím"}""");
        Assert.Null(next.Query);
        Assert.Null(next.MinPrice);
        Assert.Null(next.Connectivity);
        Assert.Equal(1000m, next.MaxPrice);
        Assert.Equal("Old SKU", previous.Query);
    }

    [Fact]
    public void CombinedConnectionsAndLayout_SurviveOmittedFields()
    {
        var next = Apply(new(new() { Connectivity = Connectivity.Wired | Connectivity.Bluetooth, Layout = "75%" }),
            """{"maxPrice":2000000,"connectivity":null}""");
        Assert.Equal((Connectivity)3, next.Connectivity);
        Assert.Equal("75%", next.Layout);
    }

    [Theory]
    [InlineData("{\"minPrice\":-1}")]
    [InlineData("{\"minPrice\":200,\"maxPrice\":100}")]
    [InlineData("{\"connectivity\":8}")]
    [InlineData("{\"categoryId\":0}")]
    [InlineData("{\"resetFilters\":\"yes\"}")]
    [InlineData("{\"sql\":\"delete\"}")]
    public void InvalidFilters_DoNotReplaceContext(string json)
    {
        var session = new ChatSearchSession(new() { MaxPrice = 1000 });
        Assert.Throws<ArgumentException>(() => Apply(session, json));
        Assert.Equal(1000m, session.Current!.MaxPrice);
    }

    [Fact]
    public void LaterSearch_ReplacesEvidenceRatherThanLeakingEarlierResults()
    {
        var evidence = new ChatToolEvidence();
        evidence.Capture("SearchKeyboards", new List<ChatProductResult> { new() { Product = new() { Id = 1 } } }, DateTimeOffset.UtcNow);
        evidence.Capture("SearchKeyboards", new List<ChatProductResult>(), DateTimeOffset.UtcNow);
        Assert.True(evidence.Searched);
        Assert.Empty(evidence.Products);
    }
}

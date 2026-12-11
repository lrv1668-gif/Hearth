using System.Net;
using Hearth.TestUtilities;

namespace Quote.Tests;

public sealed class QuoteFetcherTests
{
    private static QuoteFetcher MakeFetcher(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        var handler = new FakeHttpMessageHandler(json, status);
        var http = new HttpClient(handler);
        return new QuoteFetcher(http);
    }

    [Fact]
    public async Task FetchAsync_ValidResponse_ReturnsMappedQuoteItem()
    {
        var fetcher = MakeFetcher("""[{"q":"Carpe diem","a":"Horace"}]""");
        var result = await fetcher.FetchAsync();
        Assert.NotNull(result);
        Assert.Equal("Carpe diem", result.Q);
        Assert.Equal("Horace", result.A);
    }

    [Fact]
    public async Task FetchAsync_NoQuotes_ReturnsNull()
    {
        Assert.Null(await MakeFetcher("[]").FetchAsync());
    }

    // Thrown for the endpoint to log once and answer 502 (or fail-safe to serve the last copy)
    [Theory]
    [InlineData("not-json", HttpStatusCode.OK)]
    [InlineData("", HttpStatusCode.ServiceUnavailable)]
    public async Task FetchAsync_MalformedOrError_Throws(string json, HttpStatusCode status)
    {
        await Assert.ThrowsAnyAsync<Exception>(() => MakeFetcher(json, status).FetchAsync());
    }

    [Fact]
    public async Task FetchAsync_MultipleQuotes_ReturnsFirst()
    {
        var fetcher = MakeFetcher("""[{"q":"First","a":"Alice"},{"q":"Second","a":"Bob"}]""");
        var result = await fetcher.FetchAsync();
        Assert.NotNull(result);
        Assert.Equal("First", result.Q);
        Assert.Equal("Alice", result.A);
    }

    [Fact]
    public async Task FetchAsync_NetworkFailure_Throws()
    {
        var fetcher = new QuoteFetcher(new HttpClient(new ThrowingHttpMessageHandler()));

        await Assert.ThrowsAsync<HttpRequestException>(() => fetcher.FetchAsync());
    }
}

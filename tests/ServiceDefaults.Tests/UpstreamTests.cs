using System.Text.Json;
using Hearth.TestUtilities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Testing;

namespace ServiceDefaults.Tests;

public sealed class UpstreamTests
{
    private readonly FakeLogger _logger = new();

    private static void AssertBadGateway(IResult? error, string expected)
    {
        Assert.Equal(StatusCodes.Status502BadGateway, Assert.IsAssignableFrom<IStatusCodeHttpResult>(error).StatusCode);
        Assert.Equal($$"""{"error":"{{expected}}"}""", JsonSerializer.Serialize(Assert.IsAssignableFrom<IValueHttpResult>(error).Value));
    }

    [Fact]
    public async Task GetOr502Async_FetchSucceeds_ReturnsValue()
    {
        var (value, error) = await Upstream.GetOr502Async(() => Task.FromResult("fresh"), _logger, "things", "things fetch failed", default);

        Assert.Equal("fresh", value);
        Assert.Null(error);
        Assert.Equal(0, _logger.Collector.Count);
    }

    [Fact]
    public async Task GetOr502Async_FetchFails_Returns502AndLogsOnce()
    {
        using var http = new HttpClient(new ThrowingHttpMessageHandler());

        var (value, error) = await Upstream.GetOr502Async(
            () => http.GetStringAsync("https://upstream.test/"), _logger, "things", "things fetch failed", default);

        Assert.Null(value);
        AssertBadGateway(error, "things fetch failed");
        Assert.Equal(1, _logger.Collector.Count);
        Assert.Equal("Failed to fetch things", _logger.LatestRecord.Message);
    }

    [Fact]
    public async Task GetOr502Async_UpstreamTimesOut_Returns502()
    {
        using var http = new HttpClient(new ThrowingHttpMessageHandler { Timeout = true });

        var (_, error) = await Upstream.GetOr502Async(
            () => http.GetStringAsync("https://upstream.test/"), _logger, "things", "things fetch failed", CancellationToken.None);

        AssertBadGateway(error, "things fetch failed");
    }

    // HttpClient's own Timeout, not a simulated one: it throws a TaskCanceledException too
    [Fact]
    public async Task GetOr502Async_HttpClientTimeoutPasses_Returns502()
    {
        using var http = new HttpClient(new HangingHandler()) { Timeout = TimeSpan.FromMilliseconds(50) };

        var (_, error) = await Upstream.GetOr502Async(
            () => http.GetStringAsync("https://upstream.test/"), _logger, "things", "things fetch failed", CancellationToken.None);

        AssertBadGateway(error, "things fetch failed");
    }

    [Fact]
    public async Task GetOr502Async_RequestAborted_Throws()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        using var http = new HttpClient(new HangingHandler());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Upstream.GetOr502Async(
            () => http.GetStringAsync("https://upstream.test/", aborted.Token), _logger, "things", "things fetch failed", aborted.Token));
        Assert.Equal(0, _logger.Collector.Count);
    }

    /// <summary>An upstream that never answers.</summary>
    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }
    }
}

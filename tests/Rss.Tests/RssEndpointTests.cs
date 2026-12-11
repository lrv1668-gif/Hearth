using System.Net;
using System.Net.Http.Json;
using Hearth.TestUtilities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Rss.Records;
using ServiceDefaults;
using ZiggyCreatures.Caching.Fusion;

namespace Rss.Tests;

/// <summary>/rss/articles over a feed already in the cache, so nothing is fetched.</summary>
public sealed class RssEndpointTests : IDisposable
{
    private const string FeedUrl = "https://feeds.example.com/news";

    // Ordinal order of the raw pubDates ("Wed" > "Mon") is the reverse of time order
    private const string Feed = """
    <?xml version="1.0"?>
    <rss version="2.0"><channel><title>Example RSS</title>
      <item><title>Older</title><link>https://example.com/a</link><pubDate>Wed, 03 Jun 2026 08:00:00 GMT</pubDate></item>
      <item><title>Newest</title><link>https://example.com/b</link><pubDate>Mon, 08 Jun 2026 09:30:00 GMT</pubDate></item>
      <item><title>Middle</title><link>https://example.com/c</link><pubDate>Fri, 05 Jun 2026 12:00:00 GMT</pubDate></item>
    </channel></rss>
    """;

    private readonly TempDatabase _db = new();
    private readonly WebApplicationFactory<Program> _factory;

    public RssEndpointTests()
    {
        // A public address for the feed's host, so the SSRF check passes without DNS
        var validator = new FeedUrlValidator(_ => Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") }));
        _factory = HearthApp.Create<Program>("rss", _db,
            host => host.ConfigureTestServices(services => services.AddSingleton(validator)));

        var (title, articles) = RssFetcher.ParseFeed(FeedUrl, Feed);
        _factory.Services.GetRequiredService<IFusionCache>()
            .Set($"rss:{FeedUrl}", new Feed(title, articles.ToList()), TimeSpan.FromHours(1));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _db.Dispose();
    }

    [Fact]
    public async Task Articles_RssDates_NewestFirstByTime()
    {
        var groups = await _factory.CreateClient().GetFromJsonAsync<List<FeedGroup>>(
            $"/rss/articles?url={Uri.EscapeDataString(FeedUrl)}&count=2", HearthJson.SnakeCaseLower);

        var group = Assert.Single(groups!);
        Assert.Equal(["Newest", "Middle"], group.Articles.Select(a => a.Title));
    }
}

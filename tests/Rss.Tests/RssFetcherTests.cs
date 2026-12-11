using Hearth.TestUtilities;
using System.Net;

namespace Rss.Tests;

public sealed class RssFetcherTests
{
    private const string AtomFeed = """
    <?xml version="1.0" encoding="utf-8"?>
    <feed xmlns="http://www.w3.org/2005/Atom">
      <title>Example Atom</title>
      <entry>
        <title>First Post</title>
        <link rel="self" href="https://example.com/self"/>
        <link rel="alternate" href="https://example.com/1"/>
        <summary>Summary one</summary>
        <published>2026-06-01T10:00:00Z</published>
      </entry>
    </feed>
    """;

    private const string Rss2Feed = """
    <?xml version="1.0"?>
    <rss version="2.0">
      <channel>
        <title>Example RSS</title>
        <item>
          <title>Item One</title>
          <link>https://example.com/a</link>
          <description>Desc A</description>
          <pubDate>Mon, 01 Jun 2026 10:00:00 GMT</pubDate>
        </item>
      </channel>
    </rss>
    """;

    [Fact]
    public void ParseFeed_AtomFeed_ParsesTitleAndEntries()
    {
        var (feedTitle, articles) = RssFetcher.ParseFeed("https://example.com/feed", AtomFeed);

        Assert.Equal("Example Atom", feedTitle);
        var article = Assert.Single(articles);
        Assert.Equal("First Post", article.Title);
        // The self link must be skipped in favour of the alternate link.
        Assert.Equal("https://example.com/1", article.Link);
        Assert.Equal("Summary one", article.Description);
        Assert.Equal("2026-06-01T10:00:00.0000000+00:00", article.PublishedAt);
    }

    [Fact]
    public void ParseFeed_Rss2Feed_ParsesChannelAndItems()
    {
        var (feedTitle, articles) = RssFetcher.ParseFeed("https://example.com/feed", Rss2Feed);

        Assert.Equal("Example RSS", feedTitle);
        var article = Assert.Single(articles);
        Assert.Equal("Item One", article.Title);
        Assert.Equal("https://example.com/a", article.Link);
        Assert.Equal("Desc A", article.Description);
        // RFC 822 becomes ISO 8601 UTC, so the string sorts by time
        Assert.Equal("2026-06-01T10:00:00.0000000+00:00", article.PublishedAt);
    }

    [Theory]
    [InlineData("2026-06-01T12:00:00+02:00", "2026-06-01T10:00:00.0000000+00:00")]
    [InlineData("Mon, 01 Jun 2026 06:00:00 -0400", "2026-06-01T10:00:00.0000000+00:00")]
    [InlineData("Mon, 01 Jun 2026 06:00:00 EST", "2026-06-01T11:00:00.0000000+00:00")]
    [InlineData("Mon, 01 Jun 2026 03:00:00 PDT", "2026-06-01T10:00:00.0000000+00:00")]
    [InlineData("Mon, 01 Jun 2026 10:00:00 UT", "2026-06-01T10:00:00.0000000+00:00")]
    [InlineData("yesterday-ish", null)]
    [InlineData("", null)]
    public void ParseFeed_PublishedDates_NormalisedToUtcOrNull(string raw, string? expected)
    {
        var feed = $"""
        <?xml version="1.0"?>
        <rss version="2.0"><channel><title>Example RSS</title>
          <item><title>Item</title><link>https://example.com/a</link><pubDate>{raw}</pubDate></item>
        </channel></rss>
        """;

        var (_, articles) = RssFetcher.ParseFeed("https://example.com/feed", feed);

        Assert.Equal(expected, Assert.Single(articles).PublishedAt);
    }

    [Fact]
    public void ParseFeed_AtomEntryMissingOptionalFields_DefaultsToEmpty()
    {
        const string feed = """
        <?xml version="1.0" encoding="utf-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom">
          <title>Bare</title>
          <entry><title>Only Title</title></entry>
        </feed>
        """;

        var (_, articles) = RssFetcher.ParseFeed("https://example.com/feed", feed);

        var article = Assert.Single(articles);
        Assert.Equal("Only Title", article.Title);
        Assert.Equal("", article.Link);
        Assert.Null(article.Description);
        Assert.Null(article.PublishedAt);
    }

    [Fact]
    public void ParseFeed_AtomLinkWithJavascriptScheme_ReturnsEmptyLink()
    {
        const string feed = """
        <?xml version="1.0" encoding="utf-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom">
          <title>Example Atom</title>
          <entry>
            <title>Malicious Post</title>
            <link rel="alternate" href="javascript:alert(document.cookie)"/>
            <summary>Summary</summary>
          </entry>
        </feed>
        """;

        var (_, articles) = RssFetcher.ParseFeed("https://example.com/feed", feed);

        var article = Assert.Single(articles);
        Assert.Equal("", article.Link);
    }

    [Fact]
    public void ParseFeed_Rss2LinkWithJavascriptScheme_ReturnsEmptyLink()
    {
        const string feed = """
        <?xml version="1.0"?>
        <rss version="2.0">
          <channel>
            <title>Example RSS</title>
            <item>
              <title>Malicious Item</title>
              <link>javascript:alert(document.cookie)</link>
              <description>Desc</description>
            </item>
          </channel>
        </rss>
        """;

        var (_, articles) = RssFetcher.ParseFeed("https://example.com/feed", feed);

        var article = Assert.Single(articles);
        Assert.Equal("", article.Link);
    }

    [Fact]
    public void ParseFeed_MalformedXml_Throws()
    {
        Assert.ThrowsAny<Exception>(() => RssFetcher.ParseFeed("https://example.com/feed", "not-xml <broken"));
    }

    [Fact]
    public async Task FetchAsync_ConnectionRefused_Throws()
    {
        var fetcher = new RssFetcher();

        // Port 1 (tcpmux) on loopback: nothing listens there, so the connect fails
        // immediately (refused) instead of hanging on a timeout.
        await Assert.ThrowsAnyAsync<HttpRequestException>(
            () => fetcher.FetchAsync("https://example.com:1/feed", IPAddress.Loopback));
    }

    [Fact]
    public async Task FetchAsync_PinnedAddressServesFeed_ConnectsAndParsesResponse()
    {
        // Exercises the actual ConnectCallback/socket wiring end-to-end (not just ParseFeed):
        // the URL's host is a domain that doesn't resolve here, but FetchAsync must connect to
        // the pinned loopback address rather than the host, and still parse what comes back.
        using var server = new FeedServer(AtomFeed);

        var result = await new RssFetcher()
            .FetchAsync($"http://this-host-does-not-resolve.invalid:{server.Port}/feed", IPAddress.Loopback)
            .WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, server.Requests);
        Assert.Equal("Example Atom", result.FeedTitle);
        var article = Assert.Single(result.Articles);
        Assert.Equal("First Post", article.Title);
    }

    [Fact]
    public async Task FetchAsync_ResponseOverTheSizeLimit_Throws()
    {
        using var server = new FeedServer(new string('x', RssFetcher.MaxBytes + 1));

        await Assert.ThrowsAnyAsync<HttpRequestException>(
            () => new RssFetcher().FetchAsync($"http://feeds.invalid:{server.Port}/feed", IPAddress.Loopback)
                .WaitAsync(TimeSpan.FromSeconds(10)));
    }
}

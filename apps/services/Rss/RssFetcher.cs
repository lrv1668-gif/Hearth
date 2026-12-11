using System.Globalization;
using System.Net;
using System.Xml.Linq;
using Rss.Records;
using ServiceDefaults;

namespace Rss;

public sealed class RssFetcher
{
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

    // One slow feed shouldn't hold up the whole widget
    private static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(15);

    // A busy news feed is a few hundred KB; past this it isn't one (the ICS fetcher's limit, halved)
    internal const int MaxBytes = 5 * 1024 * 1024;

    /// <summary>
    /// Fetches and parses a feed, connecting to <paramref name="pinnedAddress"/> rather
    /// than re-resolving the URL's host. The address must come from
    /// <see cref="FeedUrlValidator.ResolvePinnedAddressAsync"/> for the same URL — using a
    /// pinned address closes the gap where the host's DNS answer could change between
    /// validation and fetch (see <see cref="PinnedHttpHandler"/>); redirects are not followed.
    /// Throws when the feed can't be fetched or parsed, so <see cref="RssFeeds"/>' fail-safe
    /// can keep serving the last good copy.
    /// </summary>
    public async Task<Feed> FetchAsync(string url, IPAddress pinnedAddress, CancellationToken ct = default)
    {
        using var handler = PinnedHttpHandler.Create(pinnedAddress);
        using var http = new HttpClient(handler) { Timeout = FetchTimeout, MaxResponseContentBufferSize = MaxBytes };

        var content = await http.GetStringAsync(new Uri(url), ct);
        var (title, articles) = ParseFeed(url, content);
        return new Feed(title, articles.ToList());
    }

    internal static (string FeedTitle, IEnumerable<ArticleItem> Articles) ParseFeed(string url, string xml)
    {
        var doc = XDocument.Parse(xml);

        // Atom feed
        var entries = doc.Descendants(Atom + "entry").ToList();
        if (entries.Count > 0)
        {
            var feedTitle = TitleSanitizer.ToPlainText(
                doc.Descendants(Atom + "title").FirstOrDefault()?.Value ?? url);
            var articles = entries.Select(e => new ArticleItem(
                TitleSanitizer.ToPlainText(e.Element(Atom + "title")?.Value),
                LinkSanitizer.ToSafeHref(e.Elements(Atom + "link")
                    .FirstOrDefault(l => l.Attribute("rel")?.Value != "self")
                    ?.Attribute("href")?.Value),
                e.Element(Atom + "summary")?.Value ?? e.Element(Atom + "content")?.Value,
                ToUtcIso(e.Element(Atom + "published")?.Value ?? e.Element(Atom + "updated")?.Value)));
            return (feedTitle, articles);
        }

        // RSS 2.0 fallback
        var channelTitle = TitleSanitizer.ToPlainText(
            doc.Descendants("channel").FirstOrDefault()?.Element("title")?.Value ?? url);
        var rssArticles = doc.Descendants("item").Select(item => new ArticleItem(
            TitleSanitizer.ToPlainText(item.Element("title")?.Value),
            LinkSanitizer.ToSafeHref(item.Element("link")?.Value),
            item.Element("description")?.Value,
            ToUtcIso(item.Element("pubDate")?.Value)));
        return (channelTitle, rssArticles);
    }

    /// <summary>
    /// A feed's date as ISO 8601 UTC, so /rss/articles' ordinal sort is a time sort (RFC 822's
    /// leading weekday or a local offset would not be); null when it doesn't parse.
    /// </summary>
    private static string? ToUtcIso(string? value) =>
        Headlines.ParseDate(value)?.ToString("o", CultureInfo.InvariantCulture);
}

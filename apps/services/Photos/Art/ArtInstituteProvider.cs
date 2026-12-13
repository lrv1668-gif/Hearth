using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Photos.Art;

/// <summary>
/// The Art Institute of Chicago's public API (no key; CC0 data). Searches public-domain works
/// with an image, and serves each through its IIIF image server. The institute asks callers to
/// name themselves in an <c>AIC-User-Agent</c> header.
/// </summary>
public sealed class ArtInstituteProvider(HttpClient http) : IArtProvider
{
    public const string Museum = "Art Institute of Chicago";
    private const string SearchUrl = "https://api.artic.edu/api/v1/artworks/search";
    public const string UserAgent = "Hearth (self-hosted home dashboard)";
    private const int PageSize = 100;
    // The search refuses an offset past 10,000 results
    private const int MaxPage = 10_000 / PageSize;

    public string Prefix => "aic";

    public async Task<IReadOnlyList<ArtWork>> SearchAsync(ArtCategory category, Random random, CancellationToken ct = default)
    {
        using var first = await PageAsync(category, 1, ct);
        var pages = Math.Min(MaxPage, first.RootElement.GetProperty("pagination").GetProperty("total_pages").GetInt32());
        var page = pages > 1 ? random.Next(1, pages + 1) : 1;
        if (page == 1) return Works(first);
        using var other = await PageAsync(category, page, ct);
        return Works(other);
    }

    public IReadOnlyList<Uri> ImageUrls(string key) => !Guid.TryParse(key, out _) ? [] :
    [
        // 1686 px wide is the largest size the institute serves to everyone; 843 when it's smaller
        new($"https://www.artic.edu/iiif/2/{key}/full/1686,/0/default.jpg"),
        new($"https://www.artic.edu/iiif/2/{key}/full/843,/0/default.jpg"),
    ];

    private async Task<JsonDocument> PageAsync(ArtCategory category, int page, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["query"] = new JsonObject
            {
                ["bool"] = new JsonObject
                {
                    ["must"] = new JsonArray(new JsonObject
                    {
                        ["multi_match"] = new JsonObject
                        {
                            ["query"] = category.AicTerms,
                            ["fields"] = new JsonArray("title", "subject_titles", "term_titles", "style_titles"),
                        },
                    }),
                    ["filter"] = new JsonArray(
                        new JsonObject { ["term"] = new JsonObject { ["is_public_domain"] = true } },
                        new JsonObject { ["exists"] = new JsonObject { ["field"] = "image_id" } },
                        new JsonObject
                        {
                            ["terms"] = new JsonObject
                            {
                                ["classification_titles.keyword"] = new JsonArray([.. category.AicClassifications.Select(c => JsonValue.Create(c))]),
                            },
                        }),
                },
            },
            ["fields"] = new JsonArray("id", "title", "artist_title", "artist_display", "date_display", "image_id", "thumbnail"),
            ["limit"] = PageSize,
            ["page"] = page,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, SearchUrl) { Content = JsonContent.Create(body) };
        request.Headers.Add("AIC-User-Agent", UserAgent);
        // Its firewall answers 403 to a request with no User-Agent, which HttpClient doesn't send
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    private static List<ArtWork> Works(JsonDocument doc)
    {
        var works = new List<ArtWork>();
        foreach (var item in doc.RootElement.GetProperty("data").EnumerateArray())
        {
            if (Text(item, "image_id") is not { } imageId || !Guid.TryParse(imageId, out _)) continue;
            if (!item.TryGetProperty("thumbnail", out var thumb) || thumb.ValueKind != JsonValueKind.Object) continue;
            if (Int(thumb, "width") is not { } width || Int(thumb, "height") is not { } height || width <= 0 || height <= 0) continue;

            var id = item.GetProperty("id").GetInt32();
            works.Add(new ArtWork(
                $"aic-{imageId.ToLowerInvariant()}",
                ArtText.ShortTitle(Text(item, "title")),
                Text(item, "artist_title") ?? ArtText.ArtistName(Text(item, "artist_display")),
                Text(item, "date_display"),
                Museum,
                string.Create(CultureInfo.InvariantCulture, $"https://www.artic.edu/artworks/{id}"),
                width,
                height));
        }
        return works;
    }

    private static string? Text(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s.Trim() : null;

    private static int? Int(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
}

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Photos.Art;

/// <summary>
/// The Cleveland Museum of Art's Open Access API (no key; CC0 works). Searches works with an
/// image within one object type, and serves each from its open-access CDN — the print-size
/// JPEG (about 3400 px), else the web size.
/// </summary>
public sealed partial class ClevelandProvider(HttpClient http) : IArtProvider
{
    public const string Museum = "Cleveland Museum of Art";
    private const string SearchUrl = "https://openaccess-api.clevelandart.org/api/artworks/";
    private const string Cdn = "https://openaccess-cdn.clevelandart.org";
    private const int PageSize = 100;

    public string Prefix => "cma";

    /// <summary>An accession number as the CDN's paths use it ("1967.19", "1942.1112.a-b") — dot-separated, no "..".</summary>
    public static bool IsAccession(string key) => Accession().IsMatch(key);

    public async Task<IReadOnlyList<ArtWork>> SearchAsync(ArtCategory category, Random random, CancellationToken ct = default)
    {
        using var first = await PageAsync(category, 0, ct);
        var total = first.RootElement.GetProperty("info").GetProperty("total").GetInt32();
        if (total <= PageSize) return Works(first);
        using var other = await PageAsync(category, random.Next(0, total - PageSize + 1), ct);
        return Works(other);
    }

    public IReadOnlyList<Uri> ImageUrls(string key) =>
        IsAccession(key) ? [new($"{Cdn}/{key}/{key}_print.jpg"), new($"{Cdn}/{key}/{key}_web.jpg")] : [];

    private async Task<JsonDocument> PageAsync(ArtCategory category, int skip, CancellationToken ct)
    {
        var url = string.Create(CultureInfo.InvariantCulture,
            $"{SearchUrl}?q={Uri.EscapeDataString(category.CmaQuery)}&type={Uri.EscapeDataString(category.CmaType)}&cc0=1&has_image=1&limit={PageSize}&skip={skip}");
        using var response = await http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    private static List<ArtWork> Works(JsonDocument doc)
    {
        var works = new List<ArtWork>();
        foreach (var item in doc.RootElement.GetProperty("data").EnumerateArray())
        {
            if (Text(item, "accession_number") is not { } accession || !IsAccession(accession)) continue;
            if (!item.TryGetProperty("images", out var images) || images.ValueKind != JsonValueKind.Object) continue;
            if ((Size(images, "print") ?? Size(images, "web")) is not { } size) continue;
            var (width, height) = size;

            string? artist = null;
            if (item.TryGetProperty("creators", out var creators) && creators.ValueKind == JsonValueKind.Array &&
                creators.GetArrayLength() > 0)
                artist = ArtText.ArtistName(Text(creators[0], "description"));

            works.Add(new ArtWork(
                $"cma-{accession}",
                ArtText.ShortTitle(Text(item, "title")),
                artist,
                Text(item, "creation_date"),
                Museum,
                Text(item, "url") ?? $"https://clevelandart.org/art/{accession}",
                width,
                height));
        }
        return works;
    }

    /// <summary>An image size's pixels — the API gives them as strings ("3400").</summary>
    private static (int Width, int Height)? Size(JsonElement images, string name)
    {
        if (!images.TryGetProperty(name, out var image) || image.ValueKind != JsonValueKind.Object) return null;
        return Number(image, "width") is { } w && Number(image, "height") is { } h && w > 0 && h > 0 ? (w, h) : null;
    }

    private static int? Number(JsonElement el, string name) =>
        !el.TryGetProperty(name, out var v) ? null
        : v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n
        : v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s
        : null;

    private static string? Text(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s.Trim() : null;

    [GeneratedRegex(@"^[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*$")]
    private static partial Regex Accession();
}

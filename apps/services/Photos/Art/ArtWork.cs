using System.Text.RegularExpressions;
using Photos.Records;

namespace Photos.Art;

/// <summary>
/// A public-domain work from a museum's open-access collection. <paramref name="Id"/> is the
/// provider's prefix and the museum's own image key ("aic-&lt;image id&gt;", "cma-&lt;accession
/// number&gt;"), so the image URL can be rebuilt from it alone (<see cref="IArtProvider.ImageUrls"/>).
/// </summary>
/// <param name="Width">The image's width in pixels, for keeping works that fit the panel's shape.</param>
public sealed record ArtWork(
    string  Id,
    string  Title,
    string? Artist,
    string? Date,
    string  Museum,
    string  Link,
    int     Width,
    int     Height)
{
    /// <summary>Where the Photos service serves the work's image, fetched from the museum on first ask.</summary>
    public string Url => $"/photos/art/{Id}.webp";

    public PhotoResponse ToPhoto() =>
        new(Id, Url, null, null, null, null, ArtPhotoSource.SourceKey, Title, Artist, Date, Museum, Link);
}

/// <summary>Credit-line text from the museums' fields.</summary>
public static partial class ArtText
{
    public const int MaxTitle = 60;

    /// <summary>
    /// <paramref name="title"/> short enough for the frame's credit line: whitespace collapsed,
    /// a series ("…, from the series …") and parentheticals (translations, alternative names)
    /// dropped, then cut at a word with an ellipsis past <see cref="MaxTitle"/> characters.
    /// </summary>
    public static string ShortTitle(string? title)
    {
        var text = Whitespace().Replace(title ?? "", " ").Trim();
        var series = text.IndexOf(", from the series", StringComparison.OrdinalIgnoreCase);
        if (series > 0) text = text[..series];
        var plain = Parenthetical().Replace(text, "").Trim();
        if (plain.Length > 0) text = Whitespace().Replace(plain, " ");
        if (text.Length <= MaxTitle) return text.Length > 0 ? text : "Untitled";
        var cut = text[..MaxTitle];
        var space = cut.LastIndexOf(' ');
        return (space > MaxTitle / 2 ? cut[..space] : cut).TrimEnd(',', ';', ':', ' ') + "…";
    }

    /// <summary>
    /// The artist's name alone: the first line, without the "(French, 1841–1901)" that follows
    /// it — null for none, or for an unknown maker ("Unknown artist").
    /// </summary>
    public static string? ArtistName(string? display)
    {
        var line = (display ?? "").Split('\n')[0];
        var paren = line.IndexOf(" (", StringComparison.Ordinal);
        if (paren > 0) line = line[..paren];
        line = line.Trim();
        return line.Length == 0 || line.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase) ? null : line;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\s*\([^)]*\)")]
    private static partial Regex Parenthetical();
}

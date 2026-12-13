namespace Photos.Art;

/// <summary>A museum's open-access API: searching it for a category, and where a work's image is.</summary>
public interface IArtProvider
{
    /// <summary>The id prefix of this museum's works ("aic").</summary>
    string Prefix { get; }

    /// <summary>
    /// Up to a page of public-domain works with an image for <paramref name="category"/>, from a
    /// random page of the results, so each day's batch differs. Throws when the museum can't be reached.
    /// </summary>
    Task<IReadOnlyList<ArtWork>> SearchAsync(ArtCategory category, Random random, CancellationToken ct = default);

    /// <summary>
    /// The image URLs for the work whose id (after the prefix) is <paramref name="key"/>, best first —
    /// the next is tried when one fails. Built from the key alone, on this museum's own host.
    /// </summary>
    IReadOnlyList<Uri> ImageUrls(string key);
}

namespace Photos.Art;

/// <summary>
/// One kind of art the household can pick for Ambient, and how each museum is asked for it:
/// the Art Institute of Chicago by words matched against titles and subject, term and style
/// tags within <paramref name="AicClassifications"/>, the Cleveland Museum of Art by a search
/// within one object type.
/// </summary>
public sealed record ArtCategory(
    string   Id,
    string   AicTerms,
    string[] AicClassifications,
    string   CmaQuery,
    string   CmaType);

/// <summary>
/// The art categories — the ids the frontend's constants/photos.ts ART_CATEGORIES lists. Each
/// gives a few hundred public-domain works across both museums, enough for a pass of each
/// shape once <see cref="ArtPhotoSource"/> keeps those that fit the panel.
/// </summary>
public static class ArtCategories
{
    private static readonly string[] Painting = ["painting"];

    public static readonly ArtCategory[] All =
    [
        new("landscapes",      "landscape landscapes countryside mountains river", Painting,            "landscape",     "Painting"),
        new("seascapes",       "seascape seascapes sea coast harbor marine boats beach", Painting,      "sea",           "Painting"),
        new("still-life",      "still life",                                       Painting,            "still life",    "Painting"),
        new("flowers",         "flowers floral bouquet garden",                    Painting,            "flowers",       "Painting"),
        new("portraits",       "portrait portraits",                               Painting,            "portrait",      "Painting"),
        new("impressionism",   "impressionism impressionist",                      Painting,            "impressionism", "Painting"),
        new("cityscapes",      "cityscape cityscapes city street urban",           Painting,            "city",          "Painting"),
        new("japanese-prints", "ukiyo-e landscape",                                ["woodblock print"], "ukiyo-e",       "Print"),
    ];

    public const string DefaultId = "landscapes";

    /// <summary>
    /// The categories named in <paramref name="query"/> (comma-separated ids, as the Photos
    /// service's <c>query</c> param carries them), unknown ids dropped — landscapes when none are left.
    /// </summary>
    public static IReadOnlyList<ArtCategory> Parse(string? query)
    {
        var ids = (query ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var picked = All.Where(c => ids.Contains(c.Id)).ToList();
        return picked.Count > 0 ? picked : [All.First(c => c.Id == DefaultId)];
    }
}

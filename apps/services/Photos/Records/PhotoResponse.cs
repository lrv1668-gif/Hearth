namespace Photos.Records;

/// <param name="Title">A museum artwork's title, shortened for the frame's credit line (art only).</param>
/// <param name="Artist">The artist's name, without nationality or dates (art only).</param>
/// <param name="Date">When the work was made, as the museum gives it ("c. 1895") (art only).</param>
/// <param name="Museum">The museum whose open-access collection it comes from (art only).</param>
/// <param name="SourceLink">The work's page on the museum's site (art only).</param>
public record PhotoResponse(
    string  Id,
    string  Url,
    string? ThumbUrl,
    string? Description,
    string? PhotographerName,
    string? UnsplashLink,
    string  Source,
    string? Title      = null,
    string? Artist     = null,
    string? Date       = null,
    string? Museum     = null,
    string? SourceLink = null
);

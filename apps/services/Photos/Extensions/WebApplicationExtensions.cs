using Photos.Art;
using ServiceDefaults;
namespace Photos.Extensions;

public record CaptionUpdate(string? Caption);

public static class WebApplicationExtensions
{
    private static readonly string[] KnownSources = ["unsplash", ArtPhotoSource.SourceKey, "local"];

    public static void InitializeWebAppForPhotos(this WebApplication app)
    {
        app.AddPhotoEndpoints();
        app.MapHearthHealth("photos");
    }

    private static void AddPhotoEndpoints(this WebApplication app)
    {
        app.MapGet("/photos/sources", (IServiceProvider sp) =>
        {
            var available = KnownSources
                .Where(k => sp.GetKeyedService<IPhotoSource>(k) is not null)
                .ToArray();
            return Results.Ok(available);
        });

        app.MapGet("/photos/random", async (
            string? source,
            string? orientation,
            string? query,
            string? exclude,
            IServiceProvider sp,
            CancellationToken ct) =>
        {
            var key = source ?? "unsplash";
            var provider = sp.GetKeyedService<IPhotoSource>(key);
            if (provider is null)
                return Results.BadRequest(new { error = $"unknown source: {key}" });

            var skip = exclude?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
            var ctx = new PhotoSourceContext(orientation ?? "portrait", query ?? "nature", skip);
            var photo = await provider.GetRandomAsync(ctx, ct);
            return photo is null ? Results.NotFound() : Results.Ok(photo);
        });

        app.MapPost("/photos/uploads", async (HttpRequest req, UploadStore uploads) =>
        {
            if (!req.HasFormContentType)
                return Results.BadRequest(new { error = "multipart/form-data required" });

            var form = await req.ReadFormAsync();
            if (form.Files.Count == 0)
                return Results.BadRequest(new { error = "no files provided" });

            var tasks = form.Files.Select(async file =>
            {
                if (file.Length == 0)
                    return new BatchFileResult(file.FileName, "error", "file is empty", null);

                if (file.Length > 25 * 1024 * 1024)
                    return new BatchFileResult(file.FileName, "error", "file exceeds 25 MB limit", null);

                var ext = Path.GetExtension(file.FileName);
                if (!uploads.IsAllowedExtension(ext))
                    return new BatchFileResult(file.FileName, "error", "only JPEG, PNG, and WebP are accepted", null);

                try
                {
                    var photo = await uploads.SaveAsync(file);
                    return photo is null
                        ? new BatchFileResult(file.FileName, "duplicate", null, null)
                        : new BatchFileResult(file.FileName, "ok", null, photo);
                }
                catch (InvalidDataException ex)
                {
                    return new BatchFileResult(file.FileName, "error", ex.Message, null);
                }
            });

            var results = await Task.WhenAll(tasks);
            return Results.Ok(results);
        });

        app.MapGet("/photos/uploads", (UploadStore uploads) =>
        {
            var list = uploads.List().Select(p => new { p.Id, p.Url, p.ThumbUrl, p.Caption });
            return Results.Ok(list);
        });

        app.MapPatch("/photos/uploads/{id}", (string id, CaptionUpdate update, UploadStore uploads) =>
            uploads.SetCaption(id, update.Caption) ? Results.NoContent() : Results.NotFound());

        app.MapDelete("/photos/uploads/{id}", (string id, UploadStore uploads, PhotoGroupStore groups) =>
        {
            if (!uploads.Delete(id)) return Results.NotFound();
            groups.RemovePhoto(id);
            return Results.NoContent();
        });

        app.MapGet("/photos/groups", (PhotoGroupStore groups) => Results.Ok(groups.List()));

        app.MapPost("/photos/groups", (PhotoGroupInput input, PhotoGroupStore groups) =>
        {
            var (group, error) = groups.Create(input);
            return group is null ? Results.BadRequest(new { error }) : Results.Ok(group);
        });

        app.MapPut("/photos/groups/{id}", (string id, PhotoGroupInput input, PhotoGroupStore groups) =>
        {
            var (found, group, error) = groups.Update(id, input);
            if (!found) return Results.NotFound();
            return group is null ? Results.BadRequest(new { error }) : Results.Ok(group);
        });

        app.MapDelete("/photos/groups/{id}", (string id, PhotoGroupStore groups) =>
            groups.Delete(id) ? Results.NoContent() : Results.NotFound());

        // A museum work's image (ArtWork.Url), fetched from the museum on first ask and kept
        app.MapGet("/photos/art/{filename}", async (string filename, ArtImageCache art, HttpContext ctx, CancellationToken ct) =>
        {
            if (!filename.EndsWith(".webp", StringComparison.Ordinal)) return Results.NotFound();
            var id = filename[..^".webp".Length];
            if (!art.IsValidId(id)) return Results.NotFound();

            var path = await art.GetPathAsync(id, ct);
            if (path is null) return Results.StatusCode(StatusCodes.Status502BadGateway);

            // A work's image never changes, so browsers and the renderer may keep it a week
            ctx.Response.Headers.CacheControl = "public, max-age=604800";
            return Results.File(path, "image/webp", enableRangeProcessing: true,
                entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{id}\""));
        });

        app.MapGet("/photos/files/{filename}", (string filename, UploadStore uploads, HttpContext ctx) =>
        {
            if (filename.Contains("..") || filename.Contains('/') || filename.Contains('\\'))
                return Results.BadRequest();

            var path = uploads.GetFilePath(filename);
            if (!File.Exists(path)) return Results.NotFound();

            var ext = Path.GetExtension(filename).ToLowerInvariant();
            var contentType = ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png"            => "image/png",
                ".webp"           => "image/webp",
                _                 => "application/octet-stream",
            };

            ctx.Response.Headers.CacheControl = "public, max-age=86400";

            return Results.File(
                path,
                contentType,
                enableRangeProcessing: true,
                lastModified: File.GetLastWriteTimeUtc(path),
                entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{Path.GetFileNameWithoutExtension(filename)}\""));
        });
    }
}

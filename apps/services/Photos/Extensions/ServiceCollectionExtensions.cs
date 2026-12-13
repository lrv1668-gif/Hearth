using Microsoft.AspNetCore.Http.Features;
using Photos.Art;
using ServiceDefaults;

namespace Photos.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddServicesForPhotos(this IServiceCollection services)
    {
        services.AddHearthCache();
        services.AddHearthHomeLocation();
        services.AddSingleton<UploadStore>();
        services.AddSingleton<PhotoGroupStore>();
        services.AddHttpClient<PhotoFetcher>(http => http.Timeout = TimeSpan.FromSeconds(10));

        services.AddKeyedSingleton<IPhotoSource, UnsplashPhotoSource>("unsplash");
        services.AddKeyedSingleton<IPhotoSource, LocalPhotoSource>("local");

        // Museum art: each museum's search client, and their images fetched once and kept on disk
        services.AddHttpClient<ArtInstituteProvider>(http => http.Timeout = TimeSpan.FromSeconds(10));
        services.AddHttpClient<ClevelandProvider>(http => http.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<IArtProvider>(sp => sp.GetRequiredService<ArtInstituteProvider>());
        services.AddSingleton<IArtProvider>(sp => sp.GetRequiredService<ClevelandProvider>());
        // A print-size JPEG is a few MB, so the download gets longer than the searches
        services.AddHttpClient(nameof(ArtImageCache), http => http.Timeout = TimeSpan.FromSeconds(60));
        // One instance: it holds the fetches in flight, so a second ask for an image waits on the first
        services.AddSingleton(sp => new ArtImageCache(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ArtImageCache)),
            sp.GetServices<IArtProvider>(),
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<ILogger<ArtImageCache>>()));
        services.AddKeyedSingleton<IPhotoSource, ArtPhotoSource>(ArtPhotoSource.SourceKey);

        services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 200L * 1024 * 1024);

        services.AddHearthWebDefaults();
        services.AddHealthChecks().AddRequiredConfig("UNSPLASH_ACCESS_KEY");
    }
}

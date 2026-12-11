using Microsoft.AspNetCore.Http.Features;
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

        services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 200L * 1024 * 1024);

        services.AddHearthWebDefaults();
        services.AddHealthChecks().AddRequiredConfig("UNSPLASH_ACCESS_KEY");
    }
}

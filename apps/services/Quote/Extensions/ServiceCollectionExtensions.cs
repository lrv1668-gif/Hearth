using Microsoft.Extensions.DependencyInjection.Extensions;
using ServiceDefaults;

namespace Quote.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddServicesForQuote(this IServiceCollection services)
    {
        services.AddHearthCache();
        services.AddHttpClient<QuoteFetcher>(http => http.Timeout = TimeSpan.FromSeconds(10));
        services.AddHearthHomeLocation();
        services.TryAddSingleton(TimeProvider.System);

        services.AddHearthWebDefaults();
    }
}

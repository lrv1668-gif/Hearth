using Data.Extensions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ServiceDefaults;

namespace Trains.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddServicesForTrains(this IServiceCollection services)
    {
        services.AddSqliteDatabase("trains", "trains.db");
        services.AddSqliteDistributedCache("trains");
        services.AddHearthCache();
        services.AddHttpClient<TrainsFetcher>(http => http.Timeout = TimeSpan.FromSeconds(10));
        services.TryAddSingleton(TimeProvider.System);

        services.AddHearthWebDefaults();
        services.AddHealthChecks().AddDatabase("trains").AddRequiredConfig("TRANSITLAND_API_KEY");
    }
}

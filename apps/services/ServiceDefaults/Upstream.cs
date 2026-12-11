using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ServiceDefaults;

public static class Upstream
{
    /// <summary>
    /// An endpoint's upstream read: runs <paramref name="fetch"/> (a fail-safe <c>GetOrSetAsync</c>,
    /// which throws only when the upstream failed with nothing cached) and turns its failure into a
    /// logged <c>502 { error }</c>. An <c>HttpClient</c> timeout is a failure too — it throws a
    /// <see cref="TaskCanceledException"/> while <paramref name="ct"/> is not cancelled — whereas
    /// the request itself being aborted still propagates.
    /// </summary>
    /// <param name="source">What was fetched, for the log: "Failed to fetch {source}".</param>
    /// <param name="error">The 502's <c>error</c>, e.g. "weather fetch failed".</param>
    public static async Task<(T? Value, IResult? Error)> GetOr502Async<T>(
        Func<Task<T>> fetch, ILogger logger, string source, string error, CancellationToken ct)
    {
        try
        {
            return (await fetch(), null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed to fetch {Source}", source);
            return (default, Results.Json(new { error }, statusCode: StatusCodes.Status502BadGateway));
        }
    }
}

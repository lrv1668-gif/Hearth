namespace Hearth.TestUtilities;

/// <summary>
/// Simulates a network-level failure (as opposed to an HTTP error status), or with
/// <see cref="Timeout"/> an <c>HttpClient.Timeout</c> running out.
/// </summary>
public sealed class ThrowingHttpMessageHandler : DelegatingHandler
{
    /// <summary>How many requests it failed (not those passed to the inner handler), for asserting what a cache saved.</summary>
    public int RequestCount { get; private set; }

    /// <summary>
    /// Fail as <c>HttpClient</c> does when its <c>Timeout</c> passes: a <see cref="TaskCanceledException"/>
    /// over a <see cref="TimeoutException"/>, while the caller's own token is not cancelled.
    /// </summary>
    public bool Timeout { get; init; }

    /// <summary>
    /// Only requests to these URL paths (or paths and queries) fail, and the rest go to
    /// <see cref="DelegatingHandler.InnerHandler"/> — for one upstream of several failing. Empty: every request fails.
    /// </summary>
    public HashSet<string> Paths { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        if (Paths.Count > 0 && !Paths.Contains(uri.PathAndQuery) && !Paths.Contains(uri.AbsolutePath))
            return base.SendAsync(request, cancellationToken);

        RequestCount++;
        if (Timeout)
            throw new TaskCanceledException("simulated HttpClient timeout", new TimeoutException());
        throw new HttpRequestException("simulated network failure");
    }
}

using System.Net;

namespace Hearth.TestUtilities;

public sealed class FakeHttpMessageHandler(string responseJson, HttpStatusCode status = HttpStatusCode.OK)
    : HttpMessageHandler
{
    /// <summary>Every request URL in order, for asserting what was called.</summary>
    public List<Uri> RequestUris { get; } = [];

    /// <summary>Each request's headers in order, copied as sent, for asserting how a key was passed.</summary>
    public List<Dictionary<string, string>> RequestHeaders { get; } = [];

    /// <summary>The URL of the most recent request.</summary>
    public Uri? LastRequestUri => RequestUris.LastOrDefault();

    /// <summary>How many requests reached the handler, for asserting what a cache saved.</summary>
    public int RequestCount => RequestUris.Count;

    /// <summary>The body later requests get; set it mid-test to simulate upstream changing.</summary>
    public string ResponseJson { get; set; } = responseJson;

    /// <summary>The status later requests get; set it mid-test to simulate an upstream failure.</summary>
    public HttpStatusCode Status { get; set; } = status;

    /// <summary>
    /// Per-endpoint answers, keyed by URL path (or path and query, which wins), for a service that
    /// calls several — a URL not listed gets <see cref="ResponseJson"/> and <see cref="Status"/>.
    /// </summary>
    public Dictionary<string, (HttpStatusCode Status, string Json)> ByPath { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestUris.Add(request.RequestUri!);
        RequestHeaders.Add(request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value)));
        var uri = request.RequestUri!;
        var (status, json) = ByPath.TryGetValue(uri.PathAndQuery, out var routed) || ByPath.TryGetValue(uri.AbsolutePath, out routed)
            ? routed
            : (Status, ResponseJson);
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };
        return Task.FromResult(response);
    }
}

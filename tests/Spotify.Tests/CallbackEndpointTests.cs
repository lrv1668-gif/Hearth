using System.Net;
using System.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Spotify.Tests;

/// <summary>GET /spotify/callback: where Spotify sends the household back after its consent page.</summary>
public sealed class CallbackEndpointTests() : SpotifyEndpointTests("{}")
{
    private HttpClient NoRedirects() => _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>The state /spotify/auth issued, read from its redirect to Spotify.</summary>
    private static async Task<string> IssueStateAsync(HttpClient client)
    {
        var auth = await client.GetAsync("/spotify/auth");
        Assert.Equal(HttpStatusCode.Redirect, auth.StatusCode);
        return HttpUtility.ParseQueryString(auth.Headers.Location!.Query)["state"]!;
    }

    [Fact]
    public async Task Callback_ConsentDeclined_RedirectsToConnectionsWithTheError()
    {
        var client = NoRedirects();
        var state = await IssueStateAsync(client);

        var response = await client.GetAsync($"/spotify/callback?error=access_denied&state={state}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/settings?section=connections&spotify_error=access_denied", response.Headers.Location!.ToString());
        Assert.Null(Store.Load());
    }

    [Fact]
    public async Task Callback_UnknownState_IsRejected()
    {
        var response = await NoRedirects().GetAsync("/spotify/callback?code=abc&state=never-issued");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Callback_NoState_IsRejected()
    {
        var response = await NoRedirects().GetAsync("/spotify/callback?error=access_denied");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("http://localhost", "http://localhost/settings?section=connections&spotify_error=access_denied")]
    [InlineData("https://hearth.local/", "https://hearth.local/settings?section=connections&spotify_error=access_denied")]
    [InlineData(null, "/settings?section=connections&spotify_error=access_denied")]
    public void ConnectionsErrorUrl_PointsAtConnectionsSettingsWithTheError(string? frontendUrl, string expected)
    {
        Assert.Equal(expected, Spotify.Extensions.WebApplicationExtensions.ConnectionsErrorUrl(frontendUrl, "access_denied"));
    }
}

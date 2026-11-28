using SpotifyAPI.Web;
using SpotifyAPI.Web.Http;

namespace Spotify;

public sealed class SpotifyClientService(
    SpotifyStore store, IConfiguration config, IHttpClientFactory? httpClients = null, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    /// <summary>The named <see cref="HttpClient"/> Spotify API calls go through.</summary>
    public const string HttpClientName = "spotify";

    private readonly string _clientId     = config["SPOTIFY_CLIENT_ID"]!;
    private readonly string _clientSecret = config["SPOTIFY_CLIENT_SECRET"]!;

    public SpotifyClient? TryGetClient()
    {
        var token = store.Load();
        if (token is null) return null;

        // Use actual remaining seconds; negative value ensures IsExpired = true for stale tokens
        var secondsRemaining = (int)(token.ExpiresAt - UtcNow).TotalSeconds;

        var initialResponse = new AuthorizationCodeTokenResponse
        {
            AccessToken  = token.AccessToken,
            RefreshToken = token.RefreshToken,
            ExpiresIn    = secondsRemaining,
            TokenType    = "Bearer",
        };

        var authenticator = new AuthorizationCodeAuthenticator(_clientId, _clientSecret, initialResponse);

        authenticator.TokenRefreshed += (_, refreshed) =>
            store.Save(
                refreshed.AccessToken,
                refreshed.RefreshToken ?? token.RefreshToken,
                UtcNow.AddSeconds(refreshed.ExpiresIn),
                refreshed.Scope ?? token.Scope);

        var clientConfig = SpotifyClientConfig
            .CreateDefault()
            .WithAuthenticator(authenticator);
        // A pooled handler, rather than the library's own HttpClient per client built every poll
        if (httpClients is not null)
            clientConfig = clientConfig.WithHTTPClient(new NetHttpClient(httpClients.CreateClient(HttpClientName)));

        return new SpotifyClient(clientConfig);
    }

    public async Task SaveTokensFromCode(string code, string redirectUri)
    {
        var response = await new OAuthClient().RequestToken(
            new AuthorizationCodeTokenRequest(_clientId, _clientSecret, code, new Uri(redirectUri)));

        store.Save(
            response.AccessToken,
            response.RefreshToken,
            UtcNow.AddSeconds(response.ExpiresIn),
            response.Scope);
    }
}

using Calendar.Providers.Google;
using Hearth.TestUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Calendar.Tests;

public sealed class GoogleAuthServiceTests
{
    private const string ClientId = "test-client-id";
    private const string ClientSecret = "test-client-secret";
    private const string RedirectUri = "https://example.com/calendar/google/callback";

    private static GoogleAuthService MakeService(TempDatabase db, FakeTimeProvider time)
    {
        var store = new CalendarStore(db.Db, TestDataProtection.Provider);
        db.Migrate<CalendarStore>();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GOOGLE_CLIENT_ID"] = ClientId,
                ["GOOGLE_CLIENT_SECRET"] = ClientSecret,
                ["GOOGLE_REDIRECT_URI"] = RedirectUri,
            })
            .Build();

        return new GoogleAuthService(store, config, time);
    }

    /// <summary>The state an auth URL carries.</summary>
    private static string StateOf(string url) =>
        System.Web.HttpUtility.ParseQueryString(new Uri(url).Query)["state"]!;

    [Fact]
    public void GenerateAuthUrl_IssuesAStateTheCallbackAcceptsAndPromptsConsent()
    {
        using var db = new TempDatabase();
        var authService = MakeService(db, new FakeTimeProvider(DateTimeOffset.UtcNow));

        var url = authService.GenerateAuthUrl();

        Assert.Contains("prompt=consent", url);
        Assert.True(authService.ValidateAndConsumeState(StateOf(url)));
    }

    [Fact]
    public void GenerateAuthUrl_EachCallIssuesANewState()
    {
        using var db = new TempDatabase();
        var authService = MakeService(db, new FakeTimeProvider(DateTimeOffset.UtcNow));

        Assert.NotEqual(StateOf(authService.GenerateAuthUrl()), StateOf(authService.GenerateAuthUrl()));
    }

    [Theory]
    [InlineData("http://localhost", "http://localhost/settings?section=connections&calendar_error=invalid_client")]
    [InlineData("https://hearth.local/", "https://hearth.local/settings?section=connections&calendar_error=invalid_client")]
    [InlineData(null, "/settings?section=connections&calendar_error=invalid_client")]
    public void ConnectionsErrorUrl_PointsAtConnectionsSettingsWithTheError(string? frontendUrl, string expected)
    {
        Assert.Equal(expected, GoogleAuthService.ConnectionsErrorUrl(frontendUrl, "invalid_client"));
    }

    [Fact]
    public void ConnectionsErrorUrl_EscapesTheError()
    {
        Assert.EndsWith("calendar_error=a%20b%26c", GoogleAuthService.ConnectionsErrorUrl("", "a b&c"));
    }

    [Fact]
    public void GenerateAuthUrl_IncludesConfiguredClientIdAndRedirectUri()
    {
        using var db = new TempDatabase();
        var authService = MakeService(db, new FakeTimeProvider(DateTimeOffset.UtcNow));

        var url = authService.GenerateAuthUrl();

        Assert.Contains($"client_id={ClientId}", url);
        Assert.Contains(Uri.EscapeDataString(RedirectUri), url);
    }

    [Fact]
    public void ValidateAndConsumeState_UnknownState_ReturnsFalse()
    {
        using var db = new TempDatabase();
        var authService = MakeService(db, new FakeTimeProvider(DateTimeOffset.UtcNow));

        Assert.False(authService.ValidateAndConsumeState("never-issued"));
    }

    [Fact]
    public void ValidateAndConsumeState_SameStateTwice_SecondCallReturnsFalse()
    {
        using var db = new TempDatabase();
        var authService = MakeService(db, new FakeTimeProvider(DateTimeOffset.UtcNow));
        var state = StateOf(authService.GenerateAuthUrl());

        Assert.True(authService.ValidateAndConsumeState(state));
        Assert.False(authService.ValidateAndConsumeState(state));
    }

    [Fact]
    public void ValidateAndConsumeState_ExactlyAtTenMinuteBoundary_ReturnsTrue()
    {
        using var db = new TempDatabase();
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var authService = MakeService(db, time);
        var state = StateOf(authService.GenerateAuthUrl());

        time.Advance(TimeSpan.FromMinutes(10));

        Assert.True(authService.ValidateAndConsumeState(state));
    }

    [Fact]
    public void ValidateAndConsumeState_OneTickPastTenMinutes_ReturnsFalse()
    {
        using var db = new TempDatabase();
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var authService = MakeService(db, time);
        var state = StateOf(authService.GenerateAuthUrl());

        time.Advance(TimeSpan.FromMinutes(10) + TimeSpan.FromTicks(1));

        Assert.False(authService.ValidateAndConsumeState(state));
    }

    [Fact]
    public void ValidateAndConsumeState_EmptyStringState_ReturnsFalse()
    {
        using var db = new TempDatabase();
        var authService = MakeService(db, new FakeTimeProvider(DateTimeOffset.UtcNow));

        Assert.False(authService.ValidateAndConsumeState(""));
    }
}

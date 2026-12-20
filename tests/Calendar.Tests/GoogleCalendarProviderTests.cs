using Calendar.Providers.Google;
using Calendar.Records;
using Hearth.TestUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ZiggyCreatures.Caching.Fusion;

namespace Calendar.Tests;

public sealed class GoogleCalendarProviderTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 12, 0, 0, TimeSpan.Zero);

    // The window /calendar/items asks for: yesterday at UTC midnight to 60 days ahead
    private static readonly DateTimeOffset From = new(2026, 7, 19, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = From.AddDays(61);

    private static readonly List<CalendarItem> Items =
    [
        new(Kind: "event", Id: "evt-1", Title: "Standup", Description: null, Location: null,
            Start: "2026-07-20T09:00:00+00:00", End: "2026-07-20T09:30:00+00:00", IsAllDay: false,
            CalendarName: null, Provider: "google", IsCompleted: null, TaskListId: null, HtmlLink: null),
    ];

    private readonly TempDatabase _db = new();
    private readonly FakeTimeProvider _clock = new(Now);
    private readonly FusionCache _cache = new(new FusionCacheOptions());
    private readonly CalendarStore _store;
    private readonly GoogleCalendarProvider _provider;

    public GoogleCalendarProviderTests()
    {
        _store = new CalendarStore(_db.Db, TestDataProtection.Provider);
        _db.Migrate<CalendarStore>();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GOOGLE_CLIENT_ID"] = "test-client-id",
                ["GOOGLE_CLIENT_SECRET"] = "test-client-secret",
                ["GOOGLE_REDIRECT_URI"] = "https://example.com/calendar/google/callback",
            })
            .Build();

        var authService = new GoogleAuthService(_store, config, _clock);
        _provider = new GoogleCalendarProvider(_store, authService, _cache, _clock, NullLogger<GoogleCalendarProvider>.Instance);
    }

    public void Dispose()
    {
        _cache.Dispose();
        _db.Dispose();
    }

    /// <summary>Caches the sample items as the last good copy, with fail-safe on so an expired copy is kept.</summary>
    private void CacheItems() =>
        _cache.Set(GoogleCalendarProvider.CacheKey, Items, new FusionCacheEntryOptions
        {
            Duration = TimeSpan.FromMinutes(5),
            IsFailSafeEnabled = true,
            FailSafeMaxDuration = TimeSpan.FromDays(1),
        });

    // --- NeedsTokenRefresh boundary ---

    [Theory]
    [InlineData(-3600, true)]  // well past expiry
    [InlineData(30, true)]     // exactly at the 30 s margin
    [InlineData(30.0000001, false)]
    [InlineData(3600, false)]  // well before expiry
    public void NeedsTokenRefresh_SecondsToExpiry_RefreshesWithinThirtySeconds(double seconds, bool expected)
    {
        Assert.Equal(expected, GoogleCalendarProvider.NeedsTokenRefresh(Now.AddTicks((long)(seconds * TimeSpan.TicksPerSecond)), Now));
    }

    // --- GetItemsAsync cache/token paths (no network) ---
    // No token is saved, so any fetch from Google fails.

    [Fact]
    public async Task GetItemsAsync_CachedItems_ServedWithoutFetching()
    {
        CacheItems();

        var item = Assert.Single(await _provider.GetItemsAsync(From, To));

        Assert.Equal("evt-1", item.Id);
    }

    [Fact]
    public async Task GetItemsAsync_RefreshFails_ServesTheLastGoodCopy()
    {
        CacheItems();
        await _provider.RefreshAsync();

        // The fetch throws (no token), so fail-safe keeps the old items rather than blanking the calendar
        var item = Assert.Single(await _provider.GetItemsAsync(From, To));

        Assert.Equal("evt-1", item.Id);
    }

    [Fact]
    public async Task GetItemsAsync_NothingCachedAndFetchFails_ReturnsEmptyList()
    {
        Assert.Empty(await _provider.GetItemsAsync(From, To));
    }

    // --- IsAuthenticated / Disconnect ---

    [Fact]
    public void IsAuthenticated_FollowsTheStoredToken()
    {
        Assert.False(_provider.IsAuthenticated);

        _store.SaveToken("google", "access", "refresh", Now.AddHours(1));

        Assert.True(_provider.IsAuthenticated);
    }

    [Fact]
    public void IsAuthenticated_TokenRowThatWontDecrypt_IsFalse()
    {
        // What a lost Data Protection key leaves behind: the row is there but unreadable
        _db.Db.NonQuery("""
            INSERT INTO calendar_tokens (provider, access_token, refresh_token, expires_at)
            VALUES ('google', 'not-protected', 'not-protected', '2026-07-20T13:00:00.0000000+00:00')
            """);

        Assert.False(_provider.IsAuthenticated);
    }

    [Fact]
    public async Task Disconnect_ClearsTokenAndCachedItems()
    {
        _store.SaveToken("google", "access", "refresh", Now.AddHours(1));
        CacheItems();

        _provider.Disconnect();

        Assert.False(_store.HasToken("google"));
        Assert.Empty(await _provider.GetItemsAsync(From, To));
    }
}

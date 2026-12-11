using System.Net.Http.Json;
using Calendar.Providers.Ics;
using Calendar.Records;
using Hearth.TestUtilities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ServiceDefaults;
using static Calendar.Tests.IcsSamples;

namespace Calendar.Tests;

/// <summary>/calendar/items gives each item the household-local days it occurs on.</summary>
public sealed class CalendarDaysEndpointTests : IDisposable
{
    private readonly TempDatabase _db = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public CalendarDaysEndpointTests()
    {
        var source = new FakeIcsSource(Feed(
            Event("trip", """
                DTSTART;VALUE=DATE:20261211
                DTEND;VALUE=DATE:20261214
                SUMMARY:Cabin trip
                """) + "\n" + Event("party", """
                DTSTART:20261213T060000Z
                DTEND:20261213T080000Z
                SUMMARY:Late party
                """)));

        _factory = HearthApp.Create<Program>("calendar", _db, host =>
        {
            // The household is in Denver, where the party runs 23:00 on the 12th to 01:00 on the 13th
            host.UseSetting("TZ", "America/Denver");
            host.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataProtectionProvider>(TestDataProtection.Provider);
                services.AddSingleton<IIcsSource>(source);
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)));
            });
        });
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _factory.Dispose();
        _db.Dispose();
    }

    [Fact]
    public async Task GetItems_MultiDayAndOvernightEvents_ListTheirHouseholdDays()
    {
        var added = await _client.PostAsJsonAsync("/calendar/ics/feeds", new { name = "Family", url = "webcal://p01-caldav.icloud.com/published/2/secret-token" });
        added.EnsureSuccessStatusCode();

        var items = await _client.GetFromJsonAsync<List<CalendarItem>>("/calendar/items", HearthJson.SnakeCaseLower);

        Assert.Equal(["2026-12-11", "2026-12-12", "2026-12-13"], items!.Single(i => i.Title == "Cabin trip").Days);
        Assert.Equal(["2026-12-12", "2026-12-13"], items!.Single(i => i.Title == "Late party").Days);
    }
}

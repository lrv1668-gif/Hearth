using System.Text.Json;
using Hearth.TestUtilities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Trains.Tests;

/// <summary>The boards against a stubbed Transitland where one stop hangs past the client's timeout.</summary>
public sealed class TrainsEndpointTests : IDisposable
{
    private readonly TempDatabase _db = new();
    private readonly ThrowingHttpMessageHandler _transitland = new()
    {
        Timeout = true,
        Paths = { "/api/v2/rest/stops/slow/departures" },
        InnerHandler = new FakeHttpMessageHandler("""{"stops": [{"stop_name": "Union Station", "departures": []}]}"""),
    };
    private readonly WebApplicationFactory<Program> _factory;

    public TrainsEndpointTests()
    {
        _factory = HearthApp.Create<Program>("trains", _db, host =>
        {
            host.UseSetting("TRANSITLAND_API_KEY", "test-key");
            host.ConfigureTestServices(services =>
                services.AddHttpClient<TrainsFetcher>().ConfigurePrimaryHttpMessageHandler(() => _transitland));
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _db.Dispose();
    }

    [Theory]
    [InlineData("/trains/departures")]
    [InlineData("/trains/timetable")]
    public async Task Board_OneStopTimesOut_ReturnsTheOthers(string path)
    {
        var json = await _factory.CreateClient().GetStringAsync($"{path}?stop=slow&stop=fast");

        using var doc = JsonDocument.Parse(json);
        var stop = Assert.Single(doc.RootElement.EnumerateArray());
        Assert.Equal("fast", stop.GetProperty("stop_key").GetString());
        Assert.Equal(1, _transitland.RequestCount);
    }
}

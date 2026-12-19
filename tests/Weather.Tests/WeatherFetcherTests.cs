using System.Globalization;
using System.Net;
using System.Text.Json;
using Hearth.TestUtilities;
using Microsoft.Extensions.Time.Testing;

namespace Weather.Tests;

public sealed class WeatherFetcherTests
{
    private const string ValidJson = """
    {
      "current": { "time": "2026-06-28T14:15", "temperature_2m": 72.5, "weather_code": 0, "wind_speed_10m": 5.0, "uv_index": 6.4,
                   "apparent_temperature": 75.2, "relative_humidity_2m": 41.6, "wind_direction_10m": 310, "is_day": 1 },
      "hourly": {
        "time": ["2026-06-28T13:00", "2026-06-28T14:00", "2026-06-28T15:00", "2026-06-28T16:00"],
        "temperature_2m": [71.0, 72.0, null, 74.0],
        "weather_code": [0, 1, 2, 3],
        "precipitation_probability": [10, 20.6, 30, null],
        "precipitation": [0, 0.02, 0.1, null],
        "snowfall": [0, 0, 0.4, null],
        "is_day": [1, 1, 1, 0]
      },
      "daily": {
        "time": ["2026-06-28", "2026-06-29"],
        "temperature_2m_max": [80.1, 78.0],
        "temperature_2m_min": [60.0, 58.5],
        "weather_code": [0, 999],
        "sunrise": ["2026-06-28T05:30", "2026-06-29T05:31"],
        "sunset": ["2026-06-28T20:30", "2026-06-29T20:29"],
        "uv_index_max": [7.6, null],
        "precipitation_probability_max": [64.4, null],
        "wind_speed_10m_max": [18.2, null],
        "precipitation_sum": [0.34, null],
        "snowfall_sum": [0.0, 2.6]
      }
    }
    """;

    private const string ValidAqiJson = """{ "current": { "us_aqi": 42 } }""";

    private const string AirQualityPath = "/v1/air-quality";

    private static WeatherFetcher MakeFetcher(
        string json,
        HttpStatusCode status = HttpStatusCode.OK,
        string? airQualityJson = null,
        HttpStatusCode airQualityStatus = HttpStatusCode.OK) =>
        MakeFetcher(out _, json, status, airQualityJson, airQualityStatus);

    private static WeatherFetcher MakeFetcher(
        out FakeHttpMessageHandler handler,
        string json,
        HttpStatusCode status = HttpStatusCode.OK,
        string? airQualityJson = null,
        HttpStatusCode airQualityStatus = HttpStatusCode.OK)
    {
        handler = new FakeHttpMessageHandler(json, status);
        if (airQualityJson is not null)
            handler.ByPath[AirQualityPath] = (airQualityStatus, airQualityJson);
        return new WeatherFetcher(new HttpClient(handler));
    }

    [Fact]
    public async Task FetchAsync_ValidResponse_MapsCurrentWeather()
    {
        var fetcher = MakeFetcher(ValidJson);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(72.5, current.Temperature);
        Assert.Equal(0, current.WeatherCode);
        Assert.Equal("Clear sky", current.Description);
        Assert.Equal(5.0, current.WindSpeed);
    }

    [Fact]
    public async Task FetchAsync_ValidResponse_StampsFetchedAtFromTheClock()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 13, 18, 30, 0, TimeSpan.Zero));
        var fetcher = new WeatherFetcher(new HttpClient(new FakeHttpMessageHandler(ValidJson)), clock);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal("2026-12-13T18:30:00.0000000Z", current.FetchedAt);
    }

    [Fact]
    public async Task FetchAsync_ValidResponse_MapsSevenDayShapedForecast()
    {
        var fetcher = MakeFetcher(ValidJson);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(2, forecast.Count);
        Assert.Equal("2026-06-28", forecast[0].Date);
        Assert.Equal(80.1, forecast[0].TempMax);
        Assert.Equal(60.0, forecast[0].TempMin);
        Assert.Equal("2026-06-28T05:30", forecast[0].Sunrise);
        Assert.Equal("2026-06-28T20:30", forecast[0].Sunset);
    }

    [Fact]
    public async Task FetchAsync_UnknownWeatherCode_DescribesAsUnknown()
    {
        var fetcher = MakeFetcher(ValidJson);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        // Second day uses WMO code 999, which is not in the description table.
        Assert.Equal("Unknown", forecast[1].Description);
    }

    [Fact]
    public async Task FetchAsync_ValidResponses_MapsUvIndexAndUsAqi()
    {
        var fetcher = MakeFetcher(ValidJson, airQualityJson: ValidAqiJson);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(6.4, current.UvIndex);
        Assert.Equal("High", current.UvCategory);
        Assert.Equal(42, current.UsAqi);
        Assert.Equal("Good", current.AqiCategory);
    }

    [Fact]
    public async Task FetchAsync_AirQualityTimesOut_ReturnsWeatherWithoutAqi()
    {
        var airQuality = new ThrowingHttpMessageHandler
        {
            Timeout = true, Paths = { AirQualityPath }, InnerHandler = new FakeHttpMessageHandler(ValidJson),
        };
        var fetcher = new WeatherFetcher(new HttpClient(airQuality));

        var (current, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(1, airQuality.RequestCount);
        Assert.Equal(72.5, current.Temperature);
        Assert.Null(current.UsAqi);
        Assert.NotEmpty(forecast);
    }

    [Fact]
    public async Task FetchAsync_DailyUvIndexMax_MapsPeakAndNullGaps()
    {
        var fetcher = MakeFetcher(ValidJson);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(7.6, forecast[0].UvIndexMax);
        Assert.Equal("Very high", forecast[0].UvMaxCategory);
        Assert.Null(forecast[1].UvIndexMax);
        Assert.Null(forecast[1].UvMaxCategory);
    }

    [Fact]
    public async Task FetchAsync_DailyUvIndexMaxMissing_ReturnsNullPeak()
    {
        var noUvMaxJson = ValidJson.Replace("\"uv_index_max\"", "\"unused\"");
        var fetcher = MakeFetcher(noUvMaxJson);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.All(forecast, day => Assert.Null(day.UvIndexMax));
    }

    [Fact]
    public async Task FetchAsync_DailyPrecipitationChance_RoundsPercentAndKeepsGaps()
    {
        var fetcher = MakeFetcher(ValidJson);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(64, forecast[0].PrecipitationChance);
        Assert.Equal(18.2, forecast[0].WindSpeedMax);
        Assert.Null(forecast[1].WindSpeedMax);
        Assert.Null(forecast[1].PrecipitationChance);
    }

    [Fact]
    public async Task FetchAsync_DailyPrecipitationChanceMissing_ReturnsNull()
    {
        var noRainJson = ValidJson.Replace("\"precipitation_probability_max\"", "\"unused_rain\"");
        var fetcher = MakeFetcher(noRainJson);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.All(forecast, day => Assert.Null(day.PrecipitationChance));
    }

    [Fact]
    public async Task FetchAsync_CommaDecimalCulture_FormatsCoordinatesInvariantly()
    {
        var fetcher = MakeFetcher(out var handler, ValidJson, airQualityJson: ValidAqiJson);
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            await fetcher.FetchAsync(47.6, -122.3);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        Assert.All(handler.RequestUris, uri =>
            Assert.Contains("latitude=47.6&longitude=-122.3", uri.Query));
    }

    [Fact]
    public async Task FetchAsync_Imperial_AsksForFahrenheitAndMph()
    {
        var fetcher = MakeFetcher(out var handler, ValidJson, airQualityJson: ValidAqiJson);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Contains(handler.RequestUris, uri => uri.Query.Contains("temperature_unit=fahrenheit&wind_speed_unit=mph&precipitation_unit=inch"));
        Assert.Equal("F", current.TemperatureUnit);
        Assert.Equal("mph", current.WindUnit);
        Assert.Equal("in", current.PrecipitationUnit);
        Assert.Equal("in", current.SnowfallUnit);
    }

    [Fact]
    public async Task FetchAsync_Metric_AsksForCelsiusAndKmh()
    {
        var fetcher = MakeFetcher(out var handler, ValidJson, airQualityJson: ValidAqiJson);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0, metric: true);

        Assert.Contains(handler.RequestUris, uri => uri.Query.Contains("temperature_unit=celsius&wind_speed_unit=kmh"));
        Assert.DoesNotContain(handler.RequestUris, uri => uri.Query.Contains("precipitation_unit"));
        Assert.Equal("C", current.TemperatureUnit);
        Assert.Equal("km/h", current.WindUnit);
        Assert.Equal("mm", current.PrecipitationUnit);
        Assert.Equal("cm", current.SnowfallUnit);
    }

    [Fact]
    public async Task FetchAsync_AirQualityUnavailable_ReturnsNullAqi()
    {
        var fetcher = MakeFetcher(ValidJson,
            airQualityJson: "", airQualityStatus: HttpStatusCode.ServiceUnavailable);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(72.5, current.Temperature);
        Assert.Null(current.UsAqi);
    }

    [Fact]
    public async Task FetchAsync_AirQualityMalformedJson_ReturnsNullAqi()
    {
        var fetcher = MakeFetcher(ValidJson, airQualityJson: "not-json");

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Null(current.UsAqi);
    }

    [Fact]
    public async Task FetchAsync_UvIndexMissing_ReturnsNullUvIndex()
    {
        var noUvJson = ValidJson.Replace(", \"uv_index\": 6.4", "");
        var fetcher = MakeFetcher(noUvJson, airQualityJson: ValidAqiJson);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Null(current.UvIndex);
        Assert.Equal(42, current.UsAqi);
    }

    [Fact]
    public async Task FetchAsync_CurrentExtras_MapsFeelsLikeHumidityAndWind()
    {
        var fetcher = MakeFetcher(ValidJson);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(75.2, current.ApparentTemperature);
        Assert.Equal(42, current.Humidity);
        Assert.Equal(310, current.WindDirection);
        Assert.Equal("NW", current.WindCompass);
    }

    [Fact]
    public async Task FetchAsync_CurrentExtrasMissing_ReturnsNulls()
    {
        var bare = ValidJson.Replace("\"apparent_temperature\"", "\"a\"")
            .Replace("\"relative_humidity_2m\"", "\"b\"").Replace("\"wind_direction_10m\"", "\"c\"");
        var fetcher = MakeFetcher(bare);

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Null(current.ApparentTemperature);
        Assert.Null(current.Humidity);
        Assert.Null(current.WindCompass);
    }

    [Fact]
    public async Task FetchAsync_Hourly_StartsAtTheCurrentHourAndSkipsGaps()
    {
        var fetcher = MakeFetcher(ValidJson);

        var hourly = (await fetcher.FetchAsync(40.0, -75.0)).Hourly;

        Assert.Equal(["2026-06-28T14:00", "2026-06-28T16:00"], hourly.Select(h => h.Time));
        Assert.Equal(72.0, hourly[0].Temperature);
        Assert.Equal(1, hourly[0].WeatherCode);
        Assert.Equal(21, hourly[0].PrecipitationChance);
        Assert.Null(hourly[1].PrecipitationChance);
    }

    [Fact]
    public async Task FetchAsync_DailyAmounts_MapsSumsAndWords()
    {
        var fetcher = MakeFetcher(ValidJson);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.Equal(0.34, forecast[0].PrecipitationSum);
        Assert.Equal("0.3 in", forecast[0].Expected);
        Assert.Null(forecast[1].PrecipitationSum);
        Assert.Equal(2.6, forecast[1].SnowfallSum);
        Assert.Equal("3 in snow", forecast[1].Expected);
    }

    [Fact]
    public async Task FetchAsync_DailyAmountsMissing_ReturnsNulls()
    {
        var bare = ValidJson.Replace("\"precipitation_sum\"", "\"x\"").Replace("\"snowfall_sum\"", "\"y\"");
        var fetcher = MakeFetcher(bare);

        var (_, forecast) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.All(forecast, day => Assert.Null(day.Expected));
    }

    [Fact]
    public async Task FetchAsync_HourlyAmounts_MapsPrecipitationAndSnowfall()
    {
        var fetcher = MakeFetcher(ValidJson);

        var hourly = (await fetcher.FetchAsync(40.0, -75.0)).Hourly;

        Assert.Equal(0.02, hourly[0].Precipitation);
        Assert.Equal(0, hourly[0].Snowfall);
        Assert.Null(hourly[1].Precipitation);
    }

    [Fact]
    public async Task FetchAsync_HourlyIsDay_MapsDayAndNight()
    {
        var fetcher = MakeFetcher(ValidJson);

        var hourly = (await fetcher.FetchAsync(40.0, -75.0)).Hourly;

        Assert.Equal([true, false], hourly.Select(h => h.IsDay));
    }

    [Fact]
    public async Task FetchAsync_CurrentIsDay_MapsTheFlag()
    {
        var fetcher = MakeFetcher(ValidJson.Replace("\"is_day\": 1 }", "\"is_day\": 0 }"));

        var (current, _) = await fetcher.FetchAsync(40.0, -75.0);

        Assert.False(current.IsDay);
    }

    [Fact]
    public async Task FetchAsync_HourlyIsDayMissing_ReturnsNull()
    {
        var fetcher = MakeFetcher(ValidJson.Replace("\"is_day\"", "\"x\""));

        var hourly = (await fetcher.FetchAsync(40.0, -75.0)).Hourly;

        Assert.All(hourly, h => Assert.Null(h.IsDay));
    }

    [Fact]
    public async Task FetchAsync_HourlyMissing_ReturnsNoHours()
    {
        var noHourly = ValidJson.Replace("\"hourly\"", "\"unused_hourly\"");
        var fetcher = MakeFetcher(noHourly);

        Assert.Empty((await fetcher.FetchAsync(40.0, -75.0)).Hourly);
    }

    [Fact]
    public async Task FetchAsync_HttpError_ThrowsHttpRequestException()
    {
        var fetcher = MakeFetcher("", HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(() => fetcher.FetchAsync(40.0, -75.0));
    }

    [Fact]
    public async Task FetchAsync_MalformedJson_ThrowsJsonException()
    {
        var fetcher = MakeFetcher("not-json");

        // JsonDocument.Parse throws JsonReaderException, a subclass of JsonException.
        await Assert.ThrowsAnyAsync<JsonException>(() => fetcher.FetchAsync(40.0, -75.0));
    }
}

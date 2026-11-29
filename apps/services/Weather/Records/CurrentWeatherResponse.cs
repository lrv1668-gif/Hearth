namespace Weather.Records;

/// <param name="Temperature">In <paramref name="TemperatureUnit"/> ("F" or "C").</param>
/// <param name="WindSpeed">In <paramref name="WindUnit"/> ("mph" or "km/h").</param>
/// <param name="ApparentTemperature">Feels-like, in <paramref name="TemperatureUnit"/>.</param>
/// <param name="Humidity">Relative humidity, in percent.</param>
/// <param name="WindDirection">Where the wind blows from, in degrees.</param>
/// <param name="PrecipitationUnit">The forecast's rain amounts: "in" or "mm".</param>
/// <param name="SnowfallUnit">The forecast's snow depths: "in" or "cm".</param>
/// <param name="IsDay">Whether the sun is up (Open-Meteo's <c>is_day</c>), so a clear night shows a moon; null when Open-Meteo has none.</param>
public record CurrentWeatherResponse(
    double Temperature,
    int WeatherCode,
    string Description,
    double WindSpeed,
    string FetchedAt,
    double? UvIndex = null,
    int? UsAqi = null,
    string TemperatureUnit = WeatherUnits.Fahrenheit,
    string WindUnit = WeatherUnits.Mph,
    double? ApparentTemperature = null,
    int? Humidity = null,
    double? WindDirection = null,
    string PrecipitationUnit = WeatherUnits.Inches,
    string SnowfallUnit = WeatherUnits.Inches,
    bool? IsDay = null
)
{
    // Derived, not stored: a cached snapshot's category always matches its value.
    public string? UvCategory  => WeatherCategories.Uv(UvIndex);
    public string? AqiCategory => WeatherCategories.Aqi(UsAqi);
    public string? WindCompass => WeatherCategories.Compass(WindDirection);
}

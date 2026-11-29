namespace Weather.Records;

/// <param name="Time">Open-Meteo's local ISO hour, "2026-06-28T14:00".</param>
/// <param name="Temperature">In the current conditions' <c>TemperatureUnit</c>.</param>
/// <param name="PrecipitationChance">The hour's chance of precipitation, in percent.</param>
/// <param name="Precipitation">The hour's expected rain and melted snow, in the current conditions' <c>PrecipitationUnit</c>.</param>
/// <param name="Snowfall">The hour's expected snow depth, in the current conditions' <c>SnowfallUnit</c>.</param>
/// <param name="IsDay">Whether the sun is up that hour (Open-Meteo's <c>is_day</c>), so a clear night shows a moon; null when Open-Meteo has none.</param>
public record HourlyResponse(
    string Time,
    double Temperature,
    int WeatherCode,
    int? PrecipitationChance = null,
    double? Precipitation = null,
    double? Snowfall = null,
    bool? IsDay = null
);

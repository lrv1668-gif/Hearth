import { api, type CurrentWeather, type ForecastDay, type HourlyWeather, type WeatherAlert } from '#lib/api.ts';

export const weatherStore = $state({
    current: null as CurrentWeather | null,
    forecast: [] as ForecastDay[],
    /** Storms, frost, heat… most pressing first; empty on a calm day. */
    alerts: [] as WeatherAlert[],
    /** The next 24 hours from the current one (as of the last fetch). */
    hourly: [] as HourlyWeather[],
    /** The first load has finished, successfully or not — widgets show a skeleton until then. */
    loaded: false,
});

// A failed refresh keeps the last good values on screen rather than blanking the widgets.
// `timeoutMs`: a request still unanswered by then counts as failed, so `loaded` is set in
// time for a deadline — the frame's (see frameLoaders.ts).
export async function loadWeather(options?: { timeoutMs?: number }) {
    const [current, forecast, alerts, hourly] = await Promise.all([
        api.weather.current(options),
        api.weather.forecast(options),
        api.weather.alerts(options),
        api.weather.hourly(options),
    ]);
    if (current) weatherStore.current = current;
    if (forecast) weatherStore.forecast = forecast;
    if (alerts) weatherStore.alerts = alerts;
    if (hourly) weatherStore.hourly = hourly;
    weatherStore.loaded = true;
}

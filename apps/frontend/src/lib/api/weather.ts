import { get, type Timeout } from './http.ts';

/** °F and mph, or °C and km/h — the household's choice in Settings → Home. */
export type TemperatureUnit = 'F' | 'C';

export interface CurrentWeather {
    /** In `temperature_unit`; the forecast days' temperatures use the same unit. */
    temperature: number;
    weather_code: number;
    description: string;
    /** In `wind_unit`. */
    wind_speed: number;
    fetched_at: string;
    uv_index: number | null;
    us_aqi: number | null;
    /** Plain-language bands from the Weather service (WHO UV, EPA AQI). */
    uv_category: string | null;
    aqi_category: string | null;
    temperature_unit: TemperatureUnit;
    wind_unit: 'mph' | 'km/h';
    /** Feels-like, in `temperature_unit`. */
    apparent_temperature: number | null;
    /** Relative humidity, 0–100. */
    humidity: number | null;
    /** Where the wind blows from, in degrees, and as an eight-point name ("NW"). */
    wind_direction: number | null;
    wind_compass: string | null;
    /** The forecast's rain amounts ("in" or "mm") and snow depths ("in" or "cm"). */
    precipitation_unit: 'in' | 'mm';
    snowfall_unit: 'in' | 'cm';
    /** Whether the sun is up; null when Open-Meteo has none. */
    is_day: boolean | null;
}

/** One hour of the next 24, from the current hour. */
export interface HourlyWeather {
    /** Open-Meteo's local ISO hour, "2026-06-28T14:00". */
    time: string;
    /** In the current conditions' `temperature_unit`. */
    temperature: number;
    weather_code: number;
    /** 0–100; null when Open-Meteo has none. */
    precipitation_chance: number | null;
    /** The hour's expected rain and melted snow, and snow depth, in the current conditions' units. */
    precipitation: number | null;
    snowfall: number | null;
    /** Whether the sun is up that hour; null when Open-Meteo has none. */
    is_day: boolean | null;
}

export interface ForecastDay {
    date: string;
    weather_code: number;
    description: string;
    temp_max: number;
    temp_min: number;
    sunrise: string;
    sunset: string;
    /** The day's peak UV — what a scheduled frame shows, since the current UV is 0 at dawn. */
    uv_index_max: number | null;
    uv_max_category: string | null;
    /** The day's highest hourly chance of rain or snow, 0–100; null when Open-Meteo has none. */
    precipitation_chance: number | null;
    /** The day's strongest sustained wind, in the current conditions' `wind_unit`. */
    wind_speed_max: number | null;
    /** The day's expected rain and melted snow, in `precipitation_unit`, and snow depth, in `snowfall_unit`. */
    precipitation_sum: number | null;
    snowfall_sum: number | null;
    /** Those in words from the Weather service — "0.3 in" or "2 in snow" — or null when there's too little to say. */
    expected: string | null;
}

/** A line worth showing on an otherwise quiet screen, picked by the Weather service from the
 *  snapshot — most pressing first. */
export interface WeatherAlert {
    kind: 'storm' | 'snow' | 'rain' | 'frost' | 'heat' | 'wind' | 'air' | 'uv';
    text: string;
}

export const weather = {
    current: (options?: Timeout): Promise<CurrentWeather | null> => get<CurrentWeather>('/weather/current', options),

    forecast: (options?: Timeout): Promise<ForecastDay[] | null> => get<ForecastDay[]>('/weather/forecast', options),

    alerts: (options?: Timeout): Promise<WeatherAlert[] | null> => get<WeatherAlert[]>('/weather/alerts', options),

    hourly: (options?: Timeout): Promise<HourlyWeather[] | null> => get<HourlyWeather[]>('/weather/hourly', options),
};

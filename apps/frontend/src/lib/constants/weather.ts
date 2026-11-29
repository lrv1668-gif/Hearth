import {
    Cloud,
    CloudMoon,
    CloudLightning,
    CloudRain,
    CloudSnow,
    Leaf,
    Moon,
    Snowflake,
    Sun,
    SunMedium,
    ThermometerSnowflake,
    ThermometerSun,
    Wind,
    Zap,
} from '@lucide/svelte';
import type { WeatherAlert } from '#lib/api.ts';

/** Lucide icon for a WMO weather code (as returned by the Weather service). `isDay` false —
 *  the Weather service's is_day flag for an hour after sunset — swaps a clear or partly
 *  cloudy sky's sun for the moon; unknown (null) or a forecast day keeps the sun. */
export function weatherIcon(code: number, isDay: boolean | null = true) {
    const night = isDay === false;
    if (code === 0 || code === 1) return night ? Moon : Sun;
    if (code === 2 && night) return CloudMoon;
    if (code <= 3) return Cloud;
    // Drizzle (51–57) and rain, freezing rain included (61–67), then snow (71–77)
    if (code <= 67) return CloudRain;
    if (code <= 77) return CloudSnow;
    if (code <= 82) return CloudRain;
    if (code <= 86) return CloudSnow;
    return Zap;
}

const alertIcons = {
    storm: CloudLightning,
    snow: Snowflake,
    rain: CloudRain,
    frost: ThermometerSnowflake,
    heat: ThermometerSun,
    wind: Wind,
    air: Leaf,
    uv: SunMedium,
} as const;

/** Lucide icon for a weather alert's kind. */
export function alertIcon(kind: WeatherAlert['kind']) {
    return alertIcons[kind] ?? CloudLightning;
}

// Daily's masthead and forecast band: the edition line, the sun's path, the
// weather sentence and the forecast's range bars.
import type { CurrentWeather, ForecastDay, HourlyWeather } from '#lib/api.ts';

/* ── Almanac edition ──────────────────────────────────────────────────────────
   Small derivations for the Daily masthead, sun path, stamps and forecast strip. */

/** How far `now` is through the daylight between sunrise and sunset (0–1), or null
 *  while the sun is down. */
/**
 * `d` rounded to the nearest whole hour (local time). The frame draws the sun's position
 * at this, not the exact minute: Display re-renders Daily every 15 min, and a sun that
 * moved a few pixels each time would redraw the whole panel (~30 s of flashing) four
 * times an hour. Only the position snaps — dates still come from the real time.
 */
export function nearestHour(d: Date): Date {
    const snapped = new Date(d);
    snapped.setMinutes(d.getMinutes() >= 30 ? 60 : 0, 0, 0);
    return snapped;
}

export function sunProgress(sunrise: Date, sunset: Date, now: Date): number | null {
    const span = sunset.getTime() - sunrise.getTime();
    const elapsed = now.getTime() - sunrise.getTime();
    if (span <= 0 || elapsed < 0 || elapsed > span) return null;
    return elapsed / span;
}

/**
 * The Daily edition line's edition: the hour ("11 AM") while the sun is up, snapped like
 * the sun path's disc so it changes only on renders that move the disc anyway; "Evening"
 * after sunset and "Early" before sunrise, when the disc stands still and an hourly label
 * would make every render a full panel refresh; null without sun times (no sun path).
 */
export function editionLabel(sunrise: Date | null, sunset: Date | null, now: Date): string | null {
    if (!sunrise || !sunset) return null;
    const at = nearestHour(now);
    if (sunProgress(sunrise, sunset, at) !== null) return at.toLocaleTimeString('en-US', { hour: 'numeric' });
    return at > sunset ? 'Evening' : 'Early';
}

/** A moment of the day in the frame's arc list: the sun's turns, or an event or task. */
export interface DayMoment {
    at: Date;
    title: string;
    /** The sun's (sunrise, golden hours, solar noon, sunset) rather than the household's. */
    sun: boolean;
}

/** The day's moments in time order: sunrise, the end of the morning golden hour, solar
 *  noon, the evening golden hour and sunset — the Day Arc's bands, as times — with the
 *  day's events and tasks (`marks`) among them. */
export function dayMoments(sunrise: Date, sunset: Date, marks: readonly { at: Date; title: string }[]): DayMoment[] {
    const hour = 3_600_000;
    const sun = [
        { at: sunrise, title: 'Sunrise' },
        { at: new Date(sunrise.getTime() + hour), title: 'Golden hour ends' },
        { at: new Date((sunrise.getTime() + sunset.getTime()) / 2), title: 'Solar noon' },
        { at: new Date(sunset.getTime() - hour), title: 'Golden hour' },
        { at: sunset, title: 'Sunset' },
    ].map((m) => ({ ...m, sun: true }));
    return [...sun, ...marks.map((m) => ({ ...m, sun: false }))].sort((a, b) => a.at.getTime() - b.at.getTime());
}

/** "11h 03m" between two times — the one daylight format the frame and dashboard share. */
export function durationLabel(from: Date, to: Date): string {
    const minutes = Math.max(0, Math.round((to.getTime() - from.getTime()) / 60_000));
    return `${Math.floor(minutes / 60)}h ${String(minutes % 60).padStart(2, '0')}m`;
}

/** When a photo frame was drawn, "7:05 AM" — never a clock, which would be wrong in between.
 *  Only Ambient and Photo show it: they redraw on the photo interval anyway, while in the
 *  15-minute modes a changing time would make every render a full ~30 s panel refresh. */
export function updatedTime(now: Date): string {
    return now.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' });
}

/** One sentence of weather: "Partly cloudy, 58° now and rising to 63°." While an hour
 *  still ahead today is warmer than now it looks ahead to that peak — from `hourly` when
 *  given (with `at`, the time now), so an afternoon past the day's high doesn't promise
 *  one; without it, to the day's high. Otherwise it looks ahead to tonight's low (lowAhead), the same low the
 *  Weather service's frost alert quotes. `withNow: false` drops "58° now" where the
 *  temperature is already shown beside the sentence. */
export function weatherSentence(
    current: CurrentWeather,
    today: ForecastDay | null,
    tomorrow: ForecastDay | null = null,
    { withNow = true, hourly, at = new Date() }: { withNow?: boolean; hourly?: HourlyWeather[]; at?: Date } = {}
): string {
    const now = Math.round(current.temperature);
    const lead = withNow ? `${current.description}, ${now}° now` : current.description;
    if (!today) return `${lead}.`;
    const peak = hourly?.length ? peakAhead(hourly, today, at) : Math.round(today.temp_max);
    if (peak !== null && peak > now) return `${lead}${withNow ? ' and' : ','} rising to ${peak}°.`;
    if (!tomorrow) return `${lead}.`;
    return `${lead}, falling to ${Math.round(tomorrow.temp_min)}° tonight.`;
}

/** The warmest of today's hours that start after `at`, rounded, or null once none are left.
 *  The hour under way is left out: its forecast differs from the reading now by a degree
 *  or so, which would read as "rising to 48°" from 47° on a cooling evening. */
function peakAhead(hourly: HourlyWeather[], today: ForecastDay, at: Date): number | null {
    const temps = hourly
        .filter((h) => h.time.startsWith(today.date) && new Date(h.time) > at)
        .map((h) => h.temperature);
    return temps.length ? Math.round(Math.max(...temps)) : null;
}

/** The low still ahead: today's minimum, which falls around dawn, until sunrise; after it,
 *  tonight's — tomorrow's minimum, as the frost alert quotes. Null when that day is missing. */
export function lowAhead(today: ForecastDay, tomorrow: ForecastDay | null, now: Date): number | null {
    if (now < new Date(today.sunrise)) return Math.round(today.temp_min);
    return tomorrow ? Math.round(tomorrow.temp_min) : null;
}

/** The next sunrise after `now` in the forecast (Open-Meteo's local ISO times), or null. */
export function nextSunrise(forecast: ForecastDay[], now: Date): Date | null {
    return forecast.map((f) => new Date(f.sunrise)).find((sunrise) => sunrise > now) ?? null;
}

/** The shared temperature scale for the forecast strip's range bars: each day's
 *  bar as left offset and width, in percent of the week's lowest low to highest high. */
export function forecastBars(days: ForecastDay[]): { left: number; width: number }[] {
    const lo = Math.min(...days.map((d) => d.temp_min));
    const span = Math.max(...days.map((d) => d.temp_max)) - lo || 1;
    return days.map((d) => ({
        left: ((d.temp_min - lo) / span) * 100,
        width: ((d.temp_max - d.temp_min) / span) * 100,
    }));
}

/** Below this chance a day's rain isn't worth a line on the forecast. */
export const RAIN_CHANCE_SHOWN = 30;

/** A forecast day's chance of rain or snow in percent when it's worth showing, else null. */
export function rainChance(day: ForecastDay): number | null {
    const chance = day.precipitation_chance;
    return chance != null && chance >= RAIN_CHANCE_SHOWN ? chance : null;
}

import { get } from './http.ts';

export interface AlmanacSeason {
    name: string; // "spring" | "summer" | "autumn" | "winter"
    label: string; // "Early summer", "Midsummer", ...
    day_of_season: number;
    total_days: number;
    progress: number; // 0–1
    next_marker: string; // "Autumn equinox", ...
    next_marker_date: string; // "YYYY-MM-DD"
    days_until_marker: number;
}

export interface AlmanacMilestone {
    label: string; // "Last 8 pm sunset", ...
    date: string; // "YYYY-MM-DD"
}

export interface AlmanacDaylight {
    trend_minutes_per_day: number; // negative = losing light; 0 = holding steady
    drift_minutes: number; // vs. the nearest solstice extreme
    drift_reference: string; // "longest day" | "shortest day"
    milestones: AlmanacMilestone[];
}

export interface AlmanacFrost {
    label: string; // "First frost" | "Last frost"
    date: string; // "YYYY-MM-DD"
    days_until: number;
}

export interface AlmanacMoonPhase {
    phase: number; // 0 new, 0.5 full, up to 1
    name: string; // "Waxing Crescent", ...
    illumination: number; // percent lit
}

export interface AlmanacUpcomingPhase {
    name: string; // "New Moon" | "First Quarter" | "Full Moon" | "Last Quarter"
    phase: number; // 0 | 0.25 | 0.5 | 0.75
    date: string; // "YYYY-MM-DD", household-local
}

export interface AlmanacMoon extends AlmanacMoonPhase {
    next_phase: string; // the next major phase at least a day away
    days_until_next_phase: number;
    yesterday: AlmanacMoonPhase; // 24 hours earlier
    tomorrow: AlmanacMoonPhase; // 24 hours on
    upcoming: AlmanacUpcomingPhase[]; // the next four major phases, soonest first
}

export interface AlmanacResponse {
    season: AlmanacSeason;
    daylight: AlmanacDaylight | null; // null when the service has no coordinates
    frost: AlmanacFrost | null; // null when frost dates are not configured
    note: string | null; // seasonal phenology note; null for southern hemisphere
    moon: AlmanacMoon;
}

export const almanac = {
    today: (): Promise<AlmanacResponse | null> => get<AlmanacResponse>('/almanac'),
};

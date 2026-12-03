import { describe, expect, it } from 'vitest';
import type { CurrentWeather, ForecastDay, HourlyWeather } from '#lib/api.ts';
import {
    rainChance,
    dayMoments,
    durationLabel,
    editionLabel,
    forecastBars,
    lowAhead,
    nearestHour,
    nextSunrise,
    sunProgress,
    weatherSentence,
} from './sky.ts';

const now = new Date('2026-10-19T12:00');

function forecast(overrides: Partial<ForecastDay>): ForecastDay {
    return {
        date: '2026-10-19',
        weather_code: 2,
        description: 'Partly cloudy',
        temp_max: 63,
        temp_min: 47,
        sunrise: '2026-10-19T07:21',
        sunset: '2026-10-19T18:24',
        uv_index_max: null,
        uv_max_category: null,
        precipitation_chance: null,
        wind_speed_max: null,
        precipitation_sum: null,
        snowfall_sum: null,
        expected: null,
        ...overrides,
    };
}

const current: CurrentWeather = {
    temperature: 58.4,
    weather_code: 2,
    description: 'Partly cloudy',
    wind_speed: 4,
    fetched_at: '2026-10-19T12:00:00Z',
    uv_index: null,
    us_aqi: null,
    uv_category: null,
    aqi_category: null,
    temperature_unit: 'F',
    wind_unit: 'mph',
    apparent_temperature: null,
    humidity: null,
    wind_direction: null,
    wind_compass: null,
    precipitation_unit: 'in',
    snowfall_unit: 'in',
    is_day: true,
};

describe('sunProgress', () => {
    const rise = new Date('2026-10-19T07:00');
    const set = new Date('2026-10-19T19:00');

    it('is the fraction of daylight elapsed', () => {
        expect(sunProgress(rise, set, new Date('2026-10-19T13:00'))).toBeCloseTo(0.5);
    });

    it('is null while the sun is down', () => {
        expect(sunProgress(rise, set, new Date('2026-10-19T05:00'))).toBeNull();
        expect(sunProgress(rise, set, new Date('2026-10-19T21:00'))).toBeNull();
    });
});

describe('durationLabel', () => {
    it('formats hours and zero-padded minutes', () => {
        expect(durationLabel(new Date('2026-10-19T07:21'), new Date('2026-10-19T18:24'))).toBe('11h 03m');
    });
});

describe('weatherSentence', () => {
    it('looks ahead to the high while it is still warming', () => {
        expect(weatherSentence(current, forecast({}))).toBe('Partly cloudy, 58° now and rising to 63°.');
    });

    it("looks ahead to tonight's low — tomorrow's minimum — once the high is reached", () => {
        const tomorrow = forecast({ date: '2026-10-20', temp_min: 41 });
        expect(weatherSentence({ ...current, temperature: 63 }, forecast({}), tomorrow)).toBe(
            'Partly cloudy, 63° now, falling to 41° tonight.'
        );
    });

    it("never quotes today's minimum, which has already passed", () => {
        expect(weatherSentence({ ...current, temperature: 63 }, forecast({}))).toBe('Partly cloudy, 63° now.');
    });

    it('drops the current temperature when it is shown beside the sentence', () => {
        expect(weatherSentence(current, forecast({}), null, { withNow: false })).toBe('Partly cloudy, rising to 63°.');
        const tomorrow = forecast({ date: '2026-10-20', temp_min: 41 });
        expect(weatherSentence({ ...current, temperature: 63 }, forecast({}), tomorrow, { withNow: false })).toBe(
            'Partly cloudy, falling to 41° tonight.'
        );
        expect(weatherSentence(current, null, null, { withNow: false })).toBe('Partly cloudy.');
    });

    it('stops after the current reading without a forecast', () => {
        expect(weatherSentence(current, null)).toBe('Partly cloudy, 58° now.');
    });

    describe('with the hours ahead', () => {
        const hour = (time: string, temperature: number): HourlyWeather => ({
            time,
            temperature,
            weather_code: 2,
            precipitation_chance: null,
            precipitation: null,
            snowfall: null,
            is_day: true,
        });
        const tomorrow = forecast({ date: '2026-10-20', temp_min: 41 });
        const at = new Date('2026-10-19T16:18');

        it("rises to the warmest hour still ahead today, not the day's high", () => {
            const hourly = [hour('2026-10-19T16:00', 59), hour('2026-10-19T17:00', 61), hour('2026-10-19T18:00', 60)];
            expect(weatherSentence(current, forecast({}), tomorrow, { hourly, at })).toBe(
                'Partly cloudy, 58° now and rising to 61°.'
            );
        });

        it('falls to tonight once the high has passed, ignoring the hour under way', () => {
            const hourly = [hour('2026-10-19T16:00', 59), hour('2026-10-19T17:00', 56), hour('2026-10-20T01:00', 44)];
            expect(weatherSentence(current, forecast({}), tomorrow, { hourly, at })).toBe(
                'Partly cloudy, 58° now, falling to 41° tonight.'
            );
        });
    });
});

describe('nextSunrise', () => {
    it("takes today's sunrise before dawn and tomorrow's after it", () => {
        const days = [
            forecast({ date: '2026-10-19', sunrise: '2026-10-19T07:12' }),
            forecast({ date: '2026-10-20', sunrise: '2026-10-20T07:13' }),
        ];
        expect(nextSunrise(days, new Date('2026-10-19T03:00'))).toEqual(new Date('2026-10-19T07:12'));
        expect(nextSunrise(days, now)).toEqual(new Date('2026-10-20T07:13'));
        expect(nextSunrise(days, new Date('2026-10-21T03:00'))).toBeNull();
    });
});

describe('forecastBars', () => {
    it("places every day on the week's shared scale", () => {
        const bars = forecastBars([forecast({ temp_min: 40, temp_max: 60 }), forecast({ temp_min: 50, temp_max: 80 })]);
        expect(bars[0]).toEqual({ left: 0, width: 50 });
        expect(bars[1]).toEqual({ left: 25, width: 75 });
    });
});

describe('editionLabel', () => {
    const rise = new Date('2026-10-19T07:00');
    const set = new Date('2026-10-19T18:00');

    it('names the hour, snapped like the sun, while the sun is up', () => {
        expect(editionLabel(rise, set, new Date('2026-10-19T10:40'))).toBe('11 AM');
    });

    it('holds one label after sunset and another before sunrise, so it adds no redraws', () => {
        expect(editionLabel(rise, set, new Date('2026-10-19T19:40'))).toBe('Evening');
        expect(editionLabel(rise, set, new Date('2026-10-19T23:10'))).toBe('Evening');
        expect(editionLabel(rise, set, new Date('2026-10-19T05:20'))).toBe('Early');
    });

    it('is null without sun times', () => {
        expect(editionLabel(null, null, new Date('2026-10-19T10:00'))).toBeNull();
    });
});

describe('nearestHour', () => {
    it('rounds to the nearest whole hour', () => {
        expect(nearestHour(new Date(2026, 9, 23, 12, 29, 59))).toEqual(new Date(2026, 9, 23, 12, 0));
        expect(nearestHour(new Date(2026, 9, 23, 12, 30))).toEqual(new Date(2026, 9, 23, 13, 0));
    });

    it('rolls over into the next day', () => {
        expect(nearestHour(new Date(2026, 9, 23, 23, 45))).toEqual(new Date(2026, 9, 24, 0, 0));
    });

    it('keeps two renders within the same hour identical', () => {
        expect(nearestHour(new Date(2026, 9, 23, 14, 5))).toEqual(nearestHour(new Date(2026, 9, 23, 14, 20)));
    });
});

describe('rainChance', () => {
    it('shows a likely chance of rain', () => {
        expect(rainChance(forecast({ precipitation_chance: 64 }))).toBe(64);
        expect(rainChance(forecast({ precipitation_chance: 30 }))).toBe(30);
    });

    it('leaves out an unlikely or missing chance', () => {
        expect(rainChance(forecast({ precipitation_chance: 29 }))).toBeNull();
        expect(rainChance(forecast({ precipitation_chance: null }))).toBeNull();
    });
});

describe('lowAhead', () => {
    const tomorrow = forecast({ date: '2026-10-20', temp_min: 41 });

    it("is today's minimum before sunrise", () => {
        expect(lowAhead(forecast({}), tomorrow, new Date('2026-10-19T05:00'))).toBe(47);
    });

    it("is tonight's — tomorrow's minimum — after sunrise", () => {
        expect(lowAhead(forecast({}), tomorrow, now)).toBe(41);
        expect(lowAhead(forecast({}), null, now)).toBeNull();
    });
});

describe('dayMoments', () => {
    it('puts the sun’s turns and the day’s marks in time order', () => {
        const moments = dayMoments(new Date('2026-10-19T07:00'), new Date('2026-10-19T19:00'), [
            { at: new Date('2026-10-19T15:00'), title: 'Dentist' },
        ]);
        expect(moments.map((m) => [m.title, m.at.getHours(), m.sun])).toEqual([
            ['Sunrise', 7, true],
            ['Golden hour ends', 8, true],
            ['Solar noon', 13, true],
            ['Dentist', 15, false],
            ['Golden hour', 18, true],
            ['Sunset', 19, true],
        ]);
    });
});

import { describe, expect, it } from 'vitest';
import { Cloud, CloudMoon, CloudRain, CloudSnow, Moon, Sun } from '@lucide/svelte';
import { weatherIcon } from './weather.ts';

describe('weatherIcon', () => {
    it('shows the sun for a clear day, and when day or night is unknown', () => {
        expect(weatherIcon(0)).toBe(Sun);
        expect(weatherIcon(1, true)).toBe(Sun);
        expect(weatherIcon(0, null)).toBe(Sun);
        expect(weatherIcon(2, true)).toBe(Cloud);
    });

    it('swaps in the moon for a clear or partly cloudy night', () => {
        expect(weatherIcon(0, false)).toBe(Moon);
        expect(weatherIcon(1, false)).toBe(Moon);
        expect(weatherIcon(2, false)).toBe(CloudMoon);
    });

    it('shows rain for rain codes and snow for snow codes', () => {
        expect(weatherIcon(53)).toBe(CloudRain);
        expect(weatherIcon(63)).toBe(CloudRain);
        expect(weatherIcon(67)).toBe(CloudRain);
        expect(weatherIcon(73)).toBe(CloudSnow);
        expect(weatherIcon(81)).toBe(CloudRain);
        expect(weatherIcon(85)).toBe(CloudSnow);
    });

    it('keeps overcast and wet skies the same by night', () => {
        expect(weatherIcon(3, false)).toBe(Cloud);
        expect(weatherIcon(61, false)).toBe(CloudRain);
    });
});

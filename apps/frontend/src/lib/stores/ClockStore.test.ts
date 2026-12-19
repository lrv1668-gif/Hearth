import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { clock, everyMinute } from './ClockStore.svelte.ts';

describe('everyMinute', () => {
    beforeEach(() => {
        vi.useFakeTimers();
        vi.setSystemTime(new Date(2026, 11, 13, 23, 59, 30));
    });
    afterEach(() => vi.useRealTimers());

    it('ticks on the minute boundary, then every minute after', () => {
        const ticks: string[] = [];
        const stop = everyMinute(() => ticks.push(new Date().toTimeString().slice(0, 8)));

        vi.advanceTimersByTime(29_999);
        expect(ticks).toEqual([]);
        vi.advanceTimersByTime(1);
        expect(ticks).toEqual(['00:00:00']);
        vi.advanceTimersByTime(60_000);
        expect(ticks).toEqual(['00:00:00', '00:01:00']);
        stop();
    });

    it('re-aligns to the boundary after the clock jumps', () => {
        const ticks: number[] = [];
        const stop = everyMinute(() => ticks.push(new Date().getSeconds()));

        vi.advanceTimersByTime(30_000); // 00:00:00
        vi.setSystemTime(new Date(2026, 11, 14, 0, 0, 20)); // an NTP correction
        vi.advanceTimersByTime(60_000);
        vi.advanceTimersByTime(60_000);
        expect(ticks.at(-1)).toBe(0);
        stop();
    });

    it('stops ticking once stopped', () => {
        const onTick = vi.fn();
        everyMinute(onTick)();
        vi.advanceTimersByTime(5 * 60_000);
        expect(onTick).not.toHaveBeenCalled();
        expect(vi.getTimerCount()).toBe(0);
    });
});

describe('clock', () => {
    it('is the current time when read outside a reactive context', () => {
        vi.useFakeTimers();
        vi.setSystemTime(new Date(2026, 11, 14, 8, 0));
        expect(clock.now.getHours()).toBe(8);
        vi.useRealTimers();
    });
});

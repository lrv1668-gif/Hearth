import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
    calendarLabel,
    eventDateKey,
    eventDays,
    eventTime,
    formatTime,
    localClock,
    poll,
    providerLabel,
    stripHtml,
} from './utils';

describe('stripHtml', () => {
    it('strips tags', () => {
        expect(stripHtml('<p>Hello <b>world</b></p>')).toBe('Hello world');
    });

    it('collapses repeated whitespace', () => {
        expect(stripHtml('a   b\n\nc')).toBe('a b c');
    });

    it('trims leading and trailing whitespace', () => {
        expect(stripHtml('  <div> padded </div>  ')).toBe('padded');
    });
});

describe('providerLabel', () => {
    it('maps google to Google Calendar', () => {
        expect(providerLabel('google')).toBe('Google Calendar');
    });

    it('maps ics to Subscribed calendar', () => {
        expect(providerLabel('ics')).toBe('Subscribed calendar');
    });

    it('passes through unknown providers unchanged', () => {
        expect(providerLabel('outlook')).toBe('outlook');
    });
});

describe('calendarLabel', () => {
    it('uses the calendar name when there is one', () => {
        expect(calendarLabel({ calendar_name: 'Family', provider: 'ics' })).toBe('Family');
    });

    it('falls back to the provider', () => {
        expect(calendarLabel({ calendar_name: null, provider: 'google' })).toBe('Google Calendar');
    });
});

describe('formatTime', () => {
    it('omits minutes on the hour', () => {
        expect(formatTime('13:00')).toBe('1PM');
    });

    it('zero-pads non-zero minutes', () => {
        expect(formatTime('13:05')).toBe('1:05PM');
    });

    it('treats hour 0 as 12AM', () => {
        expect(formatTime('00:00')).toBe('12AM');
    });

    it('treats hour 12 as 12PM', () => {
        expect(formatTime('12:00')).toBe('12PM');
    });
});

describe('eventDateKey', () => {
    it('returns empty string when start is missing', () => {
        expect(eventDateKey({ start: undefined, is_all_day: false })).toBe('');
        expect(eventDateKey({ start: null, is_all_day: true })).toBe('');
    });

    it('all-day event slices the date directly, avoiding UTC shift', () => {
        expect(eventDateKey({ start: '2026-06-15T00:00:00Z', is_all_day: true })).toBe('2026-06-15');
    });
});

describe('eventDays', () => {
    it('uses the days the service sent, so a multi-day event lists each one', () => {
        const days = ['2026-12-11', '2026-12-12', '2026-12-13'];
        expect(eventDays({ start: '2026-12-11', is_all_day: true, days })).toEqual(days);
    });

    it('trusts an empty list from the service', () => {
        expect(eventDays({ start: '2026-12-11', is_all_day: true, days: [] })).toEqual([]);
    });

    it('falls back to the start day when there are none', () => {
        expect(eventDays({ start: '2026-12-11', is_all_day: true })).toEqual(['2026-12-11']);
        expect(eventDays({ start: '2026-12-11T09:00', is_all_day: false })).toEqual(['2026-12-11']);
        expect(eventDays({ start: null, is_all_day: false })).toEqual([]);
    });
});

describe('localClock and eventTime', () => {
    it('reads the clock of the viewer, not the clock written in the string', () => {
        // The same instant written in two zones is one local time
        const west = '2026-12-11T09:30:00-07:00';
        const utc = '2026-12-11T16:30:00Z';
        expect(localClock(west)).toBe(localClock(utc));
        const d = new Date(utc);
        expect(localClock(west)).toBe(
            `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`
        );
        expect(eventTime({ start: west, is_all_day: false })).toBe(formatTime(localClock(utc)));
    });

    it('formats a timed event as 12-hour time', () => {
        expect(eventTime({ start: '2026-12-11T09:30', is_all_day: false })).toBe('9:30AM');
        expect(eventTime({ start: '2026-12-11T16:00', is_all_day: false })).toBe('4PM');
    });

    it('has no time for all-day or undated events', () => {
        expect(eventTime({ start: '2026-12-11', is_all_day: true })).toBeNull();
        expect(eventTime({ start: null, is_all_day: false })).toBeNull();
    });
});

describe('poll', () => {
    beforeEach(() => vi.useFakeTimers());
    afterEach(() => vi.useRealTimers());

    it('does not call fn immediately', () => {
        const fn = vi.fn();
        poll(fn, 1000);
        expect(fn).not.toHaveBeenCalled();
    });

    it('calls fn once per interval', () => {
        const fn = vi.fn();
        poll(fn, 1000);
        vi.advanceTimersByTime(3000);
        expect(fn).toHaveBeenCalledTimes(3);
    });

    it('stops calling fn after cleanup', () => {
        const fn = vi.fn();
        const stop = poll(fn, 1000);
        vi.advanceTimersByTime(1000);
        stop();
        vi.advanceTimersByTime(5000);
        expect(fn).toHaveBeenCalledTimes(1);
    });
});

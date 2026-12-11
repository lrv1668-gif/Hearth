import { beforeEach, describe, expect, it } from 'vitest';
import { mockFetch } from '#lib/test/fetch.ts';
import { loadTimetable, timetableStore } from './TimetableStore.svelte.ts';
import { household } from './HouseholdStore.svelte.ts';

const { fetchMock } = mockFetch();
const timetables = [{ stop_key: 's-1', stop_name: 'Home', window_start: 'a', window_end: 'b', lines: [] }];

let upstreamUp = true;

beforeEach(() => {
    upstreamUp = true;
    timetableStore.timetables = [];
    timetableStore.error = false;
    // The household's stops come from Display; the timetable call answers or fails per test
    fetchMock.mockImplementation(async (input) => {
        const path = new URL(String(input), 'http://hearth').pathname;
        if (path === '/display/household') {
            const saved = { rss_feeds: [], train_stops: [{ label: 'Home', stop_key: 's-1', line_filter: null }] };
            return new Response(JSON.stringify(saved), { status: 200 });
        }
        if (path === '/trains/timetable' && upstreamUp)
            return new Response(JSON.stringify(timetables), { status: 200 });
        throw new TypeError('Failed to fetch');
    });
});

describe('loadTimetable', () => {
    it('fills the store', async () => {
        await loadTimetable();
        expect(timetableStore.timetables).toEqual(timetables);
        expect(timetableStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        upstreamUp = false;
        await loadTimetable();
        expect(timetableStore.error).toBe(true);
    });

    it('keeps the timetable and no error when a later load fails', async () => {
        await loadTimetable();
        upstreamUp = false;
        await loadTimetable();
        expect(timetableStore.error).toBe(false);
        expect(timetableStore.timetables).toEqual(timetables);
    });

    it('is empty, not an error, with no stops followed', async () => {
        await loadTimetable(); // loads the household once
        household.trainStops = [];
        await loadTimetable();
        expect(timetableStore.timetables).toEqual([]);
        expect(timetableStore.error).toBe(false);
    });
});

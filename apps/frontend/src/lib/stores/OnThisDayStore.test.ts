import { beforeEach, describe, expect, it } from 'vitest';
import { mockFetch } from '#lib/test/fetch.ts';
import { onThisDayStore, loadOnThisDay } from './OnThisDayStore.svelte.ts';

const { respond, unreachable } = mockFetch();

beforeEach(() => {
    onThisDayStore.day = null;
    onThisDayStore.error = false;
});

describe('loadOnThisDay', () => {
    it('fills the store', async () => {
        respond(200, { date: '2026-12-10', events: [] });
        await loadOnThisDay();
        expect(onThisDayStore.day?.date).toBe('2026-12-10');
        expect(onThisDayStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        unreachable();
        await loadOnThisDay();
        expect(onThisDayStore.error).toBe(true);
    });

    it('keeps the data and no error when a later load fails', async () => {
        respond(200, { date: '2026-12-10', events: [] });
        await loadOnThisDay();
        unreachable();
        await loadOnThisDay();
        expect(onThisDayStore.error).toBe(false);
        expect(onThisDayStore.day?.date).toBe('2026-12-10');
    });
});

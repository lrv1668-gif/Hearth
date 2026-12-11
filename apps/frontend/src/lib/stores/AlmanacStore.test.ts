import { beforeEach, describe, expect, it } from 'vitest';
import { mockFetch } from '#lib/test/fetch.ts';
import { almanacStore, loadAlmanac } from './AlmanacStore.svelte.ts';

const { respond, unreachable } = mockFetch();

beforeEach(() => {
    almanacStore.almanac = null;
    almanacStore.error = false;
});

describe('loadAlmanac', () => {
    it('fills the store', async () => {
        respond(200, { season: { name: 'Winter' }, daylight: null, frost: null, note: null });
        await loadAlmanac();
        expect(almanacStore.almanac?.note).toBe(null);
        expect(almanacStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        unreachable();
        await loadAlmanac();
        expect(almanacStore.error).toBe(true);
    });

    it('keeps the data and no error when a later load fails', async () => {
        respond(200, { season: { name: 'Winter' }, daylight: null, frost: null, note: null });
        await loadAlmanac();
        unreachable();
        await loadAlmanac();
        expect(almanacStore.error).toBe(false);
        expect(almanacStore.almanac?.note).toBe(null);
    });
});

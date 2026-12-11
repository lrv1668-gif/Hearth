import { beforeEach, describe, expect, it } from 'vitest';
import { mockFetch } from '#lib/test/fetch.ts';
import { birdsStore, loadBirds } from './BirdsStore.svelte.ts';

const { respond, unreachable } = mockFetch();

beforeEach(() => {
    birdsStore.sightings = [];
    birdsStore.error = false;
});

describe('loadBirds', () => {
    it('fills the store', async () => {
        respond(200, [{ species_code: 'x', common_name: 'Robin' }]);
        await loadBirds();
        expect(birdsStore.sightings.length).toBe(1);
        expect(birdsStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        unreachable();
        await loadBirds();
        expect(birdsStore.error).toBe(true);
    });

    it('keeps the data and no error when a later load fails', async () => {
        respond(200, [{ species_code: 'x', common_name: 'Robin' }]);
        await loadBirds();
        unreachable();
        await loadBirds();
        expect(birdsStore.error).toBe(false);
        expect(birdsStore.sightings.length).toBe(1);
    });
});

import { beforeEach, describe, expect, it } from 'vitest';
import { mockFetch } from '#lib/test/fetch.ts';
import { sportsStore, loadSports } from './SportsStore.svelte.ts';

const { respond, unreachable } = mockFetch();

beforeEach(() => {
    sportsStore.teams = [];
    sportsStore.error = false;
});

describe('loadSports', () => {
    it('fills the store', async () => {
        respond(200, { teams: [{ team: { id: 't' } }], next_poll_seconds: 30 });
        await loadSports();
        expect(sportsStore.teams.length).toBe(1);
        expect(sportsStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        unreachable();
        await loadSports();
        expect(sportsStore.error).toBe(true);
    });

    it('keeps the data and no error when a later load fails', async () => {
        respond(200, { teams: [{ team: { id: 't' } }], next_poll_seconds: 30 });
        await loadSports();
        unreachable();
        await loadSports();
        expect(sportsStore.error).toBe(false);
        expect(sportsStore.teams.length).toBe(1);
    });
});

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { LastPlayed } from '#lib/api.ts';
import { mockFetch } from '#lib/test/fetch.ts';
import { lastPlayedStore, loadLastPlayed } from './LastPlayedStore.svelte.ts';

const { respond, unreachable } = mockFetch();
const card: LastPlayed = { track: null, top_artist: 'Artist' };

beforeEach(() => {
    vi.stubGlobal(
        'Image',
        class {
            src = '';
            decode = () => Promise.resolve();
        }
    );
    lastPlayedStore.lastPlayed = null;
    lastPlayedStore.connection = 'connected';
    lastPlayedStore.error = false;
});

describe('loadLastPlayed', () => {
    it('fills the card', async () => {
        respond(200, card);
        await loadLastPlayed();
        expect(lastPlayedStore.lastPlayed).toEqual(card);
        expect(lastPlayedStore.error).toBe(false);
    });

    it('records a missing login instead of an error', async () => {
        respond(401);
        await loadLastPlayed();
        expect(lastPlayedStore.connection).toBe('disconnected');
        expect(lastPlayedStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        unreachable();
        await loadLastPlayed();
        expect(lastPlayedStore.error).toBe(true);
    });

    it('keeps the card and no error when a later load fails', async () => {
        respond(200, card);
        await loadLastPlayed();
        unreachable();
        await loadLastPlayed();
        expect(lastPlayedStore.lastPlayed).toEqual(card);
        expect(lastPlayedStore.error).toBe(false);
    });
});

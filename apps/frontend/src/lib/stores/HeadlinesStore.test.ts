import { beforeEach, describe, expect, it } from 'vitest';
import { mockFetch } from '#lib/test/fetch.ts';
import { headlinesStore, loadHeadlines } from './HeadlinesStore.svelte.ts';
import { household } from './HouseholdStore.svelte.ts';

const { fetchMock } = mockFetch();
const headlines = [{ title: 'Story', feed_title: 'BBC', published_at: null }];

let upstreamUp = true;

beforeEach(() => {
    upstreamUp = true;
    headlinesStore.headlines = [];
    headlinesStore.error = false;
    // The household's feeds come from Display; the headlines call answers or fails per test
    fetchMock.mockImplementation(async (input) => {
        const path = new URL(String(input), 'http://hearth').pathname;
        if (path === '/display/household') {
            const saved = { rss_feeds: [{ title: 'BBC', url: 'https://bbc.example/rss' }], train_stops: [] };
            return new Response(JSON.stringify(saved), { status: 200 });
        }
        if (path === '/rss/headlines' && upstreamUp) return new Response(JSON.stringify(headlines), { status: 200 });
        throw new TypeError('Failed to fetch');
    });
});

describe('loadHeadlines', () => {
    it('fills the store', async () => {
        await loadHeadlines();
        expect(headlinesStore.headlines).toEqual(headlines);
        expect(headlinesStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        upstreamUp = false;
        await loadHeadlines();
        expect(headlinesStore.error).toBe(true);
    });

    it('keeps the headlines and no error when a later load fails', async () => {
        await loadHeadlines();
        upstreamUp = false;
        await loadHeadlines();
        expect(headlinesStore.error).toBe(false);
        expect(headlinesStore.headlines).toEqual(headlines);
    });

    it('is empty, not an error, with no feeds followed', async () => {
        await loadHeadlines(); // loads the household once
        household.rssFeeds = [];
        await loadHeadlines();
        expect(headlinesStore.headlines).toEqual([]);
        expect(headlinesStore.error).toBe(false);
    });
});

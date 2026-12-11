import { beforeEach, describe, expect, it } from 'vitest';
import { mockFetch } from '#lib/test/fetch.ts';
import { dailyQuoteStore, loadDailyQuote } from './DailyQuoteStore.svelte.ts';

const { respond, unreachable } = mockFetch();
const quote = { q: 'Be here now', a: 'Anon' };

beforeEach(() => {
    dailyQuoteStore.quote = null;
    dailyQuoteStore.error = false;
});

describe('loadDailyQuote', () => {
    it('fills the quote', async () => {
        respond(200, quote);
        await loadDailyQuote();
        expect(dailyQuoteStore.quote).toEqual(quote);
        expect(dailyQuoteStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        unreachable();
        await loadDailyQuote();
        expect(dailyQuoteStore.error).toBe(true);
    });

    it('keeps the quote and no error when a later load fails', async () => {
        respond(200, quote);
        await loadDailyQuote();
        unreachable();
        await loadDailyQuote();
        expect(dailyQuoteStore.quote).toEqual(quote);
        expect(dailyQuoteStore.error).toBe(false);
    });
});

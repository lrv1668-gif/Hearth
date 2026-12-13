import { describe, expect, it } from 'vitest';
import { moonPath, nextPhaseText } from './moon.ts';

describe('moonPath', () => {
    it('lights the right side while waxing and the left while waning', () => {
        expect(moonPath(0.25)).toContain('A 40,40 0 0 1 0,40');
        expect(moonPath(0.75)).toContain('A 40,40 0 0 0 0,40');
    });

    it('draws a full disc at full moon', () => {
        expect(moonPath(0.5, 10)).toBe('M 0,-10 A 10,10 0 0 0 0,10 A 10,10 0 0 0 0,-10 Z');
    });
});

describe('nextPhaseText', () => {
    it('says day for one and days otherwise', () => {
        expect(nextPhaseText({ next_phase: 'Full Moon', days_until_next_phase: 1 })).toBe('Full Moon in 1 day');
        expect(nextPhaseText({ next_phase: 'New Moon', days_until_next_phase: 4 })).toBe('New Moon in 4 days');
    });
});

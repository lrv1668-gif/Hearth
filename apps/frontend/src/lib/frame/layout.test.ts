import { describe, expect, it } from 'vitest';
import { allocateLines, fitFontSize, hasRoom, itemsThatFit } from './layout.ts';

describe('allocateLines', () => {
    it('gives an empty widget one line and its share to the others', () => {
        const all = allocateLines(['today', 'week'], 12);
        const lines = allocateLines(['today', 'week'], 12, new Set(['today']));
        expect(lines.get('today')).toBe(1.2);
        expect(lines.get('week')).toBeCloseTo(all.get('week')! * 2 - 1.2);
        expect(allocateLines(['countdowns', 'week'], 12, new Set(['countdowns'])).get('countdowns')).toBe(1.2);
    });

    it('gives a lone widget the whole column minus its heading', () => {
        expect(allocateLines(['today'], 12).get('today')).toBeCloseTo(10.95);
    });

    it('gives fixed-height widgets their size and splits the rest between the others', () => {
        const lines = allocateLines(['arc', 'today', 'week'], 12);
        expect(lines.get('arc')).toBe(1.7);
        expect(lines.get('today')).toBeCloseTo(lines.get('week')!);
        expect(lines.get('today')!).toBeLessThan(5);
    });

    it('treats countdown stamps as fixed height', () => {
        expect(allocateLines(['countdowns', 'today'], 12).get('countdowns')).toBe(4.5);
    });

    it('gives Last Played its album square and the rest to its neighbour', () => {
        const lines = allocateLines(['last-played', 'today'], 20);
        expect(lines.get('last-played')).toBe(5.3);
        expect(lines.get('today')).toBeCloseTo(20 - 2 * 1.05 - 0.85 - 5.3);
    });

    it('lifts a list widget to the least it renders and splits the rest between the others', () => {
        // 16.4 lines less three headings, two gaps and Last Played's 5.3: 6.25 to share,
        // ~3.1 each — short of the timetable's caption and first row (3.4).
        const lines = allocateLines(['sports', 'timetable', 'last-played'], 16.4);
        expect(lines.get('timetable')).toBe(3.4);
        expect(lines.get('sports')).toBeCloseTo(16.4 - 3 * 1.05 - 2 * 0.85 - 5.3 - 3.4);
    });

    it('leaves out the last list widgets when the column can’t give them their least', () => {
        // The landscape column that clipped Last Played: 5.2 lines for the two lists, 6.2 needed
        const lines = allocateLines(['sports', 'timetable', 'last-played'], 15.3);
        expect(lines.get('timetable')).toBe(0);
        expect(hasRoom('timetable', lines.get('timetable')!)).toBe(false);
        expect(hasRoom('sports', lines.get('sports')!)).toBe(true);
        expect(hasRoom('last-played', lines.get('last-played')!)).toBe(true);
    });

    it('never overruns the column', () => {
        const heights = (column: Parameters<typeof allocateLines>[0], total: number) => {
            const lines = allocateLines(column, total);
            const shown = column.filter((id) => hasRoom(id, lines.get(id)!));
            return shown.reduce((sum, id) => sum + lines.get(id)! + 1.05, 0) + Math.max(0, shown.length - 1) * 0.85;
        };
        for (const total of [8, 10, 12, 15.3, 24]) {
            expect(heights(['sports', 'timetable', 'last-played'], total)).toBeLessThanOrEqual(total + 1e-9);
            expect(heights(['headlines', 'almanac', 'quote'], total)).toBeLessThanOrEqual(total + 1e-9);
        }
    });

    it('never hands out negative space', () => {
        expect(allocateLines(['today', 'week', 'quote'], 2).get('today')).toBe(0);
    });
});

describe('itemsThatFit', () => {
    it('floors to whole items but always shows one', () => {
        expect(itemsThatFit(5, 2)).toBe(2);
        expect(itemsThatFit(0, 2)).toBe(1);
    });
});

describe('fitFontSize', () => {
    it('finds the largest size that still fits', () => {
        expect(fitFontSize((px) => px <= 87, 22, 200)).toBe(87);
    });

    it('stops at the bounds', () => {
        expect(fitFontSize(() => true, 22, 200)).toBe(200);
        expect(fitFontSize(() => false, 22, 200)).toBe(22);
    });

    it('works on fractional bounds from a scaled frame', () => {
        expect(fitFontSize((px) => px <= 50, 10.5, 99.9)).toBe(50);
    });
});

describe('hasRoom', () => {
    it('leaves out a list widget squeezed below the least it renders', () => {
        expect(hasRoom('today', 1.4)).toBe(false);
        expect(hasRoom('today', 2)).toBe(true);
        expect(hasRoom('quote', 2)).toBe(false);
        expect(hasRoom('quote', 3)).toBe(true);
    });

    it('always keeps a fixed-height or empty widget', () => {
        expect(hasRoom('countdowns', 1.2)).toBe(true);
        expect(hasRoom('today', 1.2, new Set(['today']))).toBe(true);
    });
});

import { describe, expect, it } from 'vitest';
import { recurrenceLabel } from './recurrence.ts';

const rule = (unit: string | null, interval: number | null = null, days: string | null = null) => ({
    recurrence_unit: unit as 'day' | 'week' | 'month' | null,
    recurrence_interval: interval,
    recurrence_days: days,
});

describe('recurrenceLabel', () => {
    it('is empty when the task does not repeat', () => {
        expect(recurrenceLabel(rule(null))).toBe('');
        expect(recurrenceLabel(rule(null), 'short')).toBe('');
    });

    it.each([
        [rule('day', 1), 'Daily', 'Daily'],
        [rule('day', 3), 'Every 3 days', 'Every 3d'],
        [rule('week', 1), 'Weekly', 'Weekly'],
        [rule('week', 2), 'Bi-weekly', 'Bi-weekly'],
        [rule('week', 1, 'MO,WE'), 'Weekly · MO,WE', 'MO,WE'],
        [rule('week', 3, 'FR'), 'Every 3 weeks · FR', 'FR'],
        [rule('month', 1), 'Monthly', 'Monthly'],
        [rule('month', 3), 'Every 3 months', 'Every 3mo'],
        [rule('month', 12), 'Yearly', 'Every 12mo'],
    ])('words %j as long %s / short %s', (task, long, short) => {
        expect(recurrenceLabel(task)).toBe(long);
        expect(recurrenceLabel(task, 'long')).toBe(long);
        expect(recurrenceLabel(task, 'short')).toBe(short);
    });
});

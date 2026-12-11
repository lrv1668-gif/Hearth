import type { Task } from '#lib/api.ts';

/**
 * A task's repeat rule in words, or '' when it doesn't repeat. `long` is the editor's
 * ("Every 3 days", "Weekly · MO,WE", "Yearly"); `short` fits the agenda row ("Every 3d", "MO,WE").
 */
export function recurrenceLabel(
    task: Pick<Task, 'recurrence_unit' | 'recurrence_interval' | 'recurrence_days'>,
    style: 'short' | 'long' = 'long'
): string {
    if (!task.recurrence_unit) return '';
    const long = style === 'long';
    const n = task.recurrence_interval ?? 1;
    if (task.recurrence_unit === 'day') return n === 1 ? 'Daily' : long ? `Every ${n} days` : `Every ${n}d`;
    if (task.recurrence_unit === 'week') {
        if (task.recurrence_days) {
            if (!long) return task.recurrence_days;
            return `${n === 1 ? 'Weekly' : `Every ${n} weeks`} · ${task.recurrence_days}`;
        }
        return n === 2 ? 'Bi-weekly' : 'Weekly';
    }
    if (task.recurrence_unit === 'month') {
        if (long && n === 12) return 'Yearly';
        return n === 1 ? 'Monthly' : long ? `Every ${n} months` : `Every ${n}mo`;
    }
    return '';
}

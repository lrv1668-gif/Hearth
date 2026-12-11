export function stripHtml(html: string): string {
    return html
        .replace(/<[^>]*>/g, ' ')
        .replace(/\s+/g, ' ')
        .trim();
}

export function providerLabel(provider: string): string {
    if (provider === 'google') return 'Google Calendar';
    if (provider === 'ics') return 'Subscribed calendar';
    return provider;
}

/** Where a calendar item came from: its calendar's name when it has one (a subscribed
 *  calendar's, e.g. "Family"), else its provider. */
export function calendarLabel(item: { calendar_name?: string | null; provider: string }): string {
    return item.calendar_name || providerLabel(item.provider);
}

/**
 * Returns "YYYY-MM-DD" for a Date in local time.
 */
export function localDateKey(d: Date): string {
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/**
 * Returns "YYYY-MM-DD" for a CalendarItem in local time.
 *
 * All-day events: slices the date string directly — avoids the UTC midnight shift
 * that new Date("YYYY-MM-DD") causes in negative UTC offset timezones.
 *
 * Timed events: ISO string with timezone offset → new Date() converts to local time
 * correctly in all browsers, so dateKey arithmetic is safe.
 */
export function eventDateKey(event: { start?: string | null; is_all_day: boolean }): string {
    if (!event.start) return '';
    if (event.is_all_day) return event.start.slice(0, 10);
    return localDateKey(new Date(event.start));
}

/**
 * Every "YYYY-MM-DD" day an event occurs on, in the household's time zone — a Fri–Sun trip
 * lists all three. The Calendar service works these out (`days`); an item without them
 * (an older service) falls back to its start day.
 */
export function eventDays(event: { start?: string | null; is_all_day: boolean; days?: string[] | null }): string[] {
    if (event.days) return event.days;
    const key = eventDateKey(event);
    return key ? [key] : [];
}

/** "HH:MM" (24-hour) of a timestamp in local time. */
export function localClock(time: string | Date): string {
    const d = typeof time === 'string' ? new Date(time) : time;
    return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
}

/**
 * When a timed event starts, as "4PM" or "4:30PM" in local time, or null for all-day events
 * and ones with no start. Every view of an event's time goes through this, so a calendar in
 * another time zone reads the same everywhere.
 */
export function eventTime(event: { start?: string | null; is_all_day: boolean }): string | null {
    if (event.is_all_day || !event.start) return null;
    return formatTime(localClock(event.start));
}

/**
 * Converts a 24-hour "HH:MM" string to 12-hour local format, e.g. "4:00PM".
 * The minutes are cut off if they're 0, e.g. 13:00 become 1PM.
 * @param time The time in the HH:MM format, in 24-hour time.
 */
export function formatTime(time: string): string {
    const [h, m] = time.split(':').map(Number);
    const period = h >= 12 ? 'PM' : 'AM';
    const hour = h % 12 || 12;

    if (m !== 0) {
        return `${hour}:${String(m).padStart(2, '0')}${period}`;
    }

    return `${hour}${period}`;
}

export const SECOND = 1000;
export const MINUTE = 60 * SECOND;

/**
 * Calls `fn` every `ms` milliseconds and returns a function that stops it. Return it from
 * `onMount` so the interval is cleared on unmount. Does not call `fn` immediately — the
 * caller does the first load itself (usually to drive a skeleton via its promise).
 */
export function poll(fn: () => unknown, ms: number): () => void {
    const id = setInterval(fn, ms);
    return () => clearInterval(id);
}

// Fitting content to the frame: the canvas scale, line budgets for columns and
// slots, and type that grows to fill its box.
import type { FrameWidgetId } from '#lib/constants/frameWidgets.ts';
import { getContext, setContext } from 'svelte';

const FRAME_SCALE = Symbol('frame-scale');

/** Shares the frame's scale with the components below (call during init). */
export function setFrameScale(scale: () => number) {
    setContext(FRAME_SCALE, scale);
}

/** The frame's scale for px thresholds measured in JS — 1 outside the frame. */
export function getFrameScale(): () => number {
    return getContext<(() => number) | undefined>(FRAME_SCALE) ?? (() => 1);
}

/* ── Column space ─────────────────────────────────────────────────────────────
   Frame widgets size their lists in "lines": one line of frame body text (48px).
   FrameDaily measures the real column height and body line height at render
   time (so font presets are accounted for); COLUMN_LINES is only the fallback —
   ~15 lines landscape, ~24 portrait at the default font, below the masthead. Every widget pays for its kicker, gaps sit between widgets, and
   fixed-height widgets (the arc, the moon, the countdown stamps) take what they
   need — the rest is split evenly between the widgets whose lists can grow.   */
export const COLUMN_LINES = { landscape: 15, portrait: 24 } as const;
const HEADING_LINES = 1.05;
const GAP_LINES = 0.85;
// Last Played is a 5-line album square plus its 3px border, whatever the column has.
const FIXED_LINES: Partial<Record<FrameWidgetId, number>> = {
    arc: 1.7,
    moon: 2.7,
    countdowns: 4.5,
    'last-played': 5.3,
    photo: 7.4,
    // One event (year, three lines of text) and the Wikipedia credit
    'on-this-day': 6.2,
};

// An empty widget shows one line of FrameEmpty; the rest of its share goes to the others.
const EMPTY_LINES = 1.2;

/** Below this many lines a list widget would show its kicker over nothing (the section
 *  clips it), so a column too full for it leaves it out instead. */
const MIN_FLEXIBLE_LINES = 2;

/* The least a list widget renders whatever its share — its first item always shows (and
   Almanac's season block, Departures' caption) — measured in lines at the reference size.
   A widget given less would overrun its share and push the column's last widget off the
   panel, so it's given at least this, or left out. Others take MIN_FLEXIBLE_LINES. */
const MIN_LINES: Partial<Record<FrameWidgetId, number>> = {
    // One team: name, result and next game
    sports: 2.8,
    // The "Scheduled · 7–9 PM" caption and one line's row
    timetable: 3.4,
    // One story: two title lines and its source
    headlines: 3.2,
    // The season, its bar and the next marker
    almanac: 3.3,
    // Two quote lines and the attribution
    quote: 3,
};

const minLinesOf = (id: FrameWidgetId) => MIN_LINES[id] ?? MIN_FLEXIBLE_LINES;

/** Content lines (excluding its heading) each widget in a column gets. The `empty` ones
 *  (nothing to list today) take a single line, so their room goes to the widgets that
 *  have something to show rather than standing blank. Fixed-height widgets take their
 *  size; the rest is split evenly between the list widgets, except that one whose even
 *  share is below its minimum (MIN_LINES) gets that minimum and the others split what's
 *  left. When the column can't give every list widget its minimum, the last ones get 0
 *  (hasRoom leaves them out) rather than overrunning the column. */
export function allocateLines(
    column: readonly FrameWidgetId[],
    totalLines: number,
    empty: ReadonlySet<FrameWidgetId> = new Set()
): Map<FrameWidgetId, number> {
    const fixedOf = (id: FrameWidgetId) => (empty.has(id) ? EMPTY_LINES : FIXED_LINES[id]);
    const fixed = column.reduce((sum, id) => sum + (fixedOf(id) ?? 0), 0);
    const flexible = column.filter((id) => fixedOf(id) === undefined);
    const lines = new Map(column.map((id) => [id, fixedOf(id) ?? 0]));

    // Drop list widgets from the end of the column until the rest fit at their minimums;
    // a dropped one's heading and gap are freed too.
    let kept = flexible;
    const roomFor = (ids: readonly FrameWidgetId[]) => {
        const shown = column.length - (flexible.length - ids.length);
        return totalLines - shown * HEADING_LINES - Math.max(0, shown - 1) * GAP_LINES - fixed;
    };
    while (kept.length && kept.reduce((sum, id) => sum + minLinesOf(id), 0) > roomFor(kept)) {
        kept = kept.slice(0, -1);
    }

    // Split the room evenly, lifting any widget whose share is below its minimum to it.
    let room = Math.max(0, roomFor(kept));
    let open = kept;
    while (open.length) {
        const share = room / open.length;
        const short = open.filter((id) => minLinesOf(id) > share);
        if (short.length === 0) {
            for (const id of open) lines.set(id, share);
            break;
        }
        for (const id of short) {
            lines.set(id, minLinesOf(id));
            room -= minLinesOf(id);
        }
        open = open.filter((id) => !short.includes(id));
    }
    return lines;
}

/** Whether a widget given `lines` by allocateLines has room to show anything. Fixed-height
 *  and `empty` widgets always do: allocateLines gives them their whole height first. */
export function hasRoom(id: FrameWidgetId, lines: number, empty: ReadonlySet<FrameWidgetId> = new Set()): boolean {
    return FIXED_LINES[id] !== undefined || empty.has(id) || lines >= minLinesOf(id);
}

/** Content lines a template slot of `totalLines` gives its one widget — all of it but
 *  the kicker, fixed-height widgets included (Last Played's L sleeve grows into it). */
export function slotLines(totalLines: number): number {
    return Math.max(0, totalLines - HEADING_LINES);
}

/** How many list items of `itemLines` height fit in `lines` (at least 1). */
export function itemsThatFit(lines: number, itemLines: number): number {
    return Math.max(1, Math.floor(lines / itemLines));
}

/** The largest whole size in [min, max] for which `fits(size)` holds — `min` if none does.
 *  `fits` must be monotonic (true up to some size, false beyond), like "the text fits its box". */
export function fitFontSize(fits: (size: number) => boolean, min: number, max: number): number {
    let lo = Math.ceil(min);
    let hi = Math.floor(max);
    if (!fits(lo)) return lo;
    while (lo < hi) {
        const mid = Math.ceil((lo + hi) / 2);
        if (fits(mid)) lo = mid;
        else hi = mid - 1;
    }
    return lo;
}

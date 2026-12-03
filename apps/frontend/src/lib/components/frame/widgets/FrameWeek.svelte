<script lang="ts">
    import { taskStore } from '#lib/stores/TaskStore.svelte.ts';
    import { calendarStore } from '#lib/stores/CalendarStore.svelte.ts';
    import { weekAhead, type WeekDay } from '#lib/frame/agenda.ts';
    import type { FrameSize } from '#lib/constants/frameTemplates.ts';
    import FrameEmpty from '../FrameEmpty.svelte';
    import FitZoom from '../FitZoom.svelte';

    // `size`: the template slot's size class (M or L); omitted in the free columns.
    let { now, lines, size }: { now: Date; lines: number; size?: FrameSize } = $props();

    // Entries are counted in text lines so the list fits its share of the column
    // whatever the data; ~15% goes to the gaps between days, and each "+N more"
    // uses a line. A day shows two entries, or more when the slot has room to give
    // each of the seven days more.
    type Row = { day: WeekDay; shown: WeekDay['entries']; more: number };
    function fitWeek(budget: number): { rows: Row[]; cut: boolean } {
        const perDay = Math.max(2, Math.floor(budget / 7) - 1);
        const days = weekAhead(taskStore.tasks, calendarStore.items, now);
        const out: Row[] = [];
        let left = budget;
        for (const day of days) {
            if (left <= 0) break;
            let take = Math.min(day.entries.length, perDay, left);
            // Leave room for the "+N more" line if anything is cut.
            if (take < day.entries.length && take === left) take = Math.max(1, take - 1);
            const more = day.entries.length - take;
            out.push({ day, shown: day.entries.slice(0, take), more });
            left -= take + (more > 0 ? 1 : 0);
        }
        return { rows: out, cut: out.length < days.length || out.some((r) => r.more > 0) };
    }

    // A wide template slot flows the days into two columns when one column would cut
    // the week short, doubling the room; otherwise the one column grows (FitZoom).
    let w = $state(0);
    let h = $state(0);
    const oneColumn = $derived(fitWeek(Math.max(1, Math.floor(lines * 0.85))));
    const columns = $derived(size && h > 0 && w / h > 1.8 && oneColumn.cut ? 2 : 1);
    const rows = $derived(columns === 1 ? oneColumn.rows : fitWeek(Math.floor(lines * 0.85) * columns).rows);
</script>

<!--
@component
Week Ahead for the e-paper frame: the next 7 days that have anything on them — calendar
events, Google Tasks and Hearth tasks — one row per day, two entries each (more in a roomy slot), trimmed to a line budget that
fits the slot. A wide slot flows a full week into two columns.
-->
{#if rows.length === 0}
    <!-- With either source down, an empty week is unknown rather than clear -->
    <FrameEmpty
        text={taskStore.error || calendarStore.error ? 'Tasks and events unavailable' : 'A clear week ahead'}
        small={size === undefined}
    />
{:else}
    <!-- A wide slot flows the days into two columns, each day kept whole; a narrower one
         grows them to fill what the week leaves (FitZoom). The label margin is one width
         throughout, in the label's own em (type-label on the row): room for "TOMORROW". -->
    <div bind:clientWidth={w} bind:clientHeight={h} class={size ? 'h-full' : ''}>
        {#if size && columns === 1}
            <FitZoom max={1.3}>{@render days()}</FitZoom>
        {:else}
            {@render days()}
        {/if}
    </div>
{/if}

{#snippet days()}
    <dl
        class="gap-x-16 {columns > 1 ? 'h-full' : ''}"
        style:columns={columns > 1 ? columns : undefined}
        style:column-fill="auto"
    >
        {#each rows as { day, shown, more } (day.key)}
            <div class="type-label mb-4 grid break-inside-avoid grid-cols-[7em_minmax(0,1fr)] gap-x-6">
                <dt class="type-label pt-1 font-semibold whitespace-nowrap text-(--text-2) uppercase">{day.label}</dt>
                <dd class="min-w-0">
                    {#each shown as entry, i (i)}
                        <p class="type-body truncate">
                            {#if entry.time}<span class="type-label mr-2 text-(--text-2)">
                                    {entry.time}
                                </span>{/if}{entry.title}
                        </p>
                    {/each}
                    {#if more > 0}
                        <p class="type-label text-(--text-2)">+{more} more</p>
                    {/if}
                </dd>
            </div>
        {/each}
    </dl>
{/snippet}

<script lang="ts">
    import DayArcWidget from '#lib/components/widgets/DayArcWidget.svelte';
    import { weatherStore } from '#lib/stores/WeatherStore.svelte.ts';
    import { taskStore } from '#lib/stores/TaskStore.svelte.ts';
    import { calendarStore } from '#lib/stores/CalendarStore.svelte.ts';
    import { todayMarks } from '#lib/frame/agenda.ts';
    import { dayMoments, type DayMoment } from '#lib/frame/sky.ts';
    import { getFrameScale, itemsThatFit } from '#lib/frame/layout.ts';
    import { localDateKey } from '#lib/utils.ts';
    import FitZoom from '../FitZoom.svelte';

    // `lines`: the slot's line budget.
    let { now, lines }: { now: Date; lines: number } = $props();

    // In body lines: the ribbon with its labels and the gap below them, and a moment's row.
    const ARC_LINES = 3.2;
    const ROW_LINES = 1.45;

    // A wide slot runs the moments in two columns when one won't hold them all — if each
    // column keeps room for a title (~1000px across at the reference panel size).
    const scale = getFrameScale();
    let w = $state(0);
    let h = $state(0);
    const wide = $derived(h > 0 && w / h > 1.8 && w >= 1000 * scale());
    const rows = $derived(itemsThatFit(Math.max(0, lines - ARC_LINES), ROW_LINES));

    const today = $derived(weatherStore.forecast.find((f) => f.date === localDateKey(now)) ?? null);
    const marks = $derived(todayMarks(taskStore.tasks, calendarStore.items, now));
    // When they don't all fit, the household's own marks go first, then sunrise and sunset,
    // then the golden hours and noon — and the ones kept go back into time order.
    const rank = (m: DayMoment) =>
        !m.sun ? 0 : ['Sunrise', 'Sunset', 'Golden hour', 'Solar noon', 'Golden hour ends'].indexOf(m.title) + 1;
    const all = $derived(today ? dayMoments(new Date(today.sunrise), new Date(today.sunset), marks) : []);
    const columns = $derived(wide && all.length > rows ? 2 : 1);
    const moments = $derived.by(() => {
        const room = rows * columns;
        const kept = new Set([...all].sort((a, b) => rank(a) - rank(b)).slice(0, room));
        return all.filter((m) => kept.has(m));
    });

    const clock = (d: Date) => d.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' });
</script>

<!--
@component
Today's Arc for a template slot: the Day Arc's ribbon, then the day it draws as a list —
sunrise, the golden hours, solar noon and sunset among the day's timed events and tasks —
so the slot reads as the day's timetable rather than a thin band. A wide slot runs the
list in columns. The free columns show the ribbon alone (DayArcWidget).
-->
<div bind:clientWidth={w} bind:clientHeight={h} class="h-full">
    <!-- Grows to fill the slot when the day has few moments -->
    <FitZoom>
        <div class="type-body flex flex-col gap-[0.9em]">
            <DayArcWidget hourly />
            {#if moments.length > 0}
                <ul class="gap-x-[1.5em]" style:columns style:column-fill="balance">
                    {#each moments as m (`${m.at.getTime()}:${m.title}`)}
                        <li class="flex break-inside-avoid items-baseline gap-[0.6em] pb-[0.35em]">
                            <span class="type-label w-[5.2em] shrink-0 text-right text-(--text-2) tabular-nums">
                                {clock(m.at)}
                            </span>
                            <span
                                class="min-w-0 truncate {m.sun
                                    ? 'font-(family-name:--display-family) text-(--text-2) italic'
                                    : 'font-medium text-(--text-1)'}"
                            >
                                {m.title}
                            </span>
                        </li>
                    {/each}
                </ul>
            {/if}
        </div>
    </FitZoom>
</div>

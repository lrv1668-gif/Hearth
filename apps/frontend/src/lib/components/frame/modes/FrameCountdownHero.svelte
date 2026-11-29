<script lang="ts">
    import { taskStore } from '#lib/stores/TaskStore.svelte.ts';
    import { followingCountdown, heroCountdown } from '#lib/frame/agenda.ts';
    import FrameDatePoster from '../FrameDatePoster.svelte';

    let { now, countdownId = null }: { now: Date; countdownId?: number | null } = $props();

    const countdown = $derived(heroCountdown(taskStore.tasks, now, countdownId));
    const next = $derived(countdown ? followingCountdown(taskStore.tasks, now, countdown) : null);
    const date = $derived(
        countdown?.task.due_date
            ? new Date(`${countdown.task.due_date.slice(0, 10)}T00:00`).toLocaleDateString('en-US', {
                  weekday: 'long',
                  month: 'long',
                  day: 'numeric',
              })
            : ''
    );
</script>

<!--
@component
Countdown mode for the e-paper frame: one countdown as a poster — the day count huge
in the display face (larger in portrait, which has the height for it), a short --block
rule, then the title and date, and a quiet line for the countdown after it, if any. Shows the chosen
countdown (Settings → Frame) while it's still ahead, else the next one coming up.
Flat inks only, so it takes Daily's ordered dither.
-->
<div class="absolute inset-0 flex flex-col items-center justify-center px-24 text-center">
    {#if countdown}
        {#if countdown.days === 0}
            <p class="type-poster font-(family-name:--display-family) leading-[0.9] font-semibold italic">Today</p>
        {:else}
            <p
                class="numeral type-poster font-(family-name:--display-family) leading-[0.85] font-semibold tracking-[-0.04em]"
            >
                {countdown.days}
            </p>
            <p class="type-subtitle mt-2 font-semibold tracking-[0.24em] text-(--text-2) uppercase">
                {countdown.days === 1 ? 'day to go' : 'days to go'}
            </p>
        {/if}
        <div class="my-10 h-3 w-40 bg-(--block)"></div>
        <p class="type-hero font-(family-name:--display-family) leading-tight font-medium">{countdown.task.title}</p>
        <p class="type-subtitle mt-4 text-(--text-2)">{date}</p>
        {#if next}
            <p class="type-body mt-16 text-(--text-2)">
                Then <span class="font-semibold text-(--text-1)">{next.task.title}</span>
                {next.days === 1 ? 'tomorrow' : `in ${next.days} days`}
            </p>
        {/if}
    {/if}
</div>
{#if !countdown}
    <!-- Nothing ahead: the date poster rather than a near-empty page -->
    <FrameDatePoster
        {now}
        weather={false}
        note={taskStore.error ? 'Countdowns unavailable' : 'No countdowns coming up'}
    />
{/if}

<style>
    /* Portrait has the height for a larger numeral, capped so three digits still fit its
       width at the largest text size. */
    :global(.frame.portrait) .numeral {
        font-size: min(
            calc(var(--frame-display-text) * 520px * var(--font-scale, 1) * var(--frame-scale, 1)),
            calc(540px * var(--frame-scale, 1))
        );
    }
</style>

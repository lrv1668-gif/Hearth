<script lang="ts">
    import { sportsStore } from '#lib/stores/SportsStore.svelte.ts';
    import { broadcastLabel, opponentLabel, resultLabel, resultWhen, upcomingLabel } from '#lib/sports.ts';
    import { itemsThatFit } from '#lib/frame/layout.ts';
    import type { FrameSize } from '#lib/constants/frameTemplates.ts';
    import FrameEmpty from '../FrameEmpty.svelte';
    import FitZoom from '../FitZoom.svelte';

    // `size`: the template slot's size class; omitted in the free columns.
    let { now, lines, size }: { now: Date; lines: number; size?: FrameSize } = $props();
    const small = $derived(size === undefined || size === 's');

    // A wide template slot sets the teams in two columns.
    let w = $state(0);
    let h = $state(0);
    const columns = $derived(size && h > 0 && w / h > 1.8 ? 2 : 1);
    // A team (name, result, next game) is ~3.5 lines with its gap; the last needs no gap.
    const shown = $derived(sportsStore.teams.slice(0, Math.min(4 * columns, itemsThatFit(lines + 0.5, 3.5) * columns)));
    // With a line or two to spare per team, the result and next-game lines wrap rather
    // than cut off mid-phrase (each up to two lines, ~5.5 lines a team).
    const wrap = $derived(lines + 0.5 >= Math.ceil(shown.length / columns) * 5.5);
    const fit = $derived(wrap ? 'line-clamp-2' : 'truncate');
</script>

<!--
@component
The e-paper frame's Last Result & Next Game card: each followed team's last result and next
game. A game in progress shows as "Playing now" with no score — the panel redraws every
15 minutes, so a live score would be wrong most of the time it's up.
-->
{#if sportsStore.error}
    <FrameEmpty text="Scores unavailable" {small} />
{:else if shown.length === 0}
    <FrameEmpty text="Follow a team in Settings to show its results" {small} />
{:else}
    <!-- In a slot it grows to fill what the teams leave (FitZoom) -->
    <div bind:clientWidth={w} bind:clientHeight={h} class={size ? 'h-full' : ''}>
        {#if size}
            <FitZoom>{@render teams()}</FitZoom>
        {:else}
            {@render teams()}
        {/if}
    </div>
{/if}

{#snippet teams()}
    <ul
        class="type-body grid gap-x-[1.5em] gap-y-[0.6em]"
        style:grid-template-columns="repeat({columns}, minmax(0, 1fr))"
    >
        {#each shown as t (`${t.team.league}:${t.team.id}`)}
            {@const result = resultLabel(t)}
            <li class="flex min-w-0 gap-[0.6em]">
                <!-- The abbreviation on a solid --block tab: crests dither badly to six inks. -->
                <span
                    class="type-label flex h-[1.6em] min-w-[3.2em] shrink-0 items-center justify-center bg-(--block) px-[0.3em] font-bold tracking-wide text-(--on-block)"
                >
                    {t.team.abbreviation}
                </span>
                <div class="min-w-0 flex-1">
                    <p class="truncate font-semibold text-(--text-1)">{t.team.name}</p>
                    {#if t.live}
                        {@const tv = broadcastLabel(t.live, 1)}
                        <p class="type-label {fit} text-(--text-1)">
                            Playing now {opponentLabel(t.live, t.team.id)}{#if tv}&nbsp;· on {tv}{/if}
                        </p>
                    {:else if result && t.last}
                        <p class="type-label {fit} text-(--text-1)">
                            {result} <span class="text-(--text-2)">· {resultWhen(t.last, now)}</span>
                        </p>
                    {/if}
                    {#if t.next && !t.live}
                        {@const tv = broadcastLabel(t.next, 1)}
                        <p class="type-label {fit} text-(--text-2)">
                            Next {opponentLabel(t.next, t.team.id)} ·
                            <span class="text-(--text-1)">{upcomingLabel(t.next.start, now)}</span>{#if tv}&nbsp;· {tv}{/if}
                        </p>
                    {:else if !t.live && !t.last}
                        <p class="type-label truncate text-(--text-2)">No games scheduled.</p>
                    {/if}
                </div>
            </li>
        {/each}
    </ul>
{/snippet}

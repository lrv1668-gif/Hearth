<script lang="ts">
    import type { AlmanacMoonPhase } from '#lib/api.ts';
    import { weatherStore } from '#lib/stores/WeatherStore.svelte.ts';
    import { almanacStore } from '#lib/stores/AlmanacStore.svelte.ts';
    import { moonPath, nextPhaseText } from '#lib/moon.ts';
    import { nextSunrise } from '#lib/frame/sky.ts';
    import FrameAlert from '../FrameAlert.svelte';
    import FrameEmpty from '../FrameEmpty.svelte';

    let { now }: { now: Date } = $props();

    const moon = $derived(almanacStore.almanac?.moon ?? null);
    const sunrise = $derived(nextSunrise(weatherStore.forecast, now));
    const sunriseTime = $derived(sunrise?.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' }));
    const temperature = $derived(weatherStore.current ? Math.round(weatherStore.current.temperature) : null);
</script>

{#snippet disc(phase: number, label: string, cls: string)}
    <svg viewBox="-50 -50 100 100" class={cls} aria-label={label} role="img">
        <circle
            r="46"
            fill="none"
            stroke="var(--border)"
            vector-effect="non-scaling-stroke"
            style="stroke-width: var(--stroke)"
        />
        <path d={moonPath(phase, 46)} fill="var(--text-2)" />
    </svg>
{/snippet}

{#snippet neighbour(m: AlmanacMoonPhase, when: string)}
    <!-- Only the disc takes up room, so the row centres it on the big moon; the caption hangs below. -->
    <figure class="relative">
        {@render disc(m.phase, `${when}: ${m.name}`, 'side')}
        <figcaption class="absolute top-full left-1/2 mt-5 -translate-x-1/2 whitespace-nowrap">
            <span class="type-label block font-semibold">{when}</span>
            <span class="type-label block text-(--text-2)">{m.illumination}%</span>
        </figcaption>
    </figure>
{/snippet}

<!--
@component
Night mode for the e-paper frame: a quiet page for overnight schedule rules — a large
moon in tonight's phase flanked by smaller ones for last night and tomorrow night, its
name, and one line for the next sunrise and the temperature — and the weather alert,
when there is one (frost tonight). Drawn like the dashboard's MoonPhaseView (outline in
--border, lit side in --text-2, unlit side the ground) but as a poster rather than a
widget row. The theme is whatever the frame uses; a dark one such as Night suits it best.
-->
<div class="absolute inset-0 flex flex-col items-center justify-center gap-10 text-center">
    {#if moon}
        <div class="flex items-center gap-16">
            {@render neighbour(moon.yesterday, 'Last night')}
            {@render disc(moon.phase, `Moon phase: ${moon.name}`, 'moon')}
            {@render neighbour(moon.tomorrow, 'Tomorrow')}
        </div>
        <div>
            <p class="type-hero font-(family-name:--display-family) leading-none font-medium italic">{moon.name}</p>
            <p class="type-body mt-4">{moon.illumination}% illuminated · {nextPhaseText(moon)}</p>
        </div>
    {:else}
        <FrameEmpty text="Moon phase unavailable" />
    {/if}
    {#if sunriseTime || temperature !== null}
        <p class="type-subtitle font-semibold">
            {[sunriseTime && `Sunrise ${sunriseTime}`, temperature !== null && `${temperature}°`]
                .filter(Boolean)
                .join(' · ')}
        </p>
    {/if}
    <FrameAlert class="type-body -mt-4" />
</div>

<style>
    .moon {
        width: calc(480px * var(--frame-scale, 1));
        height: calc(480px * var(--frame-scale, 1));
    }
    :global(.frame.portrait) .moon {
        width: calc(400px * var(--frame-scale, 1));
        height: calc(400px * var(--frame-scale, 1));
    }
    /* The neighbours sit level with the big moon's centre; their captions hang below. */
    figure :global(.side) {
        width: calc(160px * var(--frame-scale, 1));
        height: calc(160px * var(--frame-scale, 1));
    }
    :global(.frame.portrait) figure :global(.side) {
        width: calc(140px * var(--frame-scale, 1));
        height: calc(140px * var(--frame-scale, 1));
    }
</style>

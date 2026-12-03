<script lang="ts">
    import type { FrameSize } from '#lib/constants/frameTemplates.ts';
    import { calcMoonPhase, moonPath, upcomingPhases } from '#lib/constants/moonphase.ts';

    // `size`: the template slot's size class. L adds the lunar month ahead as a strip of
    // the next four major phases, and so does M when the slot isn't tall; S sets the name
    // a step smaller.
    let { now, size }: { now: Date; size: FrameSize } = $props();
    const large = $derived(size === 'l');

    const moon = $derived(calcMoonPhase(now));
    const phases = $derived(upcomingPhases(now));

    const shortDate = (d: Date) => d.toLocaleDateString('en-US', { weekday: 'short', month: 'short', day: 'numeric' });
</script>

{#snippet disc(phase: number, label?: string)}
    <svg viewBox="-50 -50 100 100" class="block h-full w-full" aria-label={label} role={label ? 'img' : undefined}>
        <circle r="45" fill="none" stroke="var(--border)" stroke-width="3" vector-effect="non-scaling-stroke" />
        <path d={moonPath(phase, 45)} fill="var(--block)" />
    </svg>
{/snippet}

<!--
@component
Tonight's moon for a template slot: the disc sized to the slot (container units
off the slot body), its name in the display face beside it — or below it in a tall slot
— and, in M and L, the next four major phases with their dates (beside it in a slot much
wider than tall; left out of a tall M slot). The lit side is the solid
--block ink; the free columns use the shared MoonPhaseView.
-->
<div class="moon type-body flex h-full flex-col {size === 's' ? '' : 'gap-10'}">
    <div class="hero flex min-h-0 flex-1 items-center {size === 's' ? 'gap-8' : 'gap-12'}">
        <div class="disc aspect-square shrink-0">{@render disc(moon.phase, `Moon phase: ${moon.name}`)}</div>
        <div class="min-w-0">
            <p
                class="font-(family-name:--display-family) leading-tight font-medium {large
                    ? 'type-hero'
                    : size === 's'
                      ? 'type-subtitle'
                      : 'type-title'}"
            >
                {moon.name}
            </p>
            <p class="type-body mt-3 text-(--text-2)">{moon.illumination}% illuminated</p>
            <p class="type-body text-(--text-2)">
                {moon.nextName} in {moon.nextDays} day{moon.nextDays === 1 ? '' : 's'}
            </p>
        </div>
    </div>
    {#if size !== 's'}
        <ul class="strip grid shrink-0 grid-cols-4 gap-6 border-t-3 border-(--border) pt-8 {large ? '' : 'optional'}">
            {#each phases as p (p.name)}
                <li class="flex items-center gap-4">
                    <span class="type-body h-[2.2em] w-[2.2em] shrink-0">{@render disc(p.phase)}</span>
                    <span class="min-w-0">
                        <span class="type-label block truncate font-semibold">{p.name}</span>
                        <span class="type-label block truncate text-(--text-2)">{shortDate(p.date)}</span>
                    </span>
                </li>
            {/each}
        </ul>
    {/if}
</div>

<style>
    /* The slot body is a size container (FrameDaily): the disc takes most of the hero's
       height, but never more than ~45% of the width, so the name keeps room beside it. */
    .disc {
        height: min(100%, 45cqw);
    }
    /* A tall slot (a Feature slot, a portrait quarter or Full) stacks the name under the
       disc instead, and the disc takes the width, less the room for the text below it
       (and L's strip of phases). */
    @container (aspect-ratio < 1.1) {
        .hero {
            flex-direction: column;
            justify-content: center;
            align-items: flex-start;
            gap: calc(var(--spacing) * 6);
        }
        .disc {
            height: auto;
            width: min(100cqw, calc(100cqh - 5lh));
        }
        .moon:has(.strip:not(.optional)) .disc {
            width: min(100cqw, calc(100cqh - 14lh));
        }
        .strip {
            grid-template-columns: repeat(2, minmax(0, 1fr));
        }
        .strip.optional {
            display: none;
        }
    }
    /* A banner-shaped slot sets the phases beside the moon, two by two. */
    @container (aspect-ratio > 2.5) {
        .moon {
            flex-direction: row;
            align-items: center;
        }
        .hero {
            flex: none;
            height: 100%;
        }
        .disc {
            height: 100%;
        }
        .strip {
            flex: 1;
            grid-template-columns: repeat(2, minmax(0, 1fr));
            border-top-width: 0;
            border-left-width: 3px;
            padding-top: 0;
            padding-left: calc(var(--spacing) * 10);
        }
    }
</style>

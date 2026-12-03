<script lang="ts">
    import { headlinesStore } from '#lib/stores/HeadlinesStore.svelte.ts';
    import { itemsThatFit } from '#lib/frame/layout.ts';
    import type { FrameSize } from '#lib/constants/frameTemplates.ts';
    import FitText from '../FitText.svelte';
    import FrameEmpty from '../FrameEmpty.svelte';
    import FitZoom from '../FitZoom.svelte';

    // `lines`: the line budget; `size`: the template slot's size class, omitted in the free columns.
    let { lines, size }: { lines: number; size?: FrameSize } = $props();
    // Empty states stay body-sized in the columns and S slots, like the other widgets'.
    const smallEmpty = $derived(size === undefined || size === 's');

    // A story (up to two title lines plus its source) is ~3.4 lines with its gap.
    const ITEM_LINES = 3.4;
    // A quarter with room for only one listed story sets it as a lead instead, filling the slot.
    const solo = $derived(size === 's' && itemsThatFit(lines, ITEM_LINES) < 2);
    const small = $derived(smallEmpty && !solo);
    // M and L lead with one story in the display face; it takes this share of the slot.
    const LEAD_SHARE = $derived(size === 'l' ? 0.45 : 0.4);

    // A wide M or L slot sets the lead beside the rest rather than above them, so each
    // gets the slot's full height.
    let w = $state(0);
    let h = $state(0);
    const beside = $derived(!small && h > 0 && w / h > 1.8);

    const all = $derived(headlinesStore.headlines);
    const listed = $derived(
        small
            ? all.slice(0, Math.min(6, itemsThatFit(lines, ITEM_LINES)))
            : solo
              ? []
              : all.slice(1, 1 + Math.min(5, itemsThatFit(beside ? lines : lines * (1 - LEAD_SHARE), ITEM_LINES)))
    );
    const lead = $derived(small ? undefined : all[0]);
</script>

{#snippet story(title: string, source: string)}
    <li class="min-w-0">
        <p class="line-clamp-2 font-medium text-(--text-1)">{title}</p>
        <p class="type-label truncate font-semibold tracking-[0.08em] text-(--text-2) uppercase">{source}</p>
    </li>
{/snippet}

<!--
@component
The e-paper frame's Headlines: the newest stories across the household's feeds, as the
Rss service picks them once per clock hour, so the panel redraws for news at most hourly.
S slots and the free columns list them (a quarter too short for two sets its one story as a
lead); M and L lead with the top story in the display face, broadsheet-style, above the
rest — or beside them in a slot much wider than tall.
-->
{#if headlinesStore.error}
    <FrameEmpty text="Headlines unavailable" small={smallEmpty} />
{:else if all.length === 0}
    <FrameEmpty text="Add a feed in Settings to show headlines" small={smallEmpty} />
{:else if small}
    {#snippet stories()}
        <ul class="type-body flex flex-col gap-[0.6em]">
            {#each listed as h, i (`${i}:${h.title}`)}
                {@render story(h.title, h.feed_title)}
            {/each}
        </ul>
    {/snippet}
    <!-- A quarter slot grows the list to fill what the stories leave (FitZoom) -->
    {#if size}
        <FitZoom>{@render stories()}</FitZoom>
    {:else}
        {@render stories()}
    {/if}
{:else if lead}
    <div bind:clientWidth={w} bind:clientHeight={h} class="flex h-full {beside ? 'flex-row gap-12' : 'flex-col'}">
        <div class="min-h-0 min-w-0" style:flex={beside ? '0 0 50%' : `1 0 ${listed.length ? LEAD_SHARE * 100 : 100}%`}>
            <!-- Above the list, the lead starts at its share and grows into what the list leaves -->
            <FitText min={size === 's' ? 24 : 32} max={size === 'l' ? 110 : size === 'm' ? 72 : 52} key={lead.title}>
                <p
                    class="font-(family-name:--display-family) leading-[1.1] font-medium tracking-[-0.01em] text-balance"
                >
                    {lead.title}
                </p>
                <p class="mt-[0.35em] text-[0.32em] font-semibold tracking-[0.16em] text-(--text-2) uppercase">
                    {lead.feed_title}
                </p>
            </FitText>
        </div>
        {#if listed.length > 0}
            <div class="shrink-0 bg-(--border) {beside ? 'w-[3px]' : 'my-6 h-[3px]'}"></div>
            <ul
                class="type-body flex min-h-0 min-w-0 flex-col gap-[0.6em] overflow-hidden {beside
                    ? 'flex-1 justify-center'
                    : ''}"
            >
                {#each listed as h, i (`${i}:${h.title}`)}
                    {@render story(h.title, h.feed_title)}
                {/each}
            </ul>
        {/if}
    </div>
{/if}

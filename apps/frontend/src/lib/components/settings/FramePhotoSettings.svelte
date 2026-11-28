<script lang="ts">
    import { onMount } from 'svelte';
    import { Images } from '@lucide/svelte';
    import { photoCards, photoIntervals } from '#lib/constants/frameModes.ts';
    import { settingsCardId } from '#lib/constants/settingsSections.ts';
    import { AMBIENT_POSITIONS } from '#lib/frame/settings.ts';
    import { photoAlt } from '#lib/photos.ts';
    import { frameSettings } from '#lib/stores/FrameSettingsStore.svelte.ts';
    import { ensurePhotos, photosStore } from '#lib/stores/PhotosStore.svelte.ts';
    import Button from '../ui/Button.svelte';
    import PhotoModePicker from './PhotoModePicker.svelte';
    import SegmentedControl from '../ui/SegmentedControl.svelte';
    import SettingsGroup from '../ui/SettingsGroup.svelte';
    import Spinner from '../ui/Spinner.svelte';

    // Shared with the My photos card, so an upload or delete there shows here at once
    const uploads = $derived(photosStore.uploads);

    onMount(() => {
        ensurePhotos();
    });

    // Ids that were chosen but have since been deleted don't count
    const picked = $derived(uploads.filter((u) => frameSettings.photoIds.includes(u.id)));
    const chosen = $derived(picked.length);
    // The picker grows with every upload, so it opens in a sheet; the card shows a strip of the picks.
    const STRIP_MAX = 6;
    let picking = $state(false);
</script>

<!--
@component
The frame's photo choices: how long Ambient and Photo keep a photo on the panel, where
Ambient's date and weather card sits, Photo mode's uploads (one pins it, several make an album picked from at random) and its card.
Saved with the rest of the frame settings.
-->
<div class="flex flex-col gap-5">
    <SettingsGroup title="New photo every">
        <SegmentedControl
            options={photoIntervals.map((i) => ({ value: String(i.minutes), label: i.label }))}
            value={String(frameSettings.photoIntervalMinutes)}
            onchange={(v) => (frameSettings.photoIntervalMinutes = Number(v))}
            label="New photo every"
        />
        <p class="type-caption mt-2 text-(--text-2)">
            Ambient and Photo mode on the panel. Each change is a full e-paper refresh, about 30 seconds of flashing.
        </p>
    </SettingsGroup>

    <SettingsGroup title="Ambient card">
        <!-- A 3×2 pad laid out like the frame -->
        <div
            class="grid w-fit grid-cols-3 gap-1 rounded border border-(--border) p-1"
            role="radiogroup"
            aria-label="Ambient card position"
        >
            {#each AMBIENT_POSITIONS as p (p.value)}
                {@const selected = frameSettings.ambientPosition === p.value}
                <button
                    type="button"
                    role="radio"
                    aria-checked={selected}
                    title={p.label}
                    onclick={() => (frameSettings.ambientPosition = p.value)}
                    class="type-label rounded px-3 py-1.5 transition-colors {selected
                        ? 'bg-(--accent) text-(--accent-fg)'
                        : 'text-(--text-2) hover:bg-(--surface-hi)'}"
                >
                    {p.label}
                </button>
            {/each}
        </div>
        <p class="type-caption mt-2 text-(--text-2)">Where the date and weather sit on Ambient mode’s photo.</p>
    </SettingsGroup>

    <SettingsGroup title="Photo mode">
        <p class="type-caption mb-2 text-(--text-2)">
            {#if !photosStore.loaded && photosStore.error}
                Can’t reach the Photos service to list your uploads.
            {:else if !photosStore.loaded}
                <span class="inline-flex items-center gap-1.5"><Spinner />Loading your photos…</span>
            {:else if uploads.length === 0}
                No uploads yet — add some under <a href="#{settingsCardId('My photos')}" class="underline">
                    My photos
                </a>.
            {:else if chosen === 0}
                Pick one photo to show it, several for an album, or a saved group. With none picked, Photo mode shows
                Ambient’s photos.
            {:else}
                {chosen === 1 ? 'Showing 1 photo.' : `An album of ${chosen} photos, one per refresh.`}
            {/if}
        </p>
        {#if uploads.length > 0}
            <div class="flex flex-wrap items-center gap-2">
                {#each picked.slice(0, STRIP_MAX) as u, i (u.id)}
                    <img
                        src={u.thumb_url}
                        alt={photoAlt(u, i, chosen)}
                        loading="lazy"
                        decoding="async"
                        class="size-12 rounded-lg bg-(--surface) object-cover"
                    />
                {/each}
                {#if chosen > STRIP_MAX}
                    <span class="type-label px-1 text-(--text-2) tabular-nums">+{chosen - STRIP_MAX}</span>
                {/if}
                <Button onclick={() => (picking = true)}>
                    <Images class="icon-sm" />
                    {chosen === 0 ? 'Choose photos' : 'Change'}
                </Button>
            </div>
            <PhotoModePicker bind:open={picking} {uploads} />
        {/if}
        <p class="type-label mt-4 mb-2 text-(--text-2)">Card</p>
        <SegmentedControl
            options={photoCards.map((c) => ({ value: c.value, label: c.label }))}
            value={frameSettings.photoCard}
            onchange={(v) => (frameSettings.photoCard = v)}
            label="Photo card"
        />
    </SettingsGroup>
</div>

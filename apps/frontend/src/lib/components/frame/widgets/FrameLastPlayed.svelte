<script lang="ts">
    import { Disc3 } from '@lucide/svelte';
    import { lastPlayedStore } from '#lib/stores/LastPlayedStore.svelte.ts';
    import { playedLabel } from '#lib/music.ts';
    import type { FrameSize } from '#lib/constants/frameTemplates.ts';
    import FrameEmpty from '../FrameEmpty.svelte';

    // `size`: a template slot's size class — the sleeve grows to the slot, beside the text
    // (up to the slot's height and half its width) or, when that makes it larger, above
    // it at the slot's full width. L, and M beside its sleeve, set the title larger. Omitted (the frame's columns):
    // a fixed sleeve.
    let { now, size }: { now: Date; size?: FrameSize } = $props();
    // Empty states stay body-sized in the columns and S slots, like the other widgets'.
    const small = $derived(size === undefined || size === 's');

    const track = $derived(lastPlayedStore.lastPlayed?.track ?? null);
    const topArtist = $derived(lastPlayedStore.lastPlayed?.top_artist ?? null);
    // A fixed 5-line square (its budget in lib/frame/layout.ts): big enough to read as a record
    // sleeve once dithered, and as tall as the four lines of text beside it.
    const ART_LINES = 5;
    // The text under a stacked sleeve, in body lines with the gap above it: one line each
    // for the title, artist, when and this month's artist (cut to a line when stacked) —
    // more in L for its larger title.
    const textLines = $derived(size === 'l' ? 5.8 : 4.9);
    let w = $state(0);
    let h = $state(0);
    let lineHeight = $state(0);
    const besideSide = $derived(Math.min(h, w / 2));
    const aboveSide = $derived(Math.min(w, h - textLines * lineHeight));
    // Near a tie, stacking wins: the text then gets the slot's full width.
    const stacked = $derived(!!size && lineHeight > 0 && aboveSide >= besideSide * 0.9);
    // L sets the title in the display face, and so does a wide M with text beside its sleeve.
    const titleLarge = $derived(size === 'l' || (size === 'm' && !stacked));
    const art = $derived(
        !size ? `width: ${ART_LINES}lh` : `width: ${Math.max(0, Math.floor(stacked ? aboveSide : besideSide))}px`
    );
</script>

<!--
@component
The e-paper frame's Last Played card: the latest track from the Spotify history with its
album art, when it played, and this month's top artist. History, not now-playing, so it
stays true between the frame's scheduled refreshes.
-->
{#if lastPlayedStore.connection === 'disconnected'}
    <FrameEmpty text="Connect Spotify in Settings to show what you’ve played" {small} />
{:else if lastPlayedStore.connection === 'reconnect'}
    <FrameEmpty text="Reconnect Spotify in Settings to show what you’ve played" {small} />
{:else if lastPlayedStore.error}
    <FrameEmpty text="Listening history unavailable" {small} />
{:else if !track && !topArtist}
    <FrameEmpty text="Nothing played lately" {small} />
{:else}
    <div
        bind:clientWidth={w}
        bind:clientHeight={h}
        class="type-body relative flex gap-[0.75em] {size ? 'h-full' : ''} {stacked ? 'flex-col' : ''}"
    >
        {#if size}
            <p bind:clientHeight={lineHeight} class="invisible absolute" aria-hidden="true">X</p>
        {/if}
        {#if track}
            <!-- 3px frame around the sleeve, so pale covers keep an edge on the paper. -->
            <div
                class="flex aspect-square shrink-0 items-center justify-center self-start overflow-hidden border-3 border-(--border) bg-(--block) text-(--on-block)"
                style={art}
            >
                {#if track.album_art_url}
                    <!-- Error-diffused by the renderer, like a photo, inside Daily's ordered dithering -->
                    <img
                        src={track.album_art_url}
                        alt=""
                        data-dither="diffuse"
                        class="frame-photo h-full w-full object-cover"
                    />
                {:else}
                    <Disc3 class="icon-lg" />
                {/if}
            </div>
        {/if}
        <div class="flex min-h-0 min-w-0 flex-1 flex-col">
            {#if track}
                <p
                    class="{stacked
                        ? 'truncate'
                        : 'line-clamp-2'} leading-snug font-semibold text-(--text-1) {titleLarge
                        ? 'type-title mb-2 font-(family-name:--display-family) tracking-[-0.01em]'
                        : ''}"
                >
                    {track.title}
                </p>
                <p class="type-label truncate text-(--text-2)">{track.artist}</p>
                <p class="type-label truncate text-(--text-2)">Played {playedLabel(track.played_at, now)}</p>
            {/if}
            {#if topArtist}
                <!-- Wraps to a second line rather than cutting the name off mid-word -->
                <p class="type-label {stacked ? 'truncate' : 'line-clamp-2'} text-(--text-2) {track ? 'mt-auto' : ''}">
                    This month · <span class="font-semibold text-(--text-1)">{topArtist}</span>
                </p>
            {/if}
        </div>
    </div>
{/if}

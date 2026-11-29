<script lang="ts">
    import { Disc3 } from '@lucide/svelte';
    import { lastPlayedStore } from '#lib/stores/LastPlayedStore.svelte.ts';
    import { playedLabel } from '#lib/music.ts';
    import type { FrameSize } from '#lib/constants/frameTemplates.ts';
    import FrameEmpty from '../FrameEmpty.svelte';

    // `size`: a template slot's size class — S drops the sleeve for the text alone; M and L
    // grow it to the slot's full height (up to half its width; the slot body is a size
    // container), L with a larger title. Omitted (the frame's columns): a fixed sleeve.
    let { now, size }: { now: Date; size?: FrameSize } = $props();
    // Empty states stay body-sized in the columns and S slots, like the other widgets'.
    const small = $derived(size === undefined || size === 's');

    const track = $derived(lastPlayedStore.lastPlayed?.track ?? null);
    const topArtist = $derived(lastPlayedStore.lastPlayed?.top_artist ?? null);
    // A fixed 5-line square (its budget in lib/frame/layout.ts): big enough to read as a record
    // sleeve once dithered, and as tall as the four lines of text beside it.
    const ART_LINES = 5;
    const art = $derived(size ? 'width: min(100cqh, 50cqw)' : `width: ${ART_LINES}lh`);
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
    <div class="type-body flex gap-[0.75em]">
        {#if track && size !== 's'}
            <!-- 3px frame around the sleeve, so pale covers keep an edge on the paper. -->
            <div
                class="flex aspect-square shrink-0 items-center justify-center overflow-hidden border-3 border-(--border) bg-(--block) text-(--on-block)"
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
        <div class="flex min-w-0 flex-1 flex-col">
            {#if track}
                <p
                    class="line-clamp-2 leading-snug font-semibold text-(--text-1) {size === 'l'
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
                <p class="type-label line-clamp-2 text-(--text-2) {track ? 'mt-auto' : ''}">
                    This month · <span class="font-semibold text-(--text-1)">{topArtist}</span>
                </p>
            {/if}
        </div>
    </div>
{/if}

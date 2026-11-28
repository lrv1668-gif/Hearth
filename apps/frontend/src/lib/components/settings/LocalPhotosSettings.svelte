<script lang="ts">
    import { onMount } from 'svelte';
    import { ImagePlus, Images } from '@lucide/svelte';
    import { photoAlt } from '#lib/photos.ts';
    import { ensurePhotos, photosStore } from '#lib/stores/PhotosStore.svelte.ts';
    import PhotoCollectionModal from '../modals/PhotoCollectionModal.svelte';
    import PhotoDropZone from '../PhotoDropZone.svelte';
    import PhotoUploadButton from '../PhotoUploadButton.svelte';
    import PhotoViewer from '../PhotoViewer.svelte';
    import Skeleton from '../Skeleton.svelte';
    import Button from '../ui/Button.svelte';
    import InlineMessage from '../ui/InlineMessage.svelte';

    const uploads = $derived(photosStore.uploads);
    // A row of thumbnails; past that, the last tile counts the rest and opens the collection
    const STRIP = 6;
    const shown = $derived(uploads.length > STRIP ? uploads.slice(0, STRIP - 1) : uploads);
    const more = $derived(uploads.length - shown.length);

    let managing = $state(false);
    let viewing = $state(false);
    let viewIndex = $state(0);
    let error = $state<string | null>(null);

    onMount(() => {
        ensurePhotos();
    });

    function view(index: number) {
        viewIndex = index;
        viewing = true;
    }

    const count = (n: number) => `${n} photo${n === 1 ? '' : 's'}`;
</script>

<!--
@component
The My photos card: a strip of the collection's first thumbnails (each opens the
full-size viewer), its size, and buttons to add photos or open the whole collection.
Photos can also be dropped onto the card. Reads the shared photos store.
-->
<div class="flex flex-col gap-3">
    {#if !photosStore.loaded && photosStore.error}
        <InlineMessage tone="error">
            Can’t reach the Photos service — your collection will show here once it’s back.
            <Button variant="link" onclick={() => ensurePhotos()}>Try again</Button>
        </InlineMessage>
    {:else if !photosStore.loaded}
        <div class="grid grid-cols-6 gap-2" aria-hidden="true">
            {#each { length: STRIP } as _, i (i)}
                <Skeleton class="aspect-square rounded-lg" />
            {/each}
        </div>
        <Skeleton class="h-10 w-56 rounded-full" />
        <span class="sr-only">Loading your photos…</span>
    {:else if uploads.length === 0}
        <PhotoDropZone onerror={(m) => (error = m)}>
            <div
                class="flex flex-col items-center gap-3 rounded-xl border border-dashed border-(--border) px-4 py-6 text-center"
            >
                <ImagePlus class="icon-lg text-(--text-3)" />
                <div>
                    <p class="type-body font-medium text-(--text-1)">No photos yet</p>
                    <p class="type-label text-(--text-2)">
                        Upload JPEG, PNG or WebP photos, up to 25 MB each — or drop them here.
                    </p>
                </div>
                <PhotoUploadButton label="Upload photos" onerror={(m) => (error = m)} />
            </div>
        </PhotoDropZone>
    {:else}
        <PhotoDropZone onerror={(m) => (error = m)} class="flex flex-col gap-3">
            <ul class="grid grid-cols-6 gap-2" aria-label="Your photos">
                {#each shown as p, i (p.id)}
                    <li>
                        <button
                            type="button"
                            onclick={() => view(i)}
                            class="group block aspect-square w-full cursor-zoom-in overflow-hidden rounded-lg bg-(--surface) focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-(--accent)"
                        >
                            <img
                                src={p.thumb_url}
                                alt={photoAlt(p, i, uploads.length)}
                                loading="lazy"
                                decoding="async"
                                class="h-full w-full object-cover transition-[opacity,transform] duration-300 group-hover:scale-[1.04] group-hover:opacity-90 motion-reduce:transition-none"
                            />
                        </button>
                    </li>
                {/each}
                {#if more > 0}
                    <li>
                        <button
                            type="button"
                            onclick={() => (managing = true)}
                            aria-label="See all {count(uploads.length)}"
                            class="type-label flex aspect-square w-full items-center justify-center rounded-lg border border-(--border) font-semibold text-(--text-2) tabular-nums transition-colors hover:bg-(--surface-hi) hover:text-(--text-1) focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-(--accent)"
                        >
                            +{more}
                        </button>
                    </li>
                {/if}
            </ul>
            <div class="flex flex-wrap items-center gap-2">
                <PhotoUploadButton onerror={(m) => (error = m)} />
                <Button onclick={() => (managing = true)}>
                    <Images class="icon-sm" />
                    Manage collection
                </Button>
                <span class="type-label ml-auto text-(--text-2) tabular-nums">{count(uploads.length)}</span>
            </div>
        </PhotoDropZone>
    {/if}

    {#if error}
        <InlineMessage tone="error">{error}</InlineMessage>
    {/if}
</div>

<PhotoCollectionModal bind:open={managing} onview={view} />
<PhotoViewer bind:open={viewing} bind:index={viewIndex} />

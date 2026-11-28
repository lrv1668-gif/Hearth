<script lang="ts">
    import { ImagePlus, Pin, Trash2 } from '@lucide/svelte';
    import { photoAlt } from '#lib/photos.ts';
    import { loadModes, modeStore, togglePhotoPin } from '#lib/stores/ModeStore.svelte.ts';
    import { photosStore, removePhoto } from '#lib/stores/PhotosStore.svelte.ts';
    import PhotoDeleteConfirm from '../PhotoDeleteConfirm.svelte';
    import PhotoDropZone from '../PhotoDropZone.svelte';
    import PhotoUploadButton from '../PhotoUploadButton.svelte';
    import InlineMessage from '../ui/InlineMessage.svelte';
    import Modal from '../ui/Modal.svelte';

    interface Props {
        open?: boolean;
        /** Opens the full-size viewer on the upload at this index. */
        onview: (index: number) => void;
    }

    let { open = $bindable(false), onview }: Props = $props();

    const uploads = $derived(photosStore.uploads);
    let error = $state<string | null>(null);
    // The tile asking "Delete?" — one at a time
    let confirming = $state<string | null>(null);

    $effect(() => {
        if (open) {
            error = null;
            confirming = null;
            loadModes();
        }
    });

    async function remove(id: string) {
        if (await removePhoto(id)) {
            confirming = null;
            error = null;
        } else {
            error = 'Couldn’t delete the photo — is the Photos service running?';
        }
    }

    const count = (n: number) => `${n} photo${n === 1 ? '' : 's'}`;
</script>

{#snippet errorNotice()}
    <InlineMessage tone="error">{error}</InlineMessage>
{/snippet}

<!--
@component
The whole photo collection: a grid of thumbnails that open the full-size viewer, with
"Show on frame" and a delete that asks first on each. Photos can be added with the
header's button or dropped onto the grid. Reads the shared photos store.
-->
<Modal
    bind:open
    title="Photo collection"
    subtitle={uploads.length === 0 ? 'No photos yet' : count(uploads.length)}
    size="xl"
    divided
    notice={error ? errorNotice : undefined}
>
    {#snippet actions()}
        <PhotoUploadButton onerror={(m) => (error = m)} />
    {/snippet}
    <PhotoDropZone onerror={(m) => (error = m)} class="min-h-40">
        {#if uploads.length === 0}
            <div class="flex flex-col items-center gap-2 py-12 text-center">
                <ImagePlus class="icon-lg text-(--text-3)" />
                <p class="type-label text-(--text-2)">No photos yet. Add some, or drop them here.</p>
            </div>
        {:else}
            <div class="@container">
                <ul class="grid grid-cols-2 gap-3 @sm:grid-cols-3 @xl:grid-cols-4">
                    {#each uploads as p, i (p.id)}
                        {@const pinned = modeStore.pinnedPhotoId === p.id}
                        {@const alt = photoAlt(p, i, uploads.length)}
                        <li class="flex min-w-0 flex-col gap-1">
                            <div class="group relative aspect-square overflow-hidden rounded-lg bg-(--surface)">
                                <button
                                    type="button"
                                    onclick={() => onview(i)}
                                    class="absolute inset-0 cursor-zoom-in rounded-lg focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-(--accent)"
                                >
                                    <img
                                        src={p.thumb_url}
                                        {alt}
                                        loading="lazy"
                                        decoding="async"
                                        class="h-full w-full object-cover transition-transform duration-300 group-hover:scale-[1.03] motion-reduce:transition-none"
                                    />
                                </button>
                                {#if confirming === p.id}
                                    <div class="absolute inset-0 flex items-center justify-center bg-(--bg)/90 p-2">
                                        <PhotoDeleteConfirm
                                            compact
                                            {pinned}
                                            ondelete={() => remove(p.id)}
                                            oncancel={() => (confirming = null)}
                                        />
                                    </div>
                                {:else}
                                    <button
                                        type="button"
                                        onclick={() => (confirming = p.id)}
                                        class="absolute top-1.5 right-1.5 rounded-md bg-black/60 p-1.5 text-white opacity-0 transition-opacity group-hover:opacity-100 focus-visible:opacity-100 pointer-coarse:opacity-100"
                                        aria-label="Delete {alt}"
                                    >
                                        <Trash2 class="icon-xs" />
                                    </button>
                                    <button
                                        type="button"
                                        onclick={() => togglePhotoPin(p.id)}
                                        aria-pressed={pinned}
                                        aria-label="Show {alt} on frame"
                                        title={pinned ? 'Showing on the frame — click to stop' : 'Show on frame'}
                                        class="type-caption absolute bottom-1.5 left-1.5 flex items-center gap-1 rounded-md px-2 py-1 font-semibold transition-opacity
                                            {pinned
                                            ? 'bg-(--accent) text-(--accent-fg)'
                                            : 'bg-black/60 text-white opacity-0 group-hover:opacity-100 focus-visible:opacity-100 pointer-coarse:opacity-100'}"
                                    >
                                        <Pin class="icon-xs" />
                                        <span aria-hidden="true">{pinned ? 'On frame' : 'Show on frame'}</span>
                                    </button>
                                {/if}
                            </div>
                            <p
                                class="type-caption truncate px-0.5 {p.caption ? 'text-(--text-1)' : 'text-(--text-2)'}"
                                title={p.caption ?? undefined}
                            >
                                {p.caption ?? 'No caption'}
                            </p>
                        </li>
                    {/each}
                </ul>
            </div>
            <p class="type-caption mt-4 text-(--text-2)">
                Open a photo to see it full size and edit its caption. Drop more here to add them.
            </p>
        {/if}
    </PhotoDropZone>
</Modal>

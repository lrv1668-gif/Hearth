<script lang="ts">
    import { Pin, Trash2 } from '@lucide/svelte';
    import { photoAlt } from '#lib/photos.ts';
    import { loadModes, modeStore, togglePhotoPin } from '#lib/stores/ModeStore.svelte.ts';
    import { photosStore, removePhoto } from '#lib/stores/PhotosStore.svelte.ts';
    import PhotoCaptionField from './PhotoCaptionField.svelte';
    import PhotoDeleteConfirm from './PhotoDeleteConfirm.svelte';
    import Button from './ui/Button.svelte';
    import IconButton from './ui/IconButton.svelte';
    import InlineMessage from './ui/InlineMessage.svelte';
    import Lightbox from './ui/Lightbox.svelte';

    interface Props {
        open?: boolean;
        /** The upload shown, as an index into the shared photos list. */
        index?: number;
    }

    let { open = $bindable(false), index = $bindable(0) }: Props = $props();

    const uploads = $derived(photosStore.uploads);
    const images = $derived(
        uploads.map((p, i) => ({ src: p.url, placeholder: p.thumb_url, alt: photoAlt(p, i, uploads.length) }))
    );

    let confirming = $state(false);
    let error = $state<string | null>(null);

    $effect(() => {
        if (!open) return;
        // The pin switch needs to know what the frame shows
        loadModes();
    });

    // Every photo opens on its caption, not on the last one's question
    $effect(() => {
        void index;
        void open;
        confirming = false;
        error = null;
    });

    async function remove(id: string) {
        if (await removePhoto(id)) confirming = false;
        else error = 'Couldn’t delete the photo — is the Photos service running?';
    }
</script>

<!--
@component
The photo collection's full-size viewer: an upload at a time in the shared Lightbox,
with its caption to edit, "Show on frame" and a delete that asks first. Reads and
changes the shared photos store, so every card sees what it does.
-->
<Lightbox bind:open bind:index {images} label="Photo viewer">
    {#snippet actions(i)}
        {@const photo = uploads[i]}
        {#if photo}
            {@const pinned = modeStore.pinnedPhotoId === photo.id}
            <Button
                size="sm"
                variant={pinned ? 'primary' : 'secondary'}
                aria-pressed={pinned}
                title={pinned ? 'Showing on the frame — click to stop' : 'Pin this photo to the frame'}
                onclick={() => togglePhotoPin(photo.id)}
            >
                <Pin class="icon-xs" />
                {pinned ? 'On frame' : 'Show on frame'}
            </Button>
            <IconButton label="Delete photo" onclick={() => (confirming = true)} disabled={confirming}>
                <Trash2 class="icon-sm" />
            </IconButton>
        {/if}
    {/snippet}
    {#snippet footer(i)}
        {@const photo = uploads[i]}
        {#if photo}
            {#if error}
                <InlineMessage tone="error" class="mb-2">{error}</InlineMessage>
            {/if}
            {#if confirming}
                <PhotoDeleteConfirm
                    pinned={modeStore.pinnedPhotoId === photo.id}
                    ondelete={() => remove(photo.id)}
                    oncancel={() => (confirming = false)}
                />
            {:else}
                {#key photo.id}
                    <PhotoCaptionField {photo} />
                {/key}
            {/if}
        {/if}
    {/snippet}
</Lightbox>

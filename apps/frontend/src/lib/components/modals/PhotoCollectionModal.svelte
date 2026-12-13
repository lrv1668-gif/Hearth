<script lang="ts">
    import { Check, Folder, ImagePlus, Images, Pin, Trash2 } from '@lucide/svelte';
    import { api, type PhotoGroup } from '#lib/api.ts';
    import { isUnpicked, photoAlt, photoUsage, pickPhotoIn } from '#lib/photos.ts';
    import { frameSettings } from '#lib/stores/FrameSettingsStore.svelte.ts';
    import { loadModes, modeStore, togglePhotoPin } from '#lib/stores/ModeStore.svelte.ts';
    import { photosStore, removePhoto } from '#lib/stores/PhotosStore.svelte.ts';
    import PhotoDeleteConfirm from '../PhotoDeleteConfirm.svelte';
    import PhotoDropZone from '../PhotoDropZone.svelte';
    import PhotoUploadButton from '../PhotoUploadButton.svelte';
    import Button from '../ui/Button.svelte';
    import InlineMessage from '../ui/InlineMessage.svelte';
    import Modal from '../ui/Modal.svelte';
    import SegmentedControl from '../ui/SegmentedControl.svelte';

    interface Props {
        open?: boolean;
        /** Opens the full-size viewer on the upload at this index. */
        onview: (index: number) => void;
    }

    let { open = $bindable(false), onview }: Props = $props();

    type Filter = 'all' | 'used' | 'unpicked';

    const uploads = $derived(photosStore.uploads);
    let groups = $state<PhotoGroup[]>([]);
    let filter = $state<Filter>('all');
    let error = $state<string | null>(null);
    // The tile asking "Delete?" — one at a time
    let confirming = $state<string | null>(null);

    // Select mode: tiles toggle instead of opening, and the bar deletes the lot
    let selecting = $state(false);
    let selected = $state<string[]>([]);
    let anchor = $state<string | null>(null);
    let confirmingBulk = $state(false);

    $effect(() => {
        if (open) {
            error = null;
            confirming = null;
            filter = 'all';
            endSelect();
            loadModes();
            api.photos.groups().then((g) => (groups = g));
        }
    });

    const usage = $derived(
        photoUsage(
            uploads.map((p) => p.id),
            modeStore.pinnedPhotoId,
            frameSettings.photoIds,
            groups
        )
    );
    const unpickedCount = $derived(uploads.filter((p) => isUnpicked(usage.get(p.id))).length);
    const shown = $derived(
        filter === 'all' ? uploads : uploads.filter((p) => isUnpicked(usage.get(p.id)) === (filter === 'unpicked'))
    );
    // Ambient shows every upload when it draws from them, so "not picked" isn't "never shown"
    const ambientUsesUploads = $derived(frameSettings.photoSources.includes('local'));
    const selectedPinned = $derived(selected.some((id) => usage.get(id)?.pinned));

    function endSelect() {
        selecting = false;
        selected = [];
        anchor = null;
        confirmingBulk = false;
    }

    function toggle(id: string, range: boolean) {
        selected = pickPhotoIn(
            selected,
            id,
            'several',
            shown.map((p) => p.id),
            anchor,
            range
        );
        anchor = id;
        confirmingBulk = false;
    }

    async function remove(id: string) {
        if (await removePhoto(id)) {
            confirming = null;
            error = null;
            dropFromGroups([id]);
        } else {
            error = 'Couldn’t delete the photo — is the Photos service running?';
        }
    }

    // One at a time: each delete may unpin the frame, and parallel unpins would race
    async function removeSelected() {
        const ids = [...selected];
        const gone: string[] = [];
        for (const id of ids) {
            try {
                if (await removePhoto(id)) gone.push(id);
            } catch {
                // Keep going: one failure mustn't strand the rest of the selection
            }
        }
        dropFromGroups(gone);
        selected = selected.filter((id) => !gone.includes(id));
        confirmingBulk = false;
        if (gone.length === ids.length) {
            error = null;
            endSelect();
        } else {
            error = `Deleted ${gone.length} of ${ids.length} — is the Photos service running? The rest are still selected.`;
        }
    }

    // The Photos service takes a deleted photo out of its groups; mirror that here
    function dropFromGroups(ids: string[]) {
        groups = groups.map((g) => ({ ...g, photo_ids: g.photo_ids.filter((id) => !ids.includes(id)) }));
    }

    const count = (n: number) => `${n} photo${n === 1 ? '' : 's'}`;
</script>

{#snippet toolbar()}
    <div class="flex flex-col gap-2.5">
        {#if error}<InlineMessage tone="error">{error}</InlineMessage>{/if}
        <div class="flex flex-wrap items-center gap-2">
            <SegmentedControl
                options={[
                    { value: 'all', label: `All ${uploads.length}` },
                    { value: 'used', label: `Picked ${uploads.length - unpickedCount}` },
                    { value: 'unpicked', label: `Not picked ${unpickedCount}` },
                ]}
                value={filter}
                onchange={(v) => {
                    filter = v;
                    anchor = null;
                }}
                label="Show"
            />
            <div class="ml-auto flex items-center gap-2">
                {#if selecting}
                    <span class="type-label text-(--text-2) tabular-nums" aria-live="polite">
                        {selected.length} selected
                    </span>
                    {#if shown.length > 0}
                        {@const allShown = shown.every((p) => selected.includes(p.id))}
                        <Button
                            size="sm"
                            variant="link"
                            onclick={() => {
                                const ids = shown.map((p) => p.id);
                                selected = allShown
                                    ? selected.filter((id) => !ids.includes(id))
                                    : [...selected, ...ids.filter((id) => !selected.includes(id))];
                                confirmingBulk = false;
                            }}
                        >
                            {allShown ? 'Select none' : 'Select all'}
                        </Button>
                    {/if}
                    <Button
                        size="sm"
                        onclick={() => (confirmingBulk = true)}
                        disabled={selected.length === 0}
                        class="border-(--danger) hover:border-(--danger)"
                    >
                        <span class="inline-flex items-center gap-1.5 text-(--danger)">
                            <Trash2 class="icon-xs" />Delete
                        </span>
                    </Button>
                    <Button size="sm" onclick={endSelect}>Done</Button>
                {:else}
                    <Button
                        size="sm"
                        onclick={() => {
                            selecting = true;
                            confirming = null;
                        }}
                    >
                        <Check class="icon-xs" />Select
                    </Button>
                {/if}
            </div>
        </div>
        {#if confirmingBulk && selected.length > 0}
            <div class="rounded-lg border border-(--border) bg-(--surface) px-3 py-2.5">
                <PhotoDeleteConfirm
                    count={selected.length}
                    pinned={selectedPinned}
                    ondelete={removeSelected}
                    oncancel={() => (confirmingBulk = false)}
                />
            </div>
        {/if}
        {#if filter === 'unpicked'}
            <p class="type-caption text-(--text-2)">
                Not on the frame, in Photo mode’s picks or a group.
                {ambientUsesUploads
                    ? 'Ambient still draws from every upload, so these can show there.'
                    : 'Ambient draws from Unsplash, so these never reach the frame.'}
            </p>
        {/if}
    </div>
{/snippet}

<!--
@component
The whole photo collection, for seeing what's there and clearing out what isn't wanted: a
dense grid of thumbnails, each marked with what uses it (on the frame now, Photo mode's
picks, groups), filtered to all, picked or not-picked photos. Tiles open the full-size
viewer and offer "Show on frame" and a delete that asks first; Select mode picks several
(shift-click for a run) and deletes them together. Photos can be added with the header's
button or dropped onto the grid. Reads the shared photos store.
-->
<Modal
    bind:open
    title="Photo collection"
    subtitle={uploads.length === 0 ? 'No photos yet' : count(uploads.length)}
    size="full"
    divided
    notice={uploads.length > 0 ? toolbar : undefined}
>
    {#snippet actions()}
        <PhotoUploadButton onerror={(m) => (error = m)} />
    {/snippet}
    <PhotoDropZone onerror={(m) => (error = m)} class="min-h-40">
        {#if uploads.length === 0}
            {#if error}<InlineMessage tone="error">{error}</InlineMessage>{/if}
            <div class="flex flex-col items-center gap-2 py-12 text-center">
                <ImagePlus class="icon-lg text-(--text-3)" />
                <p class="type-label text-(--text-2)">No photos yet. Add some, or drop them here.</p>
            </div>
        {:else if shown.length === 0}
            <p class="type-label py-12 text-center text-(--text-2)">
                {filter === 'unpicked' ? 'Every photo is picked for something.' : 'Nothing’s picked yet.'}
            </p>
        {:else}
            <div class="@container">
                <ul
                    class="grid grid-cols-3 gap-2 @lg:grid-cols-4 @2xl:grid-cols-5 @4xl:grid-cols-6 @6xl:grid-cols-8 {selecting
                        ? 'select-none'
                        : ''}"
                    aria-label="Your photos"
                >
                    {#each shown as p (p.id)}
                        {@const i = uploads.indexOf(p)}
                        {@const u = usage.get(p.id)}
                        {@const pinned = u?.pinned ?? false}
                        {@const isSelected = selected.includes(p.id)}
                        {@const alt = photoAlt(p, i, uploads.length)}
                        <li class="flex min-w-0 flex-col gap-1">
                            <div
                                class="group relative aspect-square overflow-hidden rounded-lg bg-(--surface)
                                    {isSelected ? 'outline-3 -outline-offset-3 outline-(--accent)' : ''}"
                            >
                                {#if selecting}
                                    <button
                                        type="button"
                                        onclick={(e) => toggle(p.id, e.shiftKey)}
                                        aria-pressed={isSelected}
                                        aria-label="Select {alt}"
                                        class="absolute inset-0 rounded-lg focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-(--accent)"
                                    >
                                        <img
                                            src={p.thumb_url}
                                            {alt}
                                            loading="lazy"
                                            decoding="async"
                                            class="h-full w-full object-cover transition-opacity {isSelected
                                                ? 'opacity-70'
                                                : ''}"
                                        />
                                        <span
                                            class="absolute top-1.5 right-1.5 flex size-6 items-center justify-center rounded-full border-2
                                                {isSelected
                                                ? 'border-(--accent) bg-(--accent) text-(--accent-fg)'
                                                : 'border-white bg-black/40 text-transparent'}"
                                            aria-hidden="true"
                                        >
                                            <Check class="icon-xs" />
                                        </span>
                                    </button>
                                {:else}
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
                                {/if}
                                {#if confirming === p.id}
                                    <div class="absolute inset-0 flex items-center justify-center bg-(--bg)/90 p-2">
                                        <PhotoDeleteConfirm
                                            compact
                                            {pinned}
                                            ondelete={() => remove(p.id)}
                                            oncancel={() => (confirming = null)}
                                        />
                                    </div>
                                {:else if !selecting}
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
                                <!-- What uses it, so an unwanted photo's knock-on is clear before deleting -->
                                {#if u && (u.inPhotoMode || u.groups.length > 0)}
                                    <div class="pointer-events-none absolute top-1.5 left-1.5 flex gap-1">
                                        {#if u.inPhotoMode}
                                            <span
                                                class="rounded-md bg-black/60 p-1 text-white"
                                                title="In Photo mode’s picks"
                                            >
                                                <Images class="icon-xs" aria-hidden="true" />
                                                <span class="sr-only">In Photo mode’s picks</span>
                                            </span>
                                        {/if}
                                        {#if u.groups.length > 0}
                                            {@const names = u.groups.join(', ')}
                                            <span
                                                class="type-caption flex items-center gap-1 rounded-md bg-black/60 px-1.5 py-0.5 font-semibold text-white tabular-nums"
                                                title="In {names}"
                                            >
                                                <Folder class="icon-xs" aria-hidden="true" />
                                                {u.groups.length}
                                                <span class="sr-only">
                                                    group{u.groups.length === 1 ? '' : 's'}: {names}
                                                </span>
                                            </span>
                                        {/if}
                                    </div>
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
                {selecting
                    ? 'Click photos to select them — shift-click to select a run. Delete removes them for good.'
                    : 'Open a photo to see it full size and edit its caption. Select picks several to delete at once. Drop more here to add them.'}
            </p>
        {/if}
    </PhotoDropZone>
</Modal>

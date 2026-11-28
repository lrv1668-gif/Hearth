<script lang="ts">
    import type { Snippet } from 'svelte';
    import { ImageUp } from '@lucide/svelte';
    import { uploadPhotos } from '#lib/stores/PhotosStore.svelte.ts';

    interface Props {
        /** The batch's problems as one message, or null once a batch goes through cleanly. */
        onerror: (message: string | null) => void;
        class?: string;
        children: Snippet;
    }

    let { onerror, class: extra = '', children }: Props = $props();

    // dragenter/dragleave fire for every child crossed, so count them rather than toggling
    let depth = $state(0);
    const over = $derived(depth > 0);

    const carriesFiles = (e: DragEvent) => e.dataTransfer?.types.includes('Files') ?? false;

    function enter(e: DragEvent) {
        if (!carriesFiles(e)) return;
        e.preventDefault();
        depth++;
    }

    function overZone(e: DragEvent) {
        if (!carriesFiles(e)) return;
        // Without this the browser opens the file instead of dropping it here
        e.preventDefault();
        if (e.dataTransfer) e.dataTransfer.dropEffect = 'copy';
    }

    function leave(e: DragEvent) {
        if (carriesFiles(e)) depth = Math.max(0, depth - 1);
    }

    async function drop(e: DragEvent) {
        if (!carriesFiles(e)) return;
        e.preventDefault();
        depth = 0;
        const files = Array.from(e.dataTransfer?.files ?? []);
        if (files.length === 0) return;
        onerror(null);
        onerror(await uploadPhotos(files));
    }
</script>

<!--
@component
Wraps part of a page so photos dragged onto it upload through the shared photos store,
with an outline and a "Drop to upload" note while files are over it. A shortcut beside
a PhotoUploadButton, never the only way in: keyboard and touch users pick files instead.
-->
<div
    role="group"
    aria-label="Drop photos here to upload"
    class="relative {extra}"
    ondragenter={enter}
    ondragover={overZone}
    ondragleave={leave}
    ondrop={drop}
>
    {@render children()}
    {#if over}
        <div
            class="pointer-events-none absolute -inset-2 flex items-center justify-center rounded-xl border-2 border-dashed border-(--accent) bg-(--bg)/85"
            aria-hidden="true"
        >
            <p class="type-label flex items-center gap-2 font-semibold text-(--accent)">
                <ImageUp class="icon-sm" />
                Drop to upload
            </p>
        </div>
    {/if}
</div>

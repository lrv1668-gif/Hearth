<script lang="ts" module>
    export interface LightboxImage {
        src: string;
        /** A smaller copy already in the cache (a thumbnail), shown while `src` loads. */
        placeholder?: string;
        alt: string;
    }
</script>

<script lang="ts">
    import type { Snippet } from 'svelte';
    import { ChevronLeft, ChevronRight, X } from '@lucide/svelte';
    import IconButton from './IconButton.svelte';
    import Spinner from './Spinner.svelte';

    interface Props {
        open?: boolean;
        /** Which image is shown. Kept in range when the list shrinks. */
        index?: number;
        images: LightboxImage[];
        /** The dialog's accessible name, e.g. "Photo viewer". */
        label: string;
        /** Called when the user dismisses it — Escape or the close button — or the list empties. */
        onclose?: () => void;
        /** Buttons beside the close button, for the image at the given index. */
        actions?: Snippet<[number]>;
        /** A bar under the image (a caption, a confirmation), for the image at the given index. */
        footer?: Snippet<[number]>;
    }

    let { open = $bindable(false), index = $bindable(0), images, label, onclose, actions, footer }: Props = $props();

    let dialog = $state<HTMLDialogElement>();

    $effect(() => {
        if (!dialog) return;
        if (open && !dialog.open) {
            dialog.showModal();
            // Start on the viewer itself, not the first action — a stray Enter mustn't press it
            dialog.focus();
        } else if (!open && dialog.open) dialog.close();
    });

    // A delete can take the last image, or the one at the end, out from under it
    $effect(() => {
        if (!open) return;
        if (images.length === 0) dismiss();
        else if (index > images.length - 1) index = images.length - 1;
        else if (index < 0) index = 0;
    });

    const current = $derived(images[index]);

    // Which src finished loading or failed — compared with the current one, so stepping
    // to another image shows its placeholder until it's in
    let loadedSrc = $state<string | null>(null);
    let failedSrc = $state<string | null>(null);
    const loaded = $derived(!!current && loadedSrc === current.src);
    const failed = $derived(!!current && failedSrc === current.src);

    // Fetch the neighbours ahead of time, so stepping through feels instant
    $effect(() => {
        if (!open) return;
        for (const step of [-1, 1]) {
            const next = images[index + step];
            if (next) new Image().src = next.src;
        }
    });

    function dismiss() {
        open = false;
        onclose?.();
    }

    function go(step: number) {
        const next = index + step;
        if (next >= 0 && next < images.length) index = next;
    }

    function isTyping(target: EventTarget | null): boolean {
        return (
            target instanceof HTMLElement &&
            (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName))
        );
    }

    function onkeydown(e: KeyboardEvent) {
        // Arrow keys move the cursor in the caption field, not the photo
        if (isTyping(e.target) || e.altKey || e.ctrlKey || e.metaKey) return;
        const steps: Record<string, number> = {
            ArrowLeft: -1,
            ArrowRight: 1,
            Home: -index,
            End: images.length - 1 - index,
        };
        if (!(e.key in steps)) return;
        e.preventDefault();
        go(steps[e.key]);
    }

    // A horizontal swipe on touch steps through; a mostly vertical one is left alone
    let swipeFrom: { x: number; y: number } | null = null;
    const SWIPE_PX = 50;

    function onpointerdown(e: PointerEvent) {
        swipeFrom = e.pointerType === 'mouse' ? null : { x: e.clientX, y: e.clientY };
    }

    function onpointerup(e: PointerEvent) {
        if (!swipeFrom) return;
        const dx = e.clientX - swipeFrom.x;
        const dy = e.clientY - swipeFrom.y;
        swipeFrom = null;
        if (Math.abs(dx) > SWIPE_PX && Math.abs(dx) > Math.abs(dy)) go(dx < 0 ? 1 : -1);
    }
</script>

<!--
@component
A full-screen image viewer on a native <dialog> (focus stays inside, Escape closes, the
page behind is inert): one image at a time with a placeholder while it loads, previous
and next buttons, ← → (Home/End) keys, swipe on touch and an "n / total" counter.
`actions` and `footer` snippets add the caller's controls for the image shown. The
body is mounted only while open.
-->
<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
<dialog
    bind:this={dialog}
    aria-label={label}
    tabindex="-1"
    onclose={() => open && dismiss()}
    {onkeydown}
    class="m-0 h-dvh max-h-none w-dvw max-w-none border-0 bg-(--bg) p-0 text-(--text-1) outline-none"
>
    {#if open && current}
        <div class="flex h-full flex-col pb-[env(safe-area-inset-bottom)]">
            <div class="flex shrink-0 items-center justify-between gap-3 px-4 py-3">
                <p class="type-label text-(--text-2) tabular-nums" aria-live="polite" aria-atomic="true">
                    {index + 1} / {images.length}
                </p>
                <div class="flex items-center gap-2">
                    {@render actions?.(index)}
                    <IconButton label="Close" onclick={dismiss}>
                        <X class="icon-md" />
                    </IconButton>
                </div>
            </div>

            <!-- Swipe only adds to the buttons and arrow keys, so the stage needs no role -->
            <!-- svelte-ignore a11y_no_static_element_interactions -->
            <div class="relative min-h-0 flex-1 touch-pan-y select-none" {onpointerdown} {onpointerup}>
                <div class="absolute inset-2 sm:inset-x-16">
                    <!-- Stays under the full image, so its fade-in never shows the page through -->
                    {#if current.placeholder}
                        <img
                            src={current.placeholder}
                            alt=""
                            aria-hidden="true"
                            class="absolute inset-0 h-full w-full object-contain"
                        />
                    {/if}
                    {#key current.src}
                        {@const src = current.src}
                        <img
                            {src}
                            alt={current.alt}
                            decoding="async"
                            draggable="false"
                            onload={() => (loadedSrc = src)}
                            onerror={() => (failedSrc = src)}
                            class="absolute inset-0 h-full w-full object-contain transition-opacity duration-200
                                {loaded ? 'opacity-100' : 'opacity-0'}"
                        />
                    {/key}
                    {#if !loaded}
                        <p
                            class="type-label absolute bottom-2 left-1/2 flex -translate-x-1/2 items-center gap-1.5 rounded-full bg-(--bg)/85 px-3 py-1 text-(--text-2)"
                        >
                            {#if failed}
                                Couldn’t load the full-size photo.
                            {:else}
                                <Spinner />Loading…
                            {/if}
                        </p>
                    {/if}
                </div>

                {#if images.length > 1}
                    <IconButton
                        label="Previous photo"
                        onclick={() => go(-1)}
                        disabled={index === 0}
                        class="absolute top-1/2 left-2 -translate-y-1/2 rounded-full bg-(--bg)/70 hover:bg-(--surface-hi)"
                    >
                        <ChevronLeft class="icon-md" />
                    </IconButton>
                    <IconButton
                        label="Next photo"
                        onclick={() => go(1)}
                        disabled={index === images.length - 1}
                        class="absolute top-1/2 right-2 -translate-y-1/2 rounded-full bg-(--bg)/70 hover:bg-(--surface-hi)"
                    >
                        <ChevronRight class="icon-md" />
                    </IconButton>
                {/if}
            </div>

            {#if footer}
                <div class="shrink-0 border-t border-(--border) px-4 py-3">
                    <div class="mx-auto max-w-2xl">{@render footer(index)}</div>
                </div>
            {/if}
        </div>
    {/if}
</dialog>

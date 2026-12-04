<script lang="ts">
    import { Trash2 } from '@lucide/svelte';
    import Button from './ui/Button.svelte';
    import Spinner from './ui/Spinner.svelte';

    interface Props {
        /** The photo is the one "Show on frame" pinned, so deleting it unpins the frame too. */
        pinned?: boolean;
        /** Stacks the question over the buttons, for a thumbnail-sized space. */
        compact?: boolean;
        /** How many photos are going; more than one asks about them all. */
        count?: number;
        ondelete: () => Promise<void> | void;
        oncancel: () => void;
    }

    let { pinned = false, compact = false, count = 1, ondelete, oncancel }: Props = $props();

    let busy = $state(false);
    const what = $derived(count === 1 ? 'this photo' : `${count} photos`);

    async function confirm() {
        busy = true;
        try {
            await ondelete();
        } finally {
            busy = false;
        }
    }
</script>

<!--
@component
The second step before uploads are deleted for good: "Delete this photo?" (or "Delete 5 photos?") with Delete
and Cancel (focused first, so a stray Enter keeps the photo).
-->
<div
    role="alertdialog"
    aria-label="Delete {what}?"
    class="flex gap-2 {compact ? 'flex-col items-center text-center' : 'flex-wrap items-center justify-between'}"
>
    <div class="min-w-0">
        <p class="type-label font-semibold text-(--text-1)">{compact ? 'Delete?' : `Delete ${what}?`}</p>
        {#if !compact}
            <p class="type-caption text-(--text-2)">
                {pinned
                    ? `${count === 1 ? 'It’s' : 'One is'} on the frame now, which goes back to its schedule. This can’t be undone.`
                    : 'This can’t be undone.'}
            </p>
        {/if}
    </div>
    <div class="flex gap-2 {compact ? 'flex-col' : 'items-center'}">
        <Button size="sm" onclick={oncancel} autofocus>Cancel</Button>
        <!-- Outlined in --danger: a destructive step, not the accent's primary action -->
        <Button size="sm" onclick={confirm} disabled={busy} class="border-(--danger) hover:border-(--danger)">
            <span class="inline-flex items-center gap-1.5 text-(--danger)">
                {#if busy}<Spinner />{:else}<Trash2 class="icon-xs" />{/if}
                Delete
            </span>
        </Button>
    </div>
</div>

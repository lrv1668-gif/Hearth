<script lang="ts">
    import { onDestroy, untrack } from 'svelte';
    import { Check } from '@lucide/svelte';
    import type { UploadedPhoto } from '#lib/api.ts';
    import { setPhotoCaption } from '#lib/stores/PhotosStore.svelte.ts';
    import Spinner from './ui/Spinner.svelte';
    import Field from './ui/Field.svelte';
    import TextInput from './ui/TextInput.svelte';

    interface Props {
        /** Key the field on the photo's id, so its draft and status start fresh per photo. */
        photo: UploadedPhoto;
    }

    let { photo }: Props = $props();

    const id = $props.id();
    // The draft starts from the saved caption and stays as typed if a save fails, for a retry
    let value = $state(untrack(() => photo.caption ?? ''));
    let status = $state<'idle' | 'saving' | 'saved' | 'failed'>('idle');
    let timer: ReturnType<typeof setTimeout> | undefined;

    onDestroy(() => clearTimeout(timer));

    async function save() {
        const next = value.trim() || null;
        // Enter then blur, or a blur with nothing changed, has nothing new to send
        // Enter fires change and then submit; one save is enough
        if (status === 'saving' || (next === photo.caption && status !== 'failed')) return;
        clearTimeout(timer);
        status = 'saving';
        const ok = await setPhotoCaption(photo.id, next);
        status = ok ? 'saved' : 'failed';
        if (ok) timer = setTimeout(() => (status = 'idle'), 2500);
    }

    function onsubmit(e: SubmitEvent) {
        e.preventDefault();
        save();
    }
</script>

<!--
@component
An upload's caption — the line Ambient and Photo mode show under it — saved on Enter or
when the field loses focus, with "Saving…", "Saved" or a failure beside it.
-->
<form class="flex flex-col gap-1" {onsubmit}>
    <Field label="Caption">
        <TextInput
            size="sm"
            bind:value
            onchange={save}
            placeholder="Add a caption — shown on the frame"
            aria-describedby="{id}-status"
            aria-invalid={status === 'failed' || undefined}
        />
    </Field>
    <p id="{id}-status" class="type-caption flex min-h-5 items-center gap-1.5" aria-live="polite">
        {#if status === 'saving'}
            <span class="flex items-center gap-1.5 text-(--text-2)"><Spinner />Saving…</span>
        {:else if status === 'saved'}
            <span class="flex items-center gap-1.5 text-(--text-2)"><Check class="icon-xs" />Saved</span>
        {:else if status === 'failed'}
            <span class="text-(--danger)">Couldn’t save the caption — press Enter to try again.</span>
        {/if}
    </p>
</form>

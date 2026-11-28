<script lang="ts">
    import { ImageUp } from '@lucide/svelte';
    import { PHOTO_UPLOAD_TYPES } from '#lib/photos.ts';
    import { photosStore, uploadPhotos } from '#lib/stores/PhotosStore.svelte.ts';
    import FileUploadButton from './ui/FileUploadButton.svelte';
    import Spinner from './ui/Spinner.svelte';

    interface Props {
        label?: string;
        /** The batch's problems as one message, or null once a batch goes through cleanly. */
        onerror: (message: string | null) => void;
    }

    let { label = 'Add photos', onerror }: Props = $props();

    const busy = $derived(photosStore.uploading > 0);
    const busyLabel = $derived(photosStore.uploading > 1 ? `Uploading ${photosStore.uploading} photos…` : 'Uploading…');

    async function upload(files: File[]) {
        onerror(null);
        onerror(await uploadPhotos(files));
    }
</script>

<!--
@component
Picks photos and uploads them through the shared photos store (`uploadPhotos`), which
checks them against what the Photos service accepts — used by the My photos card and the
photo collection. Shows the upload as busy wherever it was started.
-->
<FileUploadButton
    label={busy ? busyLabel : label}
    icon={busy ? Spinner : ImageUp}
    accept={PHOTO_UPLOAD_TYPES.join(',')}
    multiple
    disabled={busy}
    onfiles={upload}
/>

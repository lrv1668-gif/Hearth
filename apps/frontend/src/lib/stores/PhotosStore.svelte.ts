import { api, type UploadedPhoto } from '#lib/api.ts';
import { checkPhotoFiles, summarizeUploadErrors } from '#lib/photos.ts';
import { clearOverride, modeStore } from './ModeStore.svelte.ts';

/**
 * The photos uploaded to the Photos service — one shared list, so Settings → Photos'
 * "My photos" card, the collection, the viewer and Photo mode's picker all see an
 * upload, a delete or a caption change as soon as it lands.
 */
class PhotosStore {
    uploads = $state<UploadedPhoto[]>([]);
    /** True once a load answered, so an empty list means "none" rather than "not yet". */
    loaded = $state(false);
    /** The last load couldn't reach the Photos service; the last good list is kept. */
    error = $state(false);
    /** How many files are on their way up; 0 when no upload is running. */
    uploading = $state(0);
}

export const photosStore = new PhotosStore();

let pending: Promise<void> | null = null;

/** Loads the list. Cards that mount together share one request; a later mount refreshes,
 *  keeping `loaded` true so the list never drops back to a skeleton. */
export function ensurePhotos(): Promise<void> {
    pending ??= loadPhotos().finally(() => (pending = null));
    return pending;
}

/** Fetches the list. When the Photos service can't be reached it flags `error` and keeps
 *  the last good list — and `loaded` stays false until a load answers, so the cards never
 *  pass an outage off as an empty collection. */
export async function loadPhotos() {
    const uploads = await api.photos.list();
    photosStore.error = uploads === null;
    if (uploads === null) return;
    photosStore.uploads = uploads;
    photosStore.loaded = true;
}

/** Adds an upload, once — a photo already in the list isn't repeated. */
export function addPhoto(photo: UploadedPhoto) {
    if (photosStore.uploads.some((p) => p.id === photo.id)) return;
    photosStore.uploads = [...photosStore.uploads, photo];
}

/**
 * Deletes an upload; false (and the list untouched) when the Photos service refused or
 * couldn't be reached. A pin never outlives its photo, so a deleted photo that "Show on
 * frame" had pinned is unpinned — Display clears it only if this was the pinned one.
 */
export async function removePhoto(id: string): Promise<boolean> {
    let ok: boolean;
    try {
        ok = await api.photos.delete(id);
    } catch {
        ok = false;
    }
    if (!ok) return false;
    photosStore.uploads = photosStore.uploads.filter((p) => p.id !== id);
    // Only when this photo is what the frame is pinned to (or that isn't known yet). The
    // photo is already gone, so a Display outage must not turn the delete into a failure.
    if (!modeStore.current || modeStore.pinnedPhotoId === id) {
        try {
            await clearOverride(id);
        } catch {
            modeStore.error = true;
        }
    }
    return true;
}

/** Saves a caption (blank clears it); false, with the old caption kept, when it didn't land. */
export async function setPhotoCaption(id: string, caption: string | null): Promise<boolean> {
    const next = caption?.trim() || null;
    let ok: boolean;
    try {
        ok = await api.photos.setCaption(id, next);
    } catch {
        ok = false;
    }
    if (ok) photosStore.uploads = photosStore.uploads.map((p) => (p.id === id ? { ...p, caption: next } : p));
    return ok;
}

/**
 * Checks picked or dropped files against what the Photos service accepts, uploads the
 * rest and adds each one that landed. Returns the batch's problems as one message, or
 * null when it went through cleanly.
 */
export async function uploadPhotos(files: readonly File[]): Promise<string | null> {
    const { valid, errors, batchError } = checkPhotoFiles(files);
    if (batchError) return batchError;
    if (valid.length === 0) return summarizeUploadErrors(errors);

    photosStore.uploading = valid.length;
    let results;
    try {
        results = await api.photos.upload(valid);
    } catch {
        // A network failure rejects rather than returning per-file errors
        return 'Upload failed — check the connection and try again.';
    } finally {
        photosStore.uploading = 0;
    }

    for (const r of results) {
        if (r.status === 'ok' && r.photo) addPhoto(r.photo);
        else if (r.status === 'error') errors.push(r.error ?? r.file_name);
    }
    return summarizeUploadErrors(errors);
}

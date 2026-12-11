import { beforeEach, describe, expect, it } from 'vitest';
import type { BatchFileResult, UploadedPhoto } from '#lib/api.ts';
import { mockFetch } from '#lib/test/fetch.ts';
import { modeStore } from './ModeStore.svelte.ts';
import {
    addPhoto,
    ensurePhotos,
    loadPhotos,
    photosStore,
    removePhoto,
    setPhotoCaption,
    uploadPhotos,
} from './PhotosStore.svelte.ts';

const beach: UploadedPhoto = {
    id: 'p1',
    url: '/photos/u/p1.webp',
    thumb_url: '/photos/u/p1_thumb.webp',
    caption: null,
};
const snow: UploadedPhoto = {
    id: 'p2',
    url: '/photos/u/p2.webp',
    thumb_url: '/photos/u/p2_thumb.webp',
    caption: 'Snow',
};

const { fetchMock, respond, unreachable, call } = mockFetch();

/** Answers by method and path, so a delete's follow-up calls to Display don't depend on queue order. */
function routes(map: Record<string, [number, unknown?]>) {
    fetchMock.mockImplementation(async (input, init) => {
        const url = new URL(String(input), 'http://hearth');
        const key = `${init?.method ?? 'GET'} ${url.pathname}`;
        const route = map[key];
        if (!route) throw new TypeError(`unreachable: ${key}`);
        const [status, body] = route;
        return new Response(body === undefined ? null : JSON.stringify(body), { status });
    });
}

function jpeg(name: string, bytes = 10): File {
    return new File([new Uint8Array(bytes)], name, { type: 'image/jpeg' });
}

beforeEach(() => {
    modeStore.current = null;
    photosStore.uploads = [];
    photosStore.loaded = false;
    photosStore.error = false;
    photosStore.uploading = 0;
});

describe('loadPhotos', () => {
    it('fills the list and marks it loaded', async () => {
        respond(200, [beach, snow]);
        await loadPhotos();
        expect(photosStore.uploads).toEqual([beach, snow]);
        expect(photosStore.loaded).toBe(true);
    });

    it('flags an unreachable Photos service instead of passing it off as no photos', async () => {
        unreachable();
        await loadPhotos();
        expect(photosStore.uploads).toEqual([]);
        expect(photosStore.loaded).toBe(false);
        expect(photosStore.error).toBe(true);
    });

    it('clears the error once a load answers, even with an empty list', async () => {
        unreachable();
        await loadPhotos();
        respond(200, []);
        await loadPhotos();
        expect(photosStore.error).toBe(false);
        expect(photosStore.loaded).toBe(true);
    });

    it('keeps the last good list when a refresh can’t reach the Photos service', async () => {
        respond(200, [beach, snow]);
        await loadPhotos();
        unreachable();
        await loadPhotos();
        expect(photosStore.uploads).toEqual([beach, snow]);
        expect(photosStore.loaded).toBe(true);
        expect(photosStore.error).toBe(true);
    });

    it('takes an empty refresh at its word once every photo is deleted elsewhere', async () => {
        respond(200, [beach]);
        await loadPhotos();
        respond(200, []);
        await loadPhotos();
        expect(photosStore.uploads).toEqual([]);
    });
});

describe('ensurePhotos', () => {
    it('shares one request between cards that mount together', async () => {
        respond(200, [beach]);
        await Promise.all([ensurePhotos(), ensurePhotos()]);
        expect(fetchMock).toHaveBeenCalledTimes(1);
        expect(photosStore.uploads).toEqual([beach]);
    });

    it('refreshes on a later mount', async () => {
        respond(200, [beach]);
        await ensurePhotos();
        respond(200, [beach, snow]);
        await ensurePhotos();
        expect(fetchMock).toHaveBeenCalledTimes(2);
        expect(photosStore.uploads).toEqual([beach, snow]);
    });
});

describe('addPhoto', () => {
    it('appends a new upload but never repeats one', () => {
        addPhoto(beach);
        addPhoto(snow);
        addPhoto(beach);
        expect(photosStore.uploads.map((p) => p.id)).toEqual(['p1', 'p2']);
    });
});

describe('removePhoto', () => {
    beforeEach(() => {
        photosStore.uploads = [beach, snow];
    });

    it('drops the photo and clears its frame pin', async () => {
        routes({
            'DELETE /photos/uploads/p1': [204],
            'DELETE /display/mode/override': [204],
            'GET /display/mode': [200, { mode: 'daily', reason: 'schedule', until: null, photo_id: null }],
        });
        expect(await removePhoto('p1')).toBe(true);
        expect(photosStore.uploads).toEqual([snow]);
        expect(call(1).url).toBe('/display/mode/override?photo_id=p1');
    });

    it('does not touch Display when the frame is pinned to another photo', async () => {
        modeStore.current = { mode: 'photo', reason: 'override', until: null, photo_id: 'p2' };
        routes({ 'DELETE /photos/uploads/p1': [204] });
        expect(await removePhoto('p1')).toBe(true);
        expect(fetchMock).toHaveBeenCalledTimes(1);
    });

    it('still reports success when Display is down for the unpin', async () => {
        routes({ 'DELETE /photos/uploads/p1': [204] }); // every Display call is unreachable
        expect(await removePhoto('p1')).toBe(true);
        expect(photosStore.uploads).toEqual([snow]);
    });

    it('keeps the list when the Photos service refuses', async () => {
        respond(500);
        expect(await removePhoto('p1')).toBe(false);
        expect(photosStore.uploads).toEqual([beach, snow]);
        // No unpin for a photo that's still there
        expect(fetchMock).toHaveBeenCalledTimes(1);
    });

    it('keeps the list when the Photos service is unreachable', async () => {
        unreachable();
        expect(await removePhoto('p1')).toBe(false);
        expect(photosStore.uploads).toEqual([beach, snow]);
    });
});

describe('setPhotoCaption', () => {
    beforeEach(() => {
        photosStore.uploads = [beach, snow];
    });

    it('saves the trimmed caption', async () => {
        respond(204);
        expect(await setPhotoCaption('p1', '  Beach day ')).toBe(true);
        expect(JSON.parse(String(call().init?.body))).toEqual({ caption: 'Beach day' });
        expect(photosStore.uploads[0].caption).toBe('Beach day');
    });

    it('clears a blank caption', async () => {
        respond(204);
        expect(await setPhotoCaption('p2', '   ')).toBe(true);
        expect(JSON.parse(String(call().init?.body))).toEqual({ caption: null });
        expect(photosStore.uploads[1].caption).toBeNull();
    });

    it('keeps the old caption when the save is refused', async () => {
        respond(404);
        expect(await setPhotoCaption('p2', 'Ice')).toBe(false);
        expect(photosStore.uploads[1].caption).toBe('Snow');
    });

    it('keeps the old caption when the Photos service is unreachable', async () => {
        unreachable();
        expect(await setPhotoCaption('p2', 'Ice')).toBe(false);
        expect(photosStore.uploads[1].caption).toBe('Snow');
    });
});

describe('uploadPhotos', () => {
    it('adds each photo that landed and reports the ones that didn’t', async () => {
        const results: BatchFileResult[] = [
            { file_name: 'a.jpg', status: 'ok', error: null, photo: beach },
            { file_name: 'b.jpg', status: 'error', error: 'b.jpg: not an image', photo: null },
        ];
        respond(200, results);
        expect(await uploadPhotos([jpeg('a.jpg'), jpeg('b.jpg')])).toBe('b.jpg: not an image');
        expect(photosStore.uploads).toEqual([beach]);
        expect(photosStore.uploading).toBe(0);
    });

    it('sends only files the service accepts', async () => {
        respond(200, [{ file_name: 'a.jpg', status: 'ok', error: null, photo: beach }]);
        const gif = new File(['x'], 'c.gif', { type: 'image/gif' });
        expect(await uploadPhotos([jpeg('a.jpg'), gif])).toBe('c.gif: not a JPEG, PNG, or WebP');
        const form = call().init?.body as FormData;
        expect(form.getAll('file').map((f) => (f as File).name)).toEqual(['a.jpg']);
    });

    it('sends nothing when no file is acceptable', async () => {
        const gif = new File(['x'], 'c.gif', { type: 'image/gif' });
        expect(await uploadPhotos([gif])).toBe('c.gif: not a JPEG, PNG, or WebP');
        expect(fetchMock).not.toHaveBeenCalled();
    });

    it('reports a network failure and stops showing the upload as busy', async () => {
        unreachable();
        expect(await uploadPhotos([jpeg('a.jpg')])).toBe('Upload failed — check the connection and try again.');
        expect(photosStore.uploads).toEqual([]);
        expect(photosStore.uploading).toBe(0);
    });
});

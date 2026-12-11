import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Photo } from '#lib/api.ts';
import { mockFetch } from '#lib/test/fetch.ts';
import { framePhotoStore, loadFramePhoto } from './FramePhotoStore.svelte.ts';

const { respond, unreachable } = mockFetch();
const photo = { id: 'p1', url: '/photos/u/p1.webp' } as Photo;

beforeEach(() => {
    // The test environment can't decode images; the store only waits for the decode
    vi.stubGlobal(
        'Image',
        class {
            src = '';
            decode = () => Promise.resolve();
        }
    );
    framePhotoStore.photo = null;
    framePhotoStore.error = false;
});

describe('loadFramePhoto', () => {
    it('fills the photo', async () => {
        respond(200, photo);
        await loadFramePhoto();
        expect(framePhotoStore.photo).toEqual(photo);
        expect(framePhotoStore.error).toBe(false);
    });

    it('is not an error when Display has no photo', async () => {
        respond(204);
        await loadFramePhoto();
        expect(framePhotoStore.photo).toBeNull();
        expect(framePhotoStore.error).toBe(false);
    });

    it('flags an error when the first load fails', async () => {
        unreachable();
        await loadFramePhoto();
        expect(framePhotoStore.error).toBe(true);
    });

    it('keeps the photo and no error when a later load fails', async () => {
        respond(200, photo);
        await loadFramePhoto();
        unreachable();
        await loadFramePhoto();
        expect(framePhotoStore.photo).toEqual(photo);
        expect(framePhotoStore.error).toBe(false);
    });
});

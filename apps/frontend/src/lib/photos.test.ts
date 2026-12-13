import { describe, expect, it } from 'vitest';
import {
    checkPhotoFiles,
    isGroupPicked,
    isUnpicked,
    parsePhotoParam,
    photoAlt,
    photoUsage,
    photoQuery,
    artQuery,
    photoCredit,
    pickPhotoIn,
    toggleGroup,
    resolveSource,
    summarizeUploadErrors,
    uploadToPhoto,
} from './photos';

describe('photoQuery', () => {
    it('joins categories, falling back to nature', () => {
        expect(photoQuery(['nature', 'architecture'])).toBe('nature,architecture');
        expect(photoQuery([])).toBe('nature');
    });
});

describe('photoAlt', () => {
    it('uses the caption, else the photo’s place in the collection', () => {
        expect(photoAlt({ caption: 'Snow day' }, 0, 3)).toBe('Snow day');
        expect(photoAlt({ caption: null }, 2, 12)).toBe('Photo 3 of 12');
        expect(photoAlt({ caption: '  ' }, 0, 1)).toBe('Photo 1 of 1');
    });
});

describe('resolveSource', () => {
    it('passes single sources through', () => {
        expect(resolveSource(['unsplash'], 5)).toBe('unsplash');
        expect(resolveSource(['art'], 0)).toBe('art');
        expect(resolveSource(['local'], 0)).toBe('local');
    });

    it('splits evenly between the ticked sources however many uploads there are', () => {
        expect(resolveSource(['local', 'unsplash'], 5, 0.49)).toBe('local');
        expect(resolveSource(['local', 'unsplash'], 5, 0.51)).toBe('unsplash');
        expect(resolveSource(['local', 'unsplash'], 200, 0.49)).toBe('local');
        expect(resolveSource(['unsplash', 'art', 'local'], 3, 0.2)).toBe('unsplash');
        expect(resolveSource(['unsplash', 'art', 'local'], 3, 0.5)).toBe('art');
        expect(resolveSource(['unsplash', 'art', 'local'], 3, 0.9)).toBe('local');
    });

    it('leaves the uploads out when there are none', () => {
        expect(resolveSource(['local', 'unsplash'], 0, 0)).toBe('unsplash');
        expect(resolveSource(['art', 'local'], 0, 0.99)).toBe('art');
    });
});

describe('artQuery', () => {
    it('joins categories, falling back to landscapes', () => {
        expect(artQuery(['seascapes', 'flowers'])).toBe('seascapes,flowers');
        expect(artQuery([])).toBe('landscapes');
    });
});

describe('photoCredit', () => {
    const base = {
        id: 'x',
        url: '/x',
        thumb_url: null,
        description: null,
        photographer_name: null,
        unsplash_link: null,
    };

    it('credits a museum work by artist, title and date, and museum', () => {
        expect(
            photoCredit({
                ...base,
                source: 'art',
                title: 'Water Lilies',
                artist: 'Claude Monet',
                date: '1906',
                museum: 'Art Institute of Chicago',
            })
        ).toBe('Claude Monet · Water Lilies, 1906 · Art Institute of Chicago');
    });

    it('leaves the museum to the full credit when short', () => {
        expect(
            photoCredit(
                { ...base, source: 'art', title: 'Water Lilies', artist: 'Claude Monet', date: '1906', museum: 'AIC' },
                { short: true }
            )
        ).toBe('Claude Monet · Water Lilies, 1906');
    });

    it('leaves out what a museum work lacks', () => {
        expect(photoCredit({ ...base, source: 'art', title: 'Landscape', museum: 'Cleveland Museum of Art' })).toBe(
            'Landscape · Cleveland Museum of Art'
        );
    });

    it('credits Unsplash’s photographer, and an upload by its caption', () => {
        expect(photoCredit({ ...base, source: 'unsplash', photographer_name: 'Ana' })).toBe('Photo: Ana / Unsplash');
        expect(photoCredit({ ...base, source: 'local', description: 'Lake' })).toBe('Lake');
        expect(photoCredit(null)).toBeNull();
    });
});

describe('uploadToPhoto', () => {
    it('uses the caption as the credit line', () => {
        const photo = uploadToPhoto({ id: 'u1', url: '/u1.jpg', thumb_url: '/u1-t.jpg', caption: 'Lake at dawn' });
        expect(photo).toMatchObject({
            id: 'u1',
            description: 'Lake at dawn',
            source: 'local',
            photographer_name: null,
        });
    });
});

describe('checkPhotoFiles', () => {
    const file = (name: string, type: string, mb: number) =>
        new File([new Uint8Array(Math.round(mb * 1024 * 1024))], name, { type });

    it('keeps images and explains the rest', () => {
        const { valid, errors, batchError } = checkPhotoFiles([
            file('a.jpg', 'image/jpeg', 0.01),
            file('b.gif', 'image/gif', 0.01),
            file('c.png', 'image/png', 26),
        ]);
        expect(valid.map((f) => f.name)).toEqual(['a.jpg']);
        expect(errors).toEqual(['b.gif: not a JPEG, PNG, or WebP', 'c.png: exceeds 25 MB']);
        expect(batchError).toBeNull();
    });

    it('refuses a batch over the size cap', () => {
        const big = Array.from({ length: 8 }, (_, i) => file(`${i}.jpg`, 'image/jpeg', 24));
        expect(checkPhotoFiles(big).batchError).toMatch(/^Selected files total 192 MB/);
    });
});

describe('summarizeUploadErrors', () => {
    it('shows one problem as-is and counts several', () => {
        expect(summarizeUploadErrors([])).toBeNull();
        expect(summarizeUploadErrors(['a.gif: nope'])).toBe('a.gif: nope');
        expect(summarizeUploadErrors(['x', 'y'])).toBe('2 files had issues.');
    });
});

describe('pickPhotoIn', () => {
    const order = ['a', 'b', 'c', 'd'];

    it('picks just the clicked photo in one-at-a-time mode, and clears it on a second click', () => {
        expect(pickPhotoIn(['a', 'b'], 'c', 'one')).toEqual(['c']);
        expect(pickPhotoIn(['c'], 'c', 'one')).toEqual([]);
    });

    it('adds or removes the clicked photo in several mode', () => {
        expect(pickPhotoIn(['a'], 'c', 'several')).toEqual(['a', 'c']);
        expect(pickPhotoIn(['a', 'c'], 'a', 'several')).toEqual(['c']);
    });

    it('adds the run from the last click on a shift-click, in either direction', () => {
        expect(pickPhotoIn(['a'], 'c', 'several', order, 'a', true)).toEqual(['a', 'b', 'c']);
        expect(pickPhotoIn([], 'b', 'several', order, 'd', true)).toEqual(['b', 'c', 'd']);
    });

    it('treats a shift-click with no anchor as a plain toggle', () => {
        expect(pickPhotoIn([], 'b', 'several', order, null, true)).toEqual(['b']);
    });
});

describe('photo groups', () => {
    const group = { id: 'g', name: 'Winter', photo_ids: ['a', 'b'] };

    it('is picked only when every photo in it is', () => {
        expect(isGroupPicked(['a', 'b', 'c'], group)).toBe(true);
        expect(isGroupPicked(['a'], group)).toBe(false);
        expect(isGroupPicked([], { ...group, photo_ids: [] })).toBe(false);
    });

    it('adds the missing photos, or removes them all when the group is already picked', () => {
        expect(toggleGroup(['a', 'c'], group)).toEqual(['a', 'c', 'b']);
        expect(toggleGroup(['a', 'b', 'c'], group)).toEqual(['c']);
    });
});

describe('photoUsage', () => {
    const groups = [
        { id: 'g1', name: 'Winter', photo_ids: ['a', 'b'] },
        { id: 'g2', name: 'Family', photo_ids: ['b'] },
    ];

    it('marks the pin, Photo mode picks and groups for each upload', () => {
        const usage = photoUsage(['a', 'b', 'c'], 'c', ['a'], groups);
        expect(usage.get('a')).toEqual({ pinned: false, inPhotoMode: true, groups: ['Winter'] });
        expect(usage.get('b')).toEqual({ pinned: false, inPhotoMode: false, groups: ['Winter', 'Family'] });
        expect(usage.get('c')).toEqual({ pinned: true, inPhotoMode: false, groups: [] });
    });

    it('counts an upload nothing picks as unpicked', () => {
        const usage = photoUsage(['a', 'b', 'c', 'd'], 'c', ['a'], groups);
        expect(['a', 'b', 'c', 'd'].filter((id) => isUnpicked(usage.get(id)))).toEqual(['d']);
        expect(isUnpicked(undefined)).toBe(true);
    });
});

describe('parsePhotoParam', () => {
    const param = (url: unknown) => JSON.stringify({ id: 'p1', url });

    it('keeps a same-origin path or an Unsplash CDN URL', () => {
        expect(parsePhotoParam(param('/photos/uploads/u1.jpg'))?.url).toBe('/photos/uploads/u1.jpg');
        expect(parsePhotoParam(param('https://images.unsplash.com/photo-1?w=1080'))?.url).toBe(
            'https://images.unsplash.com/photo-1?w=1080'
        );
    });

    it('refuses a URL that leaves the origin', () => {
        for (const url of [
            '/\\evil/x.jpg',
            '//evil/x.jpg',
            '//evil',
            '/.//evil/x.jpg',
            '/a/..//evil/x.jpg',
            '/%2e//evil/x.jpg',
            '\\.//evil',
            'https://images.unsplash.com.evil.com/x.jpg',
            'https://images.unsplash.com@evil.com/x.jpg',
            'http://images.unsplash.com/x.jpg',
            'https://evil.example/x.jpg',
            'javascript:alert(1)',
            'https://',
            42,
        ]) {
            expect(parsePhotoParam(param(url)), String(url)).toBeNull();
        }
    });

    it('keeps only the path of a same-origin URL', () => {
        expect(parsePhotoParam(param('http://same.invalid/u1.jpg?w=2#a'))?.url).toBe('/u1.jpg?w=2#a');
    });

    it('is null when the param is missing or malformed', () => {
        expect(parsePhotoParam(null)).toBeNull();
        expect(parsePhotoParam('not json')).toBeNull();
        expect(parsePhotoParam('null')).toBeNull();
    });
});

export type PhotoCategory = 'nature' | 'architecture' | 'interiors' | 'abstract' | 'seasonal';

// Open-ended union: exhaustive for known values, forward-compatible for future sources.
export type PhotoSource = 'unsplash' | 'art' | 'local' | (string & {});

/** Ambient's sources in the order Settings lists them, and what it calls each. */
export const PHOTO_SOURCES: { id: PhotoSource; label: string }[] = [
    { id: 'unsplash', label: 'Unsplash' },
    { id: 'art', label: 'Museum art' },
    { id: 'local', label: 'My photos' },
];

/** Museum art categories — the Photos service's ArtCategories ids. */
export type ArtCategory =
    | 'landscapes'
    | 'seascapes'
    | 'still-life'
    | 'flowers'
    | 'portraits'
    | 'impressionism'
    | 'cityscapes'
    | 'japanese-prints';

export const ART_CATEGORIES: { id: ArtCategory; label: string }[] = [
    { id: 'landscapes', label: 'Landscapes' },
    { id: 'seascapes', label: 'Seascapes' },
    { id: 'still-life', label: 'Still life' },
    { id: 'flowers', label: 'Flowers' },
    { id: 'portraits', label: 'Portraits' },
    { id: 'impressionism', label: 'Impressionism' },
    { id: 'cityscapes', label: 'Cityscapes' },
    { id: 'japanese-prints', label: 'Japanese prints' },
];

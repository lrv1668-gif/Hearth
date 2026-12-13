import { browser } from '$app/env';
import { autosave } from '#lib/autosave.svelte.ts';
import { api, type AmbientPosition, type FrameSettings } from '#lib/api.ts';
import {
    DEFAULT_AMBIENT_POSITION,
    DEFAULT_FRAME_DITHERING,
    DEFAULT_FRAME_SIZE,
    DEFAULT_PHOTO_ADJUST_SET,
    DEFAULT_PORTRAIT_ROTATION,
    isAmbientPosition,
    isFrameDithering,
    isFrameSize,
    isFrameTextSize,
    isPhotoAdjust,
    isPortraitRotation,
    toQuietHours,
    type FrameDithering,
    type PhotoAdjust,
    type QuietHours,
    type PortraitRotation,
} from '#lib/frame/settings.ts';
import { categoryOptions } from '#lib/constants/ambient.ts';
import { ART_CATEGORIES, type ArtCategory, type PhotoCategory, type PhotoSource } from '#lib/constants/photos.ts';
import {
    isGuestSecurity,
    isPhotoCard,
    isPhotoInterval,
    type GuestSecurity,
    type PhotoCard,
} from '#lib/constants/frameModes.ts';
import { DEFAULT_FRAME_THEME, isValidFrameThemeId, type FrameThemeId } from '#lib/constants/frameThemes.ts';
import { DEFAULT_CUSTOM_THEME, isCustomFrameTheme, type CustomFrameTheme } from '#lib/frame/customTheme.ts';
import {
    DEFAULT_FRAME_SLOTS,
    DEFAULT_FRAME_TEMPLATE,
    isFrameTemplateId,
    normalizeSlots,
    type FrameTemplateId,
} from '#lib/constants/frameTemplates.ts';
import { DEFAULT_FONT_THEME, isValidFontThemeId, type FontThemeId } from '#lib/constants/fontThemes.ts';
import {
    clampSplit,
    DEFAULT_FRAME_LAYOUT,
    DEFAULT_FRAME_SPLIT,
    normalizeFrameLayout,
    type FrameLayout,
    type FrameWidgetId,
} from '#lib/constants/frameWidgets.ts';
import {
    DEFAULT_FRAME_TEXT_SIZE,
    DEFAULT_PHOTO_INTERVAL_MINUTES,
    MAX_COLUMN_WIDGETS,
} from '#lib/constants/frameLimits.ts';

/** Where SettingsStore parks frame settings it finds in an old localStorage snapshot,
 *  so they can be moved to the Display service once (see loadFrameSettings). */
export const LEGACY_FRAME_SETTINGS_KEY = 'hearth-frame-legacy';

/**
 * The e-paper frame's look, Daily layout and Ambient photos. One shared copy lives in
 * the Display service — the frame is a single physical display, so every client edits
 * the same settings and the frame's headless renderer reads them too. The browser
 * /ambient slideshow draws from the same photo source and categories.
 */
class FrameSettingsStore {
    theme = $state<FrameThemeId>(DEFAULT_FRAME_THEME);
    /** The Custom theme's colours — kept when another theme is picked, to come back to. */
    customTheme = $state<CustomFrameTheme>({ ...DEFAULT_CUSTOM_THEME });
    font = $state<FontThemeId>(DEFAULT_FONT_THEME);
    /** Percent on the reading type and icons; always valid (see isFrameTextSize). */
    textSize = $state(DEFAULT_FRAME_TEXT_SIZE);
    orientation = $state<'landscape' | 'portrait'>('landscape');
    /** The panel's native (landscape) size; always valid (see isFrameSize). */
    width = $state<number>(DEFAULT_FRAME_SIZE.width);
    height = $state<number>(DEFAULT_FRAME_SIZE.height);
    layout = $state<FrameLayout>(DEFAULT_FRAME_LAYOUT);
    split = $state(DEFAULT_FRAME_SPLIT);
    /** Daily's layout template; 'columns' uses `layout` and `split`. */
    template = $state<FrameTemplateId>(DEFAULT_FRAME_TEMPLATE);
    /** The template's widget per slot, '' for an empty slot (see normalizeSlots). */
    slots = $state<(FrameWidgetId | '')[]>([...DEFAULT_FRAME_SLOTS]);
    ambientPosition = $state<AmbientPosition>(DEFAULT_AMBIENT_POSITION);
    /** Ambient's sources, drawn from evenly; never empty (see toggleSource). */
    photoSources = $state<PhotoSource[]>(['unsplash']);
    photoCategories = $state<PhotoCategory[]>(['nature', 'architecture']);
    artCategories = $state<ArtCategory[]>(['landscapes']);
    /** Photo mode: the chosen uploads and how much of the info card to keep. */
    photoIds = $state<string[]>([]);
    photoCard = $state<PhotoCard>('full');
    /** Countdown mode: the countdown task to show; null shows the next one coming up. */
    countdownId = $state<number | null>(null);
    /** Note mode: a heading and a body, kept as typed (line breaks included). */
    noteTitle = $state('');
    noteBody = $state('');
    /** Guest mode: a heading, the guest Wi-Fi (kept exactly as typed) and a few notes. */
    guestTitle = $state('');
    guestNetwork = $state('');
    guestPassword = $state('');
    guestSecurity = $state<GuestSecurity>('WPA');
    guestNotes = $state('');
    /** The panel render: minutes Ambient and Photo keep a photo, and which way portrait turns. */
    photoIntervalMinutes = $state(DEFAULT_PHOTO_INTERVAL_MINUTES);
    portraitRotation = $state<PortraitRotation>(DEFAULT_PORTRAIT_ROTATION);
    /** Who dithers the panel's frame: Hearth, or the frame client (inky). */
    dithering = $state<FrameDithering>(DEFAULT_FRAME_DITHERING);
    /** Brightness, contrast and saturation (percent) on the photos of frames Hearth dithers. */
    photoAdjust = $state<PhotoAdjust>({ ...DEFAULT_PHOTO_ADJUST_SET });
    /** Quiet hours ("HH:mm", home time): no interval redraws in between. Null when off. */
    quietHours = $state<QuietHours | null>(null);
    /** True once the Display service has answered (or failed to). */
    loaded = $state(false);
    /** The Display service couldn't be reached — showing (and not saving) defaults. */
    error = $state(false);
    /** Counts saves that have landed, so views that read Display's state (the held photo) know to ask again. */
    saves = $state(0);

    /** Ticks or unticks a source; the last one stays, since Ambient needs something to show. */
    toggleSource(source: PhotoSource) {
        if (!this.photoSources.includes(source)) this.photoSources = [...this.photoSources, source];
        else if (this.photoSources.length > 1) this.photoSources = this.photoSources.filter((s) => s !== source);
    }

    toggleArtCategory(cat: ArtCategory) {
        this.artCategories = this.artCategories.includes(cat)
            ? this.artCategories.filter((c) => c !== cat)
            : [...this.artCategories, cat];
    }

    toggleCategory(cat: PhotoCategory) {
        this.photoCategories = this.photoCategories.includes(cat)
            ? this.photoCategories.filter((c) => c !== cat)
            : [...this.photoCategories, cat];
    }

    /** Removes the widget, or adds it to the column with more room (no-op if both are full). */
    toggleWidget(id: FrameWidgetId) {
        const { left, right } = normalizeFrameLayout(this.layout);
        if (left.includes(id) || right.includes(id)) {
            this.layout = { left: left.filter((w) => w !== id), right: right.filter((w) => w !== id) };
        } else if (Math.min(left.length, right.length) < MAX_COLUMN_WIDGETS) {
            this.layout =
                left.length <= right.length ? { left: [...left, id], right } : { left, right: [...right, id] };
        }
    }

    snapshot(): FrameSettings {
        const { left, right } = normalizeFrameLayout(this.layout);
        return {
            theme: this.theme,
            font: this.font,
            text_size: this.textSize,
            orientation: this.orientation,
            width: this.width,
            height: this.height,
            left,
            right,
            split: this.split,
            template: this.template,
            slots: normalizeSlots(this.template, this.slots),
            ambient_position: this.ambientPosition,
            // The single choice older Display services read: the uploads and Unsplash as "both"
            photo_source: legacyPhotoSource(this.photoSources),
            photo_categories: this.photoCategories,
            photo_sources: this.photoSources,
            art_categories: this.artCategories,
            photo_ids: this.photoIds,
            photo_card: this.photoCard,
            countdown_id: this.countdownId,
            note_title: this.noteTitle || null,
            note_body: this.noteBody || null,
            guest_title: this.guestTitle.trim() || null,
            guest_network: this.guestNetwork || null,
            guest_password: this.guestPassword || null,
            guest_security: this.guestSecurity,
            guest_notes: this.guestNotes.trim() ? this.guestNotes : null,
            photo_interval_minutes: this.photoIntervalMinutes,
            portrait_rotation: this.portraitRotation,
            dithering: this.dithering,
            photo_brightness: this.photoAdjust.brightness,
            photo_contrast: this.photoAdjust.contrast,
            photo_saturation: this.photoAdjust.saturation,
            quiet_start: this.quietHours?.start ?? null,
            quiet_end: this.quietHours?.end ?? null,
            custom_theme: { ...this.customTheme },
        };
    }

    /** Applies saved settings, dropping ids this frontend doesn't know. */
    apply(saved: Partial<FrameSettings>) {
        if (Array.isArray(saved.photo_ids)) this.photoIds = saved.photo_ids;
        if (isPhotoCard(saved.photo_card)) this.photoCard = saved.photo_card;
        if (saved.countdown_id !== undefined) this.countdownId = saved.countdown_id;
        if (saved.note_title !== undefined) this.noteTitle = saved.note_title ?? '';
        if (saved.note_body !== undefined) this.noteBody = saved.note_body ?? '';
        if (saved.guest_title !== undefined) this.guestTitle = saved.guest_title ?? '';
        if (saved.guest_network !== undefined) this.guestNetwork = saved.guest_network ?? '';
        if (saved.guest_password !== undefined) this.guestPassword = saved.guest_password ?? '';
        if (isGuestSecurity(saved.guest_security)) this.guestSecurity = saved.guest_security;
        if (saved.guest_notes !== undefined) this.guestNotes = saved.guest_notes ?? '';
        if (isPhotoInterval(saved.photo_interval_minutes)) this.photoIntervalMinutes = saved.photo_interval_minutes;
        if (isPortraitRotation(saved.portrait_rotation)) this.portraitRotation = saved.portrait_rotation;
        if (isFrameDithering(saved.dithering)) this.dithering = saved.dithering;
        this.photoAdjust = {
            brightness: isPhotoAdjust(saved.photo_brightness) ? saved.photo_brightness : this.photoAdjust.brightness,
            contrast: isPhotoAdjust(saved.photo_contrast) ? saved.photo_contrast : this.photoAdjust.contrast,
            saturation: isPhotoAdjust(saved.photo_saturation) ? saved.photo_saturation : this.photoAdjust.saturation,
        };
        if (saved.quiet_start !== undefined) this.quietHours = toQuietHours(saved.quiet_start, saved.quiet_end);
        if (isCustomFrameTheme(saved.custom_theme)) this.customTheme = saved.custom_theme;
        if (isValidFrameThemeId(saved.theme ?? null)) this.theme = saved.theme as FrameThemeId;
        if (isValidFontThemeId(saved.font ?? null)) this.font = saved.font as FontThemeId;
        if (isFrameTextSize(saved.text_size)) this.textSize = saved.text_size;
        if (saved.orientation === 'landscape' || saved.orientation === 'portrait') this.orientation = saved.orientation;
        if (isFrameSize(saved.width, saved.height)) {
            this.width = saved.width!;
            this.height = saved.height!;
        }
        if (saved.left && saved.right) this.layout = normalizeFrameLayout({ left: saved.left, right: saved.right });
        if (typeof saved.split === 'number') this.split = clampSplit(saved.split);
        if (isFrameTemplateId(saved.template)) this.template = saved.template;
        if (Array.isArray(saved.slots)) this.slots = normalizeSlots(this.template, saved.slots);
        if (isAmbientPosition(saved.ambient_position)) this.ambientPosition = saved.ambient_position;
        if (Array.isArray(saved.photo_sources) && saved.photo_sources.length > 0)
            this.photoSources = saved.photo_sources;
        else if (saved.photo_source)
            this.photoSources = saved.photo_source === 'both' ? ['local', 'unsplash'] : [saved.photo_source];
        if (Array.isArray(saved.art_categories)) {
            this.artCategories = saved.art_categories.filter((c): c is ArtCategory =>
                ART_CATEGORIES.some((o) => o.id === c)
            );
        }
        if (Array.isArray(saved.photo_categories)) {
            this.photoCategories = saved.photo_categories.filter((c): c is PhotoCategory =>
                categoryOptions.some((o) => o.id === c)
            );
        }
    }
}

/** The one-choice photo_source for `sources`: the uploads and Unsplash read as "both", else the first. */
function legacyPhotoSource(sources: readonly PhotoSource[]): string {
    if (sources.includes('local') && sources.includes('unsplash')) return 'both';
    return sources[0] ?? 'unsplash';
}

export const frameSettings = new FrameSettingsStore();

/** Loads the shared settings. If none are saved yet but this browser has frame
 *  settings from before they moved to the server, those are uploaded once. */
export async function loadFrameSettings() {
    const saved = await api.display.settings();
    if (saved === undefined) {
        frameSettings.error = true;
    } else {
        frameSettings.error = false;
        if (saved) frameSettings.apply(saved);
        else await migrateLegacy();
    }
    frameSettings.loaded = true;
}

async function migrateLegacy() {
    if (!browser) return;
    const raw = localStorage.getItem(LEGACY_FRAME_SETTINGS_KEY);
    if (!raw) return;
    try {
        // A snapshot from before templates existed has no template: its columns are the
        // layout, as Display assumes for rows saved back then — not today's default template.
        frameSettings.apply({ template: 'columns', ...JSON.parse(raw) });
        await api.display.saveSettings(frameSettings.snapshot());
        localStorage.removeItem(LEGACY_FRAME_SETTINGS_KEY);
    } catch {
        // keep the legacy copy for the next attempt
    }
}

/**
 * Saves every change back to the Display service, debounced so dragging the split or
 * a widget sends one request, and retried until it lands. Call once the settings have
 * loaded (it skips the initial values); returns the cleanup for onMount.
 */
export function syncFrameSettings(): () => void {
    return autosave({
        snapshot: () => frameSettings.snapshot(),
        save: (next) => api.display.saveSettings(next),
        // A failed load: saving now would put the defaults over the real settings
        canSave: () => !frameSettings.error,
        onSaved: () => {
            frameSettings.error = false;
            frameSettings.saves++;
        },
        onFailed: () => (frameSettings.error = true),
    });
}

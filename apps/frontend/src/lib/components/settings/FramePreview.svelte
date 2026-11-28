<script lang="ts" module>
    import type { FrameModeId } from '#lib/constants/frameModes.ts';
    import type { Photo } from '#lib/api.ts';
    import type { FramePalette } from '#lib/constants/frameThemes.ts';

    // Shared by every preview on the page, so the full-size one opens on the same picked
    // mode, palette, view and photo as the card's.
    const shared = $state({
        pickedMode: null as FrameModeId | null,
        // A palette picked here, and the saved one it was picked against — switching the
        // frame's palette in Settings drops it, so the preview follows the frame again.
        pickedPalette: null as { picked: FramePalette; against: FramePalette } | null,
        view: 'live' as 'live' | 'screen' | 'paper',
        photo: undefined as Photo | null | undefined,
    });
    let photoKey = '';
    let photoRequest = 0;
</script>

<script lang="ts">
    import { onMount, untrack } from 'svelte';
    import { CUSTOM_FRAME_THEME, frameDataTheme } from '#lib/constants/frameThemes.ts';
    import { CUSTOM_TOKENS, customThemeTokens } from '#lib/frame/customTheme.ts';
    import { normalizeFrameLayout } from '#lib/constants/frameWidgets.ts';
    import { normalizeSlots } from '#lib/constants/frameTemplates.ts';
    import { frameSettings } from '#lib/stores/FrameSettingsStore.svelte.ts';
    import { frameCanvas, frameUrl, photoAdjustApplies, photoFilter, type FrameOptions } from '#lib/frame/settings.ts';
    import { frameModeLabel, frameModes } from '#lib/constants/frameModes.ts';
    import { modeStore } from '#lib/stores/ModeStore.svelte.ts';
    import { api } from '#lib/api.ts';
    import { poll } from '#lib/utils.ts';
    import { Maximize2 } from '@lucide/svelte';
    import SegmentedControl from '../ui/SegmentedControl.svelte';
    import IconButton from '../ui/IconButton.svelte';
    import Disclosure from '../ui/Disclosure.svelte';
    import Select from '../ui/Select.svelte';

    // The most height (px) the whole preview may take, so a tall portrait frame shrinks to
    // fit the window instead of running off it. Unset: scale to the width alone.
    // `onexpand` adds a button that opens a full-size preview.
    let { maxHeight, onexpand }: { maxHeight?: number; onexpand?: () => void } = $props();

    // Preview-only toggles: on the real frame, the mode is switched by the mode schedule, a
    // manual choice or Button B, and Color/B&W by the Look card or Button C, so they aren't
    // saved here. The preview follows what the frame shows now until one is picked here.
    const previewMode = $derived(shared.pickedMode ?? modeStore.current?.mode ?? 'daily');
    const previewPalette = $derived(
        shared.pickedPalette?.against === modeStore.palette ? shared.pickedPalette.picked : modeStore.palette
    );
    // Live is the page itself; Screen and Paper are the Display service's dithered render.

    // Picked here and not what the frame shows: say so, so the preview's controls aren't
    // mistaken for the frame's own (Mode's "Show instead", the Look card's Colour/B&W).
    const differs = $derived(
        (!!modeStore.current && previewMode !== modeStore.current.mode) || previewPalette !== modeStore.palette
    );
    const paletteLabel = (p: FramePalette) => (p === 'bw' ? 'black & white' : 'colour');

    const layout = $derived(normalizeFrameLayout(frameSettings.layout));
    const slots = $derived(normalizeSlots(frameSettings.template, frameSettings.slots));

    // Ambient and Photo show the photo the Display service holds for the panel (its only
    // source — a pick of the preview's own could differ), handed to every view, so Live,
    // Screen, Paper and the frame itself all show the same one. Asked
    // again when the mode changes, after each settings save lands (a new photo choice picks
    // a new one there), when the pinned photo changes or the Mode card's Next photo moves it
    // on, and every minute to follow the
    // panel's next photo. Undefined while the first answer loads.
    const PHOTO_REFRESH_MS = 60_000;
    const photoMode = $derived(previewMode === 'ambient' || previewMode === 'photo');
    let photoTick = $state(0);
    onMount(() => poll(() => photoTick++, PHOTO_REFRESH_MS));
    $effect(() => {
        if (!photoMode || !frameSettings.loaded || !modeStore.loaded) return;
        const mode = previewMode as 'ambient' | 'photo';
        // Read to ask again when they change
        void [frameSettings.saves, modeStore.current?.photo_id, modeStore.photoMoves, photoTick];
        const key = JSON.stringify([mode, frameSettings.orientation]);
        if (key !== photoKey) {
            photoKey = key;
            shared.photo = undefined;
        }
        const request = ++photoRequest;
        untrack(() => api.display.photo(mode)).then(
            (held) => {
                if (request !== photoRequest) return;
                const p = held ?? null; // none to show, or Display unreachable
                // Keep the same object when the photo hasn't moved on, so nothing reloads
                if (p?.id !== shared.photo?.id || p?.url !== shared.photo?.url) shared.photo = p;
            },
            () => request === photoRequest && (shared.photo = null)
        );
    });

    // Undefined until the current mode is known too, so nothing loads in the wrong mode first.
    const photo = $derived(!modeStore.loaded ? undefined : photoMode ? shared.photo : null);

    const options = $derived<FrameOptions>({
        mode: previewMode,
        palette: previewPalette,
        theme: frameSettings.theme,
        font: frameSettings.font,
        textSize: frameSettings.textSize,
        orientation: frameSettings.orientation,
        width: frameSettings.width,
        height: frameSettings.height,
        layout,
        split: frameSettings.split,
        template: frameSettings.template,
        slots,
        position: frameSettings.ambientPosition,
        photo,
        customTheme: frameSettings.customTheme,
        // Only where Hearth dithers the panel's frame, as the Display service does
        adjust: photoAdjustApplies(frameSettings.dithering, previewPalette) ? frameSettings.photoAdjust : null,
    });

    // The full URL, shown below the preview — without the pinned photo, as the frame loads it.
    const url = $derived(frameUrl({ ...options, photo: null }));

    // A render takes a few seconds of headless Chromium on the host, so wait for the
    // settings to stop changing, and only render while a dithered view is showing. The
    // last render stays loaded under Live, so switching back doesn't render it again.
    let renderSrc = $state('');
    let rendering = $state(false);
    let renderFailed = $state(false);
    $effect(() => {
        if (shared.view === 'live' || photo === undefined) return;
        const next = api.display.previewUrl(options, shared.view);
        const timer = setTimeout(() => {
            if (next === renderSrc) return;
            renderSrc = next;
            rendering = true;
            renderFailed = false;
        }, 600);
        return () => clearTimeout(timer);
    });

    // The iframe only reloads for structural changes (mode, orientation, size, layout,
    // split, template, the picked photo). Theme (Custom's colours too), font, text size and palette are applied to the loaded frame
    // in place below — a reload would refetch everything.
    const previewSrc = $derived.by(() => {
        const structure = {
            mode: previewMode,
            orientation: frameSettings.orientation,
            width: frameSettings.width,
            height: frameSettings.height,
            layout,
            split: frameSettings.split,
            template: frameSettings.template,
            slots,
            photo,
        };
        return untrack(() =>
            frameUrl({
                ...structure,
                palette: previewPalette,
                theme: frameSettings.theme,
                font: frameSettings.font,
                textSize: frameSettings.textSize,
                position: frameSettings.ambientPosition,
                customTheme: frameSettings.customTheme,
            })
        );
    });

    let iframe = $state<HTMLIFrameElement>();

    function applyLook() {
        // Read the settings before touching the iframe: if the frame hasn't loaded yet
        // the early return must not stop the $effect from tracking them.
        const theme = frameDataTheme(frameSettings.theme, previewPalette, frameSettings.customTheme);
        const custom =
            frameSettings.theme === CUSTOM_FRAME_THEME && previewPalette === 'color'
                ? customThemeTokens(frameSettings.customTheme)
                : {};
        const font = frameSettings.font;
        const textSize = frameSettings.textSize;
        const position = frameSettings.ambientPosition;
        const filter = options.adjust ? photoFilter(options.adjust) : '';
        const root = iframe?.contentDocument?.querySelector<HTMLElement>('.frame');
        if (!root) return;
        root.dataset.theme = theme;
        root.dataset.font = font;
        root.dataset.position = position;
        root.style.setProperty('--frame-text', String(textSize / 100));
        // Custom's colours inline, as /frame sets them; cleared for any other theme
        for (const token of CUSTOM_TOKENS) {
            if (custom[token]) root.style.setProperty(`--${token}`, custom[token]);
            else root.style.removeProperty(`--${token}`);
        }
        if (filter) root.style.setProperty('--photo-filter', filter);
        else root.style.removeProperty('--photo-filter');
    }

    $effect(applyLook);

    // /frame is client-rendered, so SvelteKit's start-up navigation focuses its <body> —
    // which pulls this page's focus into the preview, out of reach of Escape, keyboard
    // shortcuts and whatever field was being typed in. Hand it straight back.
    $effect(() => {
        let lastFocus: HTMLElement | null = null;
        const onFocusIn = (e: FocusEvent) => {
            if (e.target !== iframe) lastFocus = e.target as HTMLElement;
        };
        const onBlur = () =>
            setTimeout(() => {
                if (!iframe || document.activeElement !== iframe) return;
                if (lastFocus?.isConnected) lastFocus.focus({ preventScroll: true });
                else iframe.blur();
            });
        document.addEventListener('focusin', onFocusIn);
        window.addEventListener('blur', onBlur);
        return () => {
            document.removeEventListener('focusin', onFocusIn);
            window.removeEventListener('blur', onBlur);
        };
    });

    const size = $derived(
        frameCanvas({
            width: frameSettings.width,
            height: frameSettings.height,
            orientation: frameSettings.orientation,
        })
    );
    // Fit the width available, and the height left after the controls and caption.
    let boxWidth = $state(0);
    // Measured apart from the picture, so its own size never feeds back into the fit.
    let controlsHeight = $state(0);
    let footerHeight = $state(0);
    const scale = $derived.by(() => {
        const byWidth = boxWidth / size.w;
        if (!maxHeight) return byWidth;
        return Math.max(0, Math.min(byWidth, (maxHeight - controlsHeight - footerHeight) / size.h));
    });
</script>

<!--
@component
Live preview of the real /frame page at panel resolution, scaled to fit, with
a preview-only mode and Colour/B&W choice (flagged whenever it differs from what the
frame shows), an optional full-size button and the frame URL.
-->
<div>
    <div bind:offsetHeight={controlsHeight} class="flex flex-wrap items-center gap-3 pb-3">
        <label class="type-label flex items-center gap-2 text-(--text-2)">
            Preview
            <Select
                size="sm"
                value={previewMode}
                onchange={(e) => {
                    const v = (e.target as HTMLSelectElement).value as FrameModeId;
                    // Picking what the frame shows goes back to following it
                    shared.pickedMode = v === modeStore.current?.mode ? null : v;
                }}
            >
                {#each frameModes as m (m.id)}
                    <option value={m.id}>{m.label}{m.id === modeStore.current?.mode ? ' (showing now)' : ''}</option>
                {/each}
            </Select>
        </label>
        <SegmentedControl
            options={[
                { value: 'color', label: 'Colour' },
                { value: 'bw', label: 'B&W' },
            ]}
            value={previewPalette}
            onchange={(v) =>
                (shared.pickedPalette = v === modeStore.palette ? null : { picked: v, against: modeStore.palette })}
            label="Preview palette"
        />
        <SegmentedControl
            options={[
                { value: 'live', label: 'Live' },
                { value: 'screen', label: 'Screen' },
                { value: 'paper', label: 'Paper' },
            ]}
            value={shared.view}
            onchange={(v) => {
                // Coming back after a failed render: clear it so the effect asks again
                if (renderFailed) renderSrc = '';
                shared.view = v;
            }}
            label="Preview view"
        />
        {#if onexpand}
            <IconButton label="Full-size preview" title="Full-size preview" onclick={onexpand} class="ml-auto">
                <Maximize2 class="icon-sm" aria-hidden="true" />
            </IconButton>
        {/if}
        {#if differs && modeStore.current}
            <p class="type-caption w-full text-(--text-2)">
                Preview only — the frame shows {frameModeLabel(modeStore.current.mode)} in {paletteLabel(
                    modeStore.palette
                )}.
                <button
                    type="button"
                    class="underline hover:text-(--text-1)"
                    onclick={() => ((shared.pickedMode = null), (shared.pickedPalette = null))}
                >
                    Match the frame
                </button>
            </p>
        {/if}
    </div>

    <!-- With a height budget the height sets the size; without one, cap the width so a portrait frame isn't huge -->
    <div bind:clientWidth={boxWidth} class={maxHeight ? '' : size.h > size.w ? 'mx-auto max-w-sm' : 'max-w-2xl'}>
        <div
            class="relative mx-auto overflow-hidden rounded-lg border border-(--border)"
            style="width: {size.w * scale}px; height: {size.h * scale}px"
        >
            {#if renderSrc}
                <img
                    src={renderSrc}
                    alt="Dithered frame preview"
                    onload={() => ((rendering = false), (renderFailed = false))}
                    onerror={() => ((rendering = false), (renderFailed = true))}
                    class="absolute inset-0 h-full w-full {shared.view === 'live' ? 'hidden' : ''}"
                />
            {/if}
            {#if shared.view !== 'live' && (rendering || renderFailed || !renderSrc)}
                <div
                    class="type-label absolute inset-0 flex items-center justify-center bg-(--surface)/80 text-(--text-2)"
                >
                    {renderFailed ? 'Couldn’t render the frame — is the renderer running?' : 'Rendering…'}
                </div>
            {/if}
            {#if shared.view === 'live' && boxWidth > 0 && photo !== undefined}
                <iframe
                    bind:this={iframe}
                    onload={applyLook}
                    src={previewSrc}
                    title="Frame preview"
                    tabindex="-1"
                    class="pointer-events-none absolute top-0 left-0 origin-top-left border-0"
                    style="width: {size.w}px; height: {size.h}px; transform: scale({scale})"
                ></iframe>
            {/if}
        </div>
    </div>
    <div bind:offsetHeight={footerHeight} class="pt-2">
        <p class="type-caption text-(--text-2)">
            {#if shared.view === 'live'}
                Shown before dithering — on the panel, fills become an even dot texture.
            {:else}
                {shared.view === 'screen'
                    ? 'The exact pixels the panel will show, in screen colours.'
                    : 'Approximate panel colours — e-paper is greyer and less saturated than a screen.'}
                {#if renderSrc}
                    <a href={renderSrc} target="_blank" rel="noopener noreferrer" class="underline">Open full size</a>.
                {/if}
            {/if}
        </p>
        <Disclosure class="type-caption">
            {#snippet summary()}Frame URL{/snippet}
            <a
                href={url}
                target="_blank"
                rel="noopener noreferrer"
                class="font-mono break-all text-(--text-2) underline"
            >
                {url}
            </a>
        </Disclosure>
    </div>
</div>

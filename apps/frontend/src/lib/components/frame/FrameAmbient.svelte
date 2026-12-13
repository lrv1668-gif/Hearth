<script lang="ts">
    import { photoCredit } from '#lib/photos.ts';
    import type { Photo } from '#lib/api.ts';
    import { weatherStore } from '#lib/stores/WeatherStore.svelte.ts';
    import { PLATE_INSET, onBlockInk, pickBlockInk, plateRect, type Pixels } from '#lib/frame/ink.ts';
    import { getFrameScale } from '#lib/frame/layout.ts';
    import { isAmbientPosition } from '#lib/frame/settings.ts';
    import { updatedTime, weatherSentence } from '#lib/frame/sky.ts';
    import { FRAME_INKS } from '#lib/constants/frameThemes.ts';
    import type { PhotoCard } from '#lib/constants/frameModes.ts';
    import { localDateKey } from '#lib/utils.ts';
    import FrameDatePoster from './FrameDatePoster.svelte';

    let {
        now,
        photo,
        pixels = null,
        card = 'full',
    }: { now: Date; photo: Photo | null; pixels?: Pixels | null; card?: PhotoCard } = $props();

    // Photo mode can drop the card, or keep only an upload's caption.
    const caption = $derived(photo?.source === 'local' ? photo.description : null);

    // When the frame was drawn: the panel holds a render for up to the photo interval, so
    // this is a timestamp ("Updated 3:15"), never a clock that would be wrong in between.
    const updated = $derived(updatedTime(now));
    const todayIndex = $derived(weatherStore.forecast.findIndex((f) => f.date === localDateKey(now)));
    const today = $derived(weatherStore.forecast[todayIndex] ?? null);
    const tomorrow = $derived(todayIndex < 0 ? null : (weatherStore.forecast[todayIndex + 1] ?? null));
    const month = $derived(now.toLocaleDateString('en-US', { month: 'short' }));
    // What the meta line credits after the stamp: Unsplash's photographer (their API guidelines
    // require it wherever the photo is shown, never truncated), a museum work's artist, title and
    // date, or your own upload's caption.
    const credit = $derived(photoCredit(photo, { short: true }));
    // A museum work's credit (public domain, so it may be cut) can outrun the panel, above all in
    // portrait: the meta line is capped and ends in an ellipsis rather than widening the plate.
    const capped = $derived(photo?.source === 'art');

    // Theme tokens that are a pure ink the date block may switch to.
    const INK_TOKENS = ['--block', '--accent', '--text-1', '--text-2', '--done', '--border'];

    const scale = getFrameScale();
    let plate = $state<HTMLElement>();
    let plateW = $state(0);
    let plateH = $state(0);
    // The frame root's position and theme. Settings' preview edits these attributes
    // in place, so watch them rather than reading them once.
    let attrs = $state({ position: '', theme: '' });

    $effect(() => {
        const root = plate?.closest<HTMLElement>('.frame');
        if (!root) return;
        const read = () => (attrs = { position: root.dataset.position ?? '', theme: root.dataset.theme ?? '' });
        read();
        const observer = new MutationObserver(read);
        observer.observe(root, { attributes: true, attributeFilter: ['data-position', 'data-theme'] });
        return () => observer.disconnect();
    });

    // The date block's ink: the theme's --block unless the photo around the plate
    // is close to it, then whichever of the theme's other inks stands out most.
    const block = $derived.by(() => {
        const root = plate?.closest<HTMLElement>('.frame');
        const { position, theme } = attrs;
        if (!pixels || !root || !plateW || !isAmbientPosition(position) || !theme) return null;
        const style = getComputedStyle(root);
        const token = (name: string) => style.getPropertyValue(name).trim().toLowerCase();
        const preferred = token('--block');
        const bg = token('--bg');
        const inks: readonly string[] = FRAME_INKS;
        const candidates = [...new Set(INK_TOKENS.map(token))].filter((ink) => inks.includes(ink) && ink !== bg);
        const frame = { w: root.clientWidth, h: root.clientHeight };
        const ink = pickBlockInk(
            pixels,
            frame,
            plateRect(position, { w: plateW, h: plateH }, frame, scale()),
            candidates,
            preferred,
            scale()
        );
        return ink === preferred ? null : { ink, on: onBlockInk(ink) };
    });
</script>

<!--
@component
Ambient Mode for the e-paper frame: the photo fills the panel, with a small plate in
a corner or at the middle of the top or bottom edge (PRODUCT.md — "information is
peripheral"; where is the frame root's data-position, from Settings → Frame or
?position=): a date block joined to a flat --bg panel, locked to two lines. The month
shares a baseline with the meta line ("Updated 3:15 · Photo: … / Unsplash"), and the
day with the temperature and one sentence of weather. Every edge has the same padding,
with text boxes trimmed to cap height and baseline so the padding is the space you see.
Weather alerts stay off the plate so it never grows; Daily and Night show them. Both
halves are pure inks, not a gradient scrim or a tint: this mode is error-diffusion
dithered for the photo, and tints streak under that (see HARDWARE.md).
The date block takes the theme's --block ink unless the photo around the plate is
close to that colour; then it switches to whichever of the theme's other pure inks
stands out most there (pickBlockInk in lib/frame/ink.ts).
In B&W mode the frame route's CSS greyscales the photo (PRODUCT.md: B&W is pure B&W).
Photo mode reuses this view with `card`: "caption" keeps just an upload's caption on
the flat --bg panel, "none" leaves the photo bare. With no photo at all it shows a date
poster (FrameDatePoster) instead of the plate.
-->
{#if photo}
    <img
        src={photo.url}
        alt={photo.description ?? ''}
        crossorigin="anonymous"
        class="frame-photo absolute inset-0 h-full w-full object-cover"
    />
{:else}
    <!-- No photo to hang: a date poster rather than an error message, which would stay up for hours -->
    <FrameDatePoster {now} note="No photo to show" />
    <p class="type-caption absolute right-16 bottom-8 text-(--text-2)">Updated {updated}</p>
{/if}

{#if photo && card === 'caption' && caption}
    <div class="plate absolute bg-(--bg) p-6" style:--side={PLATE_INSET.side} style:--edge={PLATE_INSET.edge}>
        <p class="trim type-label font-(family-name:--display-family) leading-tight text-(--text-1) italic">
            {caption}
        </p>
    </div>
{/if}

<!-- No border or shadow — the solid inks alone separate the plate from the photo
     (shadows or translucency would dither into speckle on the panel). -->
{#if photo && card === 'full'}
    <!-- One grid holds the date block's two lines and the text beside them, so each row
         shares a baseline: the month with the meta line, the day with the weather. -->
    <div
        bind:this={plate}
        bind:clientWidth={plateW}
        bind:clientHeight={plateH}
        class="plate absolute grid grid-cols-[auto_auto] grid-rows-[auto_auto] bg-(--bg)"
        style:--side={PLATE_INSET.side}
        style:--edge={PLATE_INSET.edge}
        style:--block={block?.ink}
        style:--on-block={block?.on}
    >
        <div class="col-start-1 row-span-2 row-start-1 bg-(--block)"></div>
        <p
            class="trim type-label col-start-1 row-start-1 self-baseline-last px-6 pt-6 leading-none font-semibold tracking-[0.16em] text-(--on-block) uppercase"
        >
            {month}
        </p>
        <p
            class="trim type-stamp col-start-1 row-start-2 self-baseline-last px-6 pt-4.5 pb-6 font-(family-name:--display-family) leading-none font-semibold tracking-[-0.04em] text-(--on-block)"
        >
            {now.getDate()}
        </p>
        <p
            class="trim type-caption col-start-2 row-start-1 self-baseline-last px-6 pt-6 leading-none whitespace-nowrap text-(--text-2)
                {capped ? 'max-w-[60vw] overflow-hidden text-ellipsis' : ''}"
        >
            Updated {updated}{#if credit}<span class="mx-[0.5em]">·</span>{credit}{/if}
        </p>
        {#if weatherStore.current}
            <div class="col-start-2 row-start-2 flex items-baseline-last gap-4 self-baseline-last px-6 pt-4.5 pb-6">
                <p class="trim type-title shrink-0 leading-none font-semibold">
                    {Math.round(weatherStore.current.temperature)}°
                </p>
                <!-- Capped so a long sentence wraps rather than widening the plate; its last line
                     stays on the day's baseline -->
                <p
                    class="trim type-label max-w-[24em] font-(family-name:--display-family) leading-tight text-(--text-2) italic"
                >
                    {weatherSentence(weatherStore.current, today, tomorrow, {
                        withNow: false,
                        hourly: weatherStore.hourly,
                        at: now,
                    })}
                </p>
            </div>
        {/if}
    </div>
{/if}

<style>
    /* Trim each line box to cap height and baseline, so padding is the visible space
       around the letters rather than line-height's (Chromium 133+; the renderer's is newer). */
    .trim {
        text-box: trim-both cap alphabetic;
    }
    /* Inset 64px (times the frame's scale) from the sides, in line with Daily's margins, and
       40px from the top or bottom edge, so it reads as a label against the mat rather than
       floating in the photo; centred along that edge for the middle positions. Keyed off the
       frame root's data-position (not a prop) so the Settings preview can move the card in
       place without reloading. --side/--edge come from PLATE_INSET in lib/frame/ink.ts, which
       plateRect also uses, so the photo sampling can't drift from the CSS. */
    .plate {
        --inset-side: calc(var(--side) * 1px * var(--frame-scale, 1));
        --inset-edge: calc(var(--edge) * 1px * var(--frame-scale, 1));
        bottom: var(--inset-edge);
        left: var(--inset-side);
        /* Size to the content, the same at every position — a middle card would
           otherwise only get the half of the frame right of left: 50% and wrap taller. */
        width: max-content;
        max-width: calc(100% - 2 * var(--inset-side));
    }
    :global(.frame[data-position^='top']) .plate {
        top: var(--inset-edge);
        bottom: auto;
    }
    :global(.frame[data-position$='right']) .plate {
        right: var(--inset-side);
        left: auto;
    }
    :global(.frame[data-position$='middle']) .plate {
        left: 50%;
        transform: translateX(-50%);
    }
</style>

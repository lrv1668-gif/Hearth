<script lang="ts">
    import type { Snippet } from 'svelte';
    import { fitFontSize } from '#lib/frame/layout.ts';

    interface Props {
        /** The largest zoom, as a multiple of the content's own size. Kept modest: it
         *  takes up slack, it doesn't turn a short list into a poster. */
        max?: number;
        children: Snippet;
    }

    let { max = 1.4, children }: Props = $props();

    let box = $state<HTMLElement>();
    let content = $state<HTMLElement>();

    /** How much of the content's one-line (truncate) and clamped (line-clamp) text is cut
     *  off: the hidden share of each, summed. Measured against the text's laid-out box (a
     *  Range), since under CSS zoom Chromium's scrollWidth no longer reports the overflow. */
    function hiddenText(el: HTMLElement): number {
        let hidden = 0;
        const range = document.createRange();
        for (const t of el.querySelectorAll<HTMLElement>('.truncate, [class*="line-clamp"]')) {
            range.selectNodeContents(t);
            const text = range.getBoundingClientRect();
            const box = t.getBoundingClientRect();
            if (text.width > box.width + 1) hidden += 1 - box.width / text.width;
            if (text.height > box.height + 1) hidden += 1 - box.height / text.height;
        }
        return hidden;
    }

    function fit() {
        if (!box || !content) return;
        const el = content;
        const area = box;
        const zoom = (percent: number) => el.style.setProperty('zoom', String(percent / 100));
        // Zooming narrows the room for each line, so it stops before it hides more of the
        // text than the content's own size does — not even a letter (the slack is only
        // for sub-pixel rounding).
        zoom(100);
        const hiddenAtRest = hiddenText(el) + 0.002;
        const best = fitFontSize(
            (percent) => {
                zoom(percent);
                return (
                    area.scrollHeight <= area.clientHeight + 1 &&
                    area.scrollWidth <= area.clientWidth + 1 &&
                    hiddenText(el) <= hiddenAtRest
                );
            },
            100,
            max * 100
        );
        zoom(best);
    }

    // Refit when the content changes (data loads, a list grows), once web fonts have
    // loaded, and when the slot resizes. Only the content's own changes count: the zoom
    // this sets is an attribute, which the observer ignores.
    $effect(() => {
        fit();
        document.fonts.ready.then(fit);
        const resize = new ResizeObserver(fit);
        if (box) resize.observe(box);
        const mutation = new MutationObserver(fit);
        if (content) mutation.observe(content, { childList: true, subtree: true, characterData: true });
        return () => {
            resize.disconnect();
            mutation.disconnect();
        };
    });
</script>

<!--
@component
Grows a widget's whole content (type, icons, rules and gaps alike) with CSS zoom until it
fills its box, up to `max` — for a template slot whose list ran out of things to show
before it ran out of room: three teams, one task due today, a short almanac. Content that
already fills the slot stays at its own size; nothing is ever shrunk, and it stops short of
cutting off (truncate, line-clamp) more text than the content's own size does. Don't wrap content
sized in container units or with FitText, which already fill the slot, or content whose
item count depends on its own width.
-->
<div bind:this={box} class="h-full w-full min-w-0 overflow-hidden">
    <div bind:this={content}>{@render children()}</div>
</div>

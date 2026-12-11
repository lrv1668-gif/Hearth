<script lang="ts">
    import '../app.css';
    import { untrack } from 'svelte';
    import { browser } from '$app/env';
    import { page } from '$app/state';
    import Nav from '#lib/components/Nav.svelte';
    import KeyboardShortcuts from '#lib/components/KeyboardShortcuts.svelte';
    import { loadTasks } from '#lib/stores/TaskStore.svelte.ts';
    import { initTheme } from '#lib/stores/ThemeStore.svelte.ts';
    import { initFontTheme } from '#lib/stores/FontThemeStore.svelte.ts';
    import { initFontSize } from '#lib/stores/FontSizeStore.svelte.ts';
    import { loadCalendarStatus, loadCalendarItems } from '#lib/stores/CalendarStore.svelte.ts';
    import { MINUTE, poll } from '#lib/utils.ts';
    let { children } = $props();

    let loaded = $state(false);

    // The e-paper render target draws its own fixed-size canvas — no nav or app chrome.
    const isFrame = $derived(page.url.pathname.startsWith('/frame'));

    $effect(() => {
        if (browser) {
            // One-time DOM setup; the pickers apply live. Untracked, or every theme pick and
            // font-size step would re-run this effect and reload tasks and the calendar.
            untrack(() => {
                initTheme();
                initFontTheme();
                initFontSize();
            });
            // /frame loads (and awaits) exactly the data its layout needs — skip it here.
            if (!isFrame) {
                loadTasks();
                loadCalendarStatus();
                loadCalendarItems(); // fire-and-forget; returns [] silently when not authenticated
            }
            loaded = true;
        }
    });

    // An always-on screen picks up tasks added from a phone and newly synced events.
    $effect(() => {
        if (!browser || isFrame) return;
        const stopTasks = poll(loadTasks, MINUTE);
        const stopCalendar = poll(loadCalendarItems, 5 * MINUTE);
        return () => {
            stopTasks();
            stopCalendar();
        };
    });
</script>

{#if loaded && isFrame}
    {@render children()}
{:else if loaded}
    <div
        class="flex h-[100dvh] flex-col bg-(--bg) pr-[env(safe-area-inset-right)] pb-[calc(4rem+env(safe-area-inset-bottom))] pl-[env(safe-area-inset-left)] text-(--text-1) transition-colors duration-300 lg:pb-0"
    >
        <Nav />
        <KeyboardShortcuts />
        {@render children()}
    </div>
{/if}

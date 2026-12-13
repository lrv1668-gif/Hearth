<script lang="ts">
    import { onMount } from 'svelte';
    import SkeletonLoader from '#lib/components/SkeletonLoader.svelte';
    import { MINUTE, poll } from '#lib/utils.ts';
    import { almanacStore, loadAlmanac } from '#lib/stores/AlmanacStore.svelte.ts';
    import MoonPhaseView from './views/MoonPhaseView.svelte';

    let loadPromise = $state<Promise<void>>(new Promise(() => {}));

    onMount(() => {
        loadPromise = loadAlmanac();
        // Hourly, so the phase moves on with the night on an always-on screen
        return poll(loadAlmanac, 60 * MINUTE);
    });
</script>

<SkeletonLoader promise={loadPromise}>
    <MoonPhaseView moon={almanacStore.error ? null : (almanacStore.almanac?.moon ?? null)} />
</SkeletonLoader>

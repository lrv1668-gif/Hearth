<script lang="ts">
    import { onMount } from 'svelte';
    import SkeletonLoader from '#lib/components/SkeletonLoader.svelte';
    import { MINUTE, poll } from '#lib/utils.ts';
    import { almanacStore, loadAlmanac } from '#lib/stores/AlmanacStore.svelte.ts';
    import AlmanacView from './views/AlmanacView.svelte';

    let loadPromise = $state<Promise<void>>(new Promise(() => {}));

    onMount(() => {
        loadPromise = loadAlmanac();
        // Hourly, so the almanac's day rolls over on an always-on screen
        return poll(loadAlmanac, 60 * MINUTE);
    });
</script>

<SkeletonLoader promise={loadPromise}>
    <AlmanacView almanac={almanacStore.error ? null : almanacStore.almanac} />
</SkeletonLoader>

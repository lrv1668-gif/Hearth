<script lang="ts">
    import BirdSightingsView from '#lib/components/widgets/views/BirdSightingsView.svelte';
    import { birdsStore } from '#lib/stores/BirdsStore.svelte.ts';
    import FitZoom from '../FitZoom.svelte';

    // `lines`: the slot's line budget.
    let { now, lines }: { now: Date; lines: number } = $props();

    // A wide slot sets the sightings in two columns.
    let w = $state(0);
    let h = $state(0);
    const columns = $derived(h > 0 && w / h > 1.8 ? 2 : 1);
</script>

<!--
@component
Birds Nearby for a template slot: the shared sightings list, in two columns when the slot
is wide, grown to fill what the sightings leave (FitZoom). The free columns use
BirdSightingsView directly.
-->
<div bind:clientWidth={w} bind:clientHeight={h} class="h-full">
    <FitZoom>
        <BirdSightingsView sightings={birdsStore.sightings} {now} {lines} {columns} max={8} />
    </FitZoom>
</div>

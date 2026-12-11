<script lang="ts">
    import MoonPhaseView from './views/MoonPhaseView.svelte';

    /** The dashboard's ticking clock, so the phase rolls over without a reload. */
    let { now = new Date() }: { now?: Date } = $props();
</script>

<MoonPhaseView {now} />

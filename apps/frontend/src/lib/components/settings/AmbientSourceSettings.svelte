<script lang="ts">
    import { onMount } from 'svelte';
    import { frameSettings } from '#lib/stores/FrameSettingsStore.svelte.ts';
    import { api } from '#lib/api.ts';
    import { PHOTO_SOURCES } from '#lib/constants/photos.ts';
    import Chip from '../ui/Chip.svelte';

    let availableSources = $state<string[]>(['unsplash']);
    // The sources this Photos service offers, plus any already ticked so they can be unticked
    const options = $derived(
        PHOTO_SOURCES.filter((s) => availableSources.includes(s.id) || frameSettings.photoSources.includes(s.id))
    );

    onMount(async () => {
        availableSources = await api.photos.sources();
    });
</script>

<p class="type-label mb-3 text-(--text-2)">Tick any — Ambient takes turns between them.</p>
<div class="flex flex-wrap gap-2" role="group" aria-label="Photo sources">
    {#each options as source (source.id)}
        {@const only = frameSettings.photoSources.length === 1 && frameSettings.photoSources[0] === source.id}
        <Chip
            pressed={frameSettings.photoSources.includes(source.id)}
            disabled={only}
            title={only ? 'Ambient needs at least one source' : undefined}
            onclick={() => frameSettings.toggleSource(source.id)}
        >
            {source.label}
        </Chip>
    {/each}
</div>

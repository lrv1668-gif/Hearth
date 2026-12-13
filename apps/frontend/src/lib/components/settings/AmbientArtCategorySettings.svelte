<script lang="ts">
    import { frameSettings } from '#lib/stores/FrameSettingsStore.svelte.ts';
    import { ART_CATEGORIES } from '#lib/constants/photos.ts';
    import Chip from '../ui/Chip.svelte';
</script>

<div class="flex flex-wrap gap-2" role="group" aria-label="Art categories">
    {#each ART_CATEGORIES as cat (cat.id)}
        <Chip
            pressed={frameSettings.artCategories.includes(cat.id)}
            onclick={() => frameSettings.toggleArtCategory(cat.id)}
        >
            {cat.label}
        </Chip>
    {/each}
</div>

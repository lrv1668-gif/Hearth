<script lang="ts">
    import { frameSettings } from '#lib/stores/FrameSettingsStore.svelte.ts';
    import { categoryOptions } from '#lib/constants/ambient.ts';
    import Chip from '../ui/Chip.svelte';
</script>

<div class="flex flex-wrap gap-2" role="group" aria-label="Photo categories">
    {#each categoryOptions.toSorted((a, b) => a.label.localeCompare(b.label)) as cat (cat.id)}
        <Chip
            pressed={frameSettings.photoCategories.includes(cat.id)}
            onclick={() => frameSettings.toggleCategory(cat.id)}
        >
            {cat.label}
        </Chip>
    {/each}
</div>

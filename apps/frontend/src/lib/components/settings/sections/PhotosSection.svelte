<script lang="ts">
    import CardColumns from '#lib/components/ui/CardColumns.svelte';
    import InlineMessage from '#lib/components/ui/InlineMessage.svelte';
    import SettingsCard from '../SettingsCard.svelte';
    import AmbientSourceSettings from '../AmbientSourceSettings.svelte';
    import AmbientCadenceSettings from '../AmbientCadenceSettings.svelte';
    import AmbientCategorySettings from '../AmbientCategorySettings.svelte';
    import AmbientArtCategorySettings from '../AmbientArtCategorySettings.svelte';
    import SettingsGroup from '#lib/components/ui/SettingsGroup.svelte';
    import LocalPhotosSettings from '../LocalPhotosSettings.svelte';
    import FramePhotoSettings from '../FramePhotoSettings.svelte';
    import { frameSettings } from '#lib/stores/FrameSettingsStore.svelte.ts';
</script>

{#if frameSettings.error}
    <InlineMessage tone="error" class="mb-4">
        Can't reach the Display service — photo choices here haven't been saved or reached the frame.
    </InlineMessage>
{/if}
<CardColumns>
    {#snippet left()}
        <SettingsCard
            title="Photo source"
            description="Curated Unsplash photos, public-domain paintings from museum collections, your own uploads, or any mix — for Ambient on the frame and every device."
        >
            <AmbientSourceSettings />
        </SettingsCard>
        <!-- One card for every source's categories, a group per ticked source that has them -->
        {#if frameSettings.photoSources.includes('unsplash') || frameSettings.photoSources.includes('art')}
            <SettingsCard title="Categories" description="What Ambient draws from each source. Shared with the frame.">
                <div class="flex flex-col gap-5">
                    {#if frameSettings.photoSources.includes('unsplash')}
                        <SettingsGroup
                            title="Unsplash"
                            description="Pick any to filter by. Leave all off to show nature."
                        >
                            <AmbientCategorySettings />
                        </SettingsGroup>
                    {/if}
                    {#if frameSettings.photoSources.includes('art')}
                        <SettingsGroup
                            title="Museum art"
                            description="Public-domain works from the Art Institute of Chicago and the Cleveland Museum of Art, picked to fit the frame’s shape. Pick any to draw from; leave all off to show landscapes."
                        >
                            <AmbientArtCategorySettings />
                        </SettingsGroup>
                    {/if}
                </div>
            </SettingsCard>
        {/if}
        <!-- Always shown: Photo mode picks from uploads whatever Ambient's source is -->
        <SettingsCard
            title="My photos"
            description="Your own photos, for Ambient and Photo mode. Open one to see it full size, caption it or show it on the frame."
        >
            <LocalPhotosSettings />
        </SettingsCard>
    {/snippet}
    {#snippet right()}
        <SettingsCard
            title="On the frame"
            description="How often the panel changes photo, where Ambient’s card sits, and what Photo mode shows."
        >
            <FramePhotoSettings />
        </SettingsCard>
        <SettingsCard
            title="Browser slideshow"
            description="How often the /ambient slideshow in this browser changes photo — slower at night — and whether photos drift. The frame keeps its own schedule."
        >
            <AmbientCadenceSettings />
        </SettingsCard>
    {/snippet}
</CardColumns>

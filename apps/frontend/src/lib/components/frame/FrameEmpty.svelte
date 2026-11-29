<script lang="ts">
    // `small`: a quarter slot or the free columns, where the note stays body-sized.
    let { text, small = false }: { text: string; small?: boolean } = $props();
</script>

<!--
@component
A widget's empty or unavailable state, in the display face's italic so it reads as a
designed note rather than as data or an error. In S slots and the free columns it's a
quiet line at body size; in M and L slots it sits centred in the slot at title size.
-->
{#if small}
    <p class="type-body font-(family-name:--display-family) text-(--text-2) italic">{text}</p>
{:else}
    <div class="flex h-full items-center justify-center px-8 text-center">
        <p class="type-title font-(family-name:--display-family) text-(--text-2) italic">{text}</p>
    </div>
{/if}

<script lang="ts">
    let { now }: { now: Date } = $props();

    const month = $derived(now.toLocaleDateString('en-US', { month: 'short' }));
</script>

<!--
@component
The almanac edition's date block: the day of the month on a solid square of the
theme's --block ink. A pure-ink fill maps exactly to the panel, so unlike a tint it
never dithers. (The Ambient plate draws its own, inside its baseline grid.)
-->
<div class="flex h-40 w-40 shrink-0 flex-col justify-between bg-(--block) px-5 pt-5 pb-4 text-(--on-block)">
    <p class="type-label leading-none font-semibold tracking-[0.16em] uppercase">{month}</p>
    <p class="type-date font-(family-name:--display-family) leading-[0.8] font-semibold tracking-[-0.04em]">
        {now.getDate()}
    </p>
</div>

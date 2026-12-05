<script lang="ts">
    import { Droplet, Leaf, SunMedium, Sunrise, Sunset, Wind } from '@lucide/svelte';
    import { weatherStore } from '#lib/stores/WeatherStore.svelte.ts';
    import { alertIcon, weatherIcon } from '#lib/constants/weather.ts';
    import { localDateKey } from '#lib/utils.ts';
    import { rainChance } from '#lib/frame/sky.ts';
    import Skeleton from '#lib/components/Skeleton.svelte';

    // Sunrise, sunset and the fetch time, e.g. "6:42 AM".
    function formatTime(iso: string): string {
        return new Date(iso).toLocaleTimeString('en-US', {
            hour: 'numeric',
            minute: '2-digit',
            hour12: true,
        });
    }
</script>

{#if !weatherStore.loaded}
    <!-- Shaped like the loaded widget so nothing jumps when the forecast lands -->
    <div class="space-y-3" aria-busy="true" aria-label="Loading weather">
        <div class="flex items-center gap-3">
            <Skeleton class="icon-lg shrink-0 rounded-full" />
            <Skeleton class="h-8 w-40" />
        </div>
        <div class="flex gap-1">
            {#each { length: 5 }, i (i)}
                <Skeleton class="h-20 min-w-0 flex-1 rounded-lg" />
            {/each}
        </div>
        <Skeleton class="h-4 w-3/4" />
    </div>
{:else if weatherStore.current}
    {@const WeatherIcon = weatherIcon(weatherStore.current.weather_code, weatherStore.current.is_day)}
    <div class="space-y-3">
        <div class="flex items-center gap-3">
            <WeatherIcon class="icon-lg flex-shrink-0 text-(--accent)" />
            <div class="min-w-0 flex-1">
                <span class="type-display font-semibold text-(--text-1)">
                    {Math.round(weatherStore.current.temperature)}°{weatherStore.current.temperature_unit}
                </span>
                <span class="type-body ml-2 text-(--text-2)">{weatherStore.current.description}</span>
            </div>
            {#if weatherStore.current.fetched_at}
                <span class="type-caption shrink-0 self-start text-(--text-2)">
                    Updated {formatTime(weatherStore.current.fetched_at)}
                </span>
            {/if}
        </div>

        {#if weatherStore.alerts.length > 0}
            <ul class="flex flex-col gap-1">
                {#each weatherStore.alerts as alert (alert.kind)}
                    {@const AlertIcon = alertIcon(alert.kind)}
                    <li class="type-label flex items-center gap-2 font-medium text-(--text-1)">
                        <AlertIcon class="icon-sm shrink-0 text-(--text-2)" />{alert.text}
                    </li>
                {/each}
            </ul>
        {/if}

        {#if weatherStore.forecast.length > 0}
            <div class="flex gap-1 overflow-x-auto">
                {#each weatherStore.forecast.slice(0, 5) as day (day.date)}
                    {@const ForecastIcon = weatherIcon(day.weather_code)}
                    {@const isToday = day.date === localDateKey(new Date())}
                    <div
                        class="flex min-w-0 flex-1 flex-col items-center gap-1 rounded-lg px-1 py-2 {isToday
                            ? 'bg-(--surface-hi)'
                            : 'bg-(--surface)'}"
                    >
                        <span
                            class="type-label w-full truncate text-center {isToday
                                ? 'font-semibold text-(--accent)'
                                : 'text-(--text-1)'}"
                        >
                            {new Date(`${day.date}T00:00`).toLocaleDateString('en-US', {
                                weekday: 'short',
                            })}
                        </span>
                        <ForecastIcon class="icon-md text-(--text-2)" />
                        <div class="type-label flex items-center gap-1">
                            <span class="text-(--text-1)">{Math.round(day.temp_max)}°</span>
                            <span class="text-(--text-2)">{Math.round(day.temp_min)}°</span>
                        </div>
                        {#if rainChance(day) !== null}
                            <span class="type-caption flex items-center gap-0.5 text-(--text-2)">
                                <Droplet class="icon-xs text-(--text-3)" />{rainChance(day)}%
                            </span>
                        {/if}
                        {#if day.expected}
                            <span class="type-caption text-center text-(--text-2)">{day.expected}</span>
                        {/if}
                    </div>
                {/each}
            </div>

            <div class="type-label flex items-center gap-2 text-(--text-2)">
                {#if weatherStore.forecast[0]?.sunrise}
                    <span class="flex items-center gap-1 border-r border-r-(--border) pr-2">
                        <Sunrise class="icon-sm text-(--text-3)" />{formatTime(weatherStore.forecast[0].sunrise)}
                    </span>
                    <span class="flex items-center gap-1 border-r border-r-(--border) pr-2">
                        <Sunset class="icon-sm text-(--text-3)" />{formatTime(weatherStore.forecast[0].sunset)}
                    </span>
                {/if}
                {#if weatherStore.current.uv_index != null}
                    <span
                        class="flex items-center gap-1 border-r border-r-(--border) pr-2"
                        title={weatherStore.current.uv_category ?? undefined}
                    >
                        <SunMedium class="icon-sm text-(--text-3)" />UV {Math.round(weatherStore.current.uv_index)}
                    </span>
                {/if}
                {#if weatherStore.current.us_aqi != null}
                    <span
                        class="flex items-center gap-1 border-r border-r-(--border) pr-2"
                        title={weatherStore.current.aqi_category ?? undefined}
                    >
                        <Leaf class="icon-sm text-(--text-3)" />AQI {weatherStore.current.us_aqi}
                    </span>
                {/if}
                <span class="flex items-center gap-1">
                    <Wind class="icon-sm text-(--text-3)" />{Math.round(weatherStore.current.wind_speed)}
                    {weatherStore.current.wind_unit}
                </span>
            </div>
        {/if}
    </div>
{/if}

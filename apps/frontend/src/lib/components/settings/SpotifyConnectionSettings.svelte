<script lang="ts">
    import { onMount } from 'svelte';
    import { page } from '$app/state';
    import { Disc3 } from '@lucide/svelte';
    import { spotifyStore, refreshNowPlaying } from '#lib/stores/SpotifyStore.svelte.ts';
    import { api } from '#lib/api.ts';
    import Button from '../ui/Button.svelte';
    import ConnectionRow from '../ui/ConnectionRow.svelte';

    // A login saved before the frame's Last Played card asked for listening history
    let needsReconnect = $state(false);

    async function refresh() {
        await refreshNowPlaying();
        needsReconnect = (await api.spotify.status())?.needs_reconnect ?? false;
    }

    onMount(() => {
        refresh();
    });

    const spotifyConnected = $derived(spotifyStore.nowPlaying !== undefined);

    // Set by the Spotify service's OAuth callback when the sign-in didn't go through.
    const errorCode = $derived(page.url.searchParams.get('spotify_error'));
    const errorMessage = $derived.by(() => {
        if (!errorCode || spotifyConnected) return null;
        if (errorCode === 'access_denied') return 'Spotify access wasn’t granted, so nothing was connected.';
        if (errorCode === 'token_exchange_failed')
            return 'Spotify rejected Hearth’s sign-in. Check SPOTIFY_CLIENT_ID and SPOTIFY_CLIENT_SECRET in apps/services/Spotify/.env match the app in Spotify’s developer dashboard, then restart the spotify service.';
        return `Couldn’t connect to Spotify (${errorCode}). The spotify service’s log has details.`;
    });

    async function handleDisconnect() {
        await api.spotify.disconnect();
        await refresh();
    }
</script>

<ConnectionRow
    icon={Disc3}
    name="Spotify"
    status={!spotifyConnected
        ? 'Not connected.'
        : needsReconnect
          ? 'Connected — reconnect to let the frame show what you’ve played.'
          : 'Connected — now playing and listening history are live.'}
    error={errorMessage}
>
    {#snippet actions()}
        {#if spotifyConnected}
            {#if needsReconnect}
                <Button href="/spotify/auth" variant="primary">Reconnect</Button>
            {/if}
            <Button onclick={handleDisconnect}>Disconnect</Button>
        {:else}
            <Button href="/spotify/auth">Connect</Button>
        {/if}
    {/snippet}
</ConnectionRow>

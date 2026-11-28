import { untrack } from 'svelte';

/** How long an edit waits before it's saved, so dragging a slider sends one request. */
export const SAVE_DELAY_MS = 400;

/** How long a failed save waits before it's tried again. */
export const SAVE_RETRY_MS = 15_000;

interface Autosave<T> {
    /** The current values; read inside an effect, so every change is seen. */
    snapshot: () => T;
    /** Sends the values to the server; throws when they don't get there. */
    save: (values: T) => Promise<unknown>;
    /** False while saving would overwrite the server's values with ones it never sent, e.g. the load failed. */
    canSave: () => boolean;
    /** Each save that lands. */
    onSaved: () => void;
    /** Each save that doesn't. */
    onFailed: () => void;
}

/**
 * Saves every change to `snapshot()`, debounced by SAVE_DELAY_MS. A failed save is retried
 * every SAVE_RETRY_MS until one lands — a newer edit takes its place — so a Display restart
 * doesn't leave later edits unsaved until a reload. Skips the values it starts with.
 * Returns the cleanup for onMount.
 */
export function autosave<T>({ snapshot, save, canSave, onSaved, onFailed }: Autosave<T>): () => void {
    let last = JSON.stringify(untrack(snapshot));
    let failing = false;
    let timer: ReturnType<typeof setTimeout> | undefined;

    function schedule(values: T, json: string, delay: number) {
        clearTimeout(timer);
        timer = setTimeout(async () => {
            try {
                await save(values);
                last = json;
                failing = false;
                onSaved();
            } catch {
                failing = true;
                onFailed();
                schedule(values, json, SAVE_RETRY_MS);
            }
        }, delay);
    }

    const stop = $effect.root(() => {
        $effect(() => {
            const values = snapshot();
            const json = JSON.stringify(values);
            // Untracked: a failed save flipping an error flag mustn't reschedule itself
            if (json === last || (!failing && !untrack(canSave))) return;
            schedule(values, json, SAVE_DELAY_MS);
        });
    });
    return () => {
        clearTimeout(timer);
        stop();
    };
}

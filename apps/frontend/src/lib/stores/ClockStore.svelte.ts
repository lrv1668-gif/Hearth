import { createSubscriber } from 'svelte/reactivity';
import { MINUTE } from '#lib/utils.ts';

/**
 * Calls `onTick` on each minute boundary until the returned function is called. The delay
 * is recomputed every tick (not a fixed setInterval), so it re-aligns after a
 * suspend/resume or an NTP correction.
 */
export function everyMinute(onTick: () => void): () => void {
    const untilNextMinute = () => MINUTE - (Date.now() % MINUTE);
    const tick = () => {
        onTick();
        timeout = setTimeout(tick, untilNextMinute());
    };
    let timeout = setTimeout(tick, untilNextMinute());
    return () => clearTimeout(timeout);
}

/**
 * The time to the minute, shared by every view that has to roll over at midnight on an
 * always-on screen. Reading `now` in a component or `$derived` keeps it ticking while
 * anything reads it; read outside a reactive context it is simply the current time.
 */
class ClockStore {
    #now = new Date();
    #subscribe = createSubscriber((update) => {
        // Nothing read the clock while it was idle, so catch up before the first read
        this.#now = new Date();
        return everyMinute(() => {
            this.#now = new Date();
            update();
        });
    });

    get now(): Date {
        if (!$effect.tracking()) return new Date();
        this.#subscribe();
        return this.#now;
    }
}

export const clock = new ClockStore();

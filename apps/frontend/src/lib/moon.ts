/** Drawing the moon the Almanac service reports — the phase itself is the service's. */

/** The lit portion as an SVG path centred on 0,0, for a phase in [0, 1]: a half-circle for
 *  the lit side plus an elliptical terminator arc back to the top. */
export function moonPath(phase: number, r = 40): string {
    const tx = r * Math.cos(2 * Math.PI * phase); // terminator x-radius (signed)
    const rx = Math.abs(tx);
    if (phase < 0.5) {
        // Waxing — right side lit; the terminator bulges right for a crescent, left for a gibbous
        const sweep = tx >= 0 ? 0 : 1;
        return `M 0,${-r} A ${r},${r} 0 0 1 0,${r} A ${rx},${r} 0 0 ${sweep} 0,${-r} Z`;
    } else {
        // Waning — left side lit; the terminator bulges left for a crescent, right for a gibbous
        const sweep = tx >= 0 ? 1 : 0;
        return `M 0,${-r} A ${r},${r} 0 0 0 0,${r} A ${rx},${r} 0 0 ${sweep} 0,${-r} Z`;
    }
}

/** "Full Moon in 3 days" */
export function nextPhaseText(moon: { next_phase: string; days_until_next_phase: number }): string {
    const days = moon.days_until_next_phase;
    return `${moon.next_phase} in ${days} day${days === 1 ? '' : 's'}`;
}

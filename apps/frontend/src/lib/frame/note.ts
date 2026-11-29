/** One typed line of a Note-mode body: a list item ("- ", "* " or "• " at its start, which
 *  the frame draws as a bullet with a hanging indent), a plain line, or a blank line. */
export type NoteLine = { kind: 'item' | 'text'; text: string } | { kind: 'gap' };

const BULLET = /^\s*[-*•]\s+/;

/** The body's lines as typed, blank lines at either end dropped. */
export function noteLines(body: string): NoteLine[] {
    const text = body.replace(/^\s*\n|\n\s*$/g, '').trimEnd();
    if (!text) return [];
    return text.split('\n').map((line): NoteLine => {
        if (!line.trim()) return { kind: 'gap' };
        if (BULLET.test(line)) return { kind: 'item', text: line.replace(BULLET, '') };
        return { kind: 'text', text: line };
    });
}

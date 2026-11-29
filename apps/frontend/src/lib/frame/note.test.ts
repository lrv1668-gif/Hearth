import { describe, expect, it } from 'vitest';
import { noteLines } from './note.ts';

describe('noteLines', () => {
    it('turns "- ", "* " and "• " lines into list items without their marker', () => {
        expect(noteLines('- Lie boldly.\n* Guard your drink.\n• No peeking.')).toEqual([
            { kind: 'item', text: 'Lie boldly.' },
            { kind: 'item', text: 'Guard your drink.' },
            { kind: 'item', text: 'No peeking.' },
        ]);
    });

    it('keeps plain lines and blank lines between them', () => {
        expect(noteLines('Rules\n\nArrive.')).toEqual([
            { kind: 'text', text: 'Rules' },
            { kind: 'gap' },
            { kind: 'text', text: 'Arrive.' },
        ]);
    });

    it('leaves a hyphen without a following space, or mid-line, as text', () => {
        expect(noteLines('-5° tonight\nWi-Fi - upstairs')).toEqual([
            { kind: 'text', text: '-5° tonight' },
            { kind: 'text', text: 'Wi-Fi - upstairs' },
        ]);
    });

    it('drops blank lines at either end, and is empty for a blank body', () => {
        expect(noteLines('\n\nHello\n\n')).toEqual([{ kind: 'text', text: 'Hello' }]);
        expect(noteLines('  \n ')).toEqual([]);
    });
});

import { describe, expect, it } from 'vitest';
import type { CompositionItem, Stroke } from './types';
import { applyEdit, diffItems, isEmptyEdit } from './sharedEdit';

const sticker = (id: string, x = 0.5): CompositionItem => ({
  id,
  kind: 'sticker',
  stickerId: 'cat',
  x,
  y: 0.5,
  scale: 1,
  rotation: 0,
});
const line = (id: string): Stroke => ({ id, color: '#FF0000', width: 10, points: [0, 0, 50, 50] });
const layer = (id: string, ...strokes: Stroke[]): CompositionItem => ({
  id,
  kind: 'drawing',
  x: 0.5,
  y: 0.5,
  scale: 1,
  rotation: 0,
  strokes,
});
const ids = (items: CompositionItem[]) => items.map((i) => i.id);
const strokeIds = (item: CompositionItem | undefined) => item?.strokes?.map((s) => s.id);

describe('shared edits', () => {
  it('turn one picture into the other', () => {
    const from = [sticker('a'), sticker('b'), layer('ink', line('1'), line('2'))];
    const to = [sticker('b'), sticker('a', 0.9), layer('ink', line('1'), line('3')), sticker('c')];

    const edit = diffItems(from, to);

    expect(applyEdit(from, edit)).toEqual(to);
    expect(edit.strokes).toEqual([{ itemId: 'ink', add: [line('3')], remove: ['2'] }]);
    expect(isEmptyEdit(diffItems(to, to))).toBe(true);
  });

  it('keep what someone else did at the same time', () => {
    const base = [sticker('a'), layer('ink', line('1'))];
    // I move "a" and draw line 2; meanwhile the other person drew line 3 and added "z".
    const mine = diffItems(base, [sticker('a', 0.2), layer('ink', line('1'), line('2'))]);
    const theirs = [sticker('a'), layer('ink', line('1'), line('3')), sticker('z')];

    const merged = applyEdit(theirs, mine);

    expect(ids(merged)).toEqual(['a', 'ink', 'z']);
    expect(merged[0]!.x).toBe(0.2);
    expect(strokeIds(merged[1])).toEqual(['1', '3', '2']);
  });

  it('give the same picture when applied twice', () => {
    const base = [sticker('a'), sticker('b'), layer('ink', line('1'))];
    const edit = diffItems(base, [sticker('b'), layer('ink', line('2')), sticker('a')]);

    const once = applyEdit(base, edit);

    expect(applyEdit(once, edit)).toEqual(once);
  });

  it('drop a layer when its last line is undone, and bring it back if someone draws on it', () => {
    const base = [layer('ink', line('1'))];
    expect(applyEdit(base, { strokes: [{ itemId: 'ink', remove: ['1'] }] })).toEqual([]);

    const drawn = applyEdit([], { strokes: [{ itemId: 'ink', add: [line('2')] }] });
    expect(strokeIds(drawn[0])).toEqual(['2']);
  });

  it('only move the items the sender knew about', () => {
    const current = [sticker('a'), sticker('new'), sticker('b')];

    expect(ids(applyEdit(current, { order: ['b', 'a'] }))).toEqual(['b', 'new', 'a']);
  });
});

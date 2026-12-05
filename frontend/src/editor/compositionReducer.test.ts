import { describe, expect, it } from 'vitest';
import {
  createEditorState,
  createStickerItem,
  createTextItem,
  editorReducer,
  MAX_ITEMS,
  MAX_SCALE,
  normalizeRotation,
  placement,
  type EditorState,
} from './compositionReducer';

const withItems = (count: number): EditorState =>
  Array.from({ length: count }).reduce<EditorState>(
    (state, _, i) => editorReducer(state, { type: 'add', item: createStickerItem('star', i) }),
    createEditorState(),
  );

describe('editorReducer', () => {
  it('adds an item and selects it', () => {
    const item = createStickerItem('cat', 0);
    const state = editorReducer(createEditorState(), { type: 'add', item });

    expect(state.items).toHaveLength(1);
    expect(state.selectedId).toBe(item.id);
  });

  it(`refuses more than ${MAX_ITEMS} items`, () => {
    const full = withItems(MAX_ITEMS);
    const next = editorReducer(full, { type: 'add', item: createStickerItem('cat', 0) });

    expect(next).toBe(full);
  });

  it('clamps position, scale and rotation when updating', () => {
    const state = withItems(1);
    const id = state.items[0]!.id;
    const next = editorReducer(state, {
      type: 'update',
      id,
      patch: { x: 5, y: -2, scale: 99, rotation: 270 },
    });

    expect(next.items[0]).toMatchObject({ x: 1, y: 0, scale: MAX_SCALE, rotation: -90 });
  });

  it('undoes the last change, but a drag gesture counts as one step', () => {
    let state = withItems(1);
    const id = state.items[0]!.id;
    const before = state.items[0]!;

    state = editorReducer(state, { type: 'checkpoint' });
    for (const x of [0.5, 0.6, 0.7]) {
      state = editorReducer(state, { type: 'update', id, patch: { x }, record: false });
    }
    expect(state.items[0]!.x).toBe(0.7);

    state = editorReducer(state, { type: 'undo' });
    expect(state.items[0]).toEqual(before);
  });

  it('removes items and clears the selection', () => {
    const state = withItems(2);
    const id = state.selectedId!;
    const next = editorReducer(state, { type: 'remove', id });

    expect(next.items).toHaveLength(1);
    expect(next.selectedId).toBeNull();
  });

  it('changes layer order', () => {
    const state = withItems(2);
    const [first, second] = state.items;
    const next = editorReducer(state, { type: 'reorder', id: first!.id, direction: 'forward' });

    expect(next.items.map((i) => i.id)).toEqual([second!.id, first!.id]);
  });

  it('loads a starting composition with an empty history', () => {
    const text = createTextItem('hi', '#2B2B2B', 0);
    const next = editorReducer(withItems(3), { type: 'load', items: [text] });

    expect(next.items).toEqual([text]);
    expect(next.history).toHaveLength(0);
  });
});

describe('normalizeRotation', () => {
  it.each([
    [0, 0],
    [190, -170],
    [-190, 170],
    [360, 0],
    [180, 180],
  ])('%d° becomes %d°', (input, expected) => {
    expect(normalizeRotation(input)).toBe(expected);
  });
});

describe('placement', () => {
  it('starts in the centre and spreads later items apart inside the canvas', () => {
    const points = Array.from({ length: 8 }, (_, i) => placement(i));

    expect(points[0]).toEqual({ x: 0.5, y: 0.5 });
    for (const [i, a] of points.entries()) {
      expect(a.x).toBeGreaterThanOrEqual(0.12);
      expect(a.y).toBeLessThanOrEqual(0.88);
      for (const b of points.slice(i + 1)) {
        expect(Math.hypot(a.x - b.x, a.y - b.y)).toBeGreaterThan(0.08);
      }
    }
  });
});

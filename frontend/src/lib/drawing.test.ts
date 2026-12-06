import { describe, expect, it } from 'vitest';
import { createEditorState, createStickerItem, editorReducer } from '../editor/compositionReducer';
import { newItems, reachesBottom } from './composition';
import {
  addPoint,
  applyStroke,
  colorName,
  COLOR_SLIDER_MAX,
  GREY_STRETCH,
  penColor,
  DRAWING_HEIGHT,
  DRAWING_WIDTH,
  MAX_DRAWING_POINTS,
  simplify,
  strokePath,
  toCanvasPoint,
} from './drawing';
import type { CompositionItem, Stroke } from './types';

const ink = (points: number[], color = '#2B2B2B'): Stroke => ({ color, width: 14, points });
const eraser = (points: number[]): Stroke => ({ color: null, width: 25, erase: true, points });
const sticker = (): CompositionItem => createStickerItem('star', 0);

describe('drawing', () => {
  it('turns a pointer position into canvas units and keeps it on the canvas', () => {
    const rect = { left: 100, top: 50, width: 400, height: 300 } as DOMRect;
    expect(toCanvasPoint(rect, 300, 200)).toEqual([DRAWING_WIDTH / 2, DRAWING_HEIGHT / 2]);
    expect(toCanvasPoint(rect, 0, 9999)).toEqual([0, DRAWING_HEIGHT]);
  });

  it('skips points right next to the last one and straightens lines that hardly bend', () => {
    const points = [0, 0];
    expect(addPoint(points, 1, 0)).toBe(false);
    expect(addPoint(points, 50, 0)).toBe(true);
    expect(simplify([0, 0, 50, 0.4, 100, 0, 100, 80])).toEqual([0, 0, 100, 0, 100, 80]);
  });

  it('draws one point as a dot and longer lines as curves', () => {
    expect(strokePath([5, 6])).toBe('M5 6L5 6');
    expect(strokePath([0, 0, 10, 10, 20, 0])).toBe('M0 0Q10 10 15 5L20 0');
  });

  it('puts ink on the top drawing layer, or a new layer when a sticker is on top', () => {
    const first = applyStroke([], ink([1, 1, 9, 9]), 'a', 40);
    const second = applyStroke(first, ink([2, 2]), 'b', 40);
    expect(second).toHaveLength(1);
    expect(second[0]!.strokes).toHaveLength(2);

    const covered = [...second, sticker()];
    const third = applyStroke(covered, ink([3, 3]), 'c', 40);
    expect(third.map((i) => i.kind)).toEqual(['drawing', 'sticker', 'drawing']);
    expect(third[2]!.id).toBe('c');
  });

  it('rubs out ink in every layer but never adds a layer of its own', () => {
    const items = applyStroke([...applyStroke([], ink([1, 1]), 'a', 40), sticker()], ink([2, 2]), 'b', 40);
    const erased = applyStroke(items, eraser([1, 1]), 'x', 40);
    expect(erased.filter((i) => i.kind === 'drawing').every((i) => i.strokes!.at(-1)!.erase)).toBe(true);

    const onlyStickers = [sticker()];
    expect(applyStroke(onlyStickers, eraser([1, 1]), 'x', 40)).toBe(onlyStickers);
  });

  it('stops when the drawing is too detailed or the picture is full', () => {
    const big = ink(Array.from({ length: MAX_DRAWING_POINTS * 2 }, () => 5));
    const full = applyStroke([], big, 'a', 40);
    expect(applyStroke(full, ink([1, 1]), 'b', 40)).toBe(full);

    const crowded = [sticker()];
    expect(applyStroke(crowded, ink([1, 1]), 'a', 1)).toBe(crowded);
  });

  it('counts new strokes on an old layer as something new, and finds ink near the bottom', () => {
    const before = applyStroke([], ink([10, 10]), 'a', 40);
    const after = applyStroke(before, ink([10, 740]), 'b', 40);
    expect(newItems(before, before)).toHaveLength(0);
    expect(newItems(after, before)).toHaveLength(1);
    expect(reachesBottom({ items: before })).toBe(false);
    expect(reachesBottom({ items: after })).toBe(true);
  });

  it('can be undone stroke by stroke and cleared without touching stickers', () => {
    let state = editorReducer(createEditorState(), { type: 'add', item: sticker() });
    state = editorReducer(state, { type: 'draw', stroke: ink([1, 1]), layerId: 'a' });
    state = editorReducer(state, { type: 'draw', stroke: ink([2, 2]), layerId: 'b' });
    expect(state.items[1]!.strokes).toHaveLength(2);

    const undone = editorReducer(state, { type: 'undo' });
    expect(undone.items[1]!.strokes).toHaveLength(1);

    const cleared = editorReducer(state, { type: 'clearDrawing' });
    expect(cleared.items.map((i) => i.kind)).toEqual(['sticker']);
  });

  it('turns the colour and shade sliders into a colour and a name', () => {
    const red = GREY_STRETCH;
    expect(penColor({ hue: red, shade: 50 })).toBe('#FF0000');
    expect(penColor({ hue: red + 240, shade: 50 })).toBe('#0000FF');
    expect(penColor({ hue: red, shade: 0 })).toBe('#000000');
    expect(penColor({ hue: COLOR_SLIDER_MAX, shade: 100 })).toBe('#FFFFFF');
    // The first stretch of the colour slider is grey.
    expect(penColor({ hue: 0, shade: 50 })).toBe('#808080');

    expect(colorName({ hue: red + 240, shade: 20 })).toBe('Dark blue');
    expect(colorName({ hue: 3, shade: 80 })).toBe('Light grey');
    expect(colorName({ hue: red + 120, shade: 50 })).toBe('Green');
    expect(colorName({ hue: red + 60, shade: 2 })).toBe('Black');
  });

  it('places a dropped sticker where it was dropped', () => {
    const item = createStickerItem('star', 3, { x: 0.25, y: 1.4 });
    expect([item.x, item.y]).toEqual([0.25, 1]);
  });
});

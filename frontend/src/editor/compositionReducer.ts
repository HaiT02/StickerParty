import { applyStroke, isDrawing } from '../lib/drawing';
import type { CompositionItem, Stroke } from '../lib/types';

export const MAX_ITEMS = 40;
export const MIN_SCALE = 0.25;
export const MAX_SCALE = 4;
export const MOVE_STEP = 0.02;
export const FINE_MOVE_STEP = 0.005;
export const SCALE_STEP = 0.1;
export const ROTATE_STEP = 15;
const HISTORY_LIMIT = 50;

export interface EditorState {
  items: CompositionItem[];
  selectedId: string | null;
  /** Previous versions of `items` for undo. */
  history: CompositionItem[][];
}

export type EditorAction =
  | { type: 'add'; item: CompositionItem }
  | { type: 'update'; id: string; patch: Partial<Omit<CompositionItem, 'id' | 'kind'>>; record?: boolean }
  /** Saves an undo point before a drag gesture; the gesture's many updates use record: false. */
  | { type: 'checkpoint' }
  | { type: 'remove'; id: string }
  | { type: 'select'; id: string | null }
  | { type: 'reorder'; id: string; direction: 'forward' | 'backward' }
  /** A pen or eraser stroke; `layerId` names the new layer if one is needed. */
  | { type: 'draw'; stroke: Stroke; layerId: string }
  /** Removes every drawing layer, keeping stickers and text. */
  | { type: 'clearDrawing' }
  | { type: 'clear' }
  | { type: 'undo' }
  | { type: 'load'; items: CompositionItem[] }
  /** Solo: someone else changed the picture; the undo history is adjusted to match. */
  | { type: 'sync'; items: CompositionItem[]; history: CompositionItem[][] };

export function createEditorState(items: CompositionItem[] = []): EditorState {
  return { items, selectedId: null, history: [] };
}

export const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value));

export function normalizeRotation(degrees: number): number {
  let normalized = degrees % 360;
  if (normalized > 180) normalized -= 360;
  if (normalized <= -180) normalized += 360;
  return normalized;
}

function sanitize(item: CompositionItem): CompositionItem {
  if (isDrawing(item)) return { ...item, x: 0.5, y: 0.5, scale: 1, rotation: 0 };
  return {
    ...item,
    x: clamp(item.x, 0, 1),
    y: clamp(item.y, 0, 1),
    scale: clamp(item.scale, MIN_SCALE, MAX_SCALE),
    rotation: normalizeRotation(item.rotation),
  };
}

function withHistory(state: EditorState): CompositionItem[][] {
  return [...state.history, state.items].slice(-HISTORY_LIMIT);
}

export function editorReducer(state: EditorState, action: EditorAction): EditorState {
  switch (action.type) {
    case 'add': {
      if (state.items.length >= MAX_ITEMS) return state;
      return {
        items: [...state.items, sanitize(action.item)],
        selectedId: action.item.id,
        history: withHistory(state),
      };
    }
    case 'update': {
      const index = state.items.findIndex((item) => item.id === action.id);
      const current = state.items[index];
      if (!current) return state;
      const items = [...state.items];
      items[index] = sanitize({ ...current, ...action.patch });
      return { ...state, items, history: action.record === false ? state.history : withHistory(state) };
    }
    case 'checkpoint':
      return { ...state, history: withHistory(state) };
    case 'remove': {
      if (!state.items.some((item) => item.id === action.id)) return state;
      return {
        items: state.items.filter((item) => item.id !== action.id),
        selectedId: state.selectedId === action.id ? null : state.selectedId,
        history: withHistory(state),
      };
    }
    case 'select':
      return { ...state, selectedId: action.id };
    case 'reorder': {
      const index = state.items.findIndex((item) => item.id === action.id);
      const target = action.direction === 'forward' ? index + 1 : index - 1;
      if (index < 0 || target < 0 || target >= state.items.length) return state;
      const items = [...state.items];
      [items[index], items[target]] = [items[target]!, items[index]!];
      return { ...state, items, history: withHistory(state) };
    }
    case 'draw': {
      const items = applyStroke(state.items, action.stroke, action.layerId, MAX_ITEMS);
      if (items === state.items) return state;
      return { ...state, items, history: withHistory(state) };
    }
    case 'clearDrawing': {
      if (!state.items.some(isDrawing)) return state;
      return { ...state, items: state.items.filter((item) => !isDrawing(item)), history: withHistory(state) };
    }
    case 'clear':
      if (state.items.length === 0) return state;
      return { items: [], selectedId: null, history: withHistory(state) };
    case 'undo': {
      const previous = state.history.at(-1);
      if (!previous) return state;
      const selectedStillExists = previous.some((item) => item.id === state.selectedId);
      return {
        items: previous,
        selectedId: selectedStillExists ? state.selectedId : null,
        history: state.history.slice(0, -1),
      };
    }
    case 'load':
      return createEditorState(action.items.map(sanitize));
    case 'sync':
      return {
        items: action.items,
        history: action.history,
        selectedId: action.items.some((item) => item.id === state.selectedId) ? state.selectedId : null,
      };
  }
}

let counter = 0;
export function newId(): string {
  counter += 1;
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `item-${Date.now().toString(36)}-${counter}`;
}

const GOLDEN_ANGLE = Math.PI * (3 - Math.sqrt(5));

/**
 * Where a new item lands: the first in the centre, the following ones spread outwards on a
 * sunflower spiral so they do not cover each other. Deterministic, so it is easy to test.
 */
export function placement(existingCount: number): { x: number; y: number } {
  const n = existingCount % 10;
  const radius = 0.14 * Math.sqrt(n);
  const angle = n * GOLDEN_ANGLE;
  const round = (value: number) => Math.round(value * 1000) / 1000;
  return {
    x: round(clamp(0.5 + radius * Math.cos(angle), 0.12, 0.88)),
    y: round(clamp(0.5 + radius * Math.sin(angle), 0.12, 0.88)),
  };
}

/** A sticker where it was dropped, or (without a position) on the next free spot of the spiral. */
export function createStickerItem(
  stickerId: string,
  existingCount: number,
  at?: { x: number; y: number },
): CompositionItem {
  const { x, y } = at ?? placement(existingCount);
  return {
    id: newId(),
    kind: 'sticker',
    stickerId,
    x: clamp(x, 0, 1),
    y: clamp(y, 0, 1),
    scale: 1,
    rotation: 0,
  };
}

export function createTextItem(text: string, color: string, existingCount: number): CompositionItem {
  return { id: newId(), kind: 'text', text, color, ...placement(existingCount), scale: 1, rotation: 0 };
}

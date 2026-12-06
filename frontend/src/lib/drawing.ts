import type { CompositionItem, Stroke } from './types';

// Same limits as the server (Composition.cs).
export const DRAWING_WIDTH = 1000;
export const DRAWING_HEIGHT = 750;
export const MAX_STROKES = 400;
export const MAX_DRAWING_POINTS = 6000;

/** Points closer than this to the last one are skipped while drawing. */
const MIN_POINT_GAP = 2;
/** How far a simplified line may stray from what was drawn, in canvas units. */
const SIMPLIFY_TOLERANCE = 1.2;

export const PEN_COLORS = [
  { name: 'Ink', value: '#2B2B2B' },
  { name: 'White', value: '#FFFFFF' },
  { name: 'Grey', value: '#8A8A8A' },
  { name: 'Red', value: '#D63A2F' },
  { name: 'Orange', value: '#F08A24' },
  { name: 'Yellow', value: '#F7CB2D' },
  { name: 'Green', value: '#3A9B5A' },
  { name: 'Blue', value: '#2F6FD6' },
  { name: 'Purple', value: '#7B4DB8' },
  { name: 'Pink', value: '#EE7DB5' },
  { name: 'Brown', value: '#8B5A34' },
] as const;

export const PEN_SIZES = [
  { name: 'Thin', value: 6 },
  { name: 'Medium', value: 14 },
  { name: 'Thick', value: 28 },
  { name: 'Huge', value: 52 },
] as const;

export interface PenSettings {
  color: string;
  size: number;
  erase: boolean;
}

export const DEFAULT_PEN: PenSettings = {
  color: PEN_COLORS[0].value,
  size: PEN_SIZES[1].value,
  erase: false,
};

/** The eraser is wider than the pen at the same size, which is how erasing feels right. */
export const ERASER_FACTOR = 1.8;

export function isDrawing(item: CompositionItem): boolean {
  return item.kind === 'drawing';
}

/** A point on the canvas, in drawing units, from where the pointer is on the stage. */
export function toCanvasPoint(rect: DOMRect, clientX: number, clientY: number): [number, number] {
  const x = ((clientX - rect.left) / rect.width) * DRAWING_WIDTH;
  const y = ((clientY - rect.top) / rect.height) * DRAWING_HEIGHT;
  return [
    Math.round(Math.min(DRAWING_WIDTH, Math.max(0, x))),
    Math.round(Math.min(DRAWING_HEIGHT, Math.max(0, y))),
  ];
}

/** Adds a point unless it is right next to the previous one. Returns true if it was added. */
export function addPoint(points: number[], x: number, y: number): boolean {
  const n = points.length;
  if (n >= 2 && Math.hypot(x - points[n - 2]!, y - points[n - 1]!) < MIN_POINT_GAP) return false;
  points.push(x, y);
  return true;
}

/** Ramer–Douglas–Peucker: drops points that hardly change the line, so drawings stay small. */
export function simplify(points: number[], tolerance = SIMPLIFY_TOLERANCE): number[] {
  const count = points.length / 2;
  if (count <= 2) return [...points];
  const keep = new Uint8Array(count);
  keep[0] = 1;
  keep[count - 1] = 1;
  const stack: Array<[number, number]> = [[0, count - 1]];
  while (stack.length > 0) {
    const [first, last] = stack.pop()!;
    const ax = points[first * 2]!;
    const ay = points[first * 2 + 1]!;
    const bx = points[last * 2]!;
    const by = points[last * 2 + 1]!;
    const length = Math.hypot(bx - ax, by - ay);
    let farthest = -1;
    let distance = tolerance;
    for (let i = first + 1; i < last; i++) {
      const px = points[i * 2]!;
      const py = points[i * 2 + 1]!;
      const d =
        length === 0
          ? Math.hypot(px - ax, py - ay)
          : Math.abs((bx - ax) * (ay - py) - (ax - px) * (by - ay)) / length;
      if (d > distance) {
        distance = d;
        farthest = i;
      }
    }
    if (farthest >= 0) {
      keep[farthest] = 1;
      stack.push([first, farthest], [farthest, last]);
    }
  }
  const result: number[] = [];
  for (let i = 0; i < count; i++) if (keep[i]) result.push(points[i * 2]!, points[i * 2 + 1]!);
  return result;
}

/** A smooth SVG path through the points (quadratic curves through the midpoints). */
export function strokePath(points: number[]): string {
  const count = points.length / 2;
  if (count === 0) return '';
  const x = (i: number) => points[i * 2]!;
  const y = (i: number) => points[i * 2 + 1]!;
  // A single point is drawn as a dot: a line of length zero with round ends.
  if (count === 1) return `M${x(0)} ${y(0)}L${x(0)} ${y(0)}`;
  if (count === 2) return `M${x(0)} ${y(0)}L${x(1)} ${y(1)}`;
  let d = `M${x(0)} ${y(0)}`;
  for (let i = 1; i < count - 1; i++) {
    const mx = (x(i) + x(i + 1)) / 2;
    const my = (y(i) + y(i + 1)) / 2;
    d += `Q${x(i)} ${y(i)} ${mx} ${my}`;
  }
  return `${d}L${x(count - 1)} ${y(count - 1)}`;
}

/** How many strokes and points the picture's drawing layers hold. */
export function drawingSize(items: CompositionItem[]): { strokes: number; points: number } {
  let strokes = 0;
  let points = 0;
  for (const item of items) {
    for (const stroke of item.strokes ?? []) {
      strokes += 1;
      points += stroke.points.length / 2;
    }
  }
  return { strokes, points };
}

/**
 * The items with a new stroke added. Ink goes on the drawing layer at the top, or on a new layer
 * if a sticker or text is on top. The eraser rubs out ink in every layer, never stickers or text.
 * Returns the same array when nothing changes (nothing to erase, or the picture is full).
 */
export function applyStroke(
  items: CompositionItem[],
  stroke: Stroke,
  newLayerId: string,
  maxItems: number,
): CompositionItem[] {
  if (stroke.points.length < 2) return items;
  const size = drawingSize(items);
  const layers = items.filter(isDrawing).length;
  const added = stroke.erase ? layers : 1;
  if (
    size.strokes + added > MAX_STROKES ||
    size.points + (stroke.points.length / 2) * added > MAX_DRAWING_POINTS
  ) {
    return items;
  }

  if (stroke.erase) {
    if (layers === 0) return items;
    return items.map((item) =>
      isDrawing(item) ? { ...item, strokes: [...(item.strokes ?? []), stroke] } : item,
    );
  }

  const top = items.at(-1);
  if (top && isDrawing(top)) {
    return [...items.slice(0, -1), { ...top, strokes: [...(top.strokes ?? []), stroke] }];
  }
  if (items.length >= maxItems) return items;
  return [
    ...items,
    { id: newLayerId, kind: 'drawing', x: 0.5, y: 0.5, scale: 1, rotation: 0, strokes: [stroke] },
  ];
}

/** True if a drawing layer has ink that reaches below the given height (a fraction, 0–1). */
export function inkReachesBelow(item: CompositionItem, fraction: number): boolean {
  const limit = fraction * DRAWING_HEIGHT;
  return (item.strokes ?? []).some(
    (stroke) =>
      !stroke.erase && stroke.points.some((value, i) => i % 2 === 1 && value + stroke.width / 2 > limit),
  );
}

/** Two drawing layers hold the same strokes. */
export function sameStrokes(a: Stroke[] | null | undefined, b: Stroke[] | null | undefined): boolean {
  const left = a ?? [];
  const right = b ?? [];
  return (
    left.length === right.length &&
    left.every((stroke, i) => {
      const other = right[i]!;
      return (
        stroke.width === other.width &&
        Boolean(stroke.erase) === Boolean(other.erase) &&
        (stroke.erase || stroke.color === other.color) &&
        stroke.points.length === other.points.length &&
        stroke.points.every((value, j) => value === other.points[j])
      );
    })
  );
}

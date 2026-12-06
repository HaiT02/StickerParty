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

/**
 * The colour slider: its first stretch is grey (no colour), the rest goes once round the colour wheel.
 * With the shade slider (black → the colour → white) that reaches every colour, black, white and greys.
 */
export const GREY_STRETCH = 24;
export const COLOR_SLIDER_MAX = GREY_STRETCH + 359;
export const PEN_SIZE_MIN = 2;
export const PEN_SIZE_MAX = 60;

export interface PenSettings {
  /** Position on the colour slider, 0–COLOR_SLIDER_MAX. */
  hue: number;
  /** 0 is black, 50 the full colour, 100 white. */
  shade: number;
  /** Line width in canvas units. */
  size: number;
  erase: boolean;
}

/** Starts as an almost-black ink pen of medium size. */
export const DEFAULT_PEN: PenSettings = { hue: 0, shade: 17, size: 14, erase: false };

const isGrey = (hue: number) => hue < GREY_STRETCH;
const degrees = (hue: number) => Math.min(359, Math.max(0, hue - GREY_STRETCH));

/** `#RRGGBB` for a hue (degrees), saturation and lightness (0–1). */
export function hslToHex(hue: number, saturation: number, lightness: number): string {
  const a = saturation * Math.min(lightness, 1 - lightness);
  const channel = (n: number) => {
    const k = (n + hue / 30) % 12;
    const value = lightness - a * Math.max(-1, Math.min(k - 3, 9 - k, 1));
    return Math.round(value * 255)
      .toString(16)
      .padStart(2, '0');
  };
  return `#${channel(0)}${channel(8)}${channel(4)}`.toUpperCase();
}

/** The ink colour the sliders stand for. */
export function penColor({ hue, shade }: Pick<PenSettings, 'hue' | 'shade'>): string {
  return hslToHex(degrees(hue), isGrey(hue) ? 0 : 1, Math.min(100, Math.max(0, shade)) / 100);
}

/** The colour at full strength (shade 50), for the shade slider's middle. */
export function fullColor(hue: number): string {
  return penColor({ hue, shade: 50 });
}

const HUE_NAMES: Array<[number, string]> = [
  [16, 'red'],
  [38, 'orange'],
  [64, 'yellow'],
  [95, 'lime'],
  [150, 'green'],
  [178, 'teal'],
  [200, 'sky blue'],
  [245, 'blue'],
  [272, 'indigo'],
  [298, 'purple'],
  [335, 'pink'],
  [360, 'red'],
];

/** A colour name for screen readers, such as "Dark blue" or "Light grey". */
export function colorName({ hue, shade }: Pick<PenSettings, 'hue' | 'shade'>): string {
  if (shade <= 6) return 'Black';
  if (shade >= 96) return 'White';
  const base = isGrey(hue) ? 'grey' : HUE_NAMES.find(([upTo]) => degrees(hue) < upTo)![1];
  const name = shade < 32 ? `dark ${base}` : shade > 68 ? `light ${base}` : base;
  return name.charAt(0).toUpperCase() + name.slice(1);
}

/** Track of the colour slider: grey, then the colour wheel. */
export function colorTrack(): string {
  const greyEnd = (GREY_STRETCH / COLOR_SLIDER_MAX) * 100;
  const stops = [0, 60, 120, 180, 240, 300, 359].map(
    (d) => `${hslToHex(d, 1, 0.5)} ${greyEnd + (d / 359) * (100 - greyEnd)}%`,
  );
  return `linear-gradient(to right, #9A9A9A 0%, #9A9A9A ${greyEnd}%, ${stops.join(', ')})`;
}

/** Track of the shade slider: black, the colour, white. */
export function shadeTrack(hue: number): string {
  return `linear-gradient(to right, #000000, ${fullColor(hue)}, #FFFFFF)`;
}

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

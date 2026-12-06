import type { CSSProperties } from 'react';
import { lookupSticker } from './customStickers';
import { inkReachesBelow, sameStrokes } from './drawing';
import type { Composition, CompositionItem, Sticker } from './types';

/** Shared positioning so the editor and the read-only view render identically. */
export function itemStyle(item: CompositionItem): CSSProperties {
  // A drawing layer always covers the whole canvas.
  if (item.kind === 'drawing') return {};
  return {
    left: `${item.x * 100}%`,
    top: `${item.y * 100}%`,
    transform: `translate(-50%, -50%) rotate(${item.rotation}deg)`,
    ['--item-scale' as string]: item.scale,
    color: item.kind === 'text' ? (item.color ?? undefined) : undefined,
  };
}

/** Text alternative for a composition, read by screen readers. */
export function describeComposition(composition: Composition, byId: Map<string, Sticker>): string {
  if (composition.items.length === 0) return 'An empty page';
  const stickers = composition.items
    .filter((item) => item.kind === 'sticker')
    .map((item) => lookupSticker(byId, item.stickerId)?.name ?? 'sticker');
  const texts = composition.items.filter((item) => item.kind === 'text').map((item) => `"${item.text}"`);
  const parts = [];
  if (stickers.length > 0) parts.push(`stickers: ${stickers.join(', ')}`);
  if (texts.length > 0) parts.push(`text: ${texts.join(', ')}`);
  if (composition.items.some((item) => item.kind === 'drawing')) parts.push('a pen drawing');
  return `Composition with ${parts.join('; ')}`;
}

/** Items that were not in the previous picture (the same id showing the same sticker, text or strokes). */
export function newItems(items: CompositionItem[], previous: CompositionItem[] = []): CompositionItem[] {
  const before = new Map(previous.map((item) => [item.id, item]));
  return items.filter((item) => {
    const old = before.get(item.id);
    return (
      !old ||
      old.kind !== item.kind ||
      old.stickerId !== item.stickerId ||
      old.text !== item.text ||
      (item.kind === 'drawing' && !sameStrokes(old.strokes, item.strokes))
    );
  });
}

const MISSING_PIECE_REMOVE = 1;
const MISSING_PIECE_ADD = 2;

/** Missing Piece: why the picture cannot be passed on yet, or null when it can. */
export function missingPieceProblem(items: CompositionItem[], starting: CompositionItem[]): string | null {
  if (starting.length === 0) return null;
  const kept = new Set(items.map((item) => item.id));
  const removed = starting.filter((item) => !kept.has(item.id)).length;
  const added = newItems(items, starting).length;
  if (removed >= MISSING_PIECE_REMOVE && added >= MISSING_PIECE_ADD) return null;
  return `Take away at least ${MISSING_PIECE_REMOVE} thing (${Math.min(removed, MISSING_PIECE_REMOVE)}/${MISSING_PIECE_REMOVE}) and add ${MISSING_PIECE_ADD} new ones (${Math.min(added, MISSING_PIECE_ADD)}/${MISSING_PIECE_ADD}).`;
}

/** How much of the part above is shown: its bottom 22%. */
export const PART_EDGE = 0.22;

/** True if anything in the picture reaches down into the strip that is shown. */
export function reachesBottom(composition: Composition): boolean {
  // A sticker is about 20% of the canvas width wide and tall, which is ~27% of its height.
  return composition.items.some((item) =>
    item.kind === 'drawing'
      ? inkReachesBelow(item, 1 - PART_EDGE)
      : item.y + (item.kind === 'text' ? 0.05 : 0.133) * item.scale > 1 - PART_EDGE,
  );
}

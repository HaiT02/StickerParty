import type { CSSProperties } from 'react';
import { lookupSticker } from './customStickers';
import type { Composition, CompositionItem, Sticker } from './types';

/** Shared positioning so the editor and the read-only view render identically. */
export function itemStyle(item: CompositionItem): CSSProperties {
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
  return `Composition with ${parts.join('; ')}`;
}

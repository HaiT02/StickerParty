import { giphyUrl, isGiphyStickerId } from './giphy';
import type { Sticker } from './types';

// Player-made stickers are placed with ids like "custom:3f2b…" that point at an uploaded picture.
export const CUSTOM_STICKER_PREFIX = 'custom:';

export const CUSTOM_STICKER_MAX_BYTES = 2 * 1024 * 1024;
export const CUSTOM_STICKER_MAX_DIMENSION = 2048;
/** Still pictures are shrunk to this size before upload; stickers are never shown bigger. */
export const CUSTOM_STICKER_TARGET_SIZE = 512;
export const CUSTOM_STICKER_NAME_MAX_LENGTH = 30;
export const ACCEPTED_PICTURE_TYPES = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];

export function isCustomStickerId(id: string): boolean {
  return id.startsWith(CUSTOM_STICKER_PREFIX);
}

export function customStickerUrl(stickerId: string): string {
  return `/api/images/${encodeURIComponent(stickerId.slice(CUSTOM_STICKER_PREFIX.length))}`;
}

/** A built-in sticker, or a stand-in for a player-made one so it can be drawn like the rest. */
export function lookupSticker(
  byId: Map<string, Sticker>,
  id: string | null | undefined,
): Sticker | undefined {
  if (!id) return undefined;
  const builtIn = byId.get(id);
  if (builtIn) return builtIn;
  if (isGiphyStickerId(id)) {
    return { id, name: 'GIF', category: 'GIFs', assetPath: giphyUrl(id), emoji: null };
  }
  if (!isCustomStickerId(id)) return undefined;
  return { id, name: 'Custom sticker', category: 'Mine', assetPath: customStickerUrl(id), emoji: null };
}

/** A file name without its extension, as a starting name for a new sticker. */
export function nameFromFile(fileName: string): string {
  const base = fileName
    .replace(/\.[^.]+$/, '')
    .replace(/[_-]+/g, ' ')
    .trim();
  return (base || 'My sticker').slice(0, CUSTOM_STICKER_NAME_MAX_LENGTH);
}

export class PictureError extends Error {}

/**
 * Checks a chosen file and gets it ready for upload. Still pictures are shrunk to at most
 * 512 px, which keeps uploads small; GIFs are kept as they are so their animation survives.
 */
export async function preparePicture(file: File): Promise<Blob> {
  if (!ACCEPTED_PICTURE_TYPES.includes(file.type)) {
    throw new PictureError('Use a PNG, JPEG, GIF or WebP picture.');
  }

  if (file.type === 'image/gif') {
    if (file.size > CUSTOM_STICKER_MAX_BYTES) throw new PictureError('GIFs can be at most 2 MB.');
    return file;
  }

  let bitmap: ImageBitmap;
  try {
    bitmap = await createImageBitmap(file);
  } catch {
    throw new PictureError('That picture could not be opened.');
  }

  const scale = Math.min(1, CUSTOM_STICKER_TARGET_SIZE / Math.max(bitmap.width, bitmap.height));
  const width = Math.max(1, Math.round(bitmap.width * scale));
  const height = Math.max(1, Math.round(bitmap.height * scale));
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const context = canvas.getContext('2d');
  if (!context) throw new PictureError('That picture could not be opened.');
  context.drawImage(bitmap, 0, 0, width, height);
  bitmap.close();

  // WebP keeps transparency and is small. Browsers that cannot write WebP fall back to PNG.
  const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/webp', 0.9));
  if (!blob) throw new PictureError('That picture could not be opened.');
  if (blob.size > CUSTOM_STICKER_MAX_BYTES) throw new PictureError('That picture is too big.');
  return blob;
}

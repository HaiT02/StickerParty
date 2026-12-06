/**
 * The first characters reused the sticker drawings, so their pictures live under /stickers.
 * They stay valid for saved profiles and accounts. Every newer character is a shoulders-up
 * portrait under /avatars. This list matches Avatar.StickerCharacters on the server.
 */
export const STICKER_AVATARS: ReadonlySet<string> = new Set([
  'cat',
  'frog',
  'alien',
  'ghost',
  'smiley',
  'sunglasses',
  'donut',
  'pizza',
  'rocket',
  'cactus',
  'banana',
  'ice-cream',
  'sun',
  'cloud',
  'star',
  'flower',
]);

/** True for the shoulders-up portraits, which fill the round frame instead of floating in it. */
export function isPortraitAvatar(avatar: string): boolean {
  return !STICKER_AVATARS.has(avatar);
}

/** Where a character's picture is served, without waiting for the avatar list from the server. */
export function avatarImageSrc(avatar: string): string {
  const name = encodeURIComponent(avatar);
  return isPortraitAvatar(avatar) ? `/avatars/${name}.svg` : `/stickers/${name}.svg`;
}

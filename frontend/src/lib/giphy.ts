// GIFs from GIPHY are placed with ids like "giphy:DH1Au7j1gCGxGOkvUm". Only the id is stored; the
// picture is loaded straight from GIPHY's media servers.
export const GIPHY_STICKER_PREFIX = 'giphy:';

export function isGiphyStickerId(id: string): boolean {
  return id.startsWith(GIPHY_STICKER_PREFIX);
}

/** The animated picture for a placed GIF (200 px wide, WebP). */
export function giphyUrl(stickerId: string): string {
  const id = stickerId.slice(GIPHY_STICKER_PREFIX.length).replace(/[^A-Za-z0-9]/g, '');
  return `https://i.giphy.com/media/${id}/200w.webp`;
}

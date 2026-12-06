import { useEffect, useState } from 'react';
import { api } from '../lib/api';
import { giphyUrl } from '../lib/giphy';
import { loadGuest } from '../lib/identity';
import type { Gif, GifKind, Sticker } from '../lib/types';
import { useStickerDrag } from './stickerDrag';

interface GifPickerProps {
  /** What the player typed in the palette's search box. */
  search: string;
  disabled?: boolean;
  onPick: (sticker: Sticker) => void;
}

interface Results {
  key: string;
  gifs: Gif[];
  next: number | null;
  error: string | null;
}

const KINDS: { kind: GifKind; label: string }[] = [
  { kind: 'stickers', label: 'Animated stickers' },
  { kind: 'gifs', label: 'GIFs' },
];

/** Waits until the player stops typing, so every key press is not a search. */
function useDebounced<T>(value: T, ms: number): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = window.setTimeout(() => setDebounced(value), ms);
    return () => window.clearTimeout(timer);
  }, [value, ms]);
  return debounced;
}

const errorText = (e: unknown) => (e instanceof Error ? e.message : 'Could not load GIFs.');

/** Animated stickers and GIFs from GIPHY, searched through our server. Trending when the search is empty. */
export function GifPicker({ search, disabled = false, onPick }: GifPickerProps) {
  // The player cannot log in or out during a game, so the identity is read once.
  const [guest] = useState(loadGuest);
  const [kind, setKind] = useState<GifKind>('stickers');
  const query = useDebounced(search.trim(), 400);
  const key = `${kind}:${query}`;
  const [results, setResults] = useState<Results | null>(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const loading = results?.key !== key;

  useEffect(() => {
    if (!guest) return;
    let current = true;
    api.searchGifs(guest.token, kind, query).then(
      (page) => current && setResults({ key, gifs: page.results, next: page.nextOffset, error: null }),
      (e: unknown) => current && setResults({ key, gifs: [], next: null, error: errorText(e) }),
    );
    return () => {
      current = false;
    };
  }, [guest, kind, query, key]);

  const loadMore = async () => {
    if (!guest || !results || results.next === null) return;
    setLoadingMore(true);
    try {
      const page = await api.searchGifs(guest.token, kind, query, results.next);
      setResults((r) =>
        r && r.key === key ? { ...r, gifs: [...r.gifs, ...page.results], next: page.nextOffset } : r,
      );
    } catch (e) {
      setResults((r) => r && { ...r, error: errorText(e) });
    } finally {
      setLoadingMore(false);
    }
  };

  const drag = useStickerDrag();
  const asSticker = (gif: Gif): Sticker => ({
    id: gif.stickerId,
    name: gif.title,
    category: 'GIFs',
    assetPath: giphyUrl(gif.stickerId),
    emoji: null,
  });

  if (!guest) return <p className="muted">Join a game to use GIFs.</p>;

  return (
    <div className="gifs">
      <div className="gifs__kinds" role="group" aria-label="Kind of GIF">
        {KINDS.map((k) => (
          <button
            key={k.kind}
            type="button"
            className="chip"
            aria-pressed={kind === k.kind}
            onClick={() => setKind(k.kind)}
            disabled={disabled}
          >
            {k.label}
          </button>
        ))}
      </div>

      <p className="visually-hidden" aria-live="polite">
        {loading ? 'Loading GIFs' : results?.error ? '' : `${results?.gifs.length ?? 0} GIFs`}
      </p>
      {results?.error && !loading && (
        <p className="form-error" role="alert">
          {results.error}
        </p>
      )}
      {loading && (
        <p className="muted">{query ? `Searching GIPHY for “${query}”…` : 'Loading what is trending…'}</p>
      )}
      {!loading && !results?.error && results?.gifs.length === 0 && (
        <p className="muted">No GIFs match “{query}”.</p>
      )}

      {!loading && results && results.gifs.length > 0 && (
        <ul className="gifs__grid">
          {results.gifs.map((gif) => (
            <li key={gif.stickerId}>
              <button
                type="button"
                className="palette__sticker gifs__item"
                onPointerDown={(e) =>
                  drag?.begin(e, { preview: { src: gif.previewUrl }, resolve: () => asSticker(gif) })
                }
                onClick={() => {
                  if (!drag?.consumeClick()) onPick(asSticker(gif));
                }}
                disabled={disabled}
                aria-label={`Add ${gif.title}`}
                title={gif.title}
              >
                <img
                  src={gif.previewUrl}
                  alt=""
                  loading="lazy"
                  referrerPolicy="no-referrer"
                  draggable={false}
                />
              </button>
            </li>
          ))}
        </ul>
      )}

      <div className="gifs__footer">
        {!loading && results?.next != null && (
          <button
            type="button"
            className="btn btn--small btn--ghost"
            onClick={() => void loadMore()}
            disabled={disabled || loadingMore}
          >
            {loadingMore ? 'Loading…' : 'Load more'}
          </button>
        )}
        <span className="gifs__attribution">Powered by GIPHY</span>
      </div>
    </div>
  );
}

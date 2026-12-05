import { useEffect, useState } from 'react';
import { api } from '../lib/api';
import type { Sticker } from '../lib/types';

export interface StickerLibrary {
  stickers: Sticker[];
  byId: Map<string, Sticker>;
  loading: boolean;
  error: string | null;
}

// The built-in library is small and static, so it is fetched once and shared.
let cache: Promise<Sticker[]> | null = null;

function loadStickers(): Promise<Sticker[]> {
  cache ??= api.getStickers().catch((error: unknown) => {
    cache = null; // allow a retry later
    throw error;
  });
  return cache;
}

const EMPTY: StickerLibrary = { stickers: [], byId: new Map(), loading: true, error: null };

export function useStickers(): StickerLibrary {
  const [library, setLibrary] = useState<StickerLibrary>(EMPTY);

  useEffect(() => {
    let cancelled = false;
    loadStickers()
      .then((stickers) => {
        if (!cancelled) {
          setLibrary({
            stickers,
            byId: new Map(stickers.map((s) => [s.id, s])),
            loading: false,
            error: null,
          });
        }
      })
      .catch(() => {
        if (!cancelled)
          setLibrary({ ...EMPTY, loading: false, error: 'Could not load the sticker library.' });
      });
    return () => {
      cancelled = true;
    };
  }, []);

  return library;
}

import { useId, useMemo, useState } from 'react';
import { MyStickers } from '../components/MyStickers';
import { GifPicker } from './GifPicker';
import { useStickerDrag } from './stickerDrag';
import { useCustomStickers } from '../hooks/useCustomStickers';
import { useStickers } from '../hooks/useStickers';
import { customStickerUrl } from '../lib/customStickers';
import { loadGuest } from '../lib/identity';
import type { Sticker } from '../lib/types';

interface StickerPaletteProps {
  onPick: (sticker: Sticker) => void;
  disabled?: boolean;
  /** Show the player's own stickers and GIFs (the host can turn them off). */
  allowCustom?: boolean;
  /** Only these built-in stickers (a round's sticker pack), or null for all. */
  only?: string[] | null;
}

const ALL = 'All';
const MINE = 'My stickers';
const GIFS = 'GIFs';

/**
 * Searchable sticker library. Clicking (or Enter/Space) adds a sticker to the canvas; in the
 * editor a sticker can also be dragged to where it should go.
 */
export function StickerPalette({
  onPick,
  disabled = false,
  allowCustom = true,
  only = null,
}: StickerPaletteProps) {
  const { stickers: all, loading, error } = useStickers();
  const stickers = useMemo(() => (only ? all.filter((s) => only.includes(s.id)) : all), [all, only]);
  // The player cannot log in or out during a game, so the identity is read once.
  const [guest] = useState(loadGuest);
  const custom = useCustomStickers(guest);
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState(ALL);
  const searchId = useId();
  const drag = useStickerDrag();

  const categories = useMemo(
    () => [
      ALL,
      ...(allowCustom ? [MINE] : []),
      // A round's sticker pack is all you get, so no GIFs then.
      ...(allowCustom && !only ? [GIFS] : []),
      ...new Set(stickers.map((s) => s.category)),
    ],
    [stickers, allowCustom, only],
  );

  const visible = useMemo(() => {
    const term = search.trim().toLowerCase();
    return stickers.filter(
      (s) =>
        (category === ALL || s.category === category) &&
        (term === '' || s.name.toLowerCase().includes(term) || s.category.toLowerCase().includes(term)),
    );
  }, [stickers, search, category]);

  return (
    <section className="palette card" aria-label="Sticker library">
      <h3 className="palette__title">{only ? 'This round’s sticker pack' : 'Stickers'}</h3>
      <label htmlFor={searchId} className="field-label">
        {category === GIFS ? 'Search GIPHY' : 'Search stickers'}
      </label>
      <input
        id={searchId}
        type="search"
        className="input"
        placeholder={category === GIFS ? 'dance, cat, party…' : 'cat, pizza, wow…'}
        value={search}
        onChange={(e) => setSearch(e.target.value)}
        disabled={disabled}
      />

      <div className="palette__categories" role="group" aria-label="Categories">
        {categories.map((c) => (
          <button
            key={c}
            type="button"
            className="chip"
            aria-pressed={category === c}
            onClick={() => setCategory(c)}
            disabled={disabled}
          >
            {c}
          </button>
        ))}
      </div>

      {category === GIFS && allowCustom && !only ? (
        <GifPicker search={search} disabled={disabled} onPick={onPick} />
      ) : category === MINE && allowCustom ? (
        <MyStickers
          stickers={custom}
          disabled={disabled}
          onPick={(id, name) =>
            onPick({ id, name, category: MINE, assetPath: customStickerUrl(id), emoji: null })
          }
        />
      ) : (
        <>
          {loading && <p className="muted">Loading stickers…</p>}
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
          {!loading && visible.length === 0 && <p className="muted">No stickers match “{search}”.</p>}

          <ul className="palette__grid">
            {visible.map((sticker) => (
              <li key={sticker.id}>
                <button
                  type="button"
                  className="palette__sticker"
                  onPointerDown={(e) =>
                    drag?.begin(e, {
                      preview: { src: sticker.assetPath, emoji: sticker.emoji },
                      resolve: () => sticker,
                    })
                  }
                  onClick={() => {
                    if (!drag?.consumeClick()) onPick(sticker);
                  }}
                  disabled={disabled}
                  aria-label={`Add ${sticker.name}`}
                  title={sticker.name}
                >
                  {sticker.emoji ? (
                    <span className="palette__emoji" aria-hidden="true">
                      {sticker.emoji}
                    </span>
                  ) : (
                    <img src={sticker.assetPath ?? ''} alt="" loading="lazy" draggable={false} />
                  )}
                </button>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  );
}

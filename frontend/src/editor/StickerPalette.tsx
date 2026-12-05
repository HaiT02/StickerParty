import { useId, useMemo, useState } from 'react';
import { useStickers } from '../hooks/useStickers';
import type { Sticker } from '../lib/types';

interface StickerPaletteProps {
  onPick: (sticker: Sticker) => void;
  disabled?: boolean;
}

const ALL = 'All';

/** Searchable sticker library. Clicking (or Enter/Space) adds a sticker to the canvas. */
export function StickerPalette({ onPick, disabled = false }: StickerPaletteProps) {
  const { stickers, loading, error } = useStickers();
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState(ALL);
  const searchId = useId();

  const categories = useMemo(() => [ALL, ...new Set(stickers.map((s) => s.category))], [stickers]);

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
      <h3 className="palette__title">Stickers</h3>
      <label htmlFor={searchId} className="field-label">
        Search stickers
      </label>
      <input
        id={searchId}
        type="search"
        className="input"
        placeholder="cat, pizza, wow…"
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
              onClick={() => onPick(sticker)}
              disabled={disabled}
              aria-label={`Add ${sticker.name}`}
              title={sticker.name}
            >
              {sticker.emoji ? (
                <span className="palette__emoji" aria-hidden="true">
                  {sticker.emoji}
                </span>
              ) : (
                <img src={sticker.assetPath ?? ''} alt="" loading="lazy" />
              )}
            </button>
          </li>
        ))}
      </ul>
    </section>
  );
}

import { useState } from 'react';
import { useCustomStickers } from '../hooks/useCustomStickers';
import type { Guest } from '../lib/types';
import { Dialog } from './Dialog';
import { MyStickers } from './MyStickers';

/** A button that opens the player's own sticker library, shown on the start screen and in the lobby. */
export function MyStickersButton({ guest }: { guest: Guest | null }) {
  const [open, setOpen] = useState(false);

  return (
    <>
      <button
        type="button"
        className="pill-btn"
        onClick={() => setOpen(true)}
        aria-label="My stickers"
        title="My stickers"
      >
        <span aria-hidden="true">🖼️</span>
        <span className="pill-btn__label" aria-hidden="true">
          My stickers
        </span>
      </button>
      <Dialog open={open} onClose={() => setOpen(false)} title="My stickers">
        {open && <StickerLibrary guest={guest} />}
      </Dialog>
    </>
  );
}

function StickerLibrary({ guest }: { guest: Guest | null }) {
  const stickers = useCustomStickers(guest);
  return (
    <>
      <p>Pictures and GIFs of your own to use in games. Use them from “My stickers” in the editor.</p>
      <MyStickers stickers={stickers} manage />
    </>
  );
}

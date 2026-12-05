import { useState, type ReactNode } from 'react';
import { useCustomStickers } from '../hooks/useCustomStickers';
import { saveProfile } from '../lib/identity';
import type { Guest } from '../lib/types';
import { Dialog } from './Dialog';
import { HowToPlay } from './HowToPlay';
import { MyStickers } from './MyStickers';
import { SoundToggle } from './SoundToggle';

const SOURCE_URL = 'https://github.com/HaiT02/StickerParty';

type Page = 'menu' | 'how-to' | 'stickers' | 'about' | 'privacy' | null;

interface SiteMenuProps {
  /** Hide the info button when the page already shows "How to play" (wide screens). */
  className?: string;
  /** Extra controls shown before the sound toggle, such as the account button. */
  actions?: ReactNode;
  /** The current player, so "My stickers" knows whether to use the account or this browser. */
  guest?: Guest | null;
}

/**
 * Top bar for the start screen: a menu button on the left, and the sound toggle and a
 * "How to play" button on the right. On phones the menu opens as a full-screen sheet.
 */
export function SiteMenu({ className = '', actions, guest = null }: SiteMenuProps) {
  const [page, setPage] = useState<Page>(null);
  const close = () => setPage(null);

  return (
    <>
      <nav className={`site-bar ${className}`} aria-label="Site">
        <button
          type="button"
          className="icon-btn icon-btn--large"
          onClick={() => setPage('menu')}
          aria-label="Menu"
        >
          <span aria-hidden="true">☰</span>
        </button>
        <div className="site-bar__end">
          {actions}
          <SoundToggle />
          <button
            type="button"
            className="icon-btn icon-btn--large site-bar__info"
            onClick={() => setPage('how-to')}
            aria-label="How to play"
          >
            <span aria-hidden="true">?</span>
          </button>
        </div>
      </nav>

      <Dialog open={page === 'menu'} onClose={close} title="Menu" variant="fullscreen">
        <ul className="site-menu">
          <li>
            <button type="button" className="site-menu__link" onClick={() => setPage('how-to')}>
              How to play
            </button>
          </li>
          <li>
            <button type="button" className="site-menu__link" onClick={() => setPage('stickers')}>
              My stickers
            </button>
          </li>
          <li>
            <button type="button" className="site-menu__link" onClick={() => setPage('about')}>
              About
            </button>
          </li>
          <li>
            <button type="button" className="site-menu__link" onClick={() => setPage('privacy')}>
              Privacy
            </button>
          </li>
          <li>
            <a className="site-menu__link" href={SOURCE_URL} target="_blank" rel="noreferrer">
              Source code <span className="visually-hidden">(opens in a new tab)</span>
              <span aria-hidden="true"> ↗</span>
            </a>
          </li>
        </ul>
      </Dialog>

      <Dialog open={page === 'how-to'} onClose={close} title="How to play">
        <HowToPlay showTitle={false} />
      </Dialog>

      <Dialog open={page === 'stickers'} onClose={close} title="My stickers">
        {page === 'stickers' && <StickerLibrary guest={guest} />}
      </Dialog>

      <Dialog open={page === 'about'} onClose={close} title="About Sticker Party">
        <p>
          Sticker Party is a party game for the browser. Make silly sticker collages with friends, vote for
          the funniest one, or pass a picture around in Sticker Telephone.
        </p>
        <p>
          No downloads, and an account is optional: pick a character and a nickname, share a room code and
          play.
        </p>
        <p className="muted small">The stickers were drawn for this project.</p>
      </Dialog>

      <Dialog open={page === 'privacy'} onClose={close} title="Privacy">
        <PrivacyContent />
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

function PrivacyContent() {
  const [forgotten, setForgotten] = useState(false);

  return (
    <>
      <p>Sticker Party keeps as little as possible:</p>
      <ul className="privacy-list">
        <li>Your nickname and character, so other players can see who is who.</li>
        <li>The rooms you join, your creations and your votes, for the match history of a room.</li>
        <li>
          If you create an account: your user name and a salted hash of your password (never the password
          itself), and the custom stickers you save to it.
        </li>
        <li>No email, no ads and no tracking cookies.</li>
      </ul>
      <p>
        Your guest pass lives in this browser tab only, and a guest's custom stickers stay in this browser
        until you use them in a game. If you log in, you stay logged in on this device until you log out. Your
        last nickname and character are remembered on this device so you do not have to pick them again.
      </p>
      <button
        type="button"
        className="btn btn--small"
        onClick={() => {
          saveProfile({ nickname: '', avatar: null });
          setForgotten(true);
        }}
        disabled={forgotten}
      >
        {forgotten ? 'Forgotten on this device' : 'Forget me on this device'}
      </button>
    </>
  );
}

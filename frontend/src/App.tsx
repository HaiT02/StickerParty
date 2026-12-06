import { useMemo, useState } from 'react';
import { Doodles, Logo } from './components/Decorations';
import { Dialog } from './components/Dialog';
import { SoundToggle } from './components/SoundToggle';
import { useGameSession, type ConnectionStatus } from './hooks/useGameSession';
import { loadProfile, roomCodeFromLocation } from './lib/identity';
import type { Guest } from './lib/types';
import { ChallengeView } from './views/ChallengeView';
import { GameScreen } from './views/GameScreen';
import { StartView } from './views/StartView';

const STATUS_TEXT: Partial<Record<ConnectionStatus, string>> = {
  connecting: 'Connecting…',
  reconnecting: 'Reconnecting…',
  disconnected: 'Disconnected. Reload the page to reconnect.',
};

export default function App() {
  const session = useGameSession();
  const { room, status, guest } = session;
  const invitedCode = useMemo(() => roomCodeFromLocation(window.location), []);
  const [profile] = useState(loadProfile);
  const [challengeGuest, setChallengeGuest] = useState<Guest | null>(null);
  const inChallenge = !room && challengeGuest !== null;

  const enter = async (work: () => Promise<void>) => {
    await work();
    // Drop the /join/CODE path once inside the room.
    if (window.location.pathname !== '/') window.history.replaceState(null, '', '/');
  };

  const statusText = STATUS_TEXT[status];

  // The logo leads home. From a room that means leaving it, so it asks first.
  const [confirmHome, setConfirmHome] = useState(false);
  const goHome = () => {
    if (room) setConfirmHome(true);
    else setChallengeGuest(null);
  };
  const inMatch = room !== null && room.phase !== 'lobby' && room.phase !== 'matchOver';

  return (
    <div className="app">
      <a href="#main" className="skip-link">
        Skip to content
      </a>
      <Doodles />

      <header className="app-header">
        {room || inChallenge ? (
          <button type="button" className="logo-button" onClick={goHome} title="Go to the start page">
            <Logo />
            <span className="visually-hidden"> – go to the start page</span>
          </button>
        ) : (
          <span />
        )}
        {room && (
          <span className="badge badge--room">
            Room <strong>{room.code}</strong>
          </span>
        )}
        {statusText && (
          <span className={`connection connection--${status}`} role="status">
            <span aria-hidden="true">{status === 'disconnected' ? '🔌' : '📡'}</span> {statusText}
          </span>
        )}
        {room && <SoundToggle className="app-header__sound" />}
      </header>

      <main id="main" tabIndex={-1}>
        {room ? (
          <GameScreen room={room} actions={session} />
        ) : inChallenge ? (
          <ChallengeView guest={challengeGuest} onBack={() => setChallengeGuest(null)} />
        ) : (
          <StartView
            initialNickname={guest?.nickname ?? profile.nickname}
            initialAvatar={guest?.avatar ?? profile.avatar}
            invitedCode={invitedCode}
            onCreate={(nickname, avatar) => enter(() => session.createRoom(nickname, avatar))}
            onJoin={(nickname, avatar, code) => enter(() => session.joinRoom(nickname, avatar, code))}
            onChallenge={async (nickname, avatar) =>
              setChallengeGuest(await session.ensureGuest(nickname, avatar))
            }
            guest={guest}
            onSignIn={session.signIn}
            onSignOut={session.signOut}
          />
        )}
      </main>

      <Dialog open={confirmHome} onClose={() => setConfirmHome(false)} title="Leave the room?">
        <p>
          {inMatch
            ? 'The match goes on without you. What you already handed in stays in, and you can come back with the room code.'
            : 'You can come back with the room code while the room is open.'}
        </p>
        <div className="dialog__actions">
          <button type="button" className="btn" onClick={() => setConfirmHome(false)}>
            Stay
          </button>
          <button
            type="button"
            className="btn btn--danger"
            onClick={() => {
              setConfirmHome(false);
              void session.leaveRoom();
            }}
          >
            Leave and go home
          </button>
        </div>
      </Dialog>

      <footer className="app-footer">
        <p>Sticker Party · a sketchbook party game · stickers drawn for this project</p>
      </footer>
    </div>
  );
}

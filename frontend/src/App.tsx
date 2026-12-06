import { useMemo, useState } from 'react';
import { Doodles, Logo } from './components/Decorations';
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

  return (
    <div className="app">
      <a href="#main" className="skip-link">
        Skip to content
      </a>
      <Doodles />

      <header className="app-header">
        {room || inChallenge ? <Logo /> : <span />}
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

      <footer className="app-footer">
        <p>Sticker Party · a sketchbook party game · stickers drawn for this project</p>
      </footer>
    </div>
  );
}

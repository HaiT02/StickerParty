import { useId, useState, type FormEvent } from 'react';
import { AccountMenu } from '../components/AccountMenu';
import { AvatarPicker } from '../components/AvatarPicker';
import { Logo } from '../components/Decorations';
import { HowToPlay } from '../components/HowToPlay';
import { MyStickersButton } from '../components/MyStickersButton';
import { SiteMenu } from '../components/SiteMenu';
import { TabPanel, Tabs } from '../components/Tabs';
import { useAvatars } from '../hooks/useAvatars';
import { isValidRoomCode, normalizeNickname, normalizeRoomCode } from '../lib/identity';
import { NICKNAME_MAX_LENGTH, ROOM_CODE_LENGTH, type Guest } from '../lib/types';

interface StartViewProps {
  initialNickname?: string;
  initialAvatar?: string | null;
  invitedCode?: string | null;
  onCreate: (nickname: string, avatar: string) => Promise<void>;
  onJoin: (nickname: string, avatar: string, code: string) => Promise<void>;
  /** Opens the daily challenge, which needs no room. */
  onChallenge?: (nickname: string, avatar: string) => Promise<void>;
  /** The current player, if any; an account when it has a user name. */
  guest?: Guest | null;
  onSignIn?: (session: Guest) => void;
  onSignOut?: () => void;
}

type Mode = 'host' | 'join';

const FALLBACK_AVATAR = 'cat';

export function StartView({
  initialNickname = '',
  initialAvatar = null,
  invitedCode = null,
  onCreate,
  onJoin,
  onChallenge,
  guest = null,
  onSignIn = () => {},
  onSignOut = () => {},
}: StartViewProps) {
  const avatars = useAvatars();
  const [mode, setMode] = useState<Mode>(invitedCode ? 'join' : 'host');
  const [nickname, setNickname] = useState(initialNickname);
  const [chosenAvatar, setChosenAvatar] = useState<string | null>(initialAvatar);
  const [code, setCode] = useState(invitedCode ?? '');
  const [busy, setBusy] = useState<false | 'room' | 'challenge'>(false);
  const [nicknameError, setNicknameError] = useState<string | null>(null);
  const [codeError, setCodeError] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const nicknameId = useId();
  const codeId = useId();
  const tabsId = useId();

  // Until the player picks one, suggest the remembered character or the first in the list.
  const avatar =
    chosenAvatar && (avatars.length === 0 || avatars.some((a) => a.id === chosenAvatar))
      ? chosenAvatar
      : (avatars[0]?.id ?? FALLBACK_AVATAR);

  const validateNickname = (): string | null => {
    const value = normalizeNickname(nickname);
    if (!value) {
      setNicknameError('Please enter a nickname.');
      return null;
    }
    if (value.length > NICKNAME_MAX_LENGTH) {
      setNicknameError(`Your nickname can be at most ${NICKNAME_MAX_LENGTH} characters.`);
      return null;
    }
    setNicknameError(null);
    return value;
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setError(null);
    const name = validateNickname();

    let room: string | null = null;
    if (mode === 'join') {
      room = normalizeRoomCode(code);
      const ok = isValidRoomCode(room);
      setCodeError(ok ? null : `Room codes are ${ROOM_CODE_LENGTH} letters or digits, like K7QXM.`);
      if (!ok) return;
    } else {
      setCodeError(null);
    }
    if (!name) return;

    setBusy('room');
    try {
      if (room) await onJoin(name, avatar, room);
      else await onCreate(name, avatar);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Something went wrong. Please try again.');
      setBusy(false);
    }
  };

  const openChallenge = async () => {
    setError(null);
    const name = validateNickname();
    if (!name || !onChallenge) return;
    setBusy('challenge');
    try {
      await onChallenge(name, avatar);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Something went wrong. Please try again.');
      setBusy(false);
    }
  };

  const startLabel = mode === 'host' ? 'Create a room' : 'Join room';
  const busyLabel = mode === 'host' ? 'Creating room…' : 'Joining…';

  return (
    <div className="start">
      <SiteMenu
        className="start__site-bar"
        actions={
          <>
            <MyStickersButton guest={guest} />
            <AccountMenu
              guest={guest}
              nickname={nickname}
              avatar={avatar}
              onSignIn={(session) => {
                // Logging in brings the account's name and character to the form.
                setNickname(session.nickname);
                setChosenAvatar(session.avatar);
                onSignIn(session);
              }}
              onSignOut={onSignOut}
            />
          </>
        }
      />

      <div className="start__hero">
        <h1>
          <Logo size="large" />
        </h1>
        <p className="start__tagline">
          Make silly sticker art with friends. Play as a guest or with an account, no downloads.
        </p>
      </div>

      <div className="start__layout">
        <form className="start__panel" onSubmit={(e) => void handleSubmit(e)} noValidate>
          <Tabs
            label="How do you want to play?"
            idPrefix={tabsId}
            selected={mode}
            onSelect={(next) => {
              setMode(next);
              setCodeError(null);
              setError(null);
            }}
            tabs={[
              { id: 'host', label: 'Host a game' },
              { id: 'join', label: 'Join a game' },
            ]}
          />

          <TabPanel idPrefix={tabsId} id={mode} className="start__tab-panel card">
            {invitedCode && mode === 'join' && (
              <p className="invite-note">
                <span aria-hidden="true">💌</span> You have been invited to room{' '}
                <strong>{invitedCode}</strong>!
              </p>
            )}

            <div className="start__profile">
              <AvatarPicker avatars={avatars} value={avatar} onChange={setChosenAvatar} />

              <div className="start__fields">
                <p className="start__prompt">Choose a character and a nickname</p>

                <div className="field">
                  <label htmlFor={nicknameId} className="field-label">
                    Your nickname
                  </label>
                  <input
                    id={nicknameId}
                    className="input input--large"
                    value={nickname}
                    onChange={(e) => setNickname(e.target.value)}
                    maxLength={NICKNAME_MAX_LENGTH + 5}
                    autoComplete="nickname"
                    aria-invalid={nicknameError ? true : undefined}
                    aria-describedby={nicknameError ? `${nicknameId}-error` : undefined}
                    placeholder="e.g. Sticker Queen"
                  />
                  {nicknameError && (
                    <p id={`${nicknameId}-error`} className="form-error">
                      <span aria-hidden="true">⚠️</span> {nicknameError}
                    </p>
                  )}
                </div>

                {mode === 'join' && (
                  <div className="field">
                    <label htmlFor={codeId} className="field-label">
                      Room code
                    </label>
                    <input
                      id={codeId}
                      className="input input--code"
                      value={code}
                      onChange={(e) => setCode(e.target.value.toUpperCase())}
                      maxLength={ROOM_CODE_LENGTH}
                      autoComplete="off"
                      autoCapitalize="characters"
                      spellCheck={false}
                      aria-invalid={codeError ? true : undefined}
                      aria-describedby={codeError ? `${codeId}-error` : undefined}
                      placeholder="K7QXM"
                    />
                    {codeError && (
                      <p id={`${codeId}-error`} className="form-error">
                        <span aria-hidden="true">⚠️</span> {codeError}
                      </p>
                    )}
                  </div>
                )}

                {mode === 'host' && (
                  <p className="muted small">You will get a room code and an invite link to share.</p>
                )}
              </div>
            </div>

            {error && (
              <p className="form-error form-error--box" role="alert">
                <span aria-hidden="true">⚠️</span> {error}
              </p>
            )}
          </TabPanel>

          <div className="start__cta">
            <button type="submit" className="btn btn--start" disabled={busy !== false}>
              <span className="btn--start__icon" aria-hidden="true">
                ▶
              </span>
              {busy === 'room' ? busyLabel : startLabel}
            </button>
          </div>

          {onChallenge && (
            <button
              type="button"
              className="card start__challenge"
              disabled={busy !== false}
              onClick={() => void openChallenge()}
            >
              <span className="start__challenge-icon" aria-hidden="true">
                📅
              </span>
              <span>
                <span className="start__challenge-title">
                  {busy === 'challenge' ? 'Opening the challenge…' : 'Daily challenge'}
                </span>
                <span className="start__challenge-text">
                  A new prompt every day. Make a picture on your own and like your favourites, no room needed.
                </span>
              </span>
              <span className="start__challenge-arrow" aria-hidden="true">
                →
              </span>
            </button>
          )}
        </form>

        <aside className="start__how card">
          <HowToPlay />
        </aside>
      </div>
    </div>
  );
}

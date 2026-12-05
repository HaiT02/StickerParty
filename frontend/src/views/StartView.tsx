import { useId, useState, type FormEvent } from 'react';
import { Logo } from '../components/Decorations';
import { isValidRoomCode, normalizeNickname, normalizeRoomCode } from '../lib/identity';
import { NICKNAME_MAX_LENGTH, ROOM_CODE_LENGTH } from '../lib/types';

interface StartViewProps {
  initialNickname?: string;
  invitedCode?: string | null;
  onCreate: (nickname: string) => Promise<void>;
  onJoin: (nickname: string, code: string) => Promise<void>;
}

type Action = 'create' | 'join';

export function StartView({ initialNickname = '', invitedCode = null, onCreate, onJoin }: StartViewProps) {
  const [nickname, setNickname] = useState(initialNickname);
  const [code, setCode] = useState(invitedCode ?? '');
  const [busy, setBusy] = useState<Action | null>(null);
  const [nicknameError, setNicknameError] = useState<string | null>(null);
  const [codeError, setCodeError] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const nicknameId = useId();
  const codeId = useId();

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

  const run = async (action: Action, work: () => Promise<void>) => {
    setError(null);
    setBusy(action);
    try {
      await work();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Something went wrong. Please try again.');
      setBusy(null);
    }
  };

  const handleCreate = () => {
    const name = validateNickname();
    setCodeError(null);
    if (name) void run('create', () => onCreate(name));
  };

  const handleJoin = (event: FormEvent) => {
    event.preventDefault();
    const name = validateNickname();
    const normalized = normalizeRoomCode(code);
    const codeOk = isValidRoomCode(normalized);
    setCodeError(codeOk ? null : `Room codes are ${ROOM_CODE_LENGTH} letters or digits, like K7QXM.`);
    if (name && codeOk) void run('join', () => onJoin(name, normalized));
  };

  return (
    <div className="start">
      <section className="start__hero">
        <h1>
          <Logo size="large" />
        </h1>
        <p className="start__tagline">
          Make silly sticker art with friends. No accounts, no downloads, just a room code.
        </p>
      </section>

      <form className="card card--tape start__card" onSubmit={handleJoin} noValidate>
        {invitedCode && (
          <p className="invite-note">
            <span aria-hidden="true">💌</span> You have been invited to room <strong>{invitedCode}</strong>.
            Pick a nickname and join!
          </p>
        )}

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

        <div className="start__actions">
          <div className="start__option">
            <h2 className="start__option-title">Host a game</h2>
            <p className="muted">Create a private room and invite your friends.</p>
            <button
              type="button"
              className="btn btn--primary btn--large"
              onClick={handleCreate}
              disabled={busy !== null}
            >
              {busy === 'create' ? 'Creating room…' : 'Create a room'}
            </button>
          </div>

          <div className="start__divider" aria-hidden="true">
            or
          </div>

          <div className="start__option">
            <h2 className="start__option-title">Join a game</h2>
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
            <button type="submit" className="btn btn--yellow btn--large" disabled={busy !== null}>
              {busy === 'join' ? 'Joining…' : 'Join room'}
            </button>
          </div>
        </div>

        {error && (
          <p className="form-error form-error--box" role="alert">
            <span aria-hidden="true">⚠️</span> {error}
          </p>
        )}
      </form>

      <section className="how-to card" aria-labelledby="how-to-title">
        <h2 id="how-to-title">How to play</h2>
        <ol className="how-to__steps">
          <li>
            <span className="how-to__icon" aria-hidden="true">
              🚪
            </span>{' '}
            Create a room and share the code or invite link.
          </li>
          <li>
            <span className="how-to__icon" aria-hidden="true">
              ✂️
            </span>{' '}
            Everyone gets the same prompt and makes a sticker composition.
          </li>
          <li>
            <span className="how-to__icon" aria-hidden="true">
              🗳️
            </span>{' '}
            Vote for the funniest one. Most votes wins!
          </li>
        </ol>
        <p className="muted">
          Prefer teamwork? Try <strong>Sticker Telephone</strong>: build one story together, one turn each.
        </p>
      </section>
    </div>
  );
}

import { useEffect, useId, useState, type FormEvent } from 'react';
import { api } from '../lib/api';
import {
  PASSWORD_MAX_LENGTH,
  PASSWORD_MIN_LENGTH,
  USERNAME_MAX_LENGTH,
  USERNAME_MIN_LENGTH,
  type Account,
  type Guest,
} from '../lib/types';
import { Dialog } from './Dialog';
import { TabPanel, Tabs } from './Tabs';
import { useToasts } from './Toasts';

interface AccountMenuProps {
  /** The current player, if any. An account when `username` is set. */
  guest: Guest | null;
  /** The nickname and character picked on the start screen, used for a new account. */
  nickname: string;
  avatar: string;
  onSignIn: (session: Guest) => void;
  onSignOut: () => void;
}

/** Top-bar button that shows "Guest" or the account name and opens the account dialog. */
export function AccountMenu({ guest, nickname, avatar, onSignIn, onSignOut }: AccountMenuProps) {
  const [open, setOpen] = useState(false);
  const username = guest?.username ?? null;

  return (
    <>
      <button
        type="button"
        className={`account-btn ${username ? 'account-btn--signed-in' : ''}`}
        onClick={() => setOpen(true)}
        aria-label={username ? `Account: ${username}` : 'Playing as a guest. Log in or create an account'}
      >
        <span aria-hidden="true">{username ? '⭐' : '👤'}</span>
        <span className="account-btn__name" aria-hidden="true">
          {username ?? 'Guest'}
        </span>
      </button>

      <Dialog open={open} onClose={() => setOpen(false)} title={username ? 'Your account' : 'Account'}>
        {open &&
          (guest && username ? (
            <AccountDetails
              guest={guest}
              onSignOut={() => {
                onSignOut();
                setOpen(false);
              }}
            />
          ) : (
            <SignInForms
              guest={guest}
              nickname={nickname}
              avatar={avatar}
              onDone={(session) => {
                onSignIn(session);
                setOpen(false);
              }}
              onClose={() => setOpen(false)}
            />
          ))}
      </Dialog>
    </>
  );
}

function AccountDetails({ guest, onSignOut }: { guest: Guest; onSignOut: () => void }) {
  const [account, setAccount] = useState<Account | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let cancelled = false;
    api
      .account(guest.token)
      .then((result) => !cancelled && setAccount(result))
      .catch(() => !cancelled && setFailed(true));
    return () => {
      cancelled = true;
    };
  }, [guest.token]);

  return (
    <div className="account">
      <p>
        Logged in as <strong>{guest.username}</strong>. Your name, character and stats follow you to every
        device you log in on.
      </p>

      {account ? (
        <dl className="account__stats">
          <div>
            <dt>Matches played</dt>
            <dd>{account.stats.matchesPlayed}</dd>
          </div>
          <div>
            <dt>Wins</dt>
            <dd>{account.stats.wins}</dd>
          </div>
          <div>
            <dt>Points</dt>
            <dd>{account.stats.totalPoints}</dd>
          </div>
        </dl>
      ) : (
        <p className="muted" role="status">
          {failed ? 'Could not load your stats right now.' : 'Loading your stats…'}
        </p>
      )}

      <button type="button" className="btn" onClick={onSignOut}>
        Log out
      </button>
    </div>
  );
}

type Mode = 'login' | 'create';

interface SignInFormsProps {
  guest: Guest | null;
  nickname: string;
  avatar: string;
  onDone: (session: Guest) => void;
  onClose: () => void;
}

function SignInForms({ guest, nickname, avatar, onDone, onClose }: SignInFormsProps) {
  const { showInfo } = useToasts();
  const [mode, setMode] = useState<Mode>('login');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const tabsId = useId();
  const usernameId = useId();
  const passwordId = useId();
  const hintId = useId();
  const errorId = useId();

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError(null);
    const name = username.trim();

    if (mode === 'create') {
      if (!/^[A-Za-z0-9_-]+$/.test(name) || name.length < USERNAME_MIN_LENGTH) {
        setError(
          `User names are ${USERNAME_MIN_LENGTH}–${USERNAME_MAX_LENGTH} characters: letters A–Z, digits, _ and -.`,
        );
        return;
      }
      if (password.length < PASSWORD_MIN_LENGTH) {
        setError(`Passwords need at least ${PASSWORD_MIN_LENGTH} characters.`);
        return;
      }
    } else if (!name || !password) {
      setError('Enter your user name and password.');
      return;
    }

    setBusy(true);
    try {
      const session =
        mode === 'login'
          ? await api.login(name, password)
          : await api.createAccount(
              { username: name, password, nickname: nickname.trim() || undefined, avatar },
              guest?.token,
            );
      showInfo(mode === 'login' ? `Welcome back, ${session.nickname}!` : 'Account created. Welcome!');
      onDone(session);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Something went wrong. Please try again.');
      setBusy(false);
    }
  };

  return (
    <div className="account">
      <p>
        You are playing as a guest. An account keeps your name, character and stats on every device. It is
        optional.
      </p>

      <Tabs
        label="Log in or create an account"
        idPrefix={tabsId}
        selected={mode}
        onSelect={(next) => {
          setMode(next);
          setError(null);
        }}
        tabs={[
          { id: 'login', label: 'Log in' },
          { id: 'create', label: 'Create account' },
        ]}
        className="tabs--small"
      />

      <TabPanel idPrefix={tabsId} id={mode} className="account__panel">
        <form className="account__form" onSubmit={(e) => void submit(e)} noValidate>
          <div className="field">
            <label htmlFor={usernameId} className="field-label">
              User name
            </label>
            <input
              id={usernameId}
              className="input"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              autoComplete="username"
              autoCapitalize="none"
              spellCheck={false}
              maxLength={USERNAME_MAX_LENGTH}
              aria-invalid={error ? true : undefined}
              aria-describedby={error ? errorId : undefined}
            />
          </div>

          <div className="field">
            <label htmlFor={passwordId} className="field-label">
              Password
            </label>
            <input
              id={passwordId}
              className="input"
              type={showPassword ? 'text' : 'password'}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
              maxLength={PASSWORD_MAX_LENGTH}
              aria-invalid={error ? true : undefined}
              aria-describedby={
                [mode === 'create' ? hintId : '', error ? errorId : ''].join(' ').trim() || undefined
              }
            />
            {mode === 'create' && (
              <p id={hintId} className="muted small">
                At least {PASSWORD_MIN_LENGTH} characters. A few words in a row make a strong password.
              </p>
            )}
            <label className="check">
              <input
                type="checkbox"
                checked={showPassword}
                onChange={(e) => setShowPassword(e.target.checked)}
              />{' '}
              Show password
            </label>
          </div>

          {error && (
            <p id={errorId} className="form-error form-error--box" role="alert">
              <span aria-hidden="true">⚠️</span> {error}
            </p>
          )}

          {mode === 'create' && guest && (
            <p className="muted small">
              Your guest name, character and match history move to the new account.
            </p>
          )}

          <div className="account__actions">
            <button type="submit" className="btn btn--yellow" disabled={busy}>
              {busy
                ? mode === 'login'
                  ? 'Logging in…'
                  : 'Creating account…'
                : mode === 'login'
                  ? 'Log in'
                  : 'Create account'}
            </button>
            <button type="button" className="btn btn--ghost" onClick={onClose}>
              Keep playing as guest
            </button>
          </div>
        </form>
      </TabPanel>
    </div>
  );
}

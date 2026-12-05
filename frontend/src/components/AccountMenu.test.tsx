import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError, api } from '../lib/api';
import type { Guest } from '../lib/types';
import { AccountMenu } from './AccountMenu';
import { ToastProvider } from './Toasts';

const session = (overrides: Partial<Guest> = {}): Guest => ({
  userId: 'u1',
  nickname: 'Robin',
  avatar: 'cat',
  token: 'token',
  expiresAt: '2099-01-01T00:00:00Z',
  username: 'robin',
  ...overrides,
});

// jsdom has no <dialog> support, so opening and closing just toggles the attribute.
beforeEach(() => {
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
    this.setAttribute('open', '');
  };
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) {
    this.removeAttribute('open');
  };
  vi.restoreAllMocks();
});

function setup(guest: Guest | null) {
  const onSignIn = vi.fn();
  const onSignOut = vi.fn();
  render(
    <ToastProvider>
      <AccountMenu guest={guest} nickname="Robin" avatar="frog" onSignIn={onSignIn} onSignOut={onSignOut} />
    </ToastProvider>,
  );
  return { onSignIn, onSignOut, user: userEvent.setup() };
}

describe('AccountMenu', () => {
  it('logs in with a user name and password', async () => {
    const login = vi.spyOn(api, 'login').mockResolvedValue(session());
    const { onSignIn, user } = setup(null);

    await user.click(screen.getByRole('button', { name: /Playing as a guest/ }));
    await user.type(screen.getByLabelText('User name'), 'robin');
    await user.type(screen.getByLabelText('Password'), 'correct horse battery');
    await user.click(screen.getByRole('button', { name: 'Log in' }));

    expect(login).toHaveBeenCalledWith('robin', 'correct horse battery');
    expect(onSignIn).toHaveBeenCalledWith(session());
  });

  it('shows the server message when the password is wrong', async () => {
    vi.spyOn(api, 'login').mockRejectedValue(
      new ApiError('Wrong user name or password.', 401, 'invalid_credentials'),
    );
    const { onSignIn, user } = setup(null);

    await user.click(screen.getByRole('button', { name: /Playing as a guest/ }));
    await user.type(screen.getByLabelText('User name'), 'robin');
    await user.type(screen.getByLabelText('Password'), 'nope nope');
    await user.click(screen.getByRole('button', { name: 'Log in' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Wrong user name or password.');
    expect(onSignIn).not.toHaveBeenCalled();
  });

  it('turns the current guest into an account with their name and character', async () => {
    const create = vi.spyOn(api, 'createAccount').mockResolvedValue(session({ username: 'robin_92' }));
    const guest = session({ username: null, token: 'guest-token' });
    const { onSignIn, user } = setup(guest);

    await user.click(screen.getByRole('button', { name: /Playing as a guest/ }));
    await user.click(screen.getByRole('tab', { name: 'Create account' }));
    await user.type(screen.getByLabelText('User name'), 'robin_92');
    await user.type(screen.getByLabelText('Password'), 'short');
    await user.click(screen.getByRole('button', { name: 'Create account' }));
    expect(screen.getByRole('alert')).toHaveTextContent('at least 8 characters');
    expect(create).not.toHaveBeenCalled();

    await user.type(screen.getByLabelText('Password'), ' and longer');
    await user.click(screen.getByRole('button', { name: 'Create account' }));

    expect(create).toHaveBeenCalledWith(
      { username: 'robin_92', password: 'short and longer', nickname: 'Robin', avatar: 'frog' },
      'guest-token',
    );
    expect(onSignIn).toHaveBeenCalled();
  });

  it('shows stats and logs out for a signed-in player', async () => {
    vi.spyOn(api, 'account').mockResolvedValue({
      userId: 'u1',
      username: 'robin',
      nickname: 'Robin',
      avatar: 'cat',
      createdAt: '2026-01-01T00:00:00Z',
      stats: { matchesPlayed: 4, wins: 2, totalPoints: 650 },
    });
    const { onSignOut, user } = setup(session());

    await user.click(screen.getByRole('button', { name: 'Account: robin' }));

    expect(await screen.findByText('650')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Log out' }));
    expect(onSignOut).toHaveBeenCalled();
  });
});

import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../components/Toasts';
import { api } from '../lib/api';
import type { Challenge, ChallengeEntry, Guest } from '../lib/types';
import { ChallengeView } from './ChallengeView';

vi.mock('../hooks/useStickers', () => ({
  useStickers: () => ({ stickers: [], byId: new Map(), loading: false, error: null }),
}));

const guest: Guest = {
  userId: 'me',
  nickname: 'Robin',
  avatar: 'cat',
  token: 'token',
  expiresAt: '2099-01-01T00:00:00Z',
};

const entry = (overrides: Partial<ChallengeEntry>): ChallengeEntry => ({
  id: 'e1',
  nickname: 'Sam',
  avatar: 'frog',
  composition: { items: [] },
  likes: 2,
  likedByYou: false,
  isYours: false,
  createdAt: '2026-12-06T10:00:00Z',
  ...overrides,
});

const challenge = (overrides: Partial<Challenge> = {}): Challenge => ({
  day: '2026-12-06',
  prompt: 'A haunted coffee shop',
  endsAt: new Date(Date.now() + 3 * 3600_000).toISOString(),
  serverNow: new Date().toISOString(),
  yourEntry: null,
  entries: [entry({})],
  entryCount: 1,
  yesterday: {
    day: '2026-12-05',
    prompt: 'Summer in one picture',
    top: [entry({ id: 'y1', nickname: 'Kim' })],
  },
  ...overrides,
});

beforeEach(() => vi.restoreAllMocks());

function renderChallenge() {
  render(
    <ToastProvider>
      <ChallengeView guest={guest} onBack={vi.fn()} />
    </ToastProvider>,
  );
  return userEvent.setup();
}

describe('ChallengeView', () => {
  it('shows the prompt of the day, the gallery and yesterday’s best', async () => {
    vi.spyOn(api, 'challenge').mockResolvedValue(challenge());
    renderChallenge();

    expect(await screen.findByText('“A haunted coffee shop”')).toBeInTheDocument();
    expect(screen.getByText(/New prompt in 3 h/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Hand it in' })).toBeDisabled();
    expect(screen.getByRole('heading', { name: 'Yesterday’s best' })).toBeInTheDocument();
    expect(screen.getByText('“Summer in one picture”')).toBeInTheDocument();
  });

  it('likes a picture straight away and remembers it', async () => {
    vi.spyOn(api, 'challenge').mockResolvedValue(challenge());
    const like = vi.spyOn(api, 'likeChallengeEntry').mockResolvedValue(undefined);
    const user = renderChallenge();

    await user.click(await screen.findByRole('button', { name: /Like the picture by Sam/ }));

    expect(like).toHaveBeenCalledWith('token', 'e1', true);
    expect(screen.getByRole('button', { name: /Like the picture by Sam \(3 likes\)/ })).toHaveAttribute(
      'aria-pressed',
      'true',
    );
  });

  it('shows your picture instead of the editor once you have made one', async () => {
    const yours = entry({ id: 'mine', nickname: 'Robin', isYours: true, likes: 4 });
    vi.spyOn(api, 'challenge').mockResolvedValue(challenge({ yourEntry: yours, entries: [yours] }));
    renderChallenge();

    expect(await screen.findByText(/You’re in!/)).toBeInTheDocument();
    expect(screen.getByText(/has 4 likes so far/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Hand it in' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Like the picture by Robin/ })).not.toBeInTheDocument();
  });
});

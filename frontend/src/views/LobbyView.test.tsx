import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../components/Toasts';
import type { GameActions } from '../hooks/useGameSession';
import { applyPreset, findPreset, PRESETS } from '../lib/presets';
import type { Player, RoomSettings, RoomState } from '../lib/types';
import { LobbyView } from './LobbyView';

const settings: RoomSettings = {
  mode: 'competitive',
  rounds: 3,
  creationSeconds: 90,
  votingSeconds: 30,
  maxPlayers: 6,
  allowCustomStickers: true,
};

const player = (id: string, nickname: string, isHost = false): Player => ({
  id,
  nickname,
  avatar: 'cat',
  isHost,
  isConnected: true,
  hasLeft: false,
  score: 0,
  hasSubmitted: false,
  hasVoted: false,
  isActiveTurn: false,
});

function renderLobby(youId: string) {
  const room: RoomState = {
    code: 'K7QXM',
    youId,
    hostId: 'host',
    settings,
    phase: 'lobby',
    serverNow: new Date().toISOString(),
    phaseEndsAt: null,
    players: [player('host', 'Alex', true), player('sam', 'Sam')],
    competitive: null,
    telephone: null,
    standings: null,
  };
  const actions: GameActions = {
    updateSettings: vi.fn().mockResolvedValue(undefined),
    startMatch: vi.fn().mockResolvedValue(undefined),
    submit: vi.fn().mockResolvedValue(true),
    vote: vi.fn().mockResolvedValue(undefined),
    advance: vi.fn().mockResolvedValue(undefined),
    returnToLobby: vi.fn().mockResolvedValue(undefined),
    leaveRoom: vi.fn().mockResolvedValue(undefined),
  };
  render(
    <ToastProvider>
      <LobbyView room={room} actions={actions} />
    </ToastProvider>,
  );
  return { actions, user: userEvent.setup() };
}

describe('presets', () => {
  it('recognise matching settings and keep the room size when applied', () => {
    expect(findPreset(settings)?.id).toBe('classic');
    expect(findPreset({ ...settings, rounds: 7 })).toBeUndefined();

    const telephone = PRESETS.find((p) => p.id === 'telephone')!;
    expect(applyPreset({ ...settings, allowCustomStickers: false }, telephone)).toEqual({
      ...telephone.settings,
      maxPlayers: 6,
      allowCustomStickers: false,
    });
    // Voting time is irrelevant in Telephone, so it does not break the match.
    expect(findPreset({ ...applyPreset(settings, telephone), votingSeconds: 90 })?.id).toBe('telephone');
  });
});

describe('LobbyView', () => {
  it('shows players with free seats and lets the host pick a preset', async () => {
    const { actions, user } = renderLobby('host');

    expect(screen.getByRole('heading', { name: 'Players 2/6' })).toBeInTheDocument();
    expect(within(screen.getByRole('list', { name: 'Players' })).getAllByRole('listitem')).toHaveLength(2);
    expect(screen.getByRole('button', { name: /Classic/ })).toHaveAttribute('aria-pressed', 'true');

    await user.click(screen.getByRole('button', { name: /Quick round/ }));

    expect(actions.updateSettings).toHaveBeenCalledWith({
      mode: 'competitive',
      rounds: 2,
      creationSeconds: 60,
      votingSeconds: 20,
      maxPlayers: 6,
      allowCustomStickers: true,
    });
  });

  it('lets the host turn off custom stickers', async () => {
    const { actions, user } = renderLobby('host');

    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));
    await user.click(screen.getByRole('checkbox', { name: /own stickers/ }));

    expect(actions.updateSettings).toHaveBeenCalledWith({ ...settings, allowCustomStickers: false });
  });

  it('lets only the host change settings and start', () => {
    renderLobby('sam');

    expect(screen.getByRole('button', { name: /Quick round/ })).toBeDisabled();
    expect(screen.queryByRole('button', { name: 'Start' })).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Room size')).not.toBeInTheDocument();
    expect(screen.getByText(/Waiting for the host/)).toBeInTheDocument();
  });

  it('asks before leaving the room', async () => {
    const { actions, user } = renderLobby('sam');

    await user.click(screen.getByRole('button', { name: 'Back' }));
    await user.click(screen.getByRole('button', { name: 'Leave room' }));

    expect(actions.leaveRoom).toHaveBeenCalled();
  });
});

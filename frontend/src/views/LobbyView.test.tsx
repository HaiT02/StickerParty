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
  allowText: true,
  maxStickers: 0,
  stickerPackSize: 0,
  fasterEachRound: false,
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

function renderLobby(youId: string, roomSettings: RoomSettings = settings) {
  const room: RoomState = {
    code: 'K7QXM',
    youId,
    hostId: 'host',
    settings: roomSettings,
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
    guess: vi.fn().mockResolvedValue(undefined),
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
    expect(applyPreset({ ...settings, allowCustomStickers: false, allowText: false }, telephone)).toEqual({
      ...telephone.settings,
      maxPlayers: 6,
      allowCustomStickers: false,
      allowText: false,
    });
    // Sticker rules are part of a mode: Limited Edition sets them, Classic clears them again.
    const limited = applyPreset(
      settings,
      PRESETS.find((p) => p.id === 'limited')!,
    );
    expect(findPreset(limited)?.id).toBe('limited');
    expect(findPreset({ ...limited, maxStickers: 8 })).toBeUndefined();
    const classic = applyPreset(
      limited,
      PRESETS.find((p) => p.id === 'classic')!,
    );
    expect(classic).toMatchObject({ maxStickers: 0, stickerPackSize: 0 });
    // Voting time is irrelevant in Telephone, so it does not break the match.
    expect(findPreset({ ...applyPreset(settings, telephone), votingSeconds: 90 })?.id).toBe('telephone');
  });
});

describe('LobbyView', () => {
  it('shows players with free seats and lets the host pick a game mode', async () => {
    const { actions, user } = renderLobby('host');

    expect(screen.getByRole('heading', { name: 'Players 2/6' })).toBeInTheDocument();
    expect(within(screen.getByRole('list', { name: 'Players' })).getAllByRole('listitem')).toHaveLength(2);
    expect(screen.getByRole('tab', { name: 'Game mode' })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByRole('button', { name: /^Classic/ })).toHaveAttribute('aria-pressed', 'true');

    expect(screen.getAllByRole('button', { pressed: false }).length).toBeGreaterThanOrEqual(
      PRESETS.length - 1,
    );
    await user.click(screen.getByRole('button', { name: /Complete the Picture/ }));

    expect(actions.updateSettings).toHaveBeenCalledWith({
      ...settings,
      mode: 'completeThePicture',
    });
  });

  it('shows only the settings of the current game mode', async () => {
    const { actions, user } = renderLobby('host');

    // The gear on the selected game mode opens its settings.
    await user.click(screen.getByRole('button', { name: 'Change the settings for Classic' }));

    expect(screen.getByRole('tab', { name: 'Custom settings' })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByRole('heading', { name: 'Classic' })).toBeInTheDocument();
    expect(screen.queryByRole('radio')).not.toBeInTheDocument();
    expect(screen.queryByText('Sticker Telephone')).not.toBeInTheDocument();
    expect(screen.getByLabelText('Voting time')).toBeInTheDocument();

    await user.click(screen.getByRole('checkbox', { name: /own stickers/ }));

    expect(actions.updateSettings).toHaveBeenCalledWith({ ...settings, allowCustomStickers: false });
  });

  it('lets only the host change settings and start', () => {
    renderLobby('sam');

    expect(screen.getByRole('button', { name: /Secret Prompt/ })).toBeDisabled();
    expect(screen.queryByRole('button', { name: /Change the settings/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Start' })).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Room size')).not.toBeInTheDocument();
    expect(screen.getByText(/Waiting for the host/)).toBeInTheDocument();
  });

  it('hides voting time for Sticker Telephone', async () => {
    const { user } = renderLobby('host', { ...settings, mode: 'telephone', rounds: 4 });

    expect(screen.getByText(/custom Sticker Telephone game/)).toBeInTheDocument();
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));

    expect(screen.getByRole('heading', { name: /Sticker Telephone/ })).toHaveTextContent('Custom');
    expect(screen.getByLabelText('Laps around the table')).toHaveValue('4');
    expect(screen.queryByLabelText('Voting time')).not.toBeInTheDocument();
    expect(screen.getByLabelText('Time per turn')).toBeInTheDocument();
  });

  it('shows the sticker rules and only the settings Exquisite Stickers uses', async () => {
    const { actions, user } = renderLobby('host', {
      ...settings,
      mode: 'exquisiteStickers',
      rounds: 1,
      creationSeconds: 60,
    });

    expect(screen.getByRole('button', { name: /^Exquisite Stickers/ })).toHaveAttribute(
      'aria-pressed',
      'true',
    );
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));

    expect(screen.queryByLabelText('Rounds')).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Voting time')).not.toBeInTheDocument();
    expect(screen.getByLabelText('Time per part')).toBeInTheDocument();

    await user.selectOptions(screen.getByLabelText('Sticker pack'), '10');
    expect(actions.updateSettings).toHaveBeenLastCalledWith(expect.objectContaining({ stickerPackSize: 10 }));
    await user.click(screen.getByRole('checkbox', { name: 'Allow text' }));
    expect(actions.updateSettings).toHaveBeenLastCalledWith(expect.objectContaining({ allowText: false }));
  });

  it('asks before leaving the room', async () => {
    const { actions, user } = renderLobby('sam');

    await user.click(screen.getByRole('button', { name: 'Back' }));
    await user.click(screen.getByRole('button', { name: 'Leave room' }));

    expect(actions.leaveRoom).toHaveBeenCalled();
  });
});

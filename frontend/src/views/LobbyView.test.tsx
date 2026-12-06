import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../components/Toasts';
import type { GameActions } from '../hooks/useGameSession';
import { applyPreset, findPreset, isScored, minPlayersFor, parsePrompts, PRESETS } from '../lib/presets';
import type { Player, RoomSettings, RoomState } from '../lib/types';
import { LobbyView } from './LobbyView';

const NL = String.fromCharCode(10);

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
  customPrompts: [],
  playersWritePrompts: false,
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

function renderLobby(
  youId: string,
  roomSettings: RoomSettings = settings,
  players: Player[] = [player('host', 'Alex', true), player('sam', 'Sam')],
) {
  const room: RoomState = {
    code: 'K7QXM',
    youId,
    hostId: 'host',
    settings: roomSettings,
    phase: 'lobby',
    serverNow: new Date().toISOString(),
    phaseEndsAt: null,
    players,
    competitive: null,
    telephone: null,
    standings: null,
  };
  const actions: GameActions = {
    updateSettings: vi.fn().mockResolvedValue(undefined),
    startMatch: vi.fn().mockResolvedValue(undefined),
    submit: vi.fn().mockResolvedValue(true),
    submitStoryText: vi.fn().mockResolvedValue(true),
    submitWrittenPrompt: vi.fn().mockResolvedValue(true),
    vote: vi.fn().mockResolvedValue(undefined),
    guess: vi.fn().mockResolvedValue(undefined),
    advance: vi.fn().mockResolvedValue(undefined),
    finishSolo: vi.fn().mockResolvedValue(undefined),
    newSoloPicture: vi.fn().mockResolvedValue(undefined),
    openSoloPicture: vi.fn().mockResolvedValue(undefined),
    editSoloPicture: vi.fn().mockResolvedValue(true),
    askToHelp: vi.fn().mockResolvedValue(undefined),
    answerHelp: vi.fn().mockResolvedValue(undefined),
    stopHelping: vi.fn().mockResolvedValue(undefined),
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
      customPrompts: [],
      playersWritePrompts: false,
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

  it('keep the host’s own prompts when the game mode changes', () => {
    const story = PRESETS.find((p) => p.id === 'story')!;
    expect(applyPreset({ ...settings, customPrompts: ['Our trip'] }, story).customPrompts).toEqual([
      'Our trip',
    ]);
  });

  it('put Story Mode and Solo on the first line, and Solo can be played alone', () => {
    expect(PRESETS.slice(0, 3).map((p) => p.id)).toEqual(['classic', 'story', 'solo']);
    const solo = applyPreset(
      settings,
      PRESETS.find((p) => p.id === 'solo')!,
    );
    expect(findPreset(solo)?.id).toBe('solo');
    expect(minPlayersFor('solo')).toBe(1);
    expect(isScored('solo')).toBe(false);
  });

  it('split own prompts into tidy lines without blanks or repeats', () => {
    expect(parsePrompts('  Cats   vs Dogs ' + NL + NL + 'Our trip' + NL + 'cats vs dogs' + NL)).toEqual([
      'Cats vs Dogs',
      'Our trip',
    ]);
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

  it('lets the host start Solo alone and has no timers to set', async () => {
    const { actions, user } = renderLobby('host', { ...settings, mode: 'solo', rounds: 1 }, [
      player('host', 'Alex', true),
    ]);

    await user.click(screen.getByRole('button', { name: 'Start' }));
    expect(actions.startMatch).toHaveBeenCalled();

    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));
    expect(screen.queryByLabelText('Rounds')).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Creation time')).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Voting time')).not.toBeInTheDocument();
    expect(screen.queryByRole('checkbox', { name: /Less time/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('checkbox', { name: /Players write the prompts/ })).not.toBeInTheDocument();
    expect(screen.getByLabelText('Stickers per picture')).toBeInTheDocument();
  });

  it('still needs two players for the other modes', () => {
    renderLobby('host', settings, [player('host', 'Alex', true)]);

    expect(screen.getByRole('button', { name: 'Start' })).toBeDisabled();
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

  it('lets the host write their own prompts', async () => {
    const { actions, user } = renderLobby('host', {
      ...settings,
      mode: 'posterBattle',
      creationSeconds: 120,
    });
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));

    expect(screen.getByRole('button', { name: 'Save prompts' })).toBeDisabled();
    await user.type(
      screen.getByLabelText('Your own prompts, one per line'),
      'A poster for our class trip{Enter}{Enter}Lunch: the movie',
    );
    expect(screen.getByText('2 / 40 prompts')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Save prompts' }));

    expect(actions.updateSettings).toHaveBeenLastCalledWith(
      expect.objectContaining({ customPrompts: ['A poster for our class trip', 'Lunch: the movie'] }),
    );
  });

  it('tells Versus hosts to write two sides, and the others how many prompts there are', async () => {
    const versus = {
      ...settings,
      mode: 'versus' as const,
      customPrompts: ['Cats vs Dogs', 'Our trip'],
      customPromptCount: 2,
    };
    const { user } = renderLobby('host', versus);
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));

    expect(screen.getByText(/two sides on each line/)).toBeInTheDocument();
    expect(screen.getByText('1 of 2 written as two sides')).toBeInTheDocument();
  });

  it('shows other players only how many prompts the host wrote', async () => {
    const { user } = renderLobby('sam', { ...settings, customPrompts: [], customPromptCount: 3 });
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));

    expect(screen.getByText(/The host wrote 3 prompts/)).toBeInTheDocument();
    expect(screen.queryByLabelText('Your own prompts, one per line')).not.toBeInTheDocument();
  });

  it('lets the host have the players write the prompts', async () => {
    const { actions, user } = renderLobby('host');
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));

    await user.click(screen.getByRole('checkbox', { name: /Players write the prompts/ }));

    expect(actions.updateSettings).toHaveBeenLastCalledWith(
      expect.objectContaining({ playersWritePrompts: true }),
    );
  });

  it('tells the others that everyone writes a prompt, except in modes without prompts', async () => {
    const { user } = renderLobby('sam', { ...settings, playersWritePrompts: true });
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));
    expect(screen.getByText(/Everyone writes a prompt when the match starts/)).toBeInTheDocument();
  });

  it('has no player prompts in modes that start from a picture', async () => {
    const { user } = renderLobby('host', {
      ...settings,
      mode: 'knockOff',
      creationSeconds: 60,
      votingSeconds: 20,
    });
    await user.click(screen.getByRole('tab', { name: 'Custom settings' }));
    expect(screen.queryByRole('checkbox', { name: /Players write the prompts/ })).not.toBeInTheDocument();
  });

  it('shows what a game mode is about when you hover its card', async () => {
    const { user } = renderLobby('sam');

    const card = screen.getByText('Poster Battle');
    await user.hover(card);

    const details = await screen.findByRole('tooltip');
    expect(details).toHaveTextContent('Vote for the best poster.');
    expect(details).toHaveTextContent('3 rounds · 120 s to create');
    expect(screen.getByRole('button', { name: /Poster Battle/ })).toHaveAccessibleDescription(
      /Poster themes/,
    );

    await user.unhover(card);
    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument();
  });

  it('needs a third player to start Versus', () => {
    renderLobby('host', { ...settings, mode: 'versus' });

    expect(screen.getByRole('button', { name: 'Start' })).toBeDisabled();
    expect(screen.getByText(/Versus needs at least 3 connected players/)).toBeInTheDocument();
  });

  it('asks before leaving the room', async () => {
    const { actions, user } = renderLobby('sam');

    await user.click(screen.getByRole('button', { name: 'Back' }));
    await user.click(screen.getByRole('button', { name: 'Leave room' }));

    expect(actions.leaveRoom).toHaveBeenCalled();
  });
});

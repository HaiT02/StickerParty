import { render as plainRender, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactElement } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../components/Toasts';
import type { Player, RoomState, SoloPicture, SoloStudioState } from '../lib/types';
import { SoloGallery, SoloStudioView } from './SoloStudioView';

const render = (ui: ReactElement) => plainRender(ui, { wrapper: ToastProvider });

vi.mock('../hooks/useStickers', () => ({
  useStickers: () => ({ stickers: [], byId: new Map(), loading: false, error: null }),
}));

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

const drawing = {
  items: [{ id: 'a', kind: 'sticker' as const, stickerId: 'cat', x: 0.5, y: 0.5, scale: 1, rotation: 0 }],
};

const picture = (overrides: Partial<SoloPicture>): SoloPicture => ({
  id: 'p',
  ownerId: 'me',
  ownerNickname: 'Alex',
  idea: 'A dragon at the dentist',
  composition: drawing,
  version: 1,
  helperIds: [],
  madeWithIds: [],
  workingIds: [],
  canEdit: true,
  yourRequest: null,
  ...overrides,
});

function makeRoom(studio: Partial<SoloStudioState>, youId = 'me'): RoomState {
  const solo: SoloStudioState = {
    yourPictureId: 'mine-1',
    pictures: [
      picture({ id: 'mine-1', workingIds: [youId] }),
      picture({ id: 'mine-2', idea: 'A cat on a skateboard' }),
    ],
    helpRequests: [],
    maxPicturesEach: 12,
    ...studio,
  };
  return {
    code: 'K7QXM',
    youId,
    hostId: 'me',
    settings: {
      mode: 'solo',
      rounds: 1,
      creationSeconds: 90,
      votingSeconds: 30,
      maxPlayers: 8,
      allowCustomStickers: true,
      allowText: true,
      maxStickers: 0,
      stickerPackSize: 0,
      fasterEachRound: false,
      customPrompts: [],
      playersWritePrompts: false,
    },
    phase: 'creating',
    serverNow: new Date().toISOString(),
    phaseEndsAt: null,
    players: [player('me', 'Alex', true), player('sam', 'Sam')],
    competitive: null,
    telephone: null,
    standings: null,
    matchMode: 'solo',
    solo,
  };
}

function setup(studio: Partial<SoloStudioState>, youId = 'me') {
  const room = makeRoom(studio, youId);
  const actions = {
    newSoloPicture: vi.fn().mockResolvedValue(undefined),
    openSoloPicture: vi.fn().mockResolvedValue(undefined),
    editSoloPicture: vi.fn().mockResolvedValue(true),
    askToHelp: vi.fn().mockResolvedValue(undefined),
    answerHelp: vi.fn().mockResolvedValue(undefined),
    stopHelping: vi.fn().mockResolvedValue(undefined),
    finishSolo: vi.fn().mockResolvedValue(undefined),
  };
  render(<SoloStudioView room={room} studio={room.solo!} actions={actions} />);
  return { actions, user: userEvent.setup() };
}

describe('SoloStudioView', () => {
  it('shows the idea without a timer and lets you go back to an old picture or start a new one', async () => {
    const { actions, user } = setup({});

    expect(screen.getByText('“A dragon at the dentist”')).toBeInTheDocument();
    expect(screen.queryByRole('timer')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /A cat on a skateboard/ }));
    expect(actions.openSoloPicture).toHaveBeenCalledWith('mine-2');

    await user.click(screen.getByRole('button', { name: /New picture/ }));
    expect(actions.newSoloPicture).toHaveBeenCalled();
  });

  it('stops offering new pictures at the limit', () => {
    setup({ maxPicturesEach: 2 });

    expect(screen.getByRole('button', { name: /the most/ })).toBeDisabled();
  });

  it('shows what the others are making and lets you ask to help', async () => {
    const { actions, user } = setup({
      pictures: [
        picture({ id: 'mine-1', workingIds: ['me'] }),
        picture({ id: 'sams', ownerId: 'sam', ownerNickname: 'Sam', canEdit: false, workingIds: ['sam'] }),
      ],
    });

    const others = screen.getByRole('heading', { name: /Right now/ }).closest('section')!;
    expect(within(others).getByText('Sam')).toBeInTheDocument();
    await user.click(within(others).getByRole('button', { name: /Ask to help/ }));

    expect(actions.askToHelp).toHaveBeenCalledWith('sams');
  });

  it('says when a request is waiting or was turned down', () => {
    setup({
      pictures: [
        picture({ id: 'mine-1', workingIds: ['me'] }),
        picture({
          id: 's1',
          ownerId: 'sam',
          ownerNickname: 'Sam',
          canEdit: false,
          workingIds: ['sam'],
          yourRequest: 'pending',
        }),
        picture({
          id: 'k1',
          ownerId: 'kim',
          ownerNickname: 'Kim',
          canEdit: false,
          workingIds: ['kim'],
          yourRequest: 'declined',
        }),
      ],
    });

    expect(screen.getByText(/Waiting for Sam/)).toBeInTheDocument();
    expect(screen.getByText(/Kim said no thanks/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Ask again/ })).toBeInTheDocument();
  });

  it('lets the owner answer a request to help', async () => {
    const { actions, user } = setup({
      helpRequests: [{ pictureId: 'mine-1', requesterId: 'sam', requesterNickname: 'Sam' }],
    });

    expect(screen.getByText(/wants to help with your picture/)).toHaveTextContent('Sam');
    await user.click(screen.getByRole('button', { name: 'Let them help' }));
    await user.click(screen.getByRole('button', { name: 'No thanks' }));

    expect(actions.answerHelp).toHaveBeenNthCalledWith(1, 'mine-1', 'sam', true);
    expect(actions.answerHelp).toHaveBeenNthCalledWith(2, 'mine-1', 'sam', false);
  });

  it('shows a helper whose picture it is, and lets them stop helping', async () => {
    const { actions, user } = setup(
      {
        yourPictureId: 'alex-1',
        pictures: [
          picture({
            id: 'alex-1',
            ownerId: 'me',
            ownerNickname: 'Alex',
            helperIds: ['sam'],
            workingIds: ['me', 'sam'],
          }),
        ],
      },
      'sam',
    );

    expect(screen.getByText(/You’re helping Alex/)).toBeInTheDocument();
    expect(screen.getByText(/Alex is working on it with you/)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Stop helping' }));

    expect(actions.stopHelping).toHaveBeenCalledWith('alex-1', 'sam');
  });

  it('lets only the host end the game, after asking', async () => {
    const { actions, user } = setup({});

    await user.click(screen.getByRole('button', { name: 'Finish and show everything' }));
    const dialog = screen.getByRole('dialog', { name: 'End the game?' });
    await user.click(within(dialog).getByRole('button', { name: 'Finish and show everything' }));

    expect(actions.finishSolo).toHaveBeenCalled();
  });

  it('tells the others that the host ends the game', () => {
    setup({ pictures: [picture({ id: 'mine-1', ownerId: 'sam', workingIds: ['sam'] })] }, 'sam');

    expect(screen.queryByRole('button', { name: 'Finish and show everything' })).not.toBeInTheDocument();
    expect(screen.getByText(/The host ends the game/)).toBeInTheDocument();
  });
});

describe('SoloGallery', () => {
  it('credits everyone who helped, even someone who stopped helping', () => {
    const pictures = [
      picture({ id: 'a', madeWithIds: ['sam'], helperIds: [] }),
      picture({ id: 'b', idea: 'Alone' }),
    ];
    render(<SoloGallery pictures={pictures} room={makeRoom({ pictures })} />);

    const items = screen.getAllByRole('listitem');
    expect(within(items[0]!).getByText('with Sam')).toBeInTheDocument();
    expect(within(items[1]!).queryByText(/with/)).not.toBeInTheDocument();
  });
});

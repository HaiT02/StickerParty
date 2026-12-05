import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { PlayerList } from '../components/PlayerList';
import type { CompetitiveState, Player, RoomState } from '../lib/types';
import { VotingView } from './VotingView';

vi.mock('../hooks/useStickers', () => ({
  useStickers: () => ({ stickers: [], byId: new Map(), loading: false, error: null }),
}));

const player = (overrides: Partial<Player>): Player => ({
  id: 'p',
  nickname: 'Player',
  avatar: 'cat',
  isHost: false,
  isConnected: true,
  hasLeft: false,
  score: 0,
  hasSubmitted: false,
  hasVoted: false,
  isActiveTurn: false,
  ...overrides,
});

const drawing = {
  items: [{ id: 'a', kind: 'sticker' as const, stickerId: 'cat', x: 0.5, y: 0.5, scale: 1, rotation: 0 }],
};

function votingRoom(yourVote: string | null = null): { room: RoomState; game: CompetitiveState } {
  const game: CompetitiveState = {
    roundNumber: 1,
    totalRounds: 3,
    prompt: 'Your Monday morning mood',
    youSubmitted: true,
    yourSubmission: drawing,
    yourVote,
    highlights: [],
    submissions: [
      {
        id: 's1',
        composition: drawing,
        isYours: true,
        authorId: null,
        authorNickname: null,
        votes: null,
        points: null,
      },
      {
        id: 's2',
        composition: drawing,
        isYours: false,
        authorId: null,
        authorNickname: null,
        votes: null,
        points: null,
      },
    ],
  };
  const room: RoomState = {
    code: 'K7QXM',
    youId: 'me',
    hostId: 'me',
    settings: {
      mode: 'competitive',
      rounds: 3,
      creationSeconds: 90,
      votingSeconds: 30,
      maxPlayers: 8,
      allowCustomStickers: true,
    },
    phase: 'voting',
    serverNow: new Date().toISOString(),
    phaseEndsAt: new Date(Date.now() + 30_000).toISOString(),
    players: [player({ id: 'me', nickname: 'Alex', isHost: true })],
    competitive: game,
    telephone: null,
    standings: null,
  };
  return { room, game };
}

describe('PlayerList', () => {
  it('describes host and status with text, not only colour', () => {
    render(
      <PlayerList
        youId="me"
        phase="creating"
        players={[
          player({ id: 'me', nickname: 'Alex', isHost: true, hasSubmitted: true }),
          player({ id: 'b', nickname: 'Sam' }),
          player({ id: 'c', nickname: 'Jamie', isConnected: false }),
        ]}
      />,
    );

    const [alex, sam, jamie] = screen.getAllByRole('listitem');
    expect(within(alex!).getByText('Host')).toBeInTheDocument();
    expect(within(alex!).getByText(/Ready/)).toBeInTheDocument();
    expect(within(alex!).getByText('(you)')).toBeInTheDocument();
    expect(within(sam!).getByText(/Creating/)).toBeInTheDocument();
    expect(within(jamie!).getByText(/Offline/)).toBeInTheDocument();
  });
});

describe('VotingView', () => {
  it('does not offer a vote button for your own creation', () => {
    const { room, game } = votingRoom();
    render(<VotingView room={room} game={game} actions={{ vote: vi.fn() }} />);

    expect(screen.getByText('Your creation')).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: /vote for/i })).toHaveLength(1);
  });

  it('sends the chosen submission id', async () => {
    const { room, game } = votingRoom();
    const vote = vi.fn().mockResolvedValue(undefined);
    render(<VotingView room={room} game={game} actions={{ vote }} />);

    await userEvent.setup().click(screen.getByRole('button', { name: 'Vote for #2' }));

    expect(vote).toHaveBeenCalledWith('s2');
  });

  it('locks voting after a vote and marks the choice', () => {
    const { room, game } = votingRoom('s2');
    render(<VotingView room={room} game={game} actions={{ vote: vi.fn() }} />);

    const chosen = screen.getByRole('button', { name: /your vote/i });
    expect(chosen).toHaveAttribute('aria-pressed', 'true');
    expect(chosen).toBeDisabled();
    expect(screen.getByText(/Vote cast/)).toBeInTheDocument();
  });
});

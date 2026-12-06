import { render as plainRender, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactElement } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { PlayerList } from '../components/PlayerList';
import { ToastProvider } from '../components/Toasts';
import { missingPieceProblem } from '../lib/composition';
import { timeUntil } from '../lib/time';
import type { CompetitiveState, ExquisiteState, Player, RoomState, TelephoneState } from '../lib/types';
import { CreatingView } from './CreatingView';
import { CreatureGallery } from './ExquisiteViews';
import { PromptWritingView } from './PromptWritingView';
import { RoundResultsView } from './ResultsViews';
import { ChainStrip, TelephoneTurnView, TelephoneWaitingView } from './TelephoneViews';
import { VotingView } from './VotingView';

// The editor shows problems (such as a sticker that could not be added) as toasts.
const render = (ui: ReactElement) => plainRender(ui, { wrapper: ToastProvider });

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
      allowText: true,
      maxStickers: 0,
      stickerPackSize: 0,
      fasterEachRound: false,
      customPrompts: [],
      playersWritePrompts: false,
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

describe('Secret Prompt', () => {
  function guessingRoom() {
    const { room, game } = votingRoom();
    const secret: CompetitiveState = {
      ...game,
      promptOptions: ['A haunted coffee shop', 'The tiniest disaster', 'Summer in one picture'],
      submissions: game.submissions.map((s) => (s.isYours ? { ...s, prompt: 'The tiniest disaster' } : s)),
    };
    return { room: { ...room, matchMode: 'secretPrompt' as const, competitive: secret }, game: secret };
  }

  it('asks for a guess instead of a vote and shows your own prompt', async () => {
    const { room, game } = guessingRoom();
    const guess = vi.fn().mockResolvedValue(undefined);
    const vote = vi.fn();
    render(<VotingView room={room} game={game} actions={{ vote, guess }} />);

    expect(screen.queryByRole('button', { name: /vote for/i })).not.toBeInTheDocument();
    expect(screen.getByText(/Yours: “The tiniest disaster”/)).toBeInTheDocument();

    const user = userEvent.setup();
    const guessButton = screen.getByRole('button', { name: 'Guess' });
    expect(guessButton).toBeDisabled();
    await user.selectOptions(
      screen.getByLabelText('Guess the prompt for creation #2'),
      'Summer in one picture',
    );
    await user.click(guessButton);

    expect(guess).toHaveBeenCalledWith('s2', 2);
    expect(vote).not.toHaveBeenCalled();
  });

  it('shows a guess once it is locked in', () => {
    const { room, game } = guessingRoom();
    const locked = {
      ...game,
      submissions: game.submissions.map((s) => (s.isYours ? s : { ...s, yourGuess: 0 })),
    };
    render(<VotingView room={room} game={locked} actions={{ vote: vi.fn(), guess: vi.fn() }} />);

    expect(screen.getByText(/Your guess: “A haunted coffee shop”/)).toBeInTheDocument();
    expect(screen.getByText(/All guessed/)).toBeInTheDocument();
  });
});

describe('Knock-Off', () => {
  it('shows the original next to the copies when voting', () => {
    const { room, game } = votingRoom();
    render(
      <VotingView
        room={{ ...room, matchMode: 'knockOff' }}
        game={{ ...game, reference: drawing }}
        actions={{ vote: vi.fn() }}
      />,
    );

    expect(screen.getByText('Vote for the closest copy')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: 'The original picture' })).toBeInTheDocument();
  });
});

describe('Missing Piece', () => {
  const item = (id: string) => ({ ...drawing.items[0]!, id });

  it('needs one thing taken away and two added before passing on', () => {
    const starting = [item('a'), item('b')];

    expect(missingPieceProblem([item('a'), item('b'), item('c'), item('d')], starting)).toMatch(/Take away/);
    expect(missingPieceProblem([item('a'), item('c')], starting)).toMatch(/\(1\/2\)/);
    expect(missingPieceProblem([item('a'), item('c'), item('d')], starting)).toBeNull();
    // The first turn starts from nothing, so anything goes.
    expect(missingPieceProblem([item('a')], [])).toBeNull();
  });
});

describe('Exquisite Stickers', () => {
  it("stacks each creature's parts and credits who made them", () => {
    const creatures: ExquisiteState['revealedCreatures'] = [
      {
        number: 1,
        theme: 'A pet from outer space',
        parts: [
          { section: 'head', playerId: 'a', nickname: 'Alex', composition: drawing, skipped: false },
          { section: 'body', playerId: 'b', nickname: 'Sam', composition: { items: [] }, skipped: true },
          { section: 'legs', playerId: 'c', nickname: 'Jamie', composition: drawing, skipped: false },
        ],
      },
    ];
    render(<CreatureGallery creatures={creatures} />);

    expect(screen.getByText('“A pet from outer space”')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: 'The head, by Alex' })).toBeInTheDocument();
    expect(screen.getByText(/No body in time/)).toBeInTheDocument();
    expect(screen.getByText('Head: Alex · Body: Sam · Legs: Jamie')).toBeInTheDocument();
  });
});

describe('Versus', () => {
  function versusRoom(yourSide: 'left' | 'right' | null, phase: RoomState['phase'] = 'voting') {
    const { room, game } = votingRoom();
    const versus: CompetitiveState = {
      ...game,
      prompt: yourSide === 'left' ? 'Cats' : yourSide === 'right' ? 'Dogs' : 'Cats vs Dogs',
      submissions: [
        { ...game.submissions[0]!, isYours: false, duel: 1, side: 'left', prompt: 'Cats' },
        { ...game.submissions[1]!, duel: 1, side: 'right', prompt: 'Dogs' },
      ],
      versus: {
        left: 'Cats',
        right: 'Dogs',
        yourSide,
        duels: [{ number: 1, isYours: yourSide !== null, canVote: yourSide === null, yourVote: null }],
      },
    };
    return { room: { ...room, phase, matchMode: 'versus' as const, competitive: versus }, game: versus };
  }

  it('lets the judge pick the winner of each duel', async () => {
    const { room, game } = versusRoom(null);
    const vote = vi.fn().mockResolvedValue(undefined);
    render(<VotingView room={room} game={game} actions={{ vote }} />);

    expect(screen.getByText('Duel 1')).toBeInTheDocument();
    await userEvent.setup().click(screen.getByRole('button', { name: 'Vote Dogs' }));

    expect(vote).toHaveBeenCalledWith('s2');
  });

  it('does not let duelists vote in their own duel', () => {
    const { room, game } = versusRoom('left');
    render(<VotingView room={room} game={game} actions={{ vote: vi.fn() }} />);

    expect(screen.queryByRole('button', { name: /^Vote/ })).not.toBeInTheDocument();
    expect(screen.getByText(/The others decide who wins your duel/)).toBeInTheDocument();
  });

  it('tells a duelist their side and the judge to wait', () => {
    const duelist = versusRoom('right', 'creating');
    const { unmount } = render(
      <CreatingView room={duelist.room} game={duelist.game} actions={{ submit: vi.fn() } as never} />,
    );
    expect(screen.getByText(/your side/)).toHaveTextContent('Versus: Cats vs Dogs');
    expect(screen.getByText(/Someone is making/)).toHaveTextContent('Cats');
    unmount();

    const judge = versusRoom(null, 'creating');
    render(<CreatingView room={judge.room} game={judge.game} actions={{ submit: vi.fn() } as never} />);
    expect(screen.getByText(/Sit back while the others duel/)).toBeInTheDocument();
  });

  it('crowns the winner of each duel in the results', () => {
    const { room, game } = versusRoom(null, 'roundResults');
    const results: CompetitiveState = {
      ...game,
      submissions: game.submissions.map((s, i) => ({
        ...s,
        authorNickname: i === 0 ? 'Sam' : 'Kim',
        votes: i === 0 ? 2 : 1,
        points: i === 0 ? 250 : 100,
      })),
    };
    render(
      <RoundResultsView
        room={{ ...room, competitive: results }}
        game={results}
        actions={{ advance: vi.fn(), finishSolo: vi.fn() }}
      />,
    );

    expect(screen.getByText('Cats', { selector: '.duel__side--winner .duel__name' })).toBeInTheDocument();
    expect(screen.getByText(/2 votes · \+250/)).toBeInTheDocument();
  });
});

describe('Solo', () => {
  const soloRoom = (phase: RoomState['phase'], youSubmitted: boolean) => {
    const { room, game } = votingRoom();
    const solo: CompetitiveState = {
      ...game,
      totalRounds: 20,
      prompt: 'A dragon at the dentist',
      youSubmitted,
      submissions:
        phase === 'roundResults'
          ? [{ ...game.submissions[0]!, authorId: 'me', authorNickname: 'Alex', votes: 0, points: 0 }]
          : [],
    };
    const soloState: RoomState = {
      ...room,
      phase,
      phaseEndsAt: null,
      matchMode: 'solo',
      settings: { ...room.settings, mode: 'solo' },
      players: [player({ id: 'me', nickname: 'Alex', isHost: true }), player({ id: 'sam', nickname: 'Sam' })],
      competitive: solo,
    };
    return { room: soloState, game: solo };
  };

  it('has no timer, says Done, and lets the host show the finished pictures early', async () => {
    const working = soloRoom('creating', false);
    const { unmount } = render(
      <CreatingView room={working.room} game={working.game} actions={{ submit: vi.fn() } as never} />,
    );
    expect(screen.queryByRole('timer')).not.toBeInTheDocument();
    expect(screen.getByText(/an idea, if you want one/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Done – show it!' })).toBeInTheDocument();
    unmount();

    const waiting = soloRoom('creating', true);
    const advance = vi.fn().mockResolvedValue(undefined);
    render(<CreatingView room={waiting.room} game={waiting.game} actions={{ advance } as never} />);
    await userEvent.setup().click(screen.getByRole('button', { name: 'Show the pictures now' }));
    expect(advance).toHaveBeenCalled();
  });

  it('shows the picture without votes and lets the host make another or finish', async () => {
    const { room, game } = soloRoom('roundResults', true);
    const advance = vi.fn().mockResolvedValue(undefined);
    const finishSolo = vi.fn().mockResolvedValue(undefined);
    render(<RoundResultsView room={room} game={game} actions={{ advance, finishSolo }} />);

    expect(screen.getByText('Alex')).toBeInTheDocument();
    expect(screen.queryByText(/vote/)).not.toBeInTheDocument();
    expect(screen.queryByText('Scoreboard')).not.toBeInTheDocument();

    const user = userEvent.setup();
    await user.click(screen.getByRole('button', { name: 'Make another picture' }));
    await user.click(screen.getByRole('button', { name: 'Finish and see them all' }));
    expect(advance).toHaveBeenCalled();
    expect(finishSolo).toHaveBeenCalled();
  });

  it('only lets the host decide what comes next', () => {
    const { room, game } = soloRoom('roundResults', true);
    render(
      <RoundResultsView
        room={{ ...room, youId: 'sam' }}
        game={game}
        actions={{ advance: vi.fn(), finishSolo: vi.fn() }}
      />,
    );

    expect(screen.queryByRole('button', { name: 'Make another picture' })).not.toBeInTheDocument();
    expect(screen.getByText(/Waiting for the host/)).toBeInTheDocument();
  });
});

describe('Story Mode', () => {
  const chain = (story: TelephoneState['story'], isYourTurn = true): TelephoneState => ({
    turnNumber: 2,
    totalTurns: 3,
    activePlayerId: 'me',
    activePlayerNickname: 'Kim',
    isYourTurn,
    prompt: null,
    startingComposition: null,
    revealedLinks: [],
    totalLinks: 1,
    story,
  });

  it('asks the writer what happens next and sends the text', async () => {
    const { room } = votingRoom();
    const submitStoryText = vi.fn().mockResolvedValue(true);
    const story = chain({
      isTextTurn: true,
      textToIllustrate: null,
      pictureToContinue: drawing,
      opening: null,
    });
    render(
      <TelephoneTurnView
        room={{ ...room, phase: 'creating', matchMode: 'story', telephone: story }}
        chain={story}
        actions={{ submit: vi.fn(), submitStoryText }}
      />,
    );

    expect(screen.getByRole('img', { name: 'The picture to continue from' })).toBeInTheDocument();
    const user = userEvent.setup();
    await user.type(screen.getByLabelText(/What happens next/), '  The   cat opened a café ');
    await user.click(screen.getByRole('button', { name: 'Pass it on →' }));

    expect(submitStoryText).toHaveBeenCalledWith('The cat opened a café');
  });

  it('shows the text to illustrate and what the others are waiting for', () => {
    const { room } = votingRoom();
    const picture = chain({
      isTextTurn: false,
      textToIllustrate: 'A frog opens a bakery',
      pictureToContinue: null,
      opening: null,
    });
    const { unmount } = render(
      <TelephoneTurnView
        room={{ ...room, phase: 'creating', telephone: picture }}
        chain={picture}
        actions={{ submit: vi.fn() }}
      />,
    );
    expect(screen.getByText('“A frog opens a bakery”')).toBeInTheDocument();
    unmount();

    const waiting = chain(
      { isTextTurn: true, textToIllustrate: null, pictureToContinue: null, opening: null },
      false,
    );
    render(
      <TelephoneWaitingView room={{ ...room, phase: 'creating', telephone: waiting }} chain={waiting} />,
    );
    expect(screen.getByRole('heading', { name: /Kim is writing what happens next/ })).toBeInTheDocument();
  });

  it('reveals written parts as pages of text', () => {
    render(
      <ChainStrip
        story
        links={[
          { turnNumber: 1, playerId: 'a', nickname: 'Alex', composition: drawing, skipped: false },
          {
            turnNumber: 2,
            playerId: 'b',
            nickname: 'Sam',
            composition: { items: [] },
            skipped: false,
            text: 'Then it rained',
          },
          { turnNumber: 3, playerId: 'c', nickname: 'Kim', composition: { items: [] }, skipped: true },
        ]}
      />,
    );

    expect(screen.getByText('“Then it rained”')).toBeInTheDocument();
    expect(screen.getByText('Page 2')).toBeInTheDocument();
    expect(screen.getByText(/so this page is blank/)).toBeInTheDocument();
  });
});

describe('timeUntil', () => {
  it('says how long until the next daily prompt', () => {
    expect(timeUntil(5 * 3600 + 12 * 60)).toBe('5 h 12 min');
    expect(timeUntil(30)).toBe('1 min');
  });
});

describe('players write the prompts', () => {
  const writingRoom = (overrides: Partial<RoomState> = {}): RoomState => {
    const { room } = votingRoom();
    return { ...room, phase: 'writingPrompts', competitive: null, matchMode: 'competitive', ...overrides };
  };
  const writing = { yourPrompt: null, written: 1, writers: 3, sides: false };

  it('sends a tidy prompt', async () => {
    const submitWrittenPrompt = vi.fn().mockResolvedValue(true);
    render(
      <PromptWritingView
        room={writingRoom({ youId: 'sam' })}
        writing={writing}
        actions={{ submitWrittenPrompt, advance: vi.fn() }}
      />,
    );
    const user = userEvent.setup();

    expect(screen.queryByRole('button', { name: 'Start without waiting' })).not.toBeInTheDocument();
    await user.type(screen.getByLabelText(/Your prompt/), '  A frog   at the opera ');
    await user.click(screen.getByRole('button', { name: 'Send my prompt' }));

    expect(submitWrittenPrompt).toHaveBeenCalledWith('A frog at the opera');
  });

  it('asks for two sides in Versus', async () => {
    const submitWrittenPrompt = vi.fn().mockResolvedValue(true);
    render(
      <PromptWritingView
        room={writingRoom({ matchMode: 'versus' })}
        writing={{ ...writing, sides: true }}
        actions={{ submitWrittenPrompt, advance: vi.fn() }}
      />,
    );
    const user = userEvent.setup();

    expect(screen.getByRole('button', { name: 'Send my duel' })).toBeDisabled();
    await user.type(screen.getByLabelText('One side'), 'Pizza');
    await user.type(screen.getByLabelText('The other side'), 'Tacos');
    await user.click(screen.getByRole('button', { name: 'Send my duel' }));

    expect(submitWrittenPrompt).toHaveBeenCalledWith('Pizza vs Tacos');
  });

  it('shows what you wrote and lets the host start without waiting', async () => {
    const advance = vi.fn();
    render(
      <PromptWritingView
        room={writingRoom()}
        writing={{ ...writing, yourPrompt: 'A frog at the opera', written: 2 }}
        actions={{ submitWrittenPrompt: vi.fn(), advance }}
      />,
    );

    expect(screen.getByText(/A frog at the opera/)).toBeInTheDocument();
    expect(screen.getByText(/Waiting for 1 more player \(2 of 3 done\)/)).toBeInTheDocument();
    await userEvent.setup().click(screen.getByRole('button', { name: 'Start without waiting' }));
    expect(advance).toHaveBeenCalled();
  });
});

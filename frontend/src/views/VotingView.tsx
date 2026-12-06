import { useId, useState } from 'react';
import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import { PlayerList } from '../components/PlayerList';
import type { GameActions } from '../hooks/useGameSession';
import type {
  CompetitiveState,
  Composition,
  Duel,
  GameMode,
  RoomState,
  Submission,
  VersusState,
} from '../lib/types';
import { playSound } from '../lib/sound';

interface VotingViewProps {
  room: RoomState;
  game: CompetitiveState;
  actions: Pick<GameActions, 'vote'> & Partial<Pick<GameActions, 'guess'>>;
}

/** What players vote for in each mode. */
const VOTE_KICKERS: Partial<Record<GameMode, string>> = {
  completeThePicture: 'Vote for the best way to finish',
  stickerFashion: 'Vote for the best outfit for',
  knockOff: 'Vote for the closest copy',
  posterBattle: 'Vote for the best poster for',
};

export function VotingView({ room, game, actions }: VotingViewProps) {
  const mode = room.matchMode ?? room.settings.mode;
  if (mode === 'secretPrompt' && actions.guess) {
    return <GuessingView room={room} game={game} guess={actions.guess} />;
  }
  if (game.versus) {
    return <DuelVotingView room={room} game={game} versus={game.versus} vote={actions.vote} />;
  }

  const hasVoted = game.yourVote !== null;
  const canVote = game.submissions.some((s) => !s.isYours);

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">{VOTE_KICKERS[mode] ?? 'Vote for the funniest answer to'}</p>
          {mode !== 'knockOff' && <p className="prompt-banner__prompt">“{game.prompt}”</p>}
        </div>
        <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} label="Voting time left" />
      </div>

      {game.reference && <ReferenceCard composition={game.reference} />}

      <p className="phase__hint" aria-live="polite">
        {hasVoted
          ? 'Vote cast! Waiting for everyone else…'
          : canVote
            ? 'Creations are anonymous. You cannot vote for your own.'
            : 'There is nothing for you to vote on this round.'}
      </p>

      <ul className="gallery">
        {game.submissions.map((submission, index) => {
          const isChoice = game.yourVote === submission.id;
          return (
            <li
              key={submission.id}
              className={`gallery__item card ${isChoice ? 'gallery__item--chosen' : ''}`}
            >
              <CompositionView composition={submission.composition} />
              <div className="gallery__footer">
                <span className="gallery__number">#{index + 1}</span>
                {submission.isYours ? (
                  <span className="badge">
                    <span aria-hidden="true">🖍️</span> Your creation
                  </span>
                ) : (
                  <button
                    type="button"
                    className={`btn btn--small ${isChoice ? 'btn--yellow' : ''}`}
                    aria-pressed={isChoice}
                    disabled={hasVoted}
                    onClick={() => {
                      playSound('select');
                      void actions.vote(submission.id);
                    }}
                  >
                    {isChoice ? '★ Your vote' : `Vote for #${index + 1}`}
                  </button>
                )}
              </div>
            </li>
          );
        })}
      </ul>

      <details className="card status-details">
        <summary>Who has voted?</summary>
        <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
      </details>
    </div>
  );
}

interface DuelVotingViewProps {
  room: RoomState;
  game: CompetitiveState;
  versus: VersusState;
  vote: GameActions['vote'];
}

/** Versus: one vote per duel, for the side that did it best. */
function DuelVotingView({ room, game, versus, vote }: DuelVotingViewProps) {
  const votable = versus.duels.filter((d) => d.canVote);
  const voted = votable.filter((d) => d.yourVote !== null).length;

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">Pick the winner of each duel</p>
          <p className="prompt-banner__prompt">
            {versus.left} <span className="versus-vs">vs</span> {versus.right}
          </p>
        </div>
        <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} label="Voting time left" />
      </div>

      <p className="phase__hint" aria-live="polite">
        {votable.length === 0
          ? 'You can’t vote in your own duel: sit back while the others pick the winners.'
          : voted === votable.length
            ? 'All votes cast! Waiting for everyone else…'
            : `Vote for the side that did it best in each duel (${voted} of ${votable.length} voted). The pictures are anonymous.`}
      </p>

      <ul className="duels">
        {versus.duels.map((duel) => (
          <DuelCard
            key={duel.number}
            duel={duel}
            versus={versus}
            submissions={game.submissions}
            onVote={vote}
          />
        ))}
      </ul>

      <details className="card status-details">
        <summary>Who has voted?</summary>
        <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
      </details>
    </div>
  );
}

interface DuelCardProps {
  duel: Duel;
  versus: VersusState;
  submissions: Submission[];
  /** While voting; leave out to show the results. */
  onVote?: (submissionId: string) => Promise<void>;
}

/** One Versus duel: the two sides next to each other, with vote buttons or the result. */
export function DuelCard({ duel, versus, submissions, onVote }: DuelCardProps) {
  const sides = (['left', 'right'] as const).map((side) => ({
    side,
    name: side === 'left' ? versus.left : versus.right,
    submission: submissions.find((s) => s.duel === duel.number && s.side === side) ?? null,
  }));
  const results = !onVote;
  const [leftVotes, rightVotes] = sides.map((s) => s.submission?.votes ?? 0);
  const winner = !results
    ? null
    : sides.filter((s) => s.submission).length === 1
      ? sides.find((s) => s.submission)!.side
      : leftVotes === rightVotes
        ? null
        : leftVotes! > rightVotes!
          ? 'left'
          : 'right';

  return (
    <li className={`card duel ${duel.isYours ? 'duel--yours' : ''}`}>
      <p className="duel__title">
        Duel {duel.number}
        {duel.isYours && <span className="badge">Your duel</span>}
        {results && !winner && sides.every((s) => s.submission) && <span className="badge">Draw</span>}
      </p>
      <div className="duel__sides">
        {sides.map(({ side, name, submission }, i) => {
          const chosen = submission !== null && duel.yourVote === submission.id;
          return (
            <div key={side} className={`duel__side ${winner === side ? 'duel__side--winner' : ''}`}>
              {i === 1 && (
                <span className="duel__vs" aria-hidden="true">
                  VS
                </span>
              )}
              <p className="duel__name">
                {winner === side && <span aria-hidden="true">🏆 </span>}
                {name}
              </p>
              {submission ? (
                <CompositionView
                  composition={submission.composition}
                  label={`${name} in duel ${duel.number}`}
                />
              ) : (
                <p className="duel__empty muted">Nothing made in time</p>
              )}
              {results && submission && (
                <p className="duel__result small">
                  <strong>{submission.authorNickname}</strong> · {submission.votes ?? 0} vote
                  {submission.votes === 1 ? '' : 's'} · +{submission.points ?? 0}
                </p>
              )}
              {!results && submission && duel.canVote && (
                <button
                  type="button"
                  className={`btn btn--small ${chosen ? 'btn--yellow' : ''}`}
                  aria-pressed={chosen}
                  disabled={duel.yourVote !== null}
                  onClick={() => {
                    playSound('select');
                    void onVote?.(submission.id);
                  }}
                >
                  {chosen ? '★ Your vote' : `Vote ${name}`}
                </button>
              )}
              {!results && submission?.isYours && <span className="badge">Yours</span>}
            </div>
          );
        })}
      </div>
      {!results && !duel.canVote && (
        <p className="muted small duel__note">
          {duel.isYours
            ? 'The others decide who wins your duel.'
            : 'Only one side made something, so it wins without a vote.'}
        </p>
      )}
    </li>
  );
}

/** Knock-Off: the original next to the copies. */
export function ReferenceCard({ composition }: { composition: Composition }) {
  return (
    <div className="card reference reference--small">
      <div className="reference__picture">
        <CompositionView composition={composition} label="The original picture" />
      </div>
      <p className="reference__title">The original</p>
    </div>
  );
}

interface GuessingViewProps {
  room: RoomState;
  game: CompetitiveState;
  guess: GameActions['guess'];
}

/** Secret Prompt: guess which prompt each of the others' creations shows. */
function GuessingView({ room, game, guess }: GuessingViewProps) {
  const options = game.promptOptions ?? [];
  const others = game.submissions.filter((s) => !s.isYours);
  const guessed = others.filter((s) => s.yourGuess !== null && s.yourGuess !== undefined).length;

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">Secret Prompt</p>
          <p className="prompt-banner__prompt">What was everyone trying to make?</p>
        </div>
        <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} label="Guessing time left" />
      </div>

      <p className="phase__hint" aria-live="polite">
        {others.length === 0
          ? 'There is nothing for you to guess this round.'
          : guessed === others.length
            ? 'All guessed! Waiting for everyone else…'
            : `Pick the prompt you think each creation shows (${guessed} of ${others.length} guessed). Right guesses score points, and so does a picture others can guess.`}
      </p>

      <ul className="gallery">
        {game.submissions.map((submission, index) => (
          <li key={submission.id} className="gallery__item card">
            <CompositionView composition={submission.composition} />
            <div className="gallery__footer gallery__footer--stacked">
              <span className="gallery__number">#{index + 1}</span>
              {submission.isYours ? (
                <span className="badge">
                  <span aria-hidden="true">🖍️</span> Yours: “{submission.prompt}”
                </span>
              ) : (
                <GuessPicker
                  number={index + 1}
                  submission={submission}
                  options={options}
                  onGuess={(option) => guess(submission.id, option)}
                />
              )}
            </div>
          </li>
        ))}
      </ul>

      <details className="card status-details">
        <summary>Who has finished guessing?</summary>
        <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
      </details>
    </div>
  );
}

interface GuessPickerProps {
  number: number;
  submission: Submission;
  options: string[];
  onGuess: (option: number) => Promise<void>;
}

function GuessPicker({ number, submission, options, onGuess }: GuessPickerProps) {
  const id = useId();
  const [choice, setChoice] = useState('');
  const [sending, setSending] = useState(false);
  const locked = submission.yourGuess !== null && submission.yourGuess !== undefined;

  if (locked) {
    return (
      <p className="guess guess--locked">
        <span aria-hidden="true">🔒</span> Your guess: “{options[submission.yourGuess!]}”
      </p>
    );
  }

  return (
    <form
      className="guess"
      onSubmit={(e) => {
        e.preventDefault();
        if (choice === '' || sending) return;
        setSending(true);
        playSound('select');
        void onGuess(Number(choice)).finally(() => setSending(false));
      }}
    >
      <label htmlFor={id} className="visually-hidden">
        Guess the prompt for creation #{number}
      </label>
      <select id={id} className="input" value={choice} onChange={(e) => setChoice(e.target.value)}>
        <option value="">Pick a prompt…</option>
        {options.map((option, i) => (
          <option key={option} value={i}>
            {option}
          </option>
        ))}
      </select>
      <button type="submit" className="btn btn--small btn--yellow" disabled={choice === '' || sending}>
        Guess
      </button>
    </form>
  );
}

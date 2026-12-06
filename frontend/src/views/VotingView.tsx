import { useId, useState } from 'react';
import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import { PlayerList } from '../components/PlayerList';
import type { GameActions } from '../hooks/useGameSession';
import type { CompetitiveState, Composition, GameMode, RoomState, Submission } from '../lib/types';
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

import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import { PlayerList } from '../components/PlayerList';
import type { GameActions } from '../hooks/useGameSession';
import type { CompetitiveState, RoomState } from '../lib/types';
import { playSound } from '../lib/sound';

interface VotingViewProps {
  room: RoomState;
  game: CompetitiveState;
  actions: Pick<GameActions, 'vote'>;
}

export function VotingView({ room, game, actions }: VotingViewProps) {
  const hasVoted = game.yourVote !== null;
  const canVote = game.submissions.some((s) => !s.isYours);

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">Vote for the funniest answer to</p>
          <p className="prompt-banner__prompt">“{game.prompt}”</p>
        </div>
        <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} label="Voting time left" />
      </div>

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

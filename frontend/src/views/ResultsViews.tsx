import { AvatarBadge } from '../components/AvatarBadge';
import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import type { GameActions } from '../hooks/useGameSession';
import type { CompetitiveState, Player, RoomState, Standing, Submission } from '../lib/types';
import { CreatureGallery } from './ExquisiteViews';
import { ChainStrip } from './TelephoneViews';
import { DuelCard, ReferenceCard } from './VotingView';

interface SubmissionCardProps {
  submission: Submission;
  highlight?: boolean;
  /** Secret Prompt: show the real prompt and right guesses instead of votes. */
  secret?: boolean;
  /** Solo: just the picture and who made it, no votes or points. */
  plain?: boolean;
  /** A line above the picture. */
  caption?: string;
}

function SubmissionCard({
  submission,
  highlight = false,
  secret = false,
  plain = false,
  caption,
}: SubmissionCardProps) {
  const votes = submission.votes ?? 0;
  return (
    <li className={`gallery__item card ${highlight ? 'gallery__item--winner' : ''}`}>
      {highlight && (
        <span className="ribbon">
          <span aria-hidden="true">🏆</span> Top pick
        </span>
      )}
      {caption && <p className="small muted">{caption}</p>}
      <CompositionView composition={submission.composition} />
      {secret && submission.prompt && <p className="gallery__prompt">“{submission.prompt}”</p>}
      <div className="gallery__footer">
        <span className="gallery__author">
          {submission.authorNickname}
          {submission.isYours && <span className="muted"> (you)</span>}
        </span>
        {!plain && (
          <span>{secret ? `${votes} guessed right` : `${votes} ${votes === 1 ? 'vote' : 'votes'}`}</span>
        )}
        {!plain && submission.points !== null && <span className="points">+{submission.points}</span>}
      </div>
    </li>
  );
}

interface ScoreboardProps {
  standings: Standing[];
  youId: string;
  players: Player[];
}

export function Scoreboard({ standings, youId, players }: ScoreboardProps) {
  const avatarOf = (id: string) => players.find((p) => p.id === id)?.avatar;
  return (
    <ol className="scoreboard" aria-label="Scores">
      {standings.map((s) => (
        <li
          key={s.playerId}
          className={`scoreboard__row ${s.playerId === youId ? 'scoreboard__row--you' : ''}`}
        >
          <span className="scoreboard__place">
            {s.placement === 1 ? (
              <span aria-label="First place">🥇</span>
            ) : s.placement === 2 ? (
              <span aria-label="Second place">🥈</span>
            ) : s.placement === 3 ? (
              <span aria-label="Third place">🥉</span>
            ) : (
              `${s.placement}.`
            )}
          </span>
          {avatarOf(s.playerId) && <AvatarBadge avatar={avatarOf(s.playerId)!} size="small" />}
          <span className="scoreboard__name">
            {s.nickname}
            {s.playerId === youId && <span className="muted"> (you)</span>}
          </span>
          <span className="scoreboard__score">{s.score} pts</span>
        </li>
      ))}
    </ol>
  );
}

interface RoundResultsViewProps {
  room: RoomState;
  game: CompetitiveState;
  actions: Pick<GameActions, 'advance' | 'finishSolo'>;
}

export function RoundResultsView({ room, game, actions }: RoundResultsViewProps) {
  if (room.matchMode === 'solo') return <SoloPicturesView room={room} game={game} actions={actions} />;
  const isHost = room.hostId === room.youId;
  const lastRound = game.roundNumber >= game.totalRounds;
  const topVotes = Math.max(0, ...game.submissions.map((s) => s.votes ?? 0));
  const secret = room.matchMode === 'secretPrompt';

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">
            Results for round {game.roundNumber} of {game.totalRounds}
          </p>
          <p className="prompt-banner__prompt">
            {secret
              ? 'Who guessed what?'
              : room.matchMode === 'knockOff'
                ? 'The best copies'
                : `“${game.prompt}”`}
          </p>
        </div>
        <Countdown
          endsAt={room.phaseEndsAt}
          serverNow={room.serverNow}
          label={lastRound ? 'Final results in' : 'Next round in'}
          urgent={false}
        />
      </div>

      {game.reference && <ReferenceCard composition={game.reference} />}

      {game.submissions.length === 0 ? (
        <p className="card">Nobody submitted anything this round. Blank pages all around!</p>
      ) : game.versus ? (
        <ul className="duels">
          {game.versus.duels.map((duel) => (
            <DuelCard key={duel.number} duel={duel} versus={game.versus!} submissions={game.submissions} />
          ))}
        </ul>
      ) : (
        <ul className="gallery">
          {game.submissions.map((s) => (
            <SubmissionCard
              key={s.id}
              submission={s}
              highlight={topVotes > 0 && s.votes === topVotes}
              secret={secret}
            />
          ))}
        </ul>
      )}

      <div className="results-footer">
        <section className="card" aria-labelledby="score-title">
          <h3 id="score-title">Scoreboard</h3>
          {room.standings && (
            <Scoreboard standings={room.standings} youId={room.youId} players={room.players} />
          )}
        </section>
        {isHost && (
          <button
            type="button"
            className="btn btn--primary btn--large"
            onClick={() => void actions.advance()}
          >
            {lastRound ? 'Show final results' : 'Next round →'}
          </button>
        )}
      </div>
    </div>
  );
}

/** Solo: the picture(s) just made. The host makes another or finishes; there is no timer. */
function SoloPicturesView({ room, game, actions }: RoundResultsViewProps) {
  const isHost = room.hostId === room.youId;
  const lastPicture = game.roundNumber >= game.totalRounds;

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">Picture {game.roundNumber} · the idea was</p>
          <p className="prompt-banner__prompt">“{game.prompt}”</p>
        </div>
      </div>

      {game.submissions.length === 0 ? (
        <p className="card">Nothing was finished this time.</p>
      ) : (
        <ul className="gallery">
          {game.submissions.map((s) => (
            <SubmissionCard key={s.id} submission={s} plain />
          ))}
        </ul>
      )}

      <div className="match-over__actions">
        {isHost ? (
          <>
            {!lastPicture && (
              <button
                type="button"
                className="btn btn--primary btn--large"
                onClick={() => void actions.advance()}
              >
                Make another picture
              </button>
            )}
            <button type="button" className="btn btn--yellow" onClick={() => void actions.finishSolo()}>
              Finish and see them all
            </button>
            {lastPicture && (
              <p className="muted small">That was picture {game.totalRounds}, the most for one game.</p>
            )}
          </>
        ) : (
          <p className="waiting-note">
            <span aria-hidden="true">⏳</span> Waiting for the host to start another picture or finish…
          </p>
        )}
      </div>
    </div>
  );
}

interface MatchOverViewProps {
  room: RoomState;
  actions: Pick<GameActions, 'startMatch' | 'returnToLobby' | 'leaveRoom'>;
}

export function MatchOverView({ room, actions }: MatchOverViewProps) {
  const isHost = room.hostId === room.youId;
  const telephone = room.telephone;
  const exquisite = room.exquisite;
  const standings = room.standings ?? [];
  const winners = standings.filter((s) => s.placement === 1);
  const secret = room.matchMode === 'secretPrompt';
  const solo = room.matchMode === 'solo';
  const pictures = room.competitive?.highlights ?? [];

  return (
    <div className="phase">
      {solo ? (
        pictures.length === 0 ? (
          <p className="card">No pictures this time. Play again and make something!</p>
        ) : (
          <>
            <p className="phase__hint">
              {pictures.length === 1 ? 'The picture' : `All ${pictures.length} pictures`} made in this game:
            </p>
            <ul className="gallery">
              {pictures.map((h) => (
                <SubmissionCard
                  key={h.submission.id}
                  submission={h.submission}
                  plain
                  caption={`Picture ${h.roundNumber}`}
                />
              ))}
            </ul>
          </>
        )
      ) : exquisite ? (
        <>
          <p className="phase__hint">Meet the creatures you made together:</p>
          <CreatureGallery creatures={exquisite.revealedCreatures} />
        </>
      ) : telephone ? (
        <>
          <p className="phase__hint">
            The story started with <strong>“{telephone.prompt}”</strong>. Here is how it turned out:
          </p>
          <ChainStrip links={telephone.revealedLinks} story={room.matchMode === 'story'} />
        </>
      ) : (
        <>
          <div className="winner-banner card card--tape">
            <p className="winner-banner__kicker">And the winner is…</p>
            <div className="winner-banner__avatars">
              {winners.map((w) => {
                const avatar = room.players.find((p) => p.id === w.playerId)?.avatar;
                return avatar ? <AvatarBadge key={w.playerId} avatar={avatar} size="medium" /> : null;
              })}
            </div>
            <p className="winner-banner__names">
              <span aria-hidden="true">🏆 </span>
              {winners.map((w) => w.nickname).join(' & ') || 'Nobody'}
            </p>
            {winners[0] && <p className="muted">{winners[0].score} points</p>}
          </div>
          <div className="results-footer">
            <section className="card" aria-labelledby="final-title">
              <h3 id="final-title">Final scores</h3>
              <Scoreboard standings={standings} youId={room.youId} players={room.players} />
            </section>
          </div>
          {room.competitive && room.competitive.highlights.length > 0 && (
            <section aria-labelledby="highlights-title">
              <h3 id="highlights-title">Best of each round</h3>
              <ul className="gallery">
                {room.competitive.highlights.map((h) => (
                  <li key={h.roundNumber} className="gallery__item card">
                    <p className="small muted">
                      Round {h.roundNumber}: “{h.prompt}”
                    </p>
                    <CompositionView composition={h.submission.composition} />
                    <div className="gallery__footer">
                      <span className="gallery__author">{h.submission.authorNickname}</span>
                      <span>
                        {secret
                          ? `${h.submission.votes ?? 0} guessed right`
                          : `${h.submission.votes ?? 0} ${h.submission.votes === 1 ? 'vote' : 'votes'}`}
                      </span>
                    </div>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}

      <div className="match-over__actions">
        {isHost ? (
          <>
            <button
              type="button"
              className="btn btn--primary btn--large"
              onClick={() => void actions.startMatch()}
            >
              Play again
            </button>
            <button type="button" className="btn btn--yellow" onClick={() => void actions.returnToLobby()}>
              Back to lobby
            </button>
          </>
        ) : (
          <p className="waiting-note">
            <span aria-hidden="true">⏳</span> Waiting for the host to start a new match or go back to the
            lobby…
          </p>
        )}
        <button type="button" className="btn btn--ghost" onClick={() => void actions.leaveRoom()}>
          Leave room
        </button>
      </div>
    </div>
  );
}

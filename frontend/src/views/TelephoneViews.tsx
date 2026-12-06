import { DRAFT_PREFIX } from '../editor/useDraftEditor';
import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import type { GameActions } from '../hooks/useGameSession';
import { missingPieceProblem } from '../lib/composition';
import type { ChainLink, RoomState, TelephoneState } from '../lib/types';
import { PromptBanner, SubmitFlow } from './CreatingView';

interface TurnProps {
  room: RoomState;
  chain: TelephoneState;
  actions: Pick<GameActions, 'submit'>;
}

/** The active player's turn: start from the prompt, or continue the previous picture. */
export function TelephoneTurnView({ room, chain, actions }: TurnProps) {
  const starting = chain.startingComposition;
  const missingPiece = room.matchMode === 'missingPiece';

  return (
    <div className="phase">
      {chain.prompt ? (
        <PromptBanner prompt={chain.prompt} room={room} kicker="You start the story! Your prompt" />
      ) : (
        <div className="prompt-banner">
          <div>
            <p className="prompt-banner__kicker">
              Your turn ({chain.turnNumber} of {chain.totalTurns})
            </p>
            <p className="prompt-banner__prompt">
              {missingPiece
                ? 'Something has to go! Take one thing away and add two new ones.'
                : 'Continue the story: add something new to this picture!'}
            </p>
          </div>
          <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} />
        </div>
      )}
      <SubmitFlow
        room={room}
        draftKey={`${DRAFT_PREFIX}${room.code}.turn.${chain.turnNumber}.${room.phaseEndsAt ?? ''}`}
        initialItems={starting?.items ?? []}
        promptLabel={chain.prompt ?? 'Continue the story'}
        submitLabel="Pass it on →"
        onSubmit={actions.submit}
        stickerPack={chain.stickerPack}
        check={missingPiece ? (items) => missingPieceProblem(items, starting?.items ?? []) : undefined}
      />
    </div>
  );
}

export function TelephoneWaitingView({ room, chain }: { room: RoomState; chain: TelephoneState }) {
  const order = room.players.filter((p) => !p.hasLeft);

  return (
    <div className="phase phase--centered">
      <div className="card card--tape waiting-card">
        <p className="waiting-card__pencil" aria-hidden="true">
          ✏️
        </p>
        <h3>{chain.activePlayerNickname ?? 'Someone'} is adding to the story…</h3>
        <p className="muted">
          Turn {chain.turnNumber} of {chain.totalTurns}. No peeking: you will see the whole chain at the end.
        </p>
        <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} label="Time left for this turn" />
        <ol className="turn-order" aria-label="Players">
          {order.map((p) => (
            <li key={p.id} className={p.isActiveTurn ? 'turn-order__active' : ''}>
              {p.isActiveTurn && <span aria-hidden="true">👉 </span>}
              {p.nickname}
              {p.isActiveTurn && <span className="visually-hidden"> (current turn)</span>}
              {p.id === room.youId && <span className="muted"> (you)</span>}
            </li>
          ))}
        </ol>
      </div>
    </div>
  );
}

export function ChainStrip({ links }: { links: ChainLink[] }) {
  return (
    <ol className="chain">
      {links.map((link) => (
        <li key={`${link.turnNumber}-${link.playerId}`} className="chain__link card">
          <p className="chain__caption">
            <span className="badge">Turn {link.turnNumber}</span> {link.nickname}
          </p>
          <CompositionView composition={link.composition} />
          {link.skipped && (
            <p className="muted small">
              <span aria-hidden="true">⌛</span> {link.nickname} ran out of time, so the picture was passed on
              unchanged.
            </p>
          )}
        </li>
      ))}
    </ol>
  );
}

export function ChainRevealView({
  room,
  chain,
  actions,
}: {
  room: RoomState;
  chain: TelephoneState;
  actions: Pick<GameActions, 'advance'>;
}) {
  const isHost = room.hostId === room.youId;
  const allShown = chain.revealedLinks.length >= chain.totalLinks;

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">The story began with</p>
          <p className="prompt-banner__prompt">“{chain.prompt}”</p>
        </div>
        <Countdown
          endsAt={room.phaseEndsAt}
          serverNow={room.serverNow}
          label="Next reveal in"
          urgent={false}
        />
      </div>
      <p className="phase__hint" aria-live="polite">
        Showing {chain.revealedLinks.length} of {chain.totalLinks}
      </p>
      <ChainStrip links={chain.revealedLinks} />
      {isHost && (
        <button type="button" className="btn btn--primary btn--large" onClick={() => void actions.advance()}>
          {allShown ? 'Finish' : 'Reveal next →'}
        </button>
      )}
    </div>
  );
}

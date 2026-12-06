import { DRAFT_PREFIX } from '../editor/useDraftEditor';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import { PlayerList } from '../components/PlayerList';
import { StickerEditor } from '../editor/StickerEditor';
import { useDraftEditor } from '../editor/useDraftEditor';
import { useCountdown } from '../hooks/useCountdown';
import type { GameActions } from '../hooks/useGameSession';
import type { Composition, CompetitiveState, CompositionItem, GameMode, RoomState } from '../lib/types';

/** Submit automatically just before time runs out, so unfinished work still counts. */
const AUTO_SUBMIT_AT_SECONDS = 2;

interface SubmitFlowProps {
  room: RoomState;
  draftKey: string;
  initialItems?: CompositionItem[];
  promptLabel: string;
  submitLabel: string;
  onSubmit: (composition: Composition) => Promise<boolean>;
  /** Locked stickers under the player's own. */
  base?: Composition | null;
  /** The only stickers allowed, or null for all. */
  stickerPack?: string[] | null;
  /** Shown just above the canvas. */
  above?: ReactNode;
  /** A mode's own rule: returns why the picture cannot be sent yet, or null when it can. */
  check?: (items: CompositionItem[]) => string | null;
}

/** Editor + submit button + auto-submit, shared by every game mode. */
export function SubmitFlow({
  room,
  draftKey,
  initialItems,
  promptLabel,
  submitLabel,
  onSubmit,
  base,
  stickerPack,
  above,
  check,
}: SubmitFlowProps) {
  const [state, dispatch, discardDraft] = useDraftEditor(draftKey, initialItems);
  const [submitting, setSubmitting] = useState(false);
  const autoSubmitted = useRef(false);
  const left = useCountdown(room.phaseEndsAt, room.serverNow);
  const problem = state.items.length === 0 ? null : (check?.(state.items) ?? null);

  const submit = async () => {
    if (submitting || state.items.length === 0 || problem) return;
    setSubmitting(true);
    const ok = await onSubmit({ items: state.items });
    if (ok) discardDraft();
    setSubmitting(false);
  };

  useEffect(() => {
    if (
      left > 0 &&
      left <= AUTO_SUBMIT_AT_SECONDS &&
      !autoSubmitted.current &&
      state.items.length > 0 &&
      !problem
    ) {
      autoSubmitted.current = true;
      void submit();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only react to the clock
  }, [left]);

  return (
    <>
      <StickerEditor
        state={state}
        dispatch={dispatch}
        label={promptLabel}
        disabled={submitting}
        allowCustomStickers={room.settings.allowCustomStickers}
        allowText={room.settings.allowText}
        maxStickers={room.settings.maxStickers}
        stickerPack={stickerPack}
        base={base}
        previousItems={initialItems}
        above={above}
      />
      <div className="submit-bar">
        <button
          type="button"
          className="btn btn--primary btn--large"
          onClick={() => void submit()}
          disabled={submitting || state.items.length === 0 || problem !== null}
        >
          {submitting ? 'Sending…' : submitLabel}
        </button>
        {state.items.length === 0 && (
          <p className="muted">
            Add at least one sticker{room.settings.allowText ? ' or some text' : ''} first.
          </p>
        )}
        {problem && <p className="muted">{problem}</p>}
      </div>
    </>
  );
}

interface CreatingViewProps {
  room: RoomState;
  game: CompetitiveState;
  actions: GameActions;
}

/** What the prompt banner says above the prompt in each round-based mode. */
const KICKERS: Partial<Record<GameMode, string>> = {
  completeThePicture: 'Finish the picture',
  stickerFashion: 'Dress them up',
  knockOff: 'Knock-Off',
  posterBattle: 'Make the poster',
  secretPrompt: 'Your secret prompt (don’t tell!)',
  solo: 'Make anything you like · an idea, if you want one',
};

export function CreatingView({ room, game, actions }: CreatingViewProps) {
  const mode = room.matchMode ?? room.settings.mode;
  const versus = game.versus;
  const solo = mode === 'solo';
  const isHost = room.hostId === room.youId;

  if (versus && !versus.yourSide) return <JudgeWaitingView room={room} game={game} />;

  const kicker = versus
    ? `Versus: ${versus.left} vs ${versus.right} · your side`
    : (KICKERS[mode] ?? 'Your prompt');

  return (
    <div className="phase">
      <PromptBanner prompt={game.prompt} room={room} kicker={kicker} />
      {versus && (
        <p className="versus-note">
          <span aria-hidden="true">⚔️</span> Someone is making{' '}
          <strong>{versus.yourSide === 'left' ? versus.right : versus.left}</strong> at the same time. Make
          the best <strong>{game.prompt}</strong> picture to win the duel!
        </p>
      )}

      {game.youSubmitted && game.yourSubmission ? (
        <div className="submitted">
          <div className="submitted__preview">
            <CompositionView composition={game.yourSubmission} label="Your submitted creation" />
          </div>
          <div className="card">
            <h3>
              <span aria-hidden="true">✅</span> {solo ? 'Done!' : 'Submitted!'} Waiting for the others…
            </h3>
            <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
            {solo && isHost && (
              <>
                <p className="muted small">
                  There is no timer, so the others can take as long as they like. You can also show the
                  pictures that are done now.
                </p>
                <button type="button" className="btn btn--primary" onClick={() => void actions.advance()}>
                  Show the pictures now
                </button>
              </>
            )}
          </div>
        </div>
      ) : (
        <>
          {mode === 'knockOff' && <ReferencePeek room={room} game={game} />}
          <SubmitFlow
            room={room}
            draftKey={`${DRAFT_PREFIX}${room.code}.${game.roundNumber}.${game.prompt}`}
            promptLabel={game.prompt}
            submitLabel={solo ? 'Done – show it!' : "I'm ready – submit!"}
            onSubmit={actions.submit}
            base={game.base}
            stickerPack={game.stickerPack}
          />
        </>
      )}
    </div>
  );
}

/** Versus: the odd player out judges this round instead of duelling. */
function JudgeWaitingView({ room, game }: { room: RoomState; game: CompetitiveState }) {
  const versus = game.versus!;
  const duels = versus.duels.length;

  return (
    <div className="phase">
      <PromptBanner
        prompt={`${versus.left} vs ${versus.right}`}
        room={room}
        kicker="You’re the judge this round"
      />
      <div className="card judge">
        <p className="judge__title">
          <span aria-hidden="true">⚖️</span> Sit back while the others duel.
        </p>
        <p className="muted">
          {duels === 1 ? 'One duel is' : `${duels} duels are`} being fought: one side makes{' '}
          <strong>{versus.left}</strong>, the other <strong>{versus.right}</strong>. When time is up, you pick
          the winner of each duel. Everyone gets a turn to judge.
        </p>
        <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
      </div>
    </div>
  );
}

/** Knock-Off: the picture to copy, shown for a few seconds at the start of the round. */
function ReferencePeek({ room, game }: { room: RoomState; game: CompetitiveState }) {
  if (!game.reference) {
    return (
      <p className="card reference reference--gone" role="status">
        <span aria-hidden="true">🙈</span> The picture is gone! Copy it from memory as well as you can.
      </p>
    );
  }

  return (
    <div className="card reference" role="status">
      <div className="reference__picture">
        <CompositionView composition={game.reference} label="The picture to copy" />
      </div>
      <div className="reference__text">
        <p className="reference__title">Remember this picture!</p>
        <p className="muted">It disappears soon. Then make a copy that is as close as you can get.</p>
        <Countdown
          endsAt={game.referenceVisibleUntil ?? null}
          serverNow={room.serverNow}
          label="The picture disappears in"
          urgent={false}
        />
      </div>
    </div>
  );
}

export function PromptBanner({
  prompt,
  room,
  kicker = 'Your prompt',
}: {
  prompt: string;
  room: RoomState;
  kicker?: string;
}) {
  return (
    <div className="prompt-banner">
      <div>
        <p className="prompt-banner__kicker">{kicker}</p>
        <p className="prompt-banner__prompt">“{prompt}”</p>
      </div>
      <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} />
    </div>
  );
}

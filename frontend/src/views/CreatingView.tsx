import { DRAFT_PREFIX } from '../editor/useDraftEditor';
import { useEffect, useRef, useState } from 'react';
import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import { PlayerList } from '../components/PlayerList';
import { StickerEditor } from '../editor/StickerEditor';
import { useDraftEditor } from '../editor/useDraftEditor';
import { useCountdown } from '../hooks/useCountdown';
import type { GameActions } from '../hooks/useGameSession';
import type { Composition, CompetitiveState, CompositionItem, RoomState } from '../lib/types';

/** Submit automatically just before time runs out, so unfinished work still counts. */
const AUTO_SUBMIT_AT_SECONDS = 2;

interface SubmitFlowProps {
  room: RoomState;
  draftKey: string;
  initialItems?: CompositionItem[];
  promptLabel: string;
  submitLabel: string;
  onSubmit: (composition: Composition) => Promise<boolean>;
}

/** Editor + submit button + auto-submit, shared by both game modes. */
export function SubmitFlow({
  room,
  draftKey,
  initialItems,
  promptLabel,
  submitLabel,
  onSubmit,
}: SubmitFlowProps) {
  const [state, dispatch, discardDraft] = useDraftEditor(draftKey, initialItems);
  const [submitting, setSubmitting] = useState(false);
  const autoSubmitted = useRef(false);
  const left = useCountdown(room.phaseEndsAt, room.serverNow);

  const submit = async () => {
    if (submitting || state.items.length === 0) return;
    setSubmitting(true);
    const ok = await onSubmit({ items: state.items });
    if (ok) discardDraft();
    setSubmitting(false);
  };

  useEffect(() => {
    if (left > 0 && left <= AUTO_SUBMIT_AT_SECONDS && !autoSubmitted.current && state.items.length > 0) {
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
      />
      <div className="submit-bar">
        <button
          type="button"
          className="btn btn--primary btn--large"
          onClick={() => void submit()}
          disabled={submitting || state.items.length === 0}
        >
          {submitting ? 'Sending…' : submitLabel}
        </button>
        {state.items.length === 0 && <p className="muted">Add at least one sticker or some text first.</p>}
      </div>
    </>
  );
}

interface CreatingViewProps {
  room: RoomState;
  game: CompetitiveState;
  actions: GameActions;
}

export function CreatingView({ room, game, actions }: CreatingViewProps) {
  return (
    <div className="phase">
      <PromptBanner prompt={game.prompt} room={room} />

      {game.youSubmitted && game.yourSubmission ? (
        <div className="submitted">
          <div className="submitted__preview">
            <CompositionView composition={game.yourSubmission} label="Your submitted creation" />
          </div>
          <div className="card">
            <h3>
              <span aria-hidden="true">✅</span> Submitted! Waiting for the others…
            </h3>
            <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
          </div>
        </div>
      ) : (
        <SubmitFlow
          room={room}
          draftKey={`${DRAFT_PREFIX}${room.code}.${game.roundNumber}.${game.prompt}`}
          promptLabel={game.prompt}
          submitLabel="I'm ready – submit!"
          onSubmit={actions.submit}
        />
      )}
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

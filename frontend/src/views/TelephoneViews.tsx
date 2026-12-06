import { useEffect, useId, useRef, useState } from 'react';
import { DRAFT_PREFIX } from '../editor/useDraftEditor';
import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import { useCountdown } from '../hooks/useCountdown';
import type { GameActions } from '../hooks/useGameSession';
import { missingPieceProblem } from '../lib/composition';
import { STORY_TEXT_MAX_LENGTH, type ChainLink, type RoomState, type TelephoneState } from '../lib/types';
import { PromptBanner, SubmitFlow } from './CreatingView';

interface TurnProps {
  room: RoomState;
  chain: TelephoneState;
  actions: Pick<GameActions, 'submit'> & Partial<Pick<GameActions, 'submitStoryText'>>;
}

/** The active player's turn: start from the prompt, or continue the previous picture. */
export function TelephoneTurnView({ room, chain, actions }: TurnProps) {
  if (chain.story) {
    return chain.story.isTextTurn && actions.submitStoryText ? (
      <StoryWritingTurn room={room} chain={chain} onSend={actions.submitStoryText} />
    ) : (
      <StoryPictureTurn room={room} chain={chain} onSubmit={actions.submit} />
    );
  }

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

function StoryTurnBanner({ room, chain, title }: { room: RoomState; chain: TelephoneState; title: string }) {
  return (
    <div className="prompt-banner">
      <div>
        <p className="prompt-banner__kicker">
          Story Mode · your turn ({chain.turnNumber} of {chain.totalTurns})
        </p>
        <p className="prompt-banner__prompt">{title}</p>
      </div>
      <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} />
    </div>
  );
}

/** Story Mode: illustrate the latest part of the story on a blank page. */
function StoryPictureTurn({
  room,
  chain,
  onSubmit,
}: {
  room: RoomState;
  chain: TelephoneState;
  onSubmit: GameActions['submit'];
}) {
  const text = chain.story?.textToIllustrate ?? '';

  return (
    <div className="phase">
      <StoryTurnBanner room={room} chain={chain} title={`“${text}”`} />
      <p className="phase__hint">
        {chain.turnNumber === 1
          ? 'You start the story! Make a picture of how it begins.'
          : 'Make a picture of this part of the story. The next player only sees your picture.'}
      </p>
      <SubmitFlow
        room={room}
        draftKey={`${DRAFT_PREFIX}${room.code}.story.${chain.turnNumber}.${room.phaseEndsAt ?? ''}`}
        promptLabel={text}
        submitLabel="Pass it on →"
        onSubmit={onSubmit}
        stickerPack={chain.stickerPack}
      />
    </div>
  );
}

/** Story Mode: look at the picture and write what happens next. */
function StoryWritingTurn({
  room,
  chain,
  onSend,
}: {
  room: RoomState;
  chain: TelephoneState;
  onSend: GameActions['submitStoryText'];
}) {
  const id = useId();
  const [text, setText] = useState('');
  const [sending, setSending] = useState(false);
  const autoSent = useRef(false);
  const left = useCountdown(room.phaseEndsAt, room.serverNow);
  const picture = chain.story?.pictureToContinue;
  const line = text.replace(/\s+/g, ' ').trim();

  const send = async () => {
    if (sending || !line) return;
    setSending(true);
    const ok = await onSend(line);
    if (!ok) setSending(false);
  };

  // Like pictures, unfinished text is sent just before time runs out.
  useEffect(() => {
    if (left > 0 && left <= 2 && !autoSent.current && line) {
      autoSent.current = true;
      void send();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only react to the clock
  }, [left]);

  return (
    <div className="phase">
      <StoryTurnBanner room={room} chain={chain} title="What happens next?" />
      <div className="story-write">
        <div className="card story-write__cue">
          {picture ? (
            <CompositionView composition={picture} label="The picture to continue from" />
          ) : (
            <p className="story-write__opening">
              The story starts: <strong>“{chain.story?.opening}”</strong>
            </p>
          )}
        </div>
        <form
          className="card story-write__form"
          onSubmit={(e) => {
            e.preventDefault();
            void send();
          }}
        >
          <label htmlFor={id} className="field-label">
            {picture
              ? 'Look at the picture. What happens next in the story?'
              : 'What happens next in the story?'}
          </label>
          <textarea
            id={id}
            className="input story-write__input"
            rows={3}
            maxLength={STORY_TEXT_MAX_LENGTH}
            value={text}
            disabled={sending}
            placeholder="Then suddenly…"
            onChange={(e) => setText(e.target.value)}
          />
          <p className="muted small">
            {text.length} / {STORY_TEXT_MAX_LENGTH} · the next player makes a picture of what you write.
          </p>
          <button type="submit" className="btn btn--primary btn--large" disabled={sending || !line}>
            {sending ? 'Sending…' : 'Pass it on →'}
          </button>
        </form>
      </div>
    </div>
  );
}

export function TelephoneWaitingView({ room, chain }: { room: RoomState; chain: TelephoneState }) {
  const order = room.players.filter((p) => !p.hasLeft);
  const who = chain.activePlayerNickname ?? 'Someone';
  const doing = !chain.story
    ? 'is adding to the story…'
    : chain.story.isTextTurn
      ? 'is writing what happens next…'
      : 'is making the next picture…';

  return (
    <div className="phase phase--centered">
      <div className="card card--tape waiting-card">
        <p className="waiting-card__pencil" aria-hidden="true">
          ✏️
        </p>
        <h3>
          {who} {doing}
        </h3>
        <p className="muted">
          Turn {chain.turnNumber} of {chain.totalTurns}. No peeking: you will see the whole{' '}
          {chain.story ? 'story' : 'chain'} at the end.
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

/** The chain step by step. In Story Mode, written parts are shown as pages of text. */
export function ChainStrip({ links, story = false }: { links: ChainLink[]; story?: boolean }) {
  return (
    <ol className="chain">
      {links.map((link) => {
        const isText = link.text !== null && link.text !== undefined;
        return (
          <li
            key={`${link.turnNumber}-${link.playerId}`}
            className={`chain__link card ${isText ? 'chain__link--text' : ''}`}
          >
            <p className="chain__caption">
              <span className="badge">{story ? `Page ${link.turnNumber}` : `Turn ${link.turnNumber}`}</span>{' '}
              {link.nickname}
            </p>
            {isText ? (
              <p className="chain__text">{link.skipped ? '…' : `“${link.text}”`}</p>
            ) : (
              <CompositionView composition={link.composition} />
            )}
            {link.skipped && (
              <p className="muted small">
                <span aria-hidden="true">⌛</span> {link.nickname} ran out of time,{' '}
                {story
                  ? isText
                    ? 'so nothing was written here.'
                    : 'so this page is blank.'
                  : 'so the picture was passed on unchanged.'}
              </p>
            )}
          </li>
        );
      })}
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
      <ChainStrip links={chain.revealedLinks} story={room.matchMode === 'story'} />
      {isHost && (
        <button type="button" className="btn btn--primary btn--large" onClick={() => void actions.advance()}>
          {allShown ? 'Finish' : 'Reveal next →'}
        </button>
      )}
    </div>
  );
}

import { useEffect, useId, useRef, useState } from 'react';
import { Countdown } from '../components/Countdown';
import { useCountdown } from '../hooks/useCountdown';
import type { GameActions } from '../hooks/useGameSession';
import { MODE_INFO } from '../lib/presets';
import { SETTINGS_LIMITS, type GameMode, type PromptWriting, type RoomState } from '../lib/types';

/** What the prompt a player writes will be used for, per mode. */
const PROMPT_USE: Partial<Record<GameMode, { cue: string; example: string }>> = {
  competitive: { cue: 'Everyone will make a picture of it.', example: 'A frog at the opera' },
  stickerFashion: { cue: 'A theme to dress the character up for.', example: 'Prom night on the moon' },
  posterBattle: {
    cue: 'A theme for a movie poster, game cover or ad.',
    example: 'A horror movie about socks',
  },
  secretPrompt: { cue: 'Someone gets it as their secret prompt.', example: 'A haunted bakery' },
  exquisiteStickers: { cue: 'A creature to build, head to legs.', example: 'A dragon who loves tea' },
  telephone: { cue: 'It may start the picture that goes round the table.', example: 'A pirate on holiday' },
  missingPiece: { cue: 'It may start the picture that goes round the table.', example: 'A busy farm' },
  story: { cue: 'It may be how the story begins.', example: 'A penguin opens a bakery' },
};

interface PromptWritingViewProps {
  room: RoomState;
  writing: PromptWriting;
  actions: Pick<GameActions, 'submitWrittenPrompt' | 'advance'>;
}

/** Before the first round: everyone writes a prompt (in Versus, two sides of a duel). */
export function PromptWritingView({ room, writing, actions }: PromptWritingViewProps) {
  const mode = room.matchMode ?? room.settings.mode;
  const use = PROMPT_USE[mode] ?? PROMPT_USE.competitive!;
  const isHost = room.youId === room.hostId;
  const waiting = writing.writers - writing.written;

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">{MODE_INFO[mode].name} · everyone writes one</p>
          <p className="prompt-banner__prompt">
            {writing.sides ? 'Write two sides for a duel' : 'Write a prompt for the game'}
          </p>
        </div>
        <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} label="Time left to write" />
      </div>

      <div className="card prompt-write">
        {writing.yourPrompt ? (
          <div aria-live="polite">
            <p className="prompt-write__done">
              <span aria-hidden="true">✅</span> “{writing.yourPrompt}”
            </p>
            <p className="muted">
              {waiting > 0
                ? `Waiting for ${waiting} more player${waiting === 1 ? '' : 's'} (${writing.written} of ${writing.writers} done).`
                : 'Everyone is done. Here we go!'}
            </p>
          </div>
        ) : writing.sides ? (
          <SidesForm room={room} onSend={actions.submitWrittenPrompt} />
        ) : (
          <PromptForm room={room} cue={use.cue} example={use.example} onSend={actions.submitWrittenPrompt} />
        )}
        <p className="muted small">
          Prompts are mixed up, so nobody knows who wrote which one. When time runs out, the game starts with
          the prompts that are ready.
        </p>
      </div>

      {isHost && waiting > 0 && (
        <div className="submit-bar">
          <button type="button" className="btn btn--ghost" onClick={() => void actions.advance()}>
            Start without waiting
          </button>
        </div>
      )}
    </div>
  );
}

const tidy = (text: string) => text.replace(/\s+/g, ' ').trim();

/** Sends what is written just before the time runs out, like an unfinished picture. */
function useSendBeforeTimeUp(room: RoomState, ready: boolean, send: () => void) {
  const left = useCountdown(room.phaseEndsAt, room.serverNow);
  const sent = useRef(false);
  useEffect(() => {
    if (left > 0 && left <= 2 && !sent.current && ready) {
      sent.current = true;
      send();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only react to the clock
  }, [left]);
}

interface FormProps {
  room: RoomState;
  onSend: (prompt: string) => Promise<boolean>;
}

function PromptForm({ room, cue, example, onSend }: FormProps & { cue: string; example: string }) {
  const id = useId();
  const [text, setText] = useState('');
  const [sending, setSending] = useState(false);
  const prompt = tidy(text);

  const send = async () => {
    if (sending || !prompt) return;
    setSending(true);
    if (!(await onSend(prompt))) setSending(false);
  };
  useSendBeforeTimeUp(room, prompt !== '', () => void send());

  return (
    <form
      className="prompt-write"
      onSubmit={(e) => {
        e.preventDefault();
        void send();
      }}
    >
      <label htmlFor={id} className="field-label">
        Your prompt <span className="muted small">· {cue}</span>
      </label>
      <input
        id={id}
        className="input"
        maxLength={SETTINGS_LIMITS.customPrompts.maxLength}
        value={text}
        disabled={sending}
        placeholder={example}
        autoComplete="off"
        onChange={(e) => setText(e.target.value)}
      />
      <button type="submit" className="btn btn--primary btn--large" disabled={sending || !prompt}>
        {sending ? 'Sending…' : 'Send my prompt'}
      </button>
    </form>
  );
}

function SidesForm({ room, onSend }: FormProps) {
  const id = useId();
  const [left, setLeft] = useState('');
  const [right, setRight] = useState('');
  const [sending, setSending] = useState(false);
  const sides = [tidy(left), tidy(right)];
  const ready = sides.every(Boolean);
  // Both sides and the " vs " between them must fit in one prompt.
  const sideLength = Math.floor((SETTINGS_LIMITS.customPrompts.maxLength - 4) / 2);

  const send = async () => {
    if (sending || !ready) return;
    setSending(true);
    if (!(await onSend(`${sides[0]} vs ${sides[1]}`))) setSending(false);
  };
  useSendBeforeTimeUp(room, ready, () => void send());

  return (
    <form
      className="prompt-write"
      onSubmit={(e) => {
        e.preventDefault();
        void send();
      }}
    >
      <p className="muted">Two players will duel, one on each side. The others pick the winner.</p>
      <div className="prompt-write__sides">
        <div>
          <label htmlFor={`${id}-left`} className="field-label">
            One side
          </label>
          <input
            id={`${id}-left`}
            className="input"
            maxLength={sideLength}
            value={left}
            disabled={sending}
            placeholder="Pizza"
            autoComplete="off"
            onChange={(e) => setLeft(e.target.value)}
          />
        </div>
        <span className="prompt-write__vs" aria-hidden="true">
          vs
        </span>
        <div>
          <label htmlFor={`${id}-right`} className="field-label">
            The other side
          </label>
          <input
            id={`${id}-right`}
            className="input"
            maxLength={sideLength}
            value={right}
            disabled={sending}
            placeholder="Tacos"
            autoComplete="off"
            onChange={(e) => setRight(e.target.value)}
          />
        </div>
      </div>
      <button type="submit" className="btn btn--primary btn--large" disabled={sending || !ready}>
        {sending ? 'Sending…' : 'Send my duel'}
      </button>
    </form>
  );
}

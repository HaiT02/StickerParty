import { useEffect, useMemo, useRef, useState } from 'react';
import { playSound } from '../lib/sound';
import { clockOffset } from '../lib/time';

/** How long "Go!" stays up after the countdown, while play has already begun. */
export const GO_MS = 700;
/** The server counts down three seconds before play starts. */
export const COUNTDOWN_BEATS = 3;

export interface StartCountdownState {
  /** 3, 2, 1, then 0 for "Go!". */
  beat: number;
  /** True while the overlay should be shown. */
  visible: boolean;
}

/** Where the "3, 2, 1" is, from the server's `playStartsAt` and its clock. */
export function startCountdownAt(
  playStartsAt: string | null,
  offsetMs: number,
  localNow: number,
): StartCountdownState {
  if (!playStartsAt) return { beat: 0, visible: false };
  const remaining = Date.parse(playStartsAt) - (localNow + offsetMs);
  // Capped, because the clock the hook holds can be a moment old when a match starts.
  const beat = remaining > 0 ? Math.min(COUNTDOWN_BEATS, Math.ceil(remaining / 1000)) : 0;
  return { beat, visible: remaining > -GO_MS };
}

/** The match-start countdown, with a wooden "tock" on every number and a snip on "Go!". */
export function useStartCountdown(
  playStartsAt: string | null | undefined,
  serverNow: string,
): StartCountdownState {
  const offset = useMemo(() => clockOffset(serverNow), [serverNow]);
  const [now, setNow] = useState(() => Date.now());
  const state = startCountdownAt(playStartsAt ?? null, offset, now);
  const lastBeat = useRef<number | null>(null);

  // A quick clock only while the countdown runs.
  useEffect(() => {
    if (!state.visible) return;
    const timer = window.setInterval(() => setNow(Date.now()), 50);
    return () => window.clearInterval(timer);
  }, [state.visible]);

  useEffect(() => {
    if (!state.visible) {
      lastBeat.current = null;
      return;
    }
    if (lastBeat.current === state.beat) return;
    lastBeat.current = state.beat;
    playSound(state.beat === 0 ? 'go' : 'count');
  }, [state.beat, state.visible]);

  return state;
}

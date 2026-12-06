import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { clockOffset, secondsLeft } from '../lib/time';

/**
 * When play starts after the match-start countdown (server time), or null. Until then a timer
 * stays at its full length instead of counting the countdown's seconds too.
 */
export const PlayStartsAtContext = createContext<string | null>(null);

/**
 * Seconds left until a server deadline. The server's clock is the reference, so every
 * player sees the same countdown even if their computer clock is off.
 */
export function useCountdown(endsAt: string | null, serverNow: string): number {
  const offset = useMemo(() => clockOffset(serverNow), [serverNow]);
  const [now, setNow] = useState(() => Date.now());

  // The clock keeps ticking while the hook is mounted, so `now` is never more than 250 ms old
  // when a new deadline arrives. The result is derived during render instead of stored in state.
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 250);
    return () => window.clearInterval(timer);
  }, []);

  const playStartsAt = useContext(PlayStartsAtContext);
  const left = secondsLeft(endsAt, offset, now);
  return playStartsAt ? Math.min(left, secondsLeft(endsAt, 0, Date.parse(playStartsAt))) : left;
}

import { useEffect, useMemo, useState } from 'react';
import { clockOffset, secondsLeft } from '../lib/time';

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

  return secondsLeft(endsAt, offset, now);
}

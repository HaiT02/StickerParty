import { useEffect } from 'react';
import { useCountdown } from '../hooks/useCountdown';
import { playSound } from '../lib/sound';
import { formatSeconds } from '../lib/time';

interface CountdownProps {
  endsAt: string | null;
  serverNow: string;
  label?: string;
  /** Show the "Hurry!" state near the end. Off for screens that just wait, such as results. */
  urgent?: boolean;
}

const HURRY_SECONDS = 10;
const TICK_SECONDS = 5;

export function Countdown({ endsAt, serverNow, label = 'Time left', urgent = true }: CountdownProps) {
  const left = useCountdown(endsAt, serverNow);
  const ticking = urgent && endsAt !== null && left > 0 && left <= TICK_SECONDS;

  // A soft tick for each of the last few seconds.
  useEffect(() => {
    if (ticking) playSound('tick');
  }, [ticking, left]);

  if (!endsAt) return null;
  const hurry = urgent && left <= HURRY_SECONDS;

  return (
    <div
      className={`countdown ${hurry ? 'countdown--hurry' : ''}`}
      role="timer"
      aria-label={`${label}: ${left} seconds`}
    >
      <span aria-hidden="true">⏱️</span>
      <span className="countdown__value">{formatSeconds(left)}</span>
      {hurry && left > 0 && <span className="countdown__hurry">Hurry!</span>}
      {/* Announced once when the hurry phase starts, not every second. */}
      <span className="visually-hidden" aria-live="assertive">
        {hurry && left > 0 ? `${HURRY_SECONDS} seconds left` : ''}
      </span>
    </div>
  );
}

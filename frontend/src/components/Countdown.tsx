import { useCountdown } from '../hooks/useCountdown';
import { formatSeconds } from '../lib/time';

interface CountdownProps {
  endsAt: string | null;
  serverNow: string;
  label?: string;
  /** Show the "Hurry!" state near the end. Off for screens that just wait, such as results. */
  urgent?: boolean;
}

const HURRY_SECONDS = 10;

export function Countdown({ endsAt, serverNow, label = 'Time left', urgent = true }: CountdownProps) {
  const left = useCountdown(endsAt, serverNow);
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

/** Difference between the server clock and this browser's clock, in milliseconds. */
export function clockOffset(serverNow: string, localNow: number = Date.now()): number {
  return Date.parse(serverNow) - localNow;
}

/** Whole seconds left until `endsAt` (server time), never negative. */
export function secondsLeft(endsAt: string | null, offsetMs: number, localNow: number = Date.now()): number {
  if (!endsAt) return 0;
  const remaining = Date.parse(endsAt) - (localNow + offsetMs);
  return Math.max(0, Math.ceil(remaining / 1000));
}

export function formatSeconds(totalSeconds: number): string {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}:${seconds.toString().padStart(2, '0')}`;
}

/** "5 h 12 min" or "12 min" until the next prompt. */
export function timeUntil(seconds: number): string {
  const minutes = Math.max(1, Math.ceil(seconds / 60));
  const hours = Math.floor(minutes / 60);
  return hours > 0 ? `${hours} h ${minutes % 60} min` : `${minutes} min`;
}

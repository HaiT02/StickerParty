import { describe, expect, it } from 'vitest';
import { GO_MS, startCountdownAt } from './useStartCountdown';

const start = Date.parse('2026-01-01T12:00:03Z');

describe('startCountdownAt', () => {
  it('counts 3, 2, 1, shows Go! for a moment, then goes away', () => {
    const at = (msBeforeStart: number, offset = 0) =>
      startCountdownAt('2026-01-01T12:00:03Z', offset, start - msBeforeStart);

    expect(at(3000)).toEqual({ beat: 3, visible: true });
    expect(at(2100)).toEqual({ beat: 3, visible: true });
    expect(at(1500)).toEqual({ beat: 2, visible: true });
    expect(at(400)).toEqual({ beat: 1, visible: true });
    expect(at(-100)).toEqual({ beat: 0, visible: true });
    expect(at(-GO_MS - 1).visible).toBe(false);
  });

  it('never shows more than 3, even with a clock read before the match started', () => {
    // The hook's clock was last read 9 seconds before the countdown began.
    expect(startCountdownAt('2026-01-01T12:00:03Z', 0, start - 12000)).toEqual({ beat: 3, visible: true });
  });

  it('follows the server clock, not the browser clock', () => {
    // This browser is 5 seconds behind the server, so play started 2 seconds ago.
    expect(startCountdownAt('2026-01-01T12:00:03Z', 5000, start - 3000).visible).toBe(false);
    expect(startCountdownAt(null, 0, start).visible).toBe(false);
  });
});

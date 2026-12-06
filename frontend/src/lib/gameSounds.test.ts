import { describe, expect, it } from 'vitest';
import { soundForChange, type SoundSnapshot } from './gameSounds';

const lobby = (presentPlayers: number): SoundSnapshot => ({
  phaseKey: 'lobby-0-0',
  phase: 'lobby',
  isYourTurn: false,
  presentPlayers,
  countingDown: false,
});

const phase = (key: string, p: SoundSnapshot['phase'], isYourTurn = false): SoundSnapshot => ({
  phaseKey: key,
  phase: p,
  isYourTurn,
  presentPlayers: 3,
  countingDown: false,
});

describe('soundForChange', () => {
  it('plays join and leave sounds in the lobby', () => {
    expect(soundForChange(lobby(2), lobby(3))).toBe('join');
    expect(soundForChange(lobby(3), lobby(2))).toBe('leave');
    expect(soundForChange(lobby(3), lobby(3))).toBeNull();
  });

  it('plays a sound for each new phase', () => {
    expect(soundForChange(lobby(3), phase('creating-1-0', 'creating'))).toBe('start');
    expect(soundForChange(phase('creating-1-0', 'creating'), phase('voting-1-0', 'voting'))).toBe('bell');
    expect(soundForChange(phase('voting-1-0', 'voting'), phase('roundResults-1-0', 'roundResults'))).toBe(
      'reveal',
    );
    expect(
      soundForChange(phase('roundResults-3-0', 'roundResults'), phase('matchOver-3-0', 'matchOver')),
    ).toBe('win');
  });

  it('leaves the start of a match to the countdown, which makes its own sounds', () => {
    const starting = { ...phase('creating-1-0', 'creating'), countingDown: true };
    expect(soundForChange(lobby(3), starting)).toBeNull();
  });

  it('only calls the player in Sticker Telephone when it is their turn', () => {
    const turn1 = phase('creating-0-1', 'creating');
    expect(soundForChange(turn1, phase('creating-0-2', 'creating', true))).toBe('turn');
    expect(soundForChange(turn1, phase('creating-0-2', 'creating'))).toBeNull();
  });

  it('stays quiet when players leave during a game', () => {
    const before = phase('creating-1-0', 'creating');
    expect(soundForChange(before, { ...before, presentPlayers: 2 })).toBeNull();
  });
});

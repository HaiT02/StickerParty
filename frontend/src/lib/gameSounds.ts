import type { SoundName } from './sound';
import type { RoomState } from './types';

/** The parts of the room state that decide which sound to play. */
export interface SoundSnapshot {
  phaseKey: string;
  phase: RoomState['phase'];
  isYourTurn: boolean;
  presentPlayers: number;
  /** The "3, 2, 1" is running; it makes its own sounds. */
  countingDown: boolean;
}

export function soundSnapshot(room: RoomState): SoundSnapshot {
  return {
    phaseKey: `${room.phase}-${room.competitive?.roundNumber ?? 0}-${room.telephone?.turnNumber ?? 0}`,
    phase: room.phase,
    isYourTurn: room.telephone?.isYourTurn ?? false,
    presentPlayers: room.players.filter((p) => !p.hasLeft).length,
    countingDown: room.playStartsAt != null && Date.parse(room.playStartsAt) > Date.parse(room.serverNow),
  };
}

/** Which sound, if any, a change in the room should make. */
export function soundForChange(previous: SoundSnapshot, next: SoundSnapshot): SoundName | null {
  if (previous.phaseKey !== next.phaseKey) {
    // A match starting: the countdown taps "3, 2, 1" and snips "Go!" itself.
    if (next.countingDown) return null;
    switch (next.phase) {
      case 'creating':
        if (next.isYourTurn) return 'turn';
        return previous.phase === 'creating' ? null : 'start';
      case 'voting':
        return 'bell';
      case 'roundResults':
      case 'chainReveal':
        return 'reveal';
      case 'matchOver':
        return 'win';
      case 'lobby':
        return null;
    }
  }
  if (next.phase === 'lobby') {
    if (next.presentPlayers > previous.presentPlayers) return 'join';
    if (next.presentPlayers < previous.presentPlayers) return 'leave';
  }
  return null;
}

import { useEffect, useRef, useSyncExternalStore } from 'react';
import { soundForChange, soundSnapshot, type SoundSnapshot } from '../lib/gameSounds';
import { isSoundEnabled, playSound, subscribeSound } from '../lib/sound';
import type { RoomState } from '../lib/types';

/** Whether sound effects are on. Updates every component when the toggle changes. */
export function useSoundEnabled(): boolean {
  return useSyncExternalStore(subscribeSound, isSoundEnabled, () => true);
}

/** Plays a sound when the round starts, players join, the votes are revealed and so on. */
export function useGameSounds(room: RoomState): void {
  const previous = useRef<SoundSnapshot | null>(null);
  const { phaseKey, phase, isYourTurn, presentPlayers, countingDown } = soundSnapshot(room);

  useEffect(() => {
    const next: SoundSnapshot = { phaseKey, phase, isYourTurn, presentPlayers, countingDown };
    // No sound for the state the player arrives in, only for what changes afterwards.
    if (previous.current) {
      const sound = soundForChange(previous.current, next);
      if (sound) playSound(sound);
    }
    previous.current = next;
  }, [phaseKey, phase, isYourTurn, presentPlayers, countingDown]);
}

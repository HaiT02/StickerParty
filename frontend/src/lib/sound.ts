// Small sound effects made with the Web Audio API. Every sound is synthesised from a few
// oscillator notes, so there are no audio files to download or license.

export type SoundName =
  'pop' | 'remove' | 'join' | 'leave' | 'start' | 'turn' | 'bell' | 'tick' | 'select' | 'reveal' | 'win';

const STORAGE_KEY = 'stickerParty.sound';
const MASTER_VOLUME = 0.22;

interface Note {
  /** Frequency in Hz at the start of the note. */
  freq: number;
  /** Slide to this frequency by the end of the note. */
  to?: number;
  /** Seconds after the sound starts. */
  at: number;
  duration: number;
  type?: OscillatorType;
  volume?: number;
}

// Note frequencies (equal temperament) used by the jingles below.
const C5 = 523.25;
const E5 = 659.25;
const G5 = 783.99;
const A5 = 880;
const C6 = 1046.5;
const G4 = 392;
const C4 = 261.63;

export const SOUNDS: Record<SoundName, Note[]> = {
  pop: [{ freq: 320, to: 960, at: 0, duration: 0.09, type: 'sine', volume: 0.9 }],
  remove: [{ freq: 700, to: 180, at: 0, duration: 0.12, type: 'sine', volume: 0.7 }],
  join: [
    { freq: C5, at: 0, duration: 0.1, type: 'triangle' },
    { freq: G5, at: 0.09, duration: 0.16, type: 'triangle' },
  ],
  leave: [
    { freq: G4, at: 0, duration: 0.1, type: 'triangle' },
    { freq: C4, at: 0.09, duration: 0.18, type: 'triangle' },
  ],
  start: [
    { freq: C5, at: 0, duration: 0.1, type: 'triangle' },
    { freq: E5, at: 0.08, duration: 0.1, type: 'triangle' },
    { freq: G5, at: 0.16, duration: 0.1, type: 'triangle' },
    { freq: C6, at: 0.24, duration: 0.3, type: 'triangle' },
  ],
  turn: [
    { freq: A5, at: 0, duration: 0.14, type: 'sine' },
    { freq: A5, at: 0.18, duration: 0.22, type: 'sine' },
  ],
  bell: [
    { freq: A5, at: 0, duration: 0.5, type: 'sine', volume: 0.8 },
    { freq: A5 * 2, at: 0, duration: 0.3, type: 'sine', volume: 0.25 },
  ],
  tick: [{ freq: 1200, at: 0, duration: 0.035, type: 'square', volume: 0.25 }],
  select: [
    { freq: E5, at: 0, duration: 0.08, type: 'sine' },
    { freq: A5, at: 0.06, duration: 0.14, type: 'sine' },
  ],
  reveal: [
    { freq: 300, to: 1200, at: 0, duration: 0.35, type: 'sine', volume: 0.6 },
    { freq: C6, at: 0.32, duration: 0.25, type: 'triangle', volume: 0.7 },
  ],
  win: [
    { freq: C5, at: 0, duration: 0.12, type: 'triangle' },
    { freq: E5, at: 0.12, duration: 0.12, type: 'triangle' },
    { freq: G5, at: 0.24, duration: 0.12, type: 'triangle' },
    { freq: C6, at: 0.36, duration: 0.55, type: 'triangle' },
    { freq: E5, at: 0.36, duration: 0.55, type: 'sine', volume: 0.5 },
  ],
};

// --- On/off preference -----------------------------------------------------------------

const listeners = new Set<() => void>();

function readEnabled(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) !== 'off';
  } catch {
    return true;
  }
}

let enabled = readEnabled();

export function isSoundEnabled(): boolean {
  return enabled;
}

export function setSoundEnabled(value: boolean): void {
  enabled = value;
  try {
    localStorage.setItem(STORAGE_KEY, value ? 'on' : 'off');
  } catch {
    // Private mode or storage full: the choice still holds for this page.
  }
  listeners.forEach((listener) => listener());
}

/** For `useSyncExternalStore`. */
export function subscribeSound(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

// --- Playback ----------------------------------------------------------------------------

let context: AudioContext | null = null;

function audioContext(): AudioContext | null {
  if (context) return context;
  const Ctor = typeof window === 'undefined' ? undefined : window.AudioContext;
  if (!Ctor) return null;
  context = new Ctor();
  return context;
}

/**
 * Browsers only allow audio after the user has interacted with the page. Resuming the
 * context on the first click or key press means later sounds from the server (a player
 * joining, a round starting) can play.
 */
export function unlockAudioOnFirstGesture(): void {
  if (typeof window === 'undefined') return;
  const unlock = () => {
    window.removeEventListener('pointerdown', unlock);
    window.removeEventListener('keydown', unlock);
    if (enabled) void audioContext()?.resume();
  };
  window.addEventListener('pointerdown', unlock);
  window.addEventListener('keydown', unlock);
}

export function playSound(name: SoundName): void {
  if (!enabled) return;
  const ctx = audioContext();
  if (!ctx) return;
  if (ctx.state === 'suspended') void ctx.resume();

  const start = ctx.currentTime + 0.01;
  const master = ctx.createGain();
  master.gain.value = MASTER_VOLUME;
  master.connect(ctx.destination);

  let end = start;
  for (const note of SOUNDS[name]) {
    const t0 = start + note.at;
    const t1 = t0 + note.duration;
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = note.type ?? 'sine';
    osc.frequency.setValueAtTime(note.freq, t0);
    if (note.to) osc.frequency.exponentialRampToValueAtTime(note.to, t1);
    // Short attack and an exponential fade so notes do not click.
    gain.gain.setValueAtTime(0.0001, t0);
    gain.gain.exponentialRampToValueAtTime(note.volume ?? 1, t0 + 0.01);
    gain.gain.exponentialRampToValueAtTime(0.0001, t1);
    osc.connect(gain).connect(master);
    osc.start(t0);
    osc.stop(t1 + 0.02);
    end = Math.max(end, t1);
  }
  window.setTimeout(() => master.disconnect(), (end - ctx.currentTime + 0.2) * 1000);
}

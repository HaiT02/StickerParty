// Sound effects with a craft-table feel, made with the Web Audio API: paper rustles, scissor snips,
// pencil taps and sticker slaps are filtered noise, and the little tunes are wooden marimba notes.
// Everything is synthesised, so there are no audio files to download or license.

export type SoundName =
  | 'pop'
  | 'remove'
  | 'join'
  | 'leave'
  | 'start'
  | 'turn'
  | 'bell'
  | 'tick'
  | 'select'
  | 'reveal'
  | 'win'
  | 'count'
  | 'go'
  | 'scribble'
  | 'erase';

const STORAGE_KEY = 'stickerParty.sound';
const MASTER_VOLUME = 0.22;

/** A tone, such as a marimba note or the knock of a wooden tap. */
export interface Tone {
  kind: 'tone';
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

/** Filtered noise: paper, scissors, pencil and sticker sounds. */
export interface Noise {
  kind: 'noise';
  at: number;
  duration: number;
  filter: BiquadFilterType;
  /** Filter frequency in Hz at the start; `to` sweeps it, which makes a page turn or a peel. */
  freq: number;
  to?: number;
  q?: number;
  volume?: number;
  /** Seconds to reach full volume; longer for a swish, almost none for a snip. */
  attack?: number;
}

export type Layer = Tone | Noise;

// Note frequencies (equal temperament) for the marimba tunes.
const G4 = 392;
const C5 = 523.25;
const D5 = 587.33;
const E5 = 659.25;
const G5 = 783.99;
const A5 = 880;
const C6 = 1046.5;
const C4 = 261.63;
const E4 = 329.63;

/** A wooden marimba note: a soft body and a short, bright overtone. */
function marimba(freq: number, at: number, duration = 0.35, volume = 0.8): Layer[] {
  return [
    { kind: 'tone', freq, at, duration, type: 'sine', volume },
    { kind: 'tone', freq: freq * 4, at, duration: duration * 0.25, type: 'sine', volume: volume * 0.18 },
  ];
}

/** A pencil or wooden block tapped on the table. */
function tap(at: number, pitch = 900, volume = 0.7): Layer[] {
  return [
    { kind: 'tone', freq: pitch, to: pitch * 0.7, at, duration: 0.06, type: 'sine', volume },
    {
      kind: 'noise',
      at,
      duration: 0.025,
      filter: 'bandpass',
      freq: 3200,
      q: 1.2,
      volume: volume * 0.6,
      attack: 0.001,
    },
  ];
}

/** One snip of a pair of scissors: a sharp click and a little metal ring. */
function snip(at: number, volume = 0.8): Layer[] {
  return [
    { kind: 'noise', at, duration: 0.05, filter: 'highpass', freq: 3500, volume, attack: 0.001 },
    {
      kind: 'tone',
      freq: 2600,
      to: 2300,
      at: at + 0.005,
      duration: 0.08,
      type: 'triangle',
      volume: volume * 0.12,
    },
  ];
}

/** A page of the sketchbook being turned. */
function pageTurn(at: number, volume = 0.7): Layer[] {
  return [
    {
      kind: 'noise',
      at,
      duration: 0.32,
      filter: 'bandpass',
      freq: 5000,
      to: 900,
      q: 0.8,
      volume,
      attack: 0.08,
    },
    {
      kind: 'noise',
      at: at + 0.24,
      duration: 0.07,
      filter: 'lowpass',
      freq: 1400,
      volume: volume * 0.7,
      attack: 0.002,
    },
  ];
}

/** Paper scraps or confetti landing: many tiny crackles at fixed, irregular moments. */
function crackle(at: number, duration: number, volume = 0.35): Layer[] {
  const offsets = [0, 0.07, 0.11, 0.19, 0.23, 0.31, 0.38, 0.42, 0.51, 0.57, 0.66, 0.71, 0.8, 0.88, 0.93];
  return offsets
    .filter((offset) => offset < duration)
    .map((offset, i) => ({
      kind: 'noise' as const,
      at: at + offset,
      duration: 0.03,
      filter: 'bandpass' as BiquadFilterType,
      freq: 2500 + (i % 4) * 900,
      q: 2,
      volume: volume * (1 - offset / (duration * 1.4)),
      attack: 0.001,
    }));
}

export const SOUNDS: Record<SoundName, Layer[]> = {
  // A sticker slapped onto the page: a papery smack with a soft thump.
  pop: [
    {
      kind: 'noise',
      at: 0,
      duration: 0.06,
      filter: 'bandpass',
      freq: 2200,
      q: 0.9,
      volume: 0.9,
      attack: 0.002,
    },
    { kind: 'tone', freq: 190, to: 110, at: 0, duration: 0.08, type: 'sine', volume: 0.6 },
  ],
  // A sticker peeled off again.
  remove: [
    {
      kind: 'noise',
      at: 0,
      duration: 0.2,
      filter: 'bandpass',
      freq: 700,
      to: 4200,
      q: 3,
      volume: 0.6,
      attack: 0.03,
    },
  ],
  join: [...tap(0, 1100, 0.5), ...marimba(C5, 0.06, 0.25), ...marimba(G5, 0.16, 0.35)],
  leave: [...tap(0, 700, 0.5), ...marimba(G4, 0.06, 0.25), ...marimba(C4, 0.16, 0.4)],
  // A new round: the sketchbook opens on a fresh page.
  start: [
    ...pageTurn(0),
    ...marimba(C5, 0.3),
    ...marimba(E5, 0.4),
    ...marimba(G5, 0.5),
    ...marimba(C6, 0.6, 0.5),
  ],
  turn: [...pageTurn(0, 0.6), ...marimba(A5, 0.3, 0.2), ...marimba(A5, 0.48, 0.35)],
  // Time to vote: snip, snip.
  bell: [...snip(0), ...snip(0.16), ...marimba(E5, 0.3, 0.45, 0.6)],
  // The last seconds of a timer: a pencil tapping the table.
  tick: tap(0, 1400, 0.35),
  // Picking a favourite: a crayon tick mark.
  select: [
    {
      kind: 'noise',
      at: 0,
      duration: 0.07,
      filter: 'bandpass',
      freq: 1800,
      q: 1.5,
      volume: 0.6,
      attack: 0.01,
    },
    {
      kind: 'noise',
      at: 0.08,
      duration: 0.11,
      filter: 'bandpass',
      freq: 2400,
      q: 1.5,
      volume: 0.6,
      attack: 0.01,
    },
    ...marimba(A5, 0.06, 0.2, 0.5),
  ],
  // Unfolding the results: a paper rustle, then a rising tune.
  reveal: [
    {
      kind: 'noise',
      at: 0,
      duration: 0.45,
      filter: 'bandpass',
      freq: 1200,
      to: 4800,
      q: 0.7,
      volume: 0.5,
      attack: 0.1,
    },
    ...crackle(0.05, 0.4, 0.25),
    ...marimba(E5, 0.35, 0.25),
    ...marimba(A5, 0.45, 0.25),
    ...marimba(C6, 0.55, 0.5),
  ],
  // Winning: a marimba fanfare and paper confetti.
  win: [
    ...marimba(C5, 0, 0.2),
    ...marimba(E5, 0.12, 0.2),
    ...marimba(G5, 0.24, 0.2),
    ...marimba(C6, 0.36, 0.7),
    ...marimba(E4, 0.36, 0.7, 0.5),
    ...crackle(0.4, 0.95),
  ],
  // "3, 2, 1": a wooden block.
  count: tap(0, 620, 0.8),
  // "Go!": a snip and a bright chord.
  go: [
    ...snip(0),
    ...marimba(C5, 0.05, 0.5),
    ...marimba(E5, 0.05, 0.5, 0.6),
    ...marimba(G5, 0.05, 0.6, 0.6),
    ...marimba(D5 * 2, 0.12, 0.4, 0.3),
  ],
  // A pen line finished: a quick pencil scratch.
  scribble: [
    {
      kind: 'noise',
      at: 0,
      duration: 0.09,
      filter: 'bandpass',
      freq: 3800,
      to: 2600,
      q: 2.5,
      volume: 0.35,
      attack: 0.01,
    },
  ],
  // Rubbing out: a softer, lower rub.
  erase: [
    {
      kind: 'noise',
      at: 0,
      duration: 0.14,
      filter: 'bandpass',
      freq: 900,
      to: 1300,
      q: 1.2,
      volume: 0.45,
      attack: 0.03,
    },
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

let noiseBuffer: AudioBuffer | null = null;

/** One second of white noise, made once and reused by every noise layer. */
function whiteNoise(ctx: AudioContext): AudioBuffer {
  if (noiseBuffer && noiseBuffer.sampleRate === ctx.sampleRate) return noiseBuffer;
  const buffer = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
  const data = buffer.getChannelData(0);
  for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
  noiseBuffer = buffer;
  return buffer;
}

/** A short attack and an exponential fade, so nothing clicks. */
function envelope(gain: GainNode, t0: number, t1: number, volume: number, attack: number) {
  gain.gain.setValueAtTime(0.0001, t0);
  gain.gain.exponentialRampToValueAtTime(Math.max(0.0002, volume), t0 + Math.min(attack, (t1 - t0) / 2));
  gain.gain.exponentialRampToValueAtTime(0.0001, t1);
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
  for (const layer of SOUNDS[name]) {
    const t0 = start + layer.at;
    const t1 = t0 + layer.duration;
    const gain = ctx.createGain();

    if (layer.kind === 'tone') {
      const osc = ctx.createOscillator();
      osc.type = layer.type ?? 'sine';
      osc.frequency.setValueAtTime(layer.freq, t0);
      if (layer.to) osc.frequency.exponentialRampToValueAtTime(layer.to, t1);
      envelope(gain, t0, t1, layer.volume ?? 1, 0.01);
      osc.connect(gain).connect(master);
      osc.start(t0);
      osc.stop(t1 + 0.02);
    } else {
      const source = ctx.createBufferSource();
      source.buffer = whiteNoise(ctx);
      source.loop = true;
      const filter = ctx.createBiquadFilter();
      filter.type = layer.filter;
      filter.frequency.setValueAtTime(layer.freq, t0);
      if (layer.to) filter.frequency.exponentialRampToValueAtTime(layer.to, t1);
      filter.Q.value = layer.q ?? 1;
      envelope(gain, t0, t1, layer.volume ?? 1, layer.attack ?? 0.005);
      // Start somewhere random in the noise so repeated sounds are not identical.
      source.connect(filter).connect(gain).connect(master);
      source.start(t0, Math.random() * 0.5);
      source.stop(t1 + 0.02);
    }
    end = Math.max(end, t1);
  }
  window.setTimeout(() => master.disconnect(), (end - ctx.currentTime + 0.2) * 1000);
}

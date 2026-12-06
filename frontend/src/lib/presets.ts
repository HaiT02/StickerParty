import type { GameMode, RoomSettings } from './types';

/** How a mode runs; modes with the same flow share their screens. */
export type MatchFlow = 'rounds' | 'chain' | 'sections';

export interface ModeInfo {
  name: string;
  description: string;
  icon: string;
  flow: MatchFlow;
}

/** The underlying game modes, as the server knows them. */
export const MODE_INFO: Record<GameMode, ModeInfo> = {
  competitive: {
    name: 'Competitive',
    description: 'Same prompt for everyone, then vote for the best.',
    icon: 'star',
    flow: 'rounds',
  },
  completeThePicture: {
    name: 'Complete the Picture',
    description: 'Everyone finishes the same half-made scene, then you vote.',
    icon: 'rainbow',
    flow: 'rounds',
  },
  stickerFashion: {
    name: 'Sticker Fashion',
    description: 'Dress up the same character for a theme, then vote for the best outfit.',
    icon: 'sunglasses',
    flow: 'rounds',
  },
  knockOff: {
    name: 'Knock-Off',
    description: 'Look at a picture for a few seconds, then copy it from memory.',
    icon: 'eyes',
    flow: 'rounds',
  },
  posterBattle: {
    name: 'Poster Battle',
    description: 'Make the movie poster, game cover or ad for a theme, then vote.',
    icon: 'wow',
    flow: 'rounds',
  },
  secretPrompt: {
    name: 'Secret Prompt',
    description: 'Everyone gets a different secret prompt. Guess what the others made.',
    icon: 'ghost',
    flow: 'rounds',
  },
  exquisiteStickers: {
    name: 'Exquisite Stickers',
    description: 'Make the head, body or legs of a creature without seeing the rest.',
    icon: 'alien',
    flow: 'sections',
  },
  telephone: {
    name: 'Sticker Telephone',
    description: 'Take turns adding to one shared picture.',
    icon: 'speech',
    flow: 'chain',
  },
  missingPiece: {
    name: 'Missing Piece',
    description: 'Pass a picture around: each turn, take one thing away and add two.',
    icon: 'omg',
    flow: 'chain',
  },
};

export const flowOf = (mode: GameMode): MatchFlow => MODE_INFO[mode].flow;

/** Scored modes have points, votes (or guesses) and a winner. */
export const isScored = (mode: GameMode) => flowOf(mode) === 'rounds';

/** The settings a game mode card sets. Room size and what players may use stay as the host chose. */
export type PresetSettings = Omit<RoomSettings, 'maxPlayers' | 'allowCustomStickers' | 'allowText'>;

export interface Preset {
  id: string;
  name: string;
  description: string;
  /** Sticker used as the card illustration. */
  icon: string;
  settings: PresetSettings;
}

const base = { maxStickers: 0, stickerPackSize: 0, fasterEachRound: false };

/**
 * The cards on the lobby's Game mode tab: each one is a mode with ready-made settings, which the
 * host can then fine-tune under Custom settings. Max players is chosen separately.
 */
export const PRESETS: Preset[] = [
  {
    id: 'classic',
    name: 'Classic',
    description: 'Same prompt, then vote',
    icon: 'star',
    settings: { ...base, mode: 'competitive', rounds: 3, creationSeconds: 90, votingSeconds: 30 },
  },
  {
    id: 'speed',
    name: 'Speed run',
    description: 'Less time every round',
    icon: 'rocket',
    settings: {
      ...base,
      mode: 'competitive',
      rounds: 5,
      creationSeconds: 45,
      votingSeconds: 15,
      fasterEachRound: true,
    },
  },
  {
    id: 'masterpiece',
    name: 'Masterpiece',
    description: '2 rounds · 4 min to create',
    icon: 'crown',
    settings: { ...base, mode: 'competitive', rounds: 2, creationSeconds: 240, votingSeconds: 45 },
  },
  {
    id: 'limited',
    name: 'Limited Edition',
    description: '10 random stickers, max 5',
    icon: 'fire',
    settings: {
      ...base,
      mode: 'competitive',
      rounds: 3,
      creationSeconds: 60,
      votingSeconds: 20,
      maxStickers: 5,
      stickerPackSize: 10,
    },
  },
  {
    id: 'complete',
    name: 'Complete the Picture',
    description: 'Finish a half-made scene',
    icon: 'rainbow',
    settings: { ...base, mode: 'completeThePicture', rounds: 3, creationSeconds: 90, votingSeconds: 30 },
  },
  {
    id: 'fashion',
    name: 'Sticker Fashion',
    description: 'Dress up a character',
    icon: 'sunglasses',
    settings: { ...base, mode: 'stickerFashion', rounds: 3, creationSeconds: 90, votingSeconds: 30 },
  },
  {
    id: 'knock-off',
    name: 'Knock-Off',
    description: 'Copy a picture from memory',
    icon: 'eyes',
    settings: { ...base, mode: 'knockOff', rounds: 3, creationSeconds: 60, votingSeconds: 20 },
  },
  {
    id: 'poster',
    name: 'Poster Battle',
    description: 'Posters, covers and ads',
    icon: 'wow',
    settings: { ...base, mode: 'posterBattle', rounds: 3, creationSeconds: 120, votingSeconds: 30 },
  },
  {
    id: 'secret',
    name: 'Secret Prompt',
    description: 'Guess the others’ prompts',
    icon: 'ghost',
    settings: { ...base, mode: 'secretPrompt', rounds: 3, creationSeconds: 90, votingSeconds: 45 },
  },
  {
    id: 'exquisite',
    name: 'Exquisite Stickers',
    description: 'Head, body and legs',
    icon: 'alien',
    settings: { ...base, mode: 'exquisiteStickers', rounds: 1, creationSeconds: 60, votingSeconds: 30 },
  },
  {
    id: 'telephone',
    name: 'Sticker Telephone',
    description: 'Pass one picture around',
    icon: 'speech',
    settings: { ...base, mode: 'telephone', rounds: 1, creationSeconds: 60, votingSeconds: 30 },
  },
  {
    id: 'missing-piece',
    name: 'Missing Piece',
    description: 'Take one away, add two',
    icon: 'omg',
    settings: { ...base, mode: 'missingPiece', rounds: 1, creationSeconds: 60, votingSeconds: 30 },
  },
];

/** The game mode card the settings correspond to, or undefined for custom settings. */
export function findPreset(settings: RoomSettings): Preset | undefined {
  const flow = flowOf(settings.mode);
  return PRESETS.find(
    ({ settings: p }) =>
      p.mode === settings.mode &&
      // Exquisite Stickers has no rounds, and only round-based modes vote.
      (flow === 'sections' || p.rounds === settings.rounds) &&
      p.creationSeconds === settings.creationSeconds &&
      (flow !== 'rounds' || p.votingSeconds === settings.votingSeconds) &&
      p.maxStickers === settings.maxStickers &&
      p.stickerPackSize === settings.stickerPackSize &&
      p.fasterEachRound === settings.fasterEachRound,
  );
}

export function applyPreset(settings: RoomSettings, preset: Preset): RoomSettings {
  return {
    ...preset.settings,
    maxPlayers: settings.maxPlayers,
    allowCustomStickers: settings.allowCustomStickers,
    allowText: settings.allowText,
  };
}

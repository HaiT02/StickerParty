import type { GameMode, RoomSettings } from './types';

/** How a mode runs; modes with the same flow share their screens. */
export type MatchFlow = 'rounds' | 'chain' | 'sections' | 'studio';

/**
 * What the host's own prompts are used for in a mode: as prompts, as Versus sides
 * ("Cats vs Dogs"), as ideas nobody has to follow (Solo), or not at all (the mode is built
 * around pictures instead).
 */
export type PromptUse = 'prompts' | 'sides' | 'ideas' | 'none';

export interface ModeInfo {
  name: string;
  description: string;
  icon: string;
  flow: MatchFlow;
  prompts: PromptUse;
  /** Fewest players the mode needs (2 unless it says otherwise). */
  minPlayers?: number;
  /** How a round or turn plays out, step by step (shown when you hover the card). */
  steps: string[];
  /** What players follow: a prompt deck, or the picture they start from. */
  follows: string;
}

/** The underlying game modes, as the server knows them. */
export const MODE_INFO: Record<GameMode, ModeInfo> = {
  competitive: {
    name: 'Competitive',
    description: 'Same prompt for everyone, then vote for the best.',
    icon: 'star',
    flow: 'rounds',
    prompts: 'prompts',
    steps: [
      'Everyone gets the same prompt.',
      'Make a picture with stickers and text before the time runs out.',
      'Vote for the best picture (not your own). Most votes wins the round.',
    ],
    follows: 'General prompts',
  },
  completeThePicture: {
    name: 'Complete the Picture',
    description: 'Everyone finishes the same half-made scene, then you vote.',
    icon: 'rainbow',
    flow: 'rounds',
    prompts: 'none',
    steps: [
      'Everyone gets the same half-made scene.',
      'Finish it with your stickers; the scene itself is locked.',
      'Vote for the best finish.',
    ],
    follows: 'A half-made scene',
  },
  stickerFashion: {
    name: 'Sticker Fashion',
    description: 'Dress up the same character for a theme, then vote for the best outfit.',
    icon: 'sunglasses',
    flow: 'rounds',
    prompts: 'prompts',
    steps: [
      'Everyone gets the same character and a theme.',
      'Dress the character up for the theme.',
      'Vote for the best outfit.',
    ],
    follows: 'Fashion themes',
  },
  knockOff: {
    name: 'Knock-Off',
    description: 'Look at a picture for a few seconds, then copy it from memory.',
    icon: 'eyes',
    flow: 'rounds',
    prompts: 'none',
    steps: [
      'A picture is shown for a few seconds.',
      'Then it is gone: copy it from memory.',
      'Vote for the best copy, next to the original.',
    ],
    follows: 'A picture to copy',
  },
  posterBattle: {
    name: 'Poster Battle',
    description: 'Make the movie poster, game cover or ad for a theme, then vote.',
    icon: 'wow',
    flow: 'rounds',
    prompts: 'prompts',
    steps: [
      'Everyone gets the same theme for a movie poster, game cover or ad.',
      'Make the poster with stickers and text.',
      'Vote for the best poster.',
    ],
    follows: 'Poster themes',
  },
  secretPrompt: {
    name: 'Secret Prompt',
    description: 'Everyone gets a different secret prompt. Guess what the others made.',
    icon: 'ghost',
    flow: 'rounds',
    prompts: 'prompts',
    steps: [
      'Everyone gets a different secret prompt.',
      'Make a picture of yours without giving it away too easily.',
      'Guess which prompt each picture was made for: points to you and to the maker.',
    ],
    follows: 'General prompts, one each',
  },
  exquisiteStickers: {
    name: 'Exquisite Stickers',
    description: 'Make the head, body or legs of a creature without seeing the rest.',
    icon: 'alien',
    flow: 'sections',
    prompts: 'prompts',
    steps: [
      'Each creature is made in three parts: head, body and legs.',
      'You only see a strip of the part above yours.',
      'The finished creatures are revealed at the end.',
    ],
    follows: 'Creature prompts',
  },
  telephone: {
    name: 'Sticker Telephone',
    description: 'Take turns adding to one shared picture.',
    icon: 'speech',
    flow: 'chain',
    prompts: 'prompts',
    steps: [
      'The first player sees the prompt and starts the picture.',
      'Everyone after that only sees the picture so far and adds to it.',
      'The reveal shows how the picture changed along the way.',
    ],
    follows: 'One general prompt to start',
  },
  missingPiece: {
    name: 'Missing Piece',
    description: 'Pass a picture around: each turn, take one thing away and add two.',
    icon: 'omg',
    flow: 'chain',
    prompts: 'prompts',
    steps: [
      'One picture is passed around the table.',
      'On your turn, take one thing away and add two.',
      'The reveal shows how far it drifted.',
    ],
    follows: 'One general prompt to start',
  },
  versus: {
    name: 'Versus',
    description: 'Duel on opposite sides, like Cats vs Dogs. The others pick the winner of each duel.',
    icon: 'lightning',
    flow: 'rounds',
    prompts: 'sides',
    minPlayers: 3,
    steps: [
      'Two players get opposite sides, like Cats vs Dogs.',
      'Each makes a picture for their own side.',
      'The others judge who won each duel. Everyone takes a turn as judge.',
    ],
    follows: 'Versus pairs',
  },
  story: {
    name: 'Story Mode',
    description: 'Tell a story together: one player makes a picture, the next writes what happens next.',
    icon: 'heart',
    flow: 'chain',
    prompts: 'prompts',
    steps: [
      'The first player makes a picture of how the story begins.',
      'The next player only sees that picture and writes what happens next.',
      'Pictures and words take turns. Read the whole story at the end.',
    ],
    follows: 'Story openings',
  },
  solo: {
    name: 'Solo',
    description: 'No timer, no votes: make whatever you want. Friends can watch and help.',
    icon: 'sun',
    flow: 'studio',
    prompts: 'ideas',
    minPlayers: 1,
    steps: [
      'Make anything you like, with no timer. An idea is there if you want one.',
      'Start new pictures or go back to old ones in your gallery.',
      'Watch what the others make, and ask if you may help. The host ends the game.',
    ],
    follows: 'An idea, if you want one',
  },
};

/** Solo: the most pictures one player can start (GameTiming.MaxSoloPicturesPerPlayer). */
export const SOLO_PICTURES_EACH = 12;

export const minPlayersFor = (mode: GameMode) => MODE_INFO[mode].minPlayers ?? 2;

export const flowOf = (mode: GameMode): MatchFlow => MODE_INFO[mode].flow;

/** Scored modes have points, votes (or guesses) and a winner. */
export const isScored = (mode: GameMode) => flowOf(mode) === 'rounds';

/** Modes without timers or votes (Solo). */
export const isUntimed = (mode: GameMode) => flowOf(mode) === 'studio';

/** Whether players can be asked to write the prompts before the match. */
export const canPlayersWritePrompts = (mode: GameMode) =>
  MODE_INFO[mode].prompts === 'prompts' || MODE_INFO[mode].prompts === 'sides';

/** The settings a game mode card sets. Room size and what players may use stay as the host chose. */
export type PresetSettings = Omit<
  RoomSettings,
  'maxPlayers' | 'allowCustomStickers' | 'allowText' | 'customPrompts' | 'playersWritePrompts'
>;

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
    id: 'story',
    name: 'Story Mode',
    description: 'Pictures and words in turn',
    icon: 'heart',
    settings: { ...base, mode: 'story', rounds: 1, creationSeconds: 60, votingSeconds: 30 },
  },
  {
    id: 'solo',
    name: 'Solo',
    description: 'No timer, make anything',
    icon: 'sun',
    settings: { ...base, mode: 'solo', rounds: 1, creationSeconds: 90, votingSeconds: 30 },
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
    id: 'versus',
    name: 'Versus',
    description: 'Cats vs Dogs duels',
    icon: 'lightning',
    settings: { ...base, mode: 'versus', rounds: 3, creationSeconds: 75, votingSeconds: 30 },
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
    customPrompts: settings.customPrompts,
    playersWritePrompts: settings.playersWritePrompts,
  };
}

/** Splits the text box into prompts: one per line, without blanks or repeats. */
export function parsePrompts(text: string): string[] {
  const seen = new Set<string>();
  return text
    .split('\n')
    .map((line) => line.replace(/\s+/g, ' ').trim())
    .filter((line) => {
      const key = line.toLowerCase();
      if (!line || seen.has(key)) return false;
      seen.add(key);
      return true;
    });
}

export interface ModeFact {
  icon: string;
  label: string;
  text: string;
}

/** The short facts shown with a game mode card's details: players, length, scoring and prompts. */
export function presetFacts(preset: Preset): ModeFact[] {
  const { mode, rounds, creationSeconds } = preset.settings;
  const info = MODE_INFO[mode];
  const flow = info.flow;
  const plural = (n: number, word: string) => `${n} ${word}${n === 1 ? '' : 's'}`;
  const length =
    flow === 'studio'
      ? `No time limit · up to ${SOLO_PICTURES_EACH} pictures each`
      : flow === 'rounds'
        ? `${plural(rounds, 'round')} · ${creationSeconds} s to create`
        : flow === 'chain'
          ? `${plural(rounds, 'lap')} around the table · ${creationSeconds} s a turn`
          : `3 parts · ${creationSeconds} s each`;
  const judged =
    flow === 'studio'
      ? 'No points: just make things, alone or together'
      : mode === 'secretPrompt'
        ? 'Guess the prompts for points'
        : mode === 'versus'
          ? 'Judges vote on each duel'
          : flow === 'rounds'
            ? 'Vote for the best, most points wins'
            : 'No points: a big reveal at the end';

  return [
    { icon: '👥', label: 'Players', text: `${minPlayersFor(mode)} or more` },
    { icon: '⏱️', label: 'Length', text: length },
    { icon: '🏆', label: 'Winning', text: judged },
    { icon: '💬', label: 'Follow', text: info.follows },
  ];
}

import type { GameMode, RoomSettings } from './types';

/** What each underlying game mode is, for the settings tab. */
export const MODE_INFO: Record<GameMode, { name: string; description: string; icon: string }> = {
  competitive: {
    name: 'Competitive',
    description: 'Same prompt for everyone, then vote for the best.',
    icon: 'star',
  },
  telephone: {
    name: 'Sticker Telephone',
    description: 'Take turns adding to one shared story.',
    icon: 'speech',
  },
};

export type PresetSettings = Omit<RoomSettings, 'maxPlayers' | 'allowCustomStickers'>;

export interface Preset {
  id: string;
  name: string;
  description: string;
  /** Sticker used as the card illustration. */
  icon: string;
  settings: PresetSettings;
}

/**
 * The game modes on the lobby's Game mode tab: each one is a ready-made combination of the room
 * settings, which the host can then fine-tune. Max players is chosen separately.
 */
export const PRESETS: Preset[] = [
  {
    id: 'classic',
    name: 'Classic',
    description: '3 rounds · 90 s to create',
    icon: 'star',
    settings: { mode: 'competitive', rounds: 3, creationSeconds: 90, votingSeconds: 30 },
  },
  {
    id: 'quick',
    name: 'Quick round',
    description: '2 rounds · 60 s to create',
    icon: 'lightning',
    settings: { mode: 'competitive', rounds: 2, creationSeconds: 60, votingSeconds: 20 },
  },
  {
    id: 'speed',
    name: 'Speed run',
    description: '5 rounds · 30 s to create',
    icon: 'rocket',
    settings: { mode: 'competitive', rounds: 5, creationSeconds: 30, votingSeconds: 15 },
  },
  {
    id: 'masterpiece',
    name: 'Masterpiece',
    description: '2 rounds · 4 min to create',
    icon: 'crown',
    settings: { mode: 'competitive', rounds: 2, creationSeconds: 240, votingSeconds: 45 },
  },
  {
    id: 'telephone',
    name: 'Sticker Telephone',
    description: '1 lap · 60 s per turn',
    icon: 'speech',
    settings: { mode: 'telephone', rounds: 1, creationSeconds: 60, votingSeconds: 30 },
  },
  {
    id: 'long-distance',
    name: 'Long distance',
    description: 'Telephone · 2 laps · 90 s',
    icon: 'rainbow',
    settings: { mode: 'telephone', rounds: 2, creationSeconds: 90, votingSeconds: 30 },
  },
];

/** The preset the settings correspond to, or undefined for custom settings. */
export function findPreset(settings: RoomSettings): Preset | undefined {
  return PRESETS.find(
    ({ settings: p }) =>
      p.mode === settings.mode &&
      p.rounds === settings.rounds &&
      p.creationSeconds === settings.creationSeconds &&
      // Voting time does not matter in Telephone, which has no voting.
      (p.mode === 'telephone' || p.votingSeconds === settings.votingSeconds),
  );
}

export function applyPreset(settings: RoomSettings, preset: Preset): RoomSettings {
  return {
    ...preset.settings,
    maxPlayers: settings.maxPlayers,
    allowCustomStickers: settings.allowCustomStickers,
  };
}

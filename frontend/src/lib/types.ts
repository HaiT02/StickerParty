// Mirrors the backend contracts (StickerParty.Api/Contracts). Enums are camelCase strings.

export type GameMode = 'competitive' | 'telephone';

export type RoomPhase = 'lobby' | 'creating' | 'voting' | 'roundResults' | 'chainReveal' | 'matchOver';

export type CompositionItemKind = 'sticker' | 'text';

export interface CompositionItem {
  id: string;
  kind: CompositionItemKind;
  stickerId?: string | null;
  text?: string | null;
  color?: string | null;
  /** Centre position as a fraction (0–1) of the canvas width. */
  x: number;
  /** Centre position as a fraction (0–1) of the canvas height. */
  y: number;
  scale: number;
  /** Degrees, (-180, 180]. */
  rotation: number;
}

export interface Composition {
  items: CompositionItem[];
}

export interface RoomSettings {
  mode: GameMode;
  rounds: number;
  creationSeconds: number;
  votingSeconds: number;
  maxPlayers: number;
  /** Whether players may use pictures they uploaded themselves. */
  allowCustomStickers: boolean;
}

export interface Player {
  id: string;
  nickname: string;
  /** Sticker id of the player's character. */
  avatar: string;
  isHost: boolean;
  isConnected: boolean;
  hasLeft: boolean;
  score: number;
  hasSubmitted: boolean;
  hasVoted: boolean;
  isActiveTurn: boolean;
}

export interface Submission {
  id: string;
  composition: Composition;
  isYours: boolean;
  authorId: string | null;
  authorNickname: string | null;
  votes: number | null;
  points: number | null;
}

export interface Highlight {
  roundNumber: number;
  prompt: string;
  submission: Submission;
}

export interface CompetitiveState {
  roundNumber: number;
  totalRounds: number;
  prompt: string;
  youSubmitted: boolean;
  yourSubmission: Composition | null;
  submissions: Submission[];
  yourVote: string | null;
  highlights: Highlight[];
}

export interface ChainLink {
  turnNumber: number;
  playerId: string;
  nickname: string;
  composition: Composition;
  skipped: boolean;
}

export interface TelephoneState {
  turnNumber: number;
  totalTurns: number;
  activePlayerId: string | null;
  activePlayerNickname: string | null;
  isYourTurn: boolean;
  prompt: string | null;
  startingComposition: Composition | null;
  revealedLinks: ChainLink[];
  totalLinks: number;
}

export interface Standing {
  playerId: string;
  nickname: string;
  score: number;
  placement: number;
}

export interface RoomState {
  code: string;
  youId: string;
  hostId: string;
  settings: RoomSettings;
  phase: RoomPhase;
  serverNow: string;
  phaseEndsAt: string | null;
  players: Player[];
  competitive: CompetitiveState | null;
  telephone: TelephoneState | null;
  standings: Standing[] | null;
}

/** The signed-in player: a guest, or an account when `username` is set. */
export interface Guest {
  userId: string;
  nickname: string;
  avatar: string;
  token: string;
  expiresAt: string;
  username?: string | null;
}

export interface PlayerStats {
  matchesPlayed: number;
  wins: number;
  totalPoints: number;
}

export interface Account {
  userId: string;
  username: string;
  nickname: string;
  avatar: string;
  createdAt: string;
  stats: PlayerStats;
}

/** A picture a player uploaded. `stickerId` (custom:…) is what compositions use. */
export interface ImageUpload {
  imageId: string;
  stickerId: string;
  url: string;
}

/** A custom sticker saved to an account. */
export interface SavedSticker extends ImageUpload {
  id: string;
  name: string;
  createdAt: string;
}

export const USERNAME_MIN_LENGTH = 3;
export const USERNAME_MAX_LENGTH = 20;
export const PASSWORD_MIN_LENGTH = 8;
export const PASSWORD_MAX_LENGTH = 128;

export interface RoomSummary {
  code: string;
  playerCount: number;
  maxPlayers: number;
  phase: RoomPhase;
  isJoinable: boolean;
}

export interface Sticker {
  id: string;
  name: string;
  category: string;
  assetPath: string | null;
  emoji: string | null;
}

export interface MatchSummary {
  matchId: string;
  mode: GameMode;
  roundCount: number;
  endedAt: string;
  standings: Standing[];
}

/** Same limits as RoomSettings on the server. */
export const SETTINGS_LIMITS = {
  rounds: { min: 1, max: 10 },
  creationSeconds: [30, 45, 60, 90, 120, 180, 240, 300],
  votingSeconds: [15, 20, 30, 45, 60, 90, 120],
  maxPlayers: { min: 2, max: 12 },
} as const;

export const NICKNAME_MAX_LENGTH = 20;
export const ROOM_CODE_LENGTH = 5;
export const TEXT_MAX_LENGTH = 60;

export interface AvatarOption {
  id: string;
  name: string;
  assetPath: string;
}

// Mirrors the backend contracts (StickerParty.Api/Contracts). Enums are camelCase strings.

export type GameMode =
  | 'competitive'
  | 'telephone'
  | 'completeThePicture'
  | 'stickerFashion'
  | 'knockOff'
  | 'posterBattle'
  | 'secretPrompt'
  | 'exquisiteStickers'
  | 'missingPiece'
  | 'versus'
  | 'story'
  | 'solo';

export type RoomPhase =
  'lobby' | 'writingPrompts' | 'creating' | 'voting' | 'roundResults' | 'chainReveal' | 'matchOver';

export type CompositionItemKind = 'sticker' | 'text' | 'drawing';

/** A pen or eraser stroke. Points are x, y pairs on a DRAWING_WIDTH × DRAWING_HEIGHT canvas. */
export interface Stroke {
  /** Ink colour; null for the eraser. */
  color?: string | null;
  width: number;
  /** An eraser stroke removes the ink drawn before it in the same layer. */
  erase?: boolean;
  points: number[];
  /** Lets strokes drawn by two people on one Solo picture be merged. Older drawings have none. */
  id?: string | null;
}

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
  /** The pen strokes of a drawing layer, oldest first. */
  strokes?: Stroke[] | null;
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
  /** Whether players may use pictures and GIFs they uploaded themselves. */
  allowCustomStickers: boolean;
  /** Whether players may add text. */
  allowText: boolean;
  /** Most stickers a player may add per picture, or 0 for no limit. */
  maxStickers: number;
  /** Above 0: everyone gets the same random pack of this many stickers each round. */
  stickerPackSize: number;
  /** Each round (or lap) gets less time than the one before. */
  fasterEachRound: boolean;
  /** Prompts the host wrote. They are used before the built-in ones. Only the host gets the list. */
  customPrompts: string[];
  /** How many prompts the host wrote (also sent to the other players). */
  customPromptCount?: number;
  /** The match starts with every player writing a prompt; those are used first. */
  playersWritePrompts: boolean;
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
  /** Versus: judges this round instead of duelling. */
  isJudge?: boolean;
}

export interface Submission {
  id: string;
  composition: Composition;
  isYours: boolean;
  authorId: string | null;
  authorNickname: string | null;
  /** Votes, or in Secret Prompt how many players guessed the prompt right. */
  votes: number | null;
  points: number | null;
  /** Secret Prompt: the option the viewer guessed for this creation. */
  yourGuess?: number | null;
  /** Secret Prompt: the creation's real prompt (with the results, or for your own). Versus: its side. */
  prompt?: string | null;
  /** Versus: which duel the creation is in. */
  duel?: number | null;
  /** Versus: which side of the duel. */
  side?: VersusSide | null;
}

export type VersusSide = 'left' | 'right';

export interface Duel {
  number: number;
  /** You are one of the two players in this duel. */
  isYours: boolean;
  /** Both sides made something and it is not your duel. */
  canVote: boolean;
  /** The creation you voted for in this duel. */
  yourVote: string | null;
}

/** Versus: this round's two sides, your side (null when you judge) and the duels. */
export interface VersusState {
  left: string;
  right: string;
  yourSide: VersusSide | null;
  duels: Duel[];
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
  /** Locked starting stickers to build on (Complete the Picture, Sticker Fashion). */
  base?: Composition | null;
  /** Knock-Off: the picture to copy, while it can be seen. */
  reference?: Composition | null;
  /** Knock-Off: when the picture disappears. */
  referenceVisibleUntil?: string | null;
  /** The only stickers allowed this round, or null for all. */
  stickerPack?: string[] | null;
  /** Secret Prompt: the prompts to guess from. */
  promptOptions?: string[] | null;
  versus?: VersusState | null;
}

export interface ChainLink {
  turnNumber: number;
  playerId: string;
  nickname: string;
  composition: Composition;
  skipped: boolean;
  /** Story Mode: the written part, for writing turns. */
  text?: string | null;
}

/** Story Mode: what the current turn is about. Only the active player gets the details. */
export interface StoryTurn {
  isTextTurn: boolean;
  /** Picture turn: the text to illustrate. */
  textToIllustrate: string | null;
  /** Writing turn: the picture to continue from. */
  pictureToContinue: Composition | null;
  /** Writing turn with no picture before it: the story's opening line. */
  opening: string | null;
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
  /** The only stickers allowed this turn, or null for all. */
  stickerPack?: string[] | null;
  story?: StoryTurn | null;
}

export interface CreaturePart {
  section: string;
  playerId: string;
  nickname: string;
  composition: Composition;
  skipped: boolean;
}

export interface Creature {
  number: number;
  theme: string;
  parts: CreaturePart[];
}

/** Exquisite Stickers: everyone makes the head, body and legs of different creatures. */
export interface ExquisiteState {
  step: number;
  totalSteps: number;
  sections: string[];
  /** The part you are making now. */
  section: string | null;
  theme: string | null;
  youSubmitted: boolean;
  yourPart: Composition | null;
  /** The part above yours; only its bottom edge is shown. */
  partAbove: Composition | null;
  stickerPack: string[] | null;
  revealedCreatures: Creature[];
  totalCreatures: number;
}

export interface Standing {
  playerId: string;
  nickname: string;
  score: number;
  placement: number;
}

export interface RoomState {
  /** While the "3, 2, 1" at the start of a match runs: when play begins (server time). */
  playStartsAt?: string | null;
  /** Solo: everyone's pictures. */
  solo?: SoloStudioState | null;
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
  exquisite?: ExquisiteState | null;
  /** The mode of the current (or just finished) match. */
  matchMode?: GameMode | null;
  /** Before the first round, while everyone writes a prompt. */
  promptWriting?: PromptWriting | null;
}

/** GIPHY search: animated stickers (see-through) or ordinary GIFs. */
export type GifKind = 'stickers' | 'gifs';

export interface Gif {
  /** What a composition stores: `giphy:<id>`. */
  stickerId: string;
  title: string;
  /** A small animated preview from GIPHY. */
  previewUrl: string;
  width: number;
  height: number;
}

export interface GifPage {
  results: Gif[];
  /** Where the next page starts, or null at the end. */
  nextOffset: number | null;
}

export interface PromptWriting {
  /** What you wrote, once you have. */
  yourPrompt: string | null;
  /** How many players have written theirs, out of `writers`. */
  written: number;
  writers: number;
  /** Versus: a prompt is two sides, "A vs B". */
  sides: boolean;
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

export interface ChallengeEntry {
  id: string;
  nickname: string;
  avatar: string;
  composition: Composition;
  likes: number;
  likedByYou: boolean;
  isYours: boolean;
  createdAt: string;
}

/** Community Challenge: one prompt a day for everyone, no room needed. */
export interface Challenge {
  day: string;
  prompt: string;
  endsAt: string;
  serverNow: string;
  yourEntry: ChallengeEntry | null;
  /** Today's gallery, most liked first. */
  entries: ChallengeEntry[];
  entryCount: number;
  yesterday: { day: string; prompt: string; top: ChallengeEntry[] } | null;
}

/** Same limits as RoomSettings on the server. */
export const SETTINGS_LIMITS = {
  rounds: { min: 1, max: 10 },
  creationSeconds: [30, 45, 60, 90, 120, 180, 240, 300],
  votingSeconds: [15, 20, 30, 45, 60, 90, 120],
  maxPlayers: { min: 2, max: 12 },
  /** 0 means no limit. */
  maxStickers: [0, 3, 5, 8, 12, 20],
  /** 0 means all stickers. */
  stickerPackSize: [0, 6, 10, 15],
  customPrompts: { max: 40, maxLength: 100 },
} as const;

/** Story Mode: how long each written part may be. */
export const STORY_TEXT_MAX_LENGTH = 120;

export const NICKNAME_MAX_LENGTH = 20;
export const ROOM_CODE_LENGTH = 5;
export const TEXT_MAX_LENGTH = 60;

export interface AvatarOption {
  id: string;
  name: string;
  /** What the character looks like, for the picker and screen readers. */
  description: string;
  assetPath: string;
}

/** Solo: a picture in someone's gallery. */
export interface SoloPicture {
  id: string;
  ownerId: string;
  ownerNickname: string;
  /** A prompt offered as an idea; nobody has to follow it. */
  idea: string;
  /** Null when the viewer can neither work on it nor watch it right now. */
  composition: Composition | null;
  /** Goes up with every change. */
  version: number;
  helperIds: string[];
  /** Everyone besides the owner who changed the picture, even if they stopped helping. */
  madeWithIds: string[];
  /** Who has the picture open right now. */
  workingIds: string[];
  canEdit: boolean;
  /** The viewer's request to help with it. */
  yourRequest: 'pending' | 'declined' | null;
  stickerPack?: string[] | null;
}

export interface HelpRequest {
  pictureId: string;
  requesterId: string;
  requesterNickname: string;
}

export interface SoloStudioState {
  yourPictureId: string | null;
  pictures: SoloPicture[];
  /** People asking the viewer whether they may help with one of the viewer's pictures. */
  helpRequests: HelpRequest[];
  maxPicturesEach: number;
}

/** Pen strokes added to and taken from one drawing layer. */
export interface StrokeChange {
  itemId: string;
  add?: Stroke[] | null;
  remove?: string[] | null;
}

/** A change to a picture that several people may edit at once (see lib/sharedEdit.ts). */
export interface CompositionEdit {
  upserts?: CompositionItem[] | null;
  removes?: string[] | null;
  strokes?: StrokeChange[] | null;
  order?: string[] | null;
}

import type { Guest } from './types';

// Session storage (not local storage) gives every browser tab its own guest, which is what
// players expect and makes it easy to test with several tabs. A reload keeps the identity.
const GUEST_KEY = 'stickerParty.guest';
// A logged-in account is shared by every tab on the device until the player logs out.
const ACCOUNT_KEY = 'stickerParty.account';
const ROOM_KEY = 'stickerParty.room';
// The last nickname and character are a preference, not an identity, so they live in
// local storage and are suggested again on the next visit.
const PROFILE_KEY = 'stickerParty.profile';

export interface Profile {
  nickname: string;
  avatar: string | null;
}

export function loadProfile(): Profile {
  try {
    const raw = localStorage.getItem(PROFILE_KEY);
    const parsed = raw ? (JSON.parse(raw) as Partial<Profile>) : {};
    return {
      nickname: typeof parsed.nickname === 'string' ? parsed.nickname : '',
      avatar: typeof parsed.avatar === 'string' ? parsed.avatar : null,
    };
  } catch {
    return { nickname: '', avatar: null };
  }
}

export function saveProfile(profile: Profile): void {
  try {
    localStorage.setItem(PROFILE_KEY, JSON.stringify(profile));
  } catch {
    // Private browsing or full storage: the preference is optional.
  }
}

function readSession(storage: Storage, key: string): Guest | null {
  try {
    const raw = storage.getItem(key);
    if (!raw) return null;
    const guest = JSON.parse(raw) as Guest;
    return Date.parse(guest.expiresAt) > Date.now() ? guest : null;
  } catch {
    return null;
  }
}

/** This tab's player: its own guest or account session, else the account logged in on this device. */
export function loadGuest(): Guest | null {
  return readSession(sessionStorage, GUEST_KEY) ?? readSession(localStorage, ACCOUNT_KEY);
}

export function saveGuest(guest: Guest): void {
  sessionStorage.setItem(GUEST_KEY, JSON.stringify(guest));
  if (guest.username) {
    try {
      localStorage.setItem(ACCOUNT_KEY, JSON.stringify(guest));
    } catch {
      // Storage full or blocked: the account still works in this tab.
    }
  }
}

/** Logs out on this device. The next room is joined as a new guest. */
export function clearGuest(): void {
  sessionStorage.removeItem(GUEST_KEY);
  localStorage.removeItem(ACCOUNT_KEY);
}

export function loadRoomCode(): string | null {
  return sessionStorage.getItem(ROOM_KEY);
}

export function saveRoomCode(code: string): void {
  sessionStorage.setItem(ROOM_KEY, code);
}

export function clearRoomCode(): void {
  sessionStorage.removeItem(ROOM_KEY);
}

/** Same normalisation as the server: trim and collapse whitespace. */
export function normalizeNickname(input: string): string {
  return input.trim().split(/\s+/).filter(Boolean).join(' ');
}

const ROOM_CODE_ALPHABET = /^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{5}$/;

export function normalizeRoomCode(input: string): string {
  return input.trim().toUpperCase();
}

export function isValidRoomCode(code: string): boolean {
  return ROOM_CODE_ALPHABET.test(code);
}

/** Reads an invite code from a /join/ABCDE link. */
export function roomCodeFromLocation(location: Pick<Location, 'pathname'>): string | null {
  const match = /^\/join\/([A-Za-z0-9]{5})\/?$/.exec(location.pathname);
  return match?.[1] ? normalizeRoomCode(match[1]) : null;
}

export function inviteLink(code: string): string {
  return `${window.location.origin}/join/${code}`;
}

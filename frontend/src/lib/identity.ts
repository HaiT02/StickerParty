import type { Guest } from './types';

// Session storage (not local storage) gives every browser tab its own guest, which is what
// players expect and makes it easy to test with several tabs. A reload keeps the identity.
const GUEST_KEY = 'stickerParty.guest';
const ROOM_KEY = 'stickerParty.room';

export function loadGuest(): Guest | null {
  try {
    const raw = sessionStorage.getItem(GUEST_KEY);
    if (!raw) return null;
    const guest = JSON.parse(raw) as Guest;
    return Date.parse(guest.expiresAt) > Date.now() ? guest : null;
  } catch {
    return null;
  }
}

export function saveGuest(guest: Guest): void {
  sessionStorage.setItem(GUEST_KEY, JSON.stringify(guest));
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

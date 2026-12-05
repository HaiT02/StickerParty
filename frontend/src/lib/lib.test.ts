import { describe, expect, it } from 'vitest';
import { describeProblem } from './api';
import { hubErrorMessage } from './hub';
import { isValidRoomCode, normalizeNickname, normalizeRoomCode, roomCodeFromLocation } from './identity';
import { customStickerUrl, isCustomStickerId, lookupSticker, nameFromFile } from './customStickers';
import { clockOffset, formatSeconds, secondsLeft } from './time';

describe('time', () => {
  it('uses the server clock for countdowns', () => {
    const local = Date.parse('2026-01-01T12:00:00Z');
    const offset = clockOffset('2026-01-01T12:00:05Z', local); // server is 5 s ahead

    expect(secondsLeft('2026-01-01T12:00:35Z', offset, local)).toBe(30);
    expect(secondsLeft('2026-01-01T11:00:00Z', offset, local)).toBe(0);
    expect(secondsLeft(null, offset, local)).toBe(0);
  });

  it('formats seconds as m:ss', () => {
    expect(formatSeconds(0)).toBe('0:00');
    expect(formatSeconds(65)).toBe('1:05');
  });
});

describe('identity helpers', () => {
  it('normalises nicknames like the server', () => {
    expect(normalizeNickname('  Sam   the  Player ')).toBe('Sam the Player');
  });

  it('validates room codes', () => {
    expect(isValidRoomCode(normalizeRoomCode(' k7qxm '))).toBe(true);
    expect(isValidRoomCode('K7QX')).toBe(false);
    expect(isValidRoomCode('K7QX0')).toBe(false);
  });

  it('reads invite codes from /join links', () => {
    expect(roomCodeFromLocation({ pathname: '/join/k7qxm' })).toBe('K7QXM');
    expect(roomCodeFromLocation({ pathname: '/' })).toBeNull();
  });
});

describe('error messages', () => {
  it('shows the server message from a hub exception', () => {
    const error = new Error(
      "An unexpected error occurred invoking 'CastVote' on the server. HubException: You cannot vote for your own creation.",
    );

    expect(hubErrorMessage(error)).toBe('You cannot vote for your own creation.');
  });

  it('prefers validation messages and handles rate limiting', () => {
    expect(
      describeProblem(
        { title: 'One or more validation errors occurred.', errors: { Nickname: ['Too long'] } },
        400,
      ),
    ).toBe('Too long');
    expect(describeProblem({ title: 'This room is full.' }, 409)).toBe('This room is full.');
    expect(describeProblem(null, 429)).toMatch(/too many requests/i);
  });
});

describe('custom stickers', () => {
  const byId = new Map([
    ['cat', { id: 'cat', name: 'Cat', category: 'Animals', assetPath: '/stickers/cat.svg', emoji: null }],
  ]);

  it('finds built-in stickers and draws uploaded ones from the server', () => {
    const id = 'custom:3f2b9c1d4e5f60718293a4b5c6d7e8f9';

    expect(lookupSticker(byId, 'cat')?.name).toBe('Cat');
    expect(isCustomStickerId(id)).toBe(true);
    expect(lookupSticker(byId, id)?.assetPath).toBe('/api/images/3f2b9c1d4e5f60718293a4b5c6d7e8f9');
    expect(customStickerUrl(id)).toBe('/api/images/3f2b9c1d4e5f60718293a4b5c6d7e8f9');
    expect(lookupSticker(byId, 'not-a-sticker')).toBeUndefined();
  });

  it('suggests a name from the file name', () => {
    expect(nameFromFile('grumpy_cat-face.png')).toBe('grumpy cat face');
    expect(nameFromFile('.gif')).toBe('My sticker');
  });
});

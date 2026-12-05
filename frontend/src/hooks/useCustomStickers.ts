import { useCallback, useEffect, useMemo, useState } from 'react';
import { api } from '../lib/api';
import { nameFromFile, preparePicture } from '../lib/customStickers';
import {
  addDeviceSticker,
  listDeviceStickers,
  removeDeviceSticker,
  updateDeviceSticker,
  type DeviceSticker,
} from '../lib/deviceStickers';
import type { Guest, SavedSticker } from '../lib/types';

export interface CustomStickerItem {
  key: string;
  name: string;
  /** Picture to show in the library (a server URL or a local object URL). */
  src: string;
}

export interface CustomStickers {
  items: CustomStickerItem[];
  /** Where the library is kept: on the account (any device) or in this browser. */
  where: 'account' | 'device';
  loading: boolean;
  error: string | null;
  add: (file: File) => Promise<void>;
  remove: (key: string) => Promise<void>;
  /** The id to place on a canvas. A device sticker is uploaded the first time it is used. */
  stickerIdFor: (key: string) => Promise<string>;
  /** Stickers saved in this browser that could move to the logged-in account. */
  deviceCountToMove: number;
  moveDeviceStickersToAccount: () => Promise<number>;
}

/**
 * The player's own stickers. Logged-in players keep them on their account; guests keep them
 * in this browser, so they are never stored on the server unless they are used in a game.
 */
export function useCustomStickers(guest: Guest | null): CustomStickers {
  const token = guest?.token ?? null;
  const isAccount = Boolean(guest?.username);
  const [saved, setSaved] = useState<SavedSticker[]>([]);
  const [device, setDevice] = useState<DeviceSticker[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((v) => v + 1), []);

  useEffect(() => {
    let cancelled = false;
    const work = Promise.all([
      isAccount && token ? api.savedStickers(token) : Promise.resolve<SavedSticker[]>([]),
      listDeviceStickers().catch(() => [] as DeviceSticker[]),
    ]);
    work
      .then(([fromAccount, fromDevice]) => {
        if (cancelled) return;
        setSaved(fromAccount);
        setDevice(fromDevice);
        setError(null);
        setLoading(false);
      })
      .catch(() => {
        if (cancelled) return;
        setError('Could not load your stickers.');
        setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [isAccount, token, version]);

  // Local pictures are shown through object URLs, released again when the list changes.
  const deviceUrls = useMemo(
    () => new Map(device.map((sticker) => [sticker.id, URL.createObjectURL(sticker.picture)])),
    [device],
  );
  useEffect(() => () => deviceUrls.forEach((url) => URL.revokeObjectURL(url)), [deviceUrls]);

  const items = useMemo<CustomStickerItem[]>(
    () =>
      isAccount
        ? saved.map((s) => ({ key: s.id, name: s.name, src: s.url }))
        : device.map((s) => ({ key: s.id, name: s.name, src: deviceUrls.get(s.id) ?? '' })),
    [isAccount, saved, device, deviceUrls],
  );

  const add = async (file: File) => {
    const picture = await preparePicture(file);
    const name = nameFromFile(file.name);
    if (isAccount && token) await api.saveSticker(token, picture, name);
    else await addDeviceSticker(name, picture);
    reload();
  };

  const remove = async (key: string) => {
    if (isAccount && token) await api.deleteSticker(token, key);
    else await removeDeviceSticker(key);
    reload();
  };

  const stickerIdFor = async (key: string): Promise<string> => {
    if (isAccount) {
      const sticker = saved.find((s) => s.id === key);
      if (!sticker) throw new Error('That sticker is no longer in your library.');
      return sticker.stickerId;
    }
    const sticker = device.find((s) => s.id === key);
    if (!sticker) throw new Error('That sticker is no longer saved in this browser.');
    if (sticker.stickerId) return sticker.stickerId;
    if (!token) throw new Error('Join a room to use your stickers.');
    const upload = await api.uploadImage(token, sticker.picture);
    const updated = { ...sticker, stickerId: upload.stickerId };
    await updateDeviceSticker(updated);
    setDevice((list) => list.map((s) => (s.id === key ? updated : s)));
    return upload.stickerId;
  };

  const moveDeviceStickersToAccount = async (): Promise<number> => {
    if (!isAccount || !token) return 0;
    let moved = 0;
    try {
      for (const sticker of device) {
        await api.saveSticker(token, sticker.picture, sticker.name);
        await removeDeviceSticker(sticker.id);
        moved++;
      }
    } finally {
      reload();
    }
    return moved;
  };

  return {
    items,
    where: isAccount ? 'account' : 'device',
    loading,
    error,
    add,
    remove,
    stickerIdFor,
    deviceCountToMove: isAccount ? device.length : 0,
    moveDeviceStickersToAccount,
  };
}

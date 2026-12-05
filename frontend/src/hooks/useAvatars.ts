import { useEffect, useState } from 'react';
import { api } from '../lib/api';
import type { AvatarOption } from '../lib/types';

// The character list is static, so it is fetched once and shared by every component.
let cache: Promise<AvatarOption[]> | null = null;

function loadAvatars(): Promise<AvatarOption[]> {
  cache ??= api.avatars().catch((error: unknown) => {
    cache = null; // allow a retry later
    throw error;
  });
  return cache;
}

export function useAvatars(): AvatarOption[] {
  const [avatars, setAvatars] = useState<AvatarOption[]>([]);

  useEffect(() => {
    let cancelled = false;
    loadAvatars()
      .then((list) => !cancelled && setAvatars(list))
      .catch(() => !cancelled && setAvatars([]));
    return () => {
      cancelled = true;
    };
  }, []);

  return avatars;
}

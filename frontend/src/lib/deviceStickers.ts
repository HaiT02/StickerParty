// A guest's custom stickers live in this browser (IndexedDB), not on the server. A picture is only
// uploaded when it is placed on a canvas in a game, because the other players need to see it.

export interface DeviceSticker {
  id: string;
  name: string;
  picture: Blob;
  createdAt: number;
  /** The `custom:…` id, set once the picture has been uploaded for a game so it is not uploaded again. */
  stickerId: string | null;
}

const DB_NAME = 'stickerParty';
const STORE = 'customStickers';
export const DEVICE_STICKER_LIMIT = 60;

function available(): boolean {
  return typeof indexedDB !== 'undefined';
}

function open(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, 1);
    request.onupgradeneeded = () => {
      if (!request.result.objectStoreNames.contains(STORE)) {
        request.result.createObjectStore(STORE, { keyPath: 'id' });
      }
    };
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error ?? new Error('Could not open the sticker storage.'));
  });
}

async function run<T>(mode: IDBTransactionMode, work: (store: IDBObjectStore) => IDBRequest<T>): Promise<T> {
  const db = await open();
  try {
    return await new Promise<T>((resolve, reject) => {
      const transaction = db.transaction(STORE, mode);
      const request = work(transaction.objectStore(STORE));
      transaction.oncomplete = () => resolve(request.result);
      transaction.onerror = () => reject(transaction.error ?? new Error('Sticker storage failed.'));
    });
  } finally {
    db.close();
  }
}

export async function listDeviceStickers(): Promise<DeviceSticker[]> {
  if (!available()) return [];
  const all = await run<DeviceSticker[]>(
    'readonly',
    (store) => store.getAll() as IDBRequest<DeviceSticker[]>,
  );
  return all.sort((a, b) => a.createdAt - b.createdAt);
}

export async function addDeviceSticker(name: string, picture: Blob): Promise<DeviceSticker> {
  if (!available()) throw new Error('This browser cannot save stickers. Log in to save them to an account.');
  const existing = await listDeviceStickers();
  if (existing.length >= DEVICE_STICKER_LIMIT) {
    throw new Error(`You can keep ${DEVICE_STICKER_LIMIT} custom stickers. Delete one to add another.`);
  }
  const sticker: DeviceSticker = {
    id: crypto.randomUUID(),
    name,
    picture,
    createdAt: Date.now(),
    stickerId: null,
  };
  await run('readwrite', (store) => store.put(sticker));
  return sticker;
}

export async function updateDeviceSticker(sticker: DeviceSticker): Promise<void> {
  if (!available()) return;
  await run('readwrite', (store) => store.put(sticker));
}

export async function removeDeviceSticker(id: string): Promise<void> {
  if (!available()) return;
  await run('readwrite', (store) => store.delete(id));
}

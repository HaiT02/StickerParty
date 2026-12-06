import { useId, useRef, useState } from 'react';
import type { CustomStickers } from '../hooks/useCustomStickers';
import { ACCEPTED_PICTURE_TYPES, customStickerUrl } from '../lib/customStickers';
import { useStickerDrag } from '../editor/stickerDrag';
import { useToasts } from './Toasts';

interface MyStickersProps {
  stickers: CustomStickers;
  /** Picking mode (in the editor): clicking a sticker places it. */
  onPick?: (stickerId: string, name: string) => void;
  /** Managing mode (from the menu): stickers can be deleted. */
  manage?: boolean;
  disabled?: boolean;
}

/** The player's own stickers: upload new ones, and place or delete them. */
export function MyStickers({ stickers, onPick, manage = false, disabled = false }: MyStickersProps) {
  const { showInfo, showError } = useToasts();
  const fileRef = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const inputId = useId();
  const { items, where, loading, error } = stickers;
  const drag = useStickerDrag();

  const attempt = async (label: string, work: () => Promise<void>) => {
    setBusy(label);
    try {
      await work();
    } catch (e) {
      showError(e instanceof Error ? e.message : 'Something went wrong. Please try again.');
    } finally {
      setBusy(null);
    }
  };

  const upload = (files: FileList | null) => {
    const file = files?.[0];
    if (fileRef.current) fileRef.current.value = '';
    if (!file) return;
    void attempt('upload', async () => {
      await stickers.add(file);
      showInfo('Sticker saved!');
    });
  };

  return (
    <div className="my-stickers">
      <p className="muted small my-stickers__where">
        {where === 'account'
          ? 'Saved to your account, so they are on every device you log in on.'
          : 'Saved in this browser only. Log in to keep them on every device.'}
      </p>

      {manage && stickers.deviceCountToMove > 0 && (
        <div className="my-stickers__move">
          <p>
            {stickers.deviceCountToMove === 1
              ? 'One sticker is saved in this browser.'
              : `${stickers.deviceCountToMove} stickers are saved in this browser.`}
          </p>
          <button
            type="button"
            className="btn btn--small"
            disabled={busy !== null}
            onClick={() =>
              void attempt('move', async () => {
                const moved = await stickers.moveDeviceStickersToAccount();
                showInfo(
                  moved === 1
                    ? 'Moved 1 sticker to your account.'
                    : `Moved ${moved} stickers to your account.`,
                );
              })
            }
          >
            {busy === 'move' ? 'Moving…' : 'Move them to my account'}
          </button>
        </div>
      )}

      <input
        ref={fileRef}
        id={inputId}
        type="file"
        accept={ACCEPTED_PICTURE_TYPES.join(',')}
        className="visually-hidden"
        tabIndex={-1}
        aria-hidden="true"
        onChange={(e) => upload(e.target.files)}
      />

      <ul className="palette__grid my-stickers__grid">
        <li>
          <button
            type="button"
            className="palette__sticker my-stickers__add"
            onClick={() => fileRef.current?.click()}
            disabled={disabled || busy !== null}
            aria-label="Add your own sticker: PNG, JPEG, GIF or WebP"
            title="Add your own sticker"
          >
            <span aria-hidden="true">{busy === 'upload' ? '…' : '＋'}</span>
          </button>
        </li>
        {items.map((item) => (
          <li key={item.key} className="my-stickers__item">
            {onPick ? (
              <button
                type="button"
                className="palette__sticker"
                disabled={disabled || busy !== null}
                aria-label={`Add ${item.name}`}
                title={item.name}
                onPointerDown={(e) =>
                  drag?.begin(e, {
                    preview: { src: item.src },
                    // A sticker kept in this browser is uploaded the first time it is used.
                    resolve: async () => {
                      const id = await stickers.stickerIdFor(item.key);
                      return {
                        id,
                        name: item.name,
                        category: 'My stickers',
                        assetPath: customStickerUrl(id),
                        emoji: null,
                      };
                    },
                  })
                }
                onClick={() => {
                  if (drag?.consumeClick()) return;
                  void attempt(item.key, async () => {
                    onPick(await stickers.stickerIdFor(item.key), item.name);
                  });
                }}
              >
                <img src={item.src} alt="" draggable={false} />
              </button>
            ) : (
              <span className="palette__sticker my-stickers__preview" title={item.name}>
                <img src={item.src} alt={item.name} />
              </span>
            )}
            {manage && (
              <button
                type="button"
                className="my-stickers__delete"
                disabled={busy !== null}
                aria-label={`Delete ${item.name}`}
                onClick={() =>
                  void attempt(item.key, async () => {
                    await stickers.remove(item.key);
                  })
                }
              >
                <span aria-hidden="true">✕</span>
              </button>
            )}
          </li>
        ))}
      </ul>

      {loading && <p className="muted small">Loading your stickers…</p>}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {!loading && !error && items.length === 0 && (
        <p className="muted small">No stickers of your own yet. Add a picture or a GIF with ＋.</p>
      )}
    </div>
  );
}

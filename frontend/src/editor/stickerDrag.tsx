import {
  createContext,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type PointerEvent as ReactPointerEvent,
  type ReactNode,
  type RefObject,
} from 'react';
import { createPortal } from 'react-dom';
import type { Sticker } from '../lib/types';

/** What is being dragged out of the library. */
export interface DragSource {
  /** Shown under the pointer while dragging. */
  preview: { src?: string | null; emoji?: string | null };
  /** The sticker to place. Own stickers may first have to be uploaded, so this can wait. */
  resolve: () => Sticker | Promise<Sticker>;
}

export interface StickerDrag {
  /** Call from a library button's pointerdown. Dragging starts once the pointer has moved a little. */
  begin: (event: ReactPointerEvent, source: DragSource) => void;
  /** True right after a drag, so the button's click that follows it does not also add the sticker. */
  consumeClick: () => boolean;
}

const StickerDragContext = createContext<StickerDrag | null>(null);

/** The editor's drag-and-drop, or null outside an editor (then buttons only add on click). */
// eslint-disable-next-line react-refresh/only-export-components -- the hook belongs with its provider
export function useStickerDrag(): StickerDrag | null {
  return useContext(StickerDragContext);
}

/** The pointer has to move this far (px) before a press turns into a drag. */
const DRAG_THRESHOLD = 6;
/** A click this soon after a drag ends is the end of that drag, not a new pick. */
const CLICK_AFTER_DROP_MS = 400;

interface Pending {
  pointerId: number;
  startX: number;
  startY: number;
  source: DragSource;
  active: boolean;
}

interface Ghost {
  x: number;
  y: number;
  preview: DragSource['preview'];
  overStage: boolean;
}

interface DropperOptions {
  stageRef: RefObject<HTMLElement | null>;
  /** False while nothing can be added (time is up, the picture is full). */
  enabled: boolean;
  /** `at` is the drop point as a fraction (0–1) of the canvas. */
  onDrop: (sticker: Sticker, at: { x: number; y: number }) => void;
  onError: (message: string) => void;
}

/**
 * Drag stickers from the library onto the canvas with a mouse or pen. Touch keeps tap-to-add,
 * because on a phone a drag in the library scrolls it.
 */
export function StickerDropper({
  stageRef,
  enabled,
  onDrop,
  onError,
  children,
}: DropperOptions & { children: ReactNode }) {
  const [ghost, setGhost] = useState<Ghost | null>(null);
  const pending = useRef<Pending | null>(null);
  const droppedAt = useRef(0);
  const cleanup = useRef<(() => void) | null>(null);
  const latest = useRef({ enabled, onDrop, onError });
  useEffect(() => {
    latest.current = { enabled, onDrop, onError };
  });
  useEffect(() => () => cleanup.current?.(), []);

  const value = useMemo<StickerDrag>(() => {
    const stageRect = () => stageRef.current?.getBoundingClientRect() ?? null;
    const inside = (rect: DOMRect | null, x: number, y: number) =>
      rect !== null && x >= rect.left && x <= rect.right && y >= rect.top && y <= rect.bottom;

    const finish = (event: PointerEvent, cancelled: boolean) => {
      const drag = pending.current;
      if (!drag || event.pointerId !== drag.pointerId) return;
      cleanup.current?.();
      pending.current = null;
      setGhost(null);
      if (!drag.active) return;

      // The click that may follow this pointerup belongs to the drag.
      droppedAt.current = Date.now();

      const rect = stageRect();
      if (cancelled || !rect || !inside(rect, event.clientX, event.clientY) || !latest.current.enabled)
        return;
      const at = {
        x: (event.clientX - rect.left) / rect.width,
        y: (event.clientY - rect.top) / rect.height,
      };
      Promise.resolve()
        .then(drag.source.resolve)
        .then((sticker) => latest.current.onDrop(sticker, at))
        .catch((error: unknown) =>
          latest.current.onError(error instanceof Error ? error.message : 'That sticker could not be added.'),
        );
    };

    const move = (event: PointerEvent) => {
      const drag = pending.current;
      if (!drag || event.pointerId !== drag.pointerId) return;
      if (!drag.active) {
        if (Math.hypot(event.clientX - drag.startX, event.clientY - drag.startY) < DRAG_THRESHOLD) return;
        drag.active = true;
      }
      event.preventDefault();
      setGhost({
        x: event.clientX,
        y: event.clientY,
        preview: drag.source.preview,
        overStage: inside(stageRect(), event.clientX, event.clientY),
      });
    };

    return {
      begin: (event, source) => {
        if (!latest.current.enabled || event.pointerType === 'touch' || event.button !== 0) return;
        cleanup.current?.();
        // Keeps the browser from selecting text or dragging the picture itself.
        event.preventDefault();
        pending.current = {
          pointerId: event.pointerId,
          startX: event.clientX,
          startY: event.clientY,
          source,
          active: false,
        };
        const up = (e: PointerEvent) => finish(e, false);
        const cancel = (e: PointerEvent) => finish(e, true);
        const escape = (e: KeyboardEvent) => {
          if (e.key !== 'Escape' || !pending.current) return;
          cleanup.current?.();
          pending.current = null;
          setGhost(null);
        };
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
        window.addEventListener('pointercancel', cancel);
        window.addEventListener('keydown', escape);
        cleanup.current = () => {
          window.removeEventListener('pointermove', move);
          window.removeEventListener('pointerup', up);
          window.removeEventListener('pointercancel', cancel);
          window.removeEventListener('keydown', escape);
          cleanup.current = null;
        };
      },
      consumeClick: () => {
        const justDropped = Date.now() - droppedAt.current < CLICK_AFTER_DROP_MS;
        droppedAt.current = 0;
        return justDropped;
      },
    };
  }, [stageRef]);

  // The stage shows that it will take the sticker.
  const overStage = ghost?.overStage ?? false;
  useEffect(() => {
    const stage = stageRef.current;
    if (!stage) return;
    stage.classList.toggle('stage--drop', overStage);
    document.body.classList.toggle('is-dragging-sticker', ghost !== null);
    return () => {
      stage.classList.remove('stage--drop');
      document.body.classList.remove('is-dragging-sticker');
    };
  }, [overStage, ghost, stageRef]);

  return (
    <StickerDragContext.Provider value={value}>
      {children}
      {ghost &&
        createPortal(
          <div
            className={`drag-ghost ${ghost.overStage ? 'drag-ghost--over' : ''}`}
            style={{ left: ghost.x, top: ghost.y }}
            aria-hidden="true"
          >
            {ghost.preview.emoji ? (
              <span className="drag-ghost__emoji">{ghost.preview.emoji}</span>
            ) : (
              <img src={ghost.preview.src ?? ''} alt="" draggable={false} />
            )}
          </div>,
          document.body,
        )}
    </StickerDragContext.Provider>
  );
}

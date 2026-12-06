import {
  useId,
  useMemo,
  useRef,
  useState,
  type Dispatch,
  type KeyboardEvent,
  type PointerEvent,
  type ReactNode,
} from 'react';
import { itemStyle, newItems } from '../lib/composition';
import { ItemContent } from '../components/CompositionView';
import { useStickers } from '../hooks/useStickers';
import { TEXT_MAX_LENGTH, type Composition, type CompositionItem, type Sticker } from '../lib/types';
import {
  createStickerItem,
  createTextItem,
  FINE_MOVE_STEP,
  MAX_ITEMS,
  MOVE_STEP,
  ROTATE_STEP,
  SCALE_STEP,
  type EditorAction,
  type EditorState,
} from './compositionReducer';
import { StickerPalette } from './StickerPalette';
import { lookupSticker } from '../lib/customStickers';
import { playSound } from '../lib/sound';

const TEXT_COLORS = [
  { name: 'Ink', value: '#2B2B2B' },
  { name: 'Red', value: '#C0392B' },
  { name: 'Blue', value: '#1F5FBF' },
  { name: 'Green', value: '#2E7D4F' },
  { name: 'Purple', value: '#6B3FA0' },
  { name: 'White', value: '#FFFFFF' },
];

type Gesture =
  | { kind: 'move'; id: string; startX: number; startY: number; itemX: number; itemY: number }
  | {
      kind: 'resize';
      id: string;
      centerX: number;
      centerY: number;
      startDistance: number;
      startScale: number;
    }
  | {
      kind: 'rotate';
      id: string;
      centerX: number;
      centerY: number;
      startAngle: number;
      startRotation: number;
    };

interface StickerEditorProps {
  state: EditorState;
  dispatch: Dispatch<EditorAction>;
  disabled?: boolean;
  /** Shown above the canvas, e.g. the round prompt. */
  label: string;
  /** The host can turn off players' own pictures for the room. */
  allowCustomStickers?: boolean;
  /** The host can turn off text for the room. */
  allowText?: boolean;
  /** Most stickers the player may add, or 0 for no limit. */
  maxStickers?: number;
  /** The only built-in stickers allowed, or null for all. */
  stickerPack?: string[] | null;
  /** Locked stickers under the player's own (a scene to finish, a character to dress up). */
  base?: Composition | null;
  /** The picture the player continues; its items do not count towards the sticker limit. */
  previousItems?: CompositionItem[];
  /** Shown just above the canvas, such as the edge of the part above in Exquisite Stickers. */
  above?: ReactNode;
}

/**
 * The creation canvas. Everything that can be done with the mouse or touch also
 * works with the keyboard (arrow keys, +/-, Q/E, Delete) and the toolbar buttons.
 */
export function StickerEditor({
  state,
  dispatch,
  disabled = false,
  label,
  allowCustomStickers = true,
  allowText = true,
  maxStickers = 0,
  stickerPack = null,
  base = null,
  previousItems,
  above,
}: StickerEditorProps) {
  const { byId } = useStickers();
  const stageRef = useRef<HTMLDivElement>(null);
  const gestureRef = useRef<Gesture | null>(null);
  const [text, setText] = useState('');
  const [textColor, setTextColor] = useState(TEXT_COLORS[0]!.value);
  const textId = useId();
  const helpId = useId();

  const selected = state.items.find((item) => item.id === state.selectedId) ?? null;
  const full = state.items.length >= MAX_ITEMS;
  const addedStickers = useMemo(
    () => newItems(state.items, previousItems).filter((item) => item.kind === 'sticker').length,
    [state.items, previousItems],
  );
  const stickerLimitReached = maxStickers > 0 && addedStickers >= maxStickers;

  const addSticker = (sticker: Sticker) => {
    if (disabled || full || stickerLimitReached) return;
    dispatch({ type: 'add', item: createStickerItem(sticker.id, state.items.length) });
    playSound('pop');
  };

  const addText = () => {
    const value = text.trim();
    if (!value || disabled || full) return;
    dispatch({ type: 'add', item: createTextItem(value, textColor, state.items.length) });
    playSound('pop');
    setText('');
  };

  const remove = (item: CompositionItem) => {
    dispatch({ type: 'remove', id: item.id });
    playSound('remove');
  };

  const update = (item: CompositionItem, patch: Partial<CompositionItem>) =>
    dispatch({ type: 'update', id: item.id, patch });

  // ------------------------------------------------------------ pointer gestures

  const startGesture = (event: PointerEvent, item: CompositionItem, kind: Gesture['kind']) => {
    if (disabled || !stageRef.current) return;
    event.preventDefault();
    event.stopPropagation();
    dispatch({ type: 'select', id: item.id });
    dispatch({ type: 'checkpoint' });

    const rect = stageRef.current.getBoundingClientRect();
    const centerX = rect.left + item.x * rect.width;
    const centerY = rect.top + item.y * rect.height;

    if (kind === 'move') {
      gestureRef.current = {
        kind,
        id: item.id,
        startX: event.clientX,
        startY: event.clientY,
        itemX: item.x,
        itemY: item.y,
      };
    } else if (kind === 'resize') {
      const startDistance = Math.max(8, Math.hypot(event.clientX - centerX, event.clientY - centerY));
      gestureRef.current = { kind, id: item.id, centerX, centerY, startDistance, startScale: item.scale };
    } else {
      const startAngle = Math.atan2(event.clientY - centerY, event.clientX - centerX);
      gestureRef.current = { kind, id: item.id, centerX, centerY, startAngle, startRotation: item.rotation };
    }

    (event.currentTarget as Element).setPointerCapture(event.pointerId);
  };

  const onPointerMove = (event: PointerEvent) => {
    const gesture = gestureRef.current;
    const stage = stageRef.current;
    if (!gesture || !stage) return;
    const rect = stage.getBoundingClientRect();

    if (gesture.kind === 'move') {
      const x = gesture.itemX + (event.clientX - gesture.startX) / rect.width;
      const y = gesture.itemY + (event.clientY - gesture.startY) / rect.height;
      dispatch({ type: 'update', id: gesture.id, patch: { x, y }, record: false });
    } else if (gesture.kind === 'resize') {
      const distance = Math.hypot(event.clientX - gesture.centerX, event.clientY - gesture.centerY);
      dispatch({
        type: 'update',
        id: gesture.id,
        patch: { scale: gesture.startScale * (distance / gesture.startDistance) },
        record: false,
      });
    } else {
      const angle = Math.atan2(event.clientY - gesture.centerY, event.clientX - gesture.centerX);
      const rotation = gesture.startRotation + ((angle - gesture.startAngle) * 180) / Math.PI;
      dispatch({ type: 'update', id: gesture.id, patch: { rotation }, record: false });
    }
  };

  const endGesture = () => {
    gestureRef.current = null;
  };

  // ------------------------------------------------------------ keyboard

  const onItemKeyDown = (event: KeyboardEvent, item: CompositionItem) => {
    if (disabled) return;
    const step = event.shiftKey ? FINE_MOVE_STEP : MOVE_STEP;
    const actions: Record<string, () => void> = {
      ArrowLeft: () => update(item, { x: item.x - step }),
      ArrowRight: () => update(item, { x: item.x + step }),
      ArrowUp: () => update(item, { y: item.y - step }),
      ArrowDown: () => update(item, { y: item.y + step }),
      '+': () => update(item, { scale: item.scale + SCALE_STEP }),
      '=': () => update(item, { scale: item.scale + SCALE_STEP }),
      '-': () => update(item, { scale: item.scale - SCALE_STEP }),
      q: () => update(item, { rotation: item.rotation - ROTATE_STEP }),
      e: () => update(item, { rotation: item.rotation + ROTATE_STEP }),
      PageUp: () => dispatch({ type: 'reorder', id: item.id, direction: 'forward' }),
      PageDown: () => dispatch({ type: 'reorder', id: item.id, direction: 'backward' }),
      Delete: () => remove(item),
      Backspace: () => remove(item),
      Escape: () => dispatch({ type: 'select', id: null }),
      Enter: () => dispatch({ type: 'select', id: item.id }),
      ' ': () => dispatch({ type: 'select', id: item.id }),
    };
    const action = actions[event.key] ?? actions[event.key.toLowerCase()];
    if (action) {
      event.preventDefault();
      action();
    }
  };

  const onEditorKeyDown = (event: KeyboardEvent) => {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'z' && !disabled) {
      event.preventDefault();
      dispatch({ type: 'undo' });
    }
  };

  const itemName = (item: CompositionItem) =>
    item.kind === 'text'
      ? `Text "${item.text}"`
      : `${lookupSticker(byId, item.stickerId)?.name ?? 'Sticker'} sticker`;

  return (
    // eslint-disable-next-line jsx-a11y/no-static-element-interactions -- only catches Ctrl+Z from focused children
    <div className="editor" onKeyDown={onEditorKeyDown}>
      <div className="editor__canvas-column">
        {above}
        <p id={helpId} className="visually-hidden">
          Canvas for: {label}.{base?.items.length ? ' The starting stickers are locked in place.' : ''} Select
          an item, then use the arrow keys to move it, plus and minus to resize, Q and E to rotate, Page Up
          and Page Down to change layer, and Delete to remove it.
        </p>
        <div
          ref={stageRef}
          className={`stage stage--editable ${disabled ? 'stage--locked' : ''}`}
          role="group"
          aria-label={`Canvas: ${label}`}
          aria-describedby={helpId}
          onPointerDown={() => dispatch({ type: 'select', id: null })}
          onPointerMove={onPointerMove}
          onPointerUp={endGesture}
          onPointerCancel={endGesture}
        >
          {state.items.length === 0 && !base?.items.length && (
            <p className="stage__hint" aria-hidden="true">
              Pick stickers from the library{allowText ? ' or add some text' : ''} ✏️
            </p>
          )}
          {base?.items.map((item) => (
            <div
              key={`base-${item.id}`}
              className={`canvas-item canvas-item--${item.kind} canvas-item--locked`}
              style={itemStyle(item)}
              aria-hidden="true"
            >
              <ItemContent
                item={item}
                sticker={item.stickerId ? lookupSticker(byId, item.stickerId) : undefined}
              />
            </div>
          ))}
          {state.items.map((item) => {
            const isSelected = item.id === state.selectedId;
            return (
              <div
                key={item.id}
                className={`canvas-item canvas-item--${item.kind} ${isSelected ? 'canvas-item--selected' : ''}`}
                style={itemStyle(item)}
                role="button"
                tabIndex={disabled ? -1 : 0}
                aria-label={`${itemName(item)}${isSelected ? ', selected' : ''}`}
                aria-pressed={isSelected}
                onFocus={() => !disabled && dispatch({ type: 'select', id: item.id })}
                onKeyDown={(e) => onItemKeyDown(e, item)}
                onPointerDown={(e) => startGesture(e, item, 'move')}
                onPointerMove={onPointerMove}
                onPointerUp={endGesture}
              >
                <ItemContent
                  item={item}
                  sticker={item.stickerId ? lookupSticker(byId, item.stickerId) : undefined}
                />
                {isSelected && !disabled && (
                  <>
                    <span
                      className="canvas-item__handle canvas-item__handle--rotate"
                      aria-hidden="true"
                      onPointerDown={(e) => startGesture(e, item, 'rotate')}
                      onPointerMove={onPointerMove}
                      onPointerUp={endGesture}
                    />
                    <span
                      className="canvas-item__handle canvas-item__handle--resize"
                      aria-hidden="true"
                      onPointerDown={(e) => startGesture(e, item, 'resize')}
                      onPointerMove={onPointerMove}
                      onPointerUp={endGesture}
                    />
                  </>
                )}
              </div>
            );
          })}
        </div>

        <div className="toolbar" role="toolbar" aria-label="Edit selected item">
          <button
            type="button"
            className="btn btn--small"
            disabled={!selected || disabled}
            onClick={() => selected && update(selected, { scale: selected.scale - SCALE_STEP })}
          >
            <span aria-hidden="true">➖</span> Smaller
          </button>
          <button
            type="button"
            className="btn btn--small"
            disabled={!selected || disabled}
            onClick={() => selected && update(selected, { scale: selected.scale + SCALE_STEP })}
          >
            <span aria-hidden="true">➕</span> Bigger
          </button>
          <button
            type="button"
            className="btn btn--small"
            disabled={!selected || disabled}
            onClick={() => selected && update(selected, { rotation: selected.rotation - ROTATE_STEP })}
          >
            <span aria-hidden="true">↺</span> Rotate left
          </button>
          <button
            type="button"
            className="btn btn--small"
            disabled={!selected || disabled}
            onClick={() => selected && update(selected, { rotation: selected.rotation + ROTATE_STEP })}
          >
            <span aria-hidden="true">↻</span> Rotate right
          </button>
          <button
            type="button"
            className="btn btn--small"
            disabled={!selected || disabled}
            onClick={() => selected && dispatch({ type: 'reorder', id: selected.id, direction: 'forward' })}
          >
            Bring forward
          </button>
          <button
            type="button"
            className="btn btn--small"
            disabled={!selected || disabled}
            onClick={() => selected && dispatch({ type: 'reorder', id: selected.id, direction: 'backward' })}
          >
            Send back
          </button>
          <button
            type="button"
            className="btn btn--small btn--danger"
            disabled={!selected || disabled}
            onClick={() => selected && remove(selected)}
          >
            <span aria-hidden="true">🗑️</span> Delete
          </button>
          <span className="toolbar__spacer" />
          <button
            type="button"
            className="btn btn--small"
            disabled={state.history.length === 0 || disabled}
            onClick={() => dispatch({ type: 'undo' })}
          >
            <span aria-hidden="true">↩</span> Undo
          </button>
          <button
            type="button"
            className="btn btn--small"
            disabled={state.items.length === 0 || disabled}
            onClick={() => dispatch({ type: 'clear' })}
          >
            Clear
          </button>
        </div>
        <p className="muted small">
          {maxStickers > 0 ? (
            <strong className={stickerLimitReached ? 'editor__limit--full' : ''}>
              {addedStickers} / {maxStickers} stickers
            </strong>
          ) : (
            <>
              {state.items.length} / {MAX_ITEMS} items
            </>
          )}{' '}
          · Tip: select an item and use the arrow keys, + / −, Q / E and Delete.
        </p>
      </div>

      <div className="editor__side">
        {allowText && (
          <form
            className="card text-tool"
            onSubmit={(e) => {
              e.preventDefault();
              addText();
            }}
          >
            <h3 className="palette__title">Text</h3>
            <label htmlFor={textId} className="field-label">
              Write something
            </label>
            <input
              id={textId}
              className="input"
              value={text}
              maxLength={TEXT_MAX_LENGTH}
              onChange={(e) => setText(e.target.value)}
              disabled={disabled}
              placeholder="When the Wi-Fi dies…"
            />
            <fieldset className="swatches" disabled={disabled}>
              <legend className="field-label">Text colour</legend>
              {TEXT_COLORS.map((color) => (
                <label key={color.value} className="swatch" title={color.name}>
                  <input
                    type="radio"
                    name={`${textId}-color`}
                    value={color.value}
                    checked={textColor === color.value}
                    onChange={() => setTextColor(color.value)}
                  />
                  <span className="swatch__dot" style={{ background: color.value }} aria-hidden="true" />
                  <span className="visually-hidden">{color.name}</span>
                </label>
              ))}
            </fieldset>
            <button
              type="submit"
              className="btn btn--small btn--yellow"
              disabled={disabled || full || text.trim() === ''}
            >
              Add text
            </button>
          </form>
        )}

        <StickerPalette
          onPick={addSticker}
          disabled={disabled || full || stickerLimitReached}
          allowCustom={allowCustomStickers && !stickerPack}
          only={stickerPack}
        />
      </div>
    </div>
  );
}

import { useId, type CSSProperties } from 'react';
import {
  COLOR_SLIDER_MAX,
  colorName,
  colorTrack,
  ERASER_FACTOR,
  PEN_SIZE_MAX,
  PEN_SIZE_MIN,
  penColor,
  shadeTrack,
  type PenSettings,
} from '../lib/drawing';

interface PenToolProps {
  pen: PenSettings;
  onChange: (pen: PenSettings) => void;
  hasDrawing: boolean;
  onClearDrawing: () => void;
  /** Why nothing more can be drawn, or null. */
  problem: string | null;
  disabled?: boolean;
}

/** How big a line of this size looks on a typical canvas (about 760 px wide for 1000 units). */
const previewPx = (size: number) => Math.max(3, Math.round(size * 0.76));

/** The pen's options: pen or eraser, colour, shade and size. Drawing itself happens on the canvas. */
export function PenTool({
  pen,
  onChange,
  hasDrawing,
  onClearDrawing,
  problem,
  disabled = false,
}: PenToolProps) {
  const id = useId();
  const color = penColor(pen);
  const name = colorName(pen);
  const dot = previewPx(pen.erase ? Math.round(pen.size * ERASER_FACTOR) : pen.size);
  const track = (background: string) => ({ ['--track' as string]: background }) as CSSProperties;

  return (
    <div className="pen-tool">
      <fieldset className="pen-tool__modes" disabled={disabled}>
        <legend className="visually-hidden">Tool</legend>
        <label className={`chip pen-tool__mode ${!pen.erase ? 'is-on' : ''}`}>
          <input
            type="radio"
            className="visually-hidden"
            name={`${id}-tool`}
            checked={!pen.erase}
            onChange={() => onChange({ ...pen, erase: false })}
          />
          <span aria-hidden="true">✏️</span> Pen
        </label>
        <label className={`chip pen-tool__mode ${pen.erase ? 'is-on' : ''}`}>
          <input
            type="radio"
            className="visually-hidden"
            name={`${id}-tool`}
            checked={pen.erase}
            onChange={() => onChange({ ...pen, erase: true })}
          />
          <span aria-hidden="true">🧽</span> Eraser
        </label>
      </fieldset>

      <div className="pen-tool__preview" aria-hidden="true">
        <span
          className={`pen-tool__dot ${pen.erase ? 'pen-tool__dot--eraser' : ''}`}
          style={{ width: dot, height: dot, background: pen.erase ? undefined : color }}
        />
      </div>
      <p className="pen-tool__name" aria-live="polite">
        {pen.erase ? 'Eraser' : name}
      </p>

      <div className={`pen-tool__sliders ${pen.erase ? 'is-dimmed' : ''}`}>
        <label htmlFor={`${id}-hue`} className="field-label">
          Colour
        </label>
        <input
          id={`${id}-hue`}
          type="range"
          className="slider slider--track"
          style={track(colorTrack())}
          min={0}
          max={COLOR_SLIDER_MAX}
          step={1}
          value={pen.hue}
          aria-valuetext={name}
          disabled={disabled}
          // Choosing a colour picks the pen up again.
          onChange={(e) => onChange({ ...pen, hue: Number(e.target.value), erase: false })}
        />

        <label htmlFor={`${id}-shade`} className="field-label">
          Shade
        </label>
        <input
          id={`${id}-shade`}
          type="range"
          className="slider slider--track"
          style={track(shadeTrack(pen.hue))}
          min={0}
          max={100}
          step={1}
          value={pen.shade}
          aria-valuetext={name}
          disabled={disabled}
          onChange={(e) => onChange({ ...pen, shade: Number(e.target.value), erase: false })}
        />
      </div>

      <label htmlFor={`${id}-size`} className="field-label">
        Size <span className="muted small">· {pen.size}</span>
      </label>
      <input
        id={`${id}-size`}
        type="range"
        className="slider"
        min={PEN_SIZE_MIN}
        max={PEN_SIZE_MAX}
        step={1}
        value={pen.size}
        disabled={disabled}
        onChange={(e) => onChange({ ...pen, size: Number(e.target.value) })}
      />

      <p className="muted small">
        {pen.erase
          ? 'Rub out pen lines on the canvas. Stickers and text stay.'
          : 'Draw on the canvas with the mouse, a finger or a stylus.'}
      </p>
      {problem && (
        <p className="form-error small" role="status">
          {problem}
        </p>
      )}
      <button
        type="button"
        className="btn btn--small btn--ghost"
        disabled={disabled || !hasDrawing}
        onClick={onClearDrawing}
      >
        Clear drawing
      </button>
    </div>
  );
}

import { useId } from 'react';
import { PEN_COLORS, PEN_SIZES, type PenSettings } from '../lib/drawing';

interface PenToolProps {
  pen: PenSettings;
  onChange: (pen: PenSettings) => void;
  hasDrawing: boolean;
  onClearDrawing: () => void;
  /** Why nothing more can be drawn, or null. */
  problem: string | null;
  disabled?: boolean;
}

/** The pen's options: pen or eraser, colour and size. Drawing itself happens on the canvas. */
export function PenTool({
  pen,
  onChange,
  hasDrawing,
  onClearDrawing,
  problem,
  disabled = false,
}: PenToolProps) {
  const id = useId();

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

      <fieldset className="swatches" disabled={disabled || pen.erase}>
        <legend className="field-label">Colour</legend>
        {PEN_COLORS.map((color) => (
          <label key={color.value} className="swatch" title={color.name}>
            <input
              type="radio"
              name={`${id}-color`}
              value={color.value}
              checked={pen.color === color.value}
              onChange={() => onChange({ ...pen, color: color.value, erase: false })}
            />
            <span className="swatch__dot" style={{ background: color.value }} aria-hidden="true" />
            <span className="visually-hidden">{color.name}</span>
          </label>
        ))}
      </fieldset>

      <fieldset className="pen-tool__sizes" disabled={disabled}>
        <legend className="field-label">Size</legend>
        {PEN_SIZES.map((size) => (
          <label key={size.value} className="pen-size" title={size.name}>
            <input
              type="radio"
              name={`${id}-size`}
              value={size.value}
              checked={pen.size === size.value}
              onChange={() => onChange({ ...pen, size: size.value })}
            />
            <span className="pen-size__box" aria-hidden="true">
              <span
                className="pen-size__dot"
                style={{
                  width: `${Math.max(4, size.value / 2)}px`,
                  height: `${Math.max(4, size.value / 2)}px`,
                  background: pen.erase ? 'transparent' : pen.color,
                }}
              />
            </span>
            <span className="visually-hidden">{size.name}</span>
          </label>
        ))}
      </fieldset>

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

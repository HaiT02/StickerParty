import { useLayoutEffect, useRef } from 'react';
import { createPortal } from 'react-dom';
import { MODE_INFO, presetFacts, type Preset } from '../lib/presets';

interface ModeDetailsProps {
  id: string;
  preset: Preset;
  /** The card the details belong to; they are placed next to it. */
  anchor: HTMLElement;
}

const GAP = 12;
const MARGIN = 8;

/**
 * More about a game mode, shown next to its card while the pointer is over it or it has keyboard
 * focus. Rendered into the page body so the scrolling card grid never cuts it off.
 */
export function ModeDetails({ id, preset, anchor }: ModeDetailsProps) {
  const ref = useRef<HTMLDivElement>(null);
  const info = MODE_INFO[preset.settings.mode];

  useLayoutEffect(() => {
    const box = ref.current;
    if (!box) return;
    const card = anchor.getBoundingClientRect();
    const { width, height } = box.getBoundingClientRect();
    const fits = (left: number) => left >= MARGIN && left + width <= window.innerWidth - MARGIN;
    const clamp = (value: number, max: number) => Math.max(MARGIN, Math.min(value, max - MARGIN));

    let left = card.right + GAP;
    let top = card.top;
    if (!fits(left)) left = card.left - GAP - width;
    if (!fits(left)) {
      // No room on either side (a phone): show it under the card instead.
      left = card.left + card.width / 2 - width / 2;
      top = card.bottom + GAP;
    }
    box.style.left = `${clamp(left, window.innerWidth - width)}px`;
    box.style.top = `${clamp(top, window.innerHeight - height)}px`;
    box.style.visibility = 'visible';
  }, [anchor, preset]);

  return createPortal(
    <div ref={ref} id={id} role="tooltip" className="mode-details" style={{ visibility: 'hidden' }}>
      <div className="mode-details__head">
        <img className="mode-details__icon" src={`/stickers/${preset.icon}.svg`} alt="" />
        <div>
          <p className="mode-details__name">{preset.name}</p>
          {preset.name !== info.name && <p className="mode-details__mode">{info.name}</p>}
        </div>
      </div>
      <p className="mode-details__description">{info.description}</p>
      <ol className="mode-details__steps">
        {info.steps.map((step) => (
          <li key={step}>{step}</li>
        ))}
      </ol>
      <dl className="mode-details__facts">
        {presetFacts(preset).map((fact) => (
          <div key={fact.label} className="mode-details__fact">
            <dt>
              <span aria-hidden="true">{fact.icon}</span> {fact.label}
            </dt>
            <dd>{fact.text}</dd>
          </div>
        ))}
      </dl>
    </div>,
    document.body,
  );
}

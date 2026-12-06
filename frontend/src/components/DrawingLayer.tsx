import { useId, type ReactNode } from 'react';
import { DRAWING_HEIGHT, DRAWING_WIDTH, strokePath } from '../lib/drawing';
import type { Stroke } from '../lib/types';

/**
 * Pen strokes as SVG. An eraser stroke hides the ink drawn before it with a mask, so it never
 * rubs out stickers or text, only this layer's ink.
 */
export function DrawingLayer({ strokes }: { strokes: Stroke[] }) {
  // Ids are used in url(#…) references, so keep them to safe characters.
  const prefix = `ink${useId().replace(/[^a-zA-Z0-9_-]/g, '')}`;
  const masks: ReactNode[] = [];
  let content: ReactNode[] = [];

  strokes.forEach((stroke, i) => {
    const d = strokePath(stroke.points);
    if (!stroke.erase) {
      content.push(<path key={i} d={d} stroke={stroke.color ?? '#2B2B2B'} strokeWidth={stroke.width} />);
      return;
    }
    if (content.length === 0) return;
    const id = `${prefix}-${i}`;
    masks.push(
      <mask
        key={id}
        id={id}
        maskUnits="userSpaceOnUse"
        x={0}
        y={0}
        width={DRAWING_WIDTH}
        height={DRAWING_HEIGHT}
      >
        <rect width={DRAWING_WIDTH} height={DRAWING_HEIGHT} fill="white" />
        <path d={d} stroke="black" strokeWidth={stroke.width} />
      </mask>,
    );
    content = [
      <g key={id} mask={`url(#${id})`}>
        {content}
      </g>,
    ];
  });

  return (
    <svg
      className="drawing-layer"
      viewBox={`0 0 ${DRAWING_WIDTH} ${DRAWING_HEIGHT}`}
      fill="none"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {masks.length > 0 && <defs>{masks}</defs>}
      {content}
    </svg>
  );
}

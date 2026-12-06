import { describeComposition, itemStyle } from '../lib/composition';
import { useStickers } from '../hooks/useStickers';
import { lookupSticker } from '../lib/customStickers';
import type { Composition, CompositionItem, Sticker } from '../lib/types';
import { DrawingLayer } from './DrawingLayer';

export function ItemContent({ item, sticker }: { item: CompositionItem; sticker: Sticker | undefined }) {
  if (item.kind === 'drawing') {
    return <DrawingLayer strokes={item.strokes ?? []} />;
  }
  if (item.kind === 'text') {
    return <span className="canvas-item__text">{item.text}</span>;
  }
  if (sticker?.emoji) {
    return <span className="canvas-item__emoji">{sticker.emoji}</span>;
  }
  if (sticker?.assetPath) {
    return <img className="canvas-item__image" src={sticker.assetPath} alt="" draggable={false} />;
  }
  return <span className="canvas-item__missing">?</span>;
}

interface CompositionViewProps {
  composition: Composition;
  className?: string;
  label?: string;
}

/** Read-only rendering of a composition, used for voting, results and the telephone chain. */
export function CompositionView({ composition, className = '', label }: CompositionViewProps) {
  const { byId } = useStickers();

  return (
    <div
      className={`stage stage--readonly ${className}`}
      role="img"
      aria-label={label ?? describeComposition(composition, byId)}
    >
      {composition.items.map((item) => (
        <div key={item.id} className={`canvas-item canvas-item--${item.kind}`} style={itemStyle(item)}>
          <ItemContent
            item={item}
            sticker={item.stickerId ? lookupSticker(byId, item.stickerId) : undefined}
          />
        </div>
      ))}
    </div>
  );
}

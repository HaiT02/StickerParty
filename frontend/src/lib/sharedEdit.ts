import type { CompositionEdit, CompositionItem, Stroke, StrokeChange } from './types';

/*
 * Solo pictures can be edited by more than one person at once. A browser sends only what its
 * player changed, as an edit, and the server merges it into the picture (CompositionEdit.cs does
 * the same as `applyEdit` here):
 *   - stickers, text and new drawing layers are replaced or added whole (the last change wins),
 *   - pen strokes are added and removed one by one, so two people can draw on the same layer,
 *   - the order only moves the items the sender knew about.
 * Applying an edit twice gives the same result, so a browser can apply its own unconfirmed edit
 * again on top of a newer picture from the server.
 */

const isDrawing = (item: CompositionItem) => item.kind === 'drawing';

const strokeKey = (stroke: Stroke) => stroke.id ?? JSON.stringify(stroke);

/** `first`, then the strokes of `second` that it does not have yet. */
function union(first: Stroke[] | null | undefined, second: Stroke[] | null | undefined): Stroke[] {
  const result = [...(first ?? [])];
  const keys = new Set(result.map(strokeKey));
  for (const stroke of second ?? []) {
    const key = strokeKey(stroke);
    if (!keys.has(key)) {
      keys.add(key);
      result.push(stroke);
    }
  }
  return result;
}

export function isEmptyEdit(edit: CompositionEdit): boolean {
  return !edit.upserts?.length && !edit.removes?.length && !edit.strokes?.length && !edit.order?.length;
}

/** The picture with an edit applied, merged the way the server merges it. */
export function applyEdit(current: CompositionItem[], edit: CompositionEdit): CompositionItem[] {
  let items = [...current];

  if (edit.removes?.length) {
    const gone = new Set(edit.removes);
    items = items.filter((item) => !gone.has(item.id));
  }

  for (const upsert of edit.upserts ?? []) {
    const index = items.findIndex((item) => item.id === upsert.id);
    if (index < 0) items.push(upsert);
    else if (isDrawing(upsert) && isDrawing(items[index]!))
      items[index] = { ...upsert, strokes: union(items[index]!.strokes, upsert.strokes) };
    else items[index] = upsert;
  }

  for (const change of edit.strokes ?? []) {
    const index = items.findIndex((item) => item.id === change.itemId);
    const layer = index >= 0 ? items[index]! : null;
    if (layer && !isDrawing(layer)) continue;
    const removed = new Set(change.remove ?? []);
    const kept = (layer?.strokes ?? []).filter((s) => !s.id || !removed.has(s.id));
    const strokes = union(kept, change.add);
    if (layer) items[index] = { ...layer, strokes };
    else if (strokes.length > 0)
      items.push({ id: change.itemId, kind: 'drawing', x: 0.5, y: 0.5, scale: 1, rotation: 0, strokes });
  }

  // A layer whose strokes were all undone is gone.
  items = items.filter((item) => !isDrawing(item) || (item.strokes?.length ?? 0) > 0);

  if (edit.order?.length) {
    const byId = new Map(items.map((item) => [item.id, item]));
    const ordered = [...new Set(edit.order)].filter((id) => byId.has(id)).map((id) => byId.get(id)!);
    const named = new Set(ordered.map((item) => item.id));
    let next = 0;
    items = items.map((item) => (named.has(item.id) ? ordered[next++]! : item));
  }

  return items;
}

const sameItem = (a: CompositionItem, b: CompositionItem) => JSON.stringify(a) === JSON.stringify(b);

/** What changed from `from` to `to`, as an edit that turns `from` into `to`. */
export function diffItems(from: CompositionItem[], to: CompositionItem[]): CompositionEdit {
  const before = new Map(from.map((item) => [item.id, item]));
  const after = new Set(to.map((item) => item.id));

  const removes = from.filter((item) => !after.has(item.id)).map((item) => item.id);
  const upserts: CompositionItem[] = [];
  const strokes: StrokeChange[] = [];

  for (const item of to) {
    const old = before.get(item.id);
    if (!old) {
      upserts.push(item);
    } else if (isDrawing(old) && isDrawing(item)) {
      // Strokes never change once drawn, so a layer only gains or loses whole strokes.
      const oldKeys = new Set((old.strokes ?? []).map(strokeKey));
      const newKeys = new Set((item.strokes ?? []).map(strokeKey));
      const add = (item.strokes ?? []).filter((s) => !oldKeys.has(strokeKey(s)));
      const remove = (old.strokes ?? []).filter((s) => s.id && !newKeys.has(s.id)).map((s) => s.id!);
      if (add.length || remove.length) {
        strokes.push({
          itemId: item.id,
          ...(add.length ? { add } : {}),
          ...(remove.length ? { remove } : {}),
        });
      }
    } else if (!sameItem(old, item)) {
      upserts.push(item);
    }
  }

  const edit: CompositionEdit = {
    ...(upserts.length ? { upserts } : {}),
    ...(removes.length ? { removes } : {}),
    ...(strokes.length ? { strokes } : {}),
  };
  // The order is only sent when applying the rest would not already give it.
  const ids = to.map((item) => item.id);
  const without = applyEdit(from, edit).map((item) => item.id);
  if (without.join('\n') !== ids.join('\n')) edit.order = ids;
  return edit;
}

/** An edit without its order, for changes that should not move anything (such as undo history). */
export function withoutOrder(edit: CompositionEdit): CompositionEdit {
  const copy = { ...edit };
  delete copy.order;
  return copy;
}

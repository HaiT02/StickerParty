import { useEffect, useMemo, useReducer, useRef } from 'react';
import { applyEdit, diffItems, isEmptyEdit, withoutOrder } from '../lib/sharedEdit';
import type { CompositionEdit, CompositionItem } from '../lib/types';
import { createEditorState, editorReducer } from './compositionReducer';

/** How often changes are sent while someone keeps working (also how live it looks to others). */
const SEND_EVERY_MS = 150;

interface SharedPicture {
  version: number;
  items: CompositionItem[];
}

/**
 * Editor state for a Solo picture that the server keeps and others may change at the same time.
 *
 * Changes are sent as edits, one at a time. When a newer picture arrives from the server, what
 * others changed is merged into this editor (and into its undo history, so undo only takes back
 * this player's own steps), and this player's unsent changes are kept on top.
 */
export function useSharedEditor(picture: SharedPicture, send: (edit: CompositionEdit) => Promise<boolean>) {
  const [state, dispatch] = useReducer(editorReducer, picture.items, createEditorState);
  const stateRef = useRef(state);
  /** The latest picture from the server. */
  const server = useRef(picture.items);
  /** What the server will have once the edit on its way is applied. */
  const sent = useRef(picture.items);
  const inflight = useRef<CompositionEdit | null>(null);
  const timer = useRef<number | null>(null);
  const sendRef = useRef(send);

  useEffect(() => {
    stateRef.current = state;
    sendRef.current = send;
  });

  // Both use refs only, so they are made once.
  const { flush, schedule } = useMemo(() => {
    const flushNow = () => {
      if (timer.current !== null) window.clearTimeout(timer.current);
      timer.current = null;
      // One edit at a time; whatever changes meanwhile goes in the next one.
      if (inflight.current) return;
      const edit = diffItems(sent.current, stateRef.current.items);
      if (isEmptyEdit(edit)) return;
      inflight.current = edit;
      sent.current = applyEdit(sent.current, edit);
      void sendRef.current(edit).then((ok) => {
        inflight.current = null;
        if (!ok) {
          // Refused (a room rule, the picture is full): back to what the server has.
          sent.current = server.current;
          dispatch({ type: 'sync', items: server.current, history: stateRef.current.history });
          return;
        }
        later();
      });
    };
    const later = () => {
      if (timer.current === null) timer.current = window.setTimeout(flushNow, SEND_EVERY_MS);
    };
    return { flush: flushNow, schedule: later };
  }, []);

  // Every local change is sent shortly after.
  useEffect(() => {
    if (state.items !== sent.current) schedule();
  }, [state.items, schedule]);

  // A newer picture from the server: keep what others did and this player's unsent changes.
  useEffect(() => {
    const latest = picture.items;
    server.current = latest;
    const expected = inflight.current ? applyEdit(latest, inflight.current) : latest;
    const local = stateRef.current;
    const pending = diffItems(sent.current, local.items);
    const remote = diffItems(sent.current, expected);
    sent.current = expected;
    if (isEmptyEdit(remote)) return;
    const others = withoutOrder(remote);
    dispatch({
      type: 'sync',
      items: applyEdit(expected, pending),
      history: local.history.map((items) => applyEdit(items, others)),
    });
    // eslint-disable-next-line react-hooks/exhaustive-deps -- the version says when the picture changed
  }, [picture.version]);

  // Switching to another picture sends what is left at once.
  useEffect(() => () => flush(), [flush]);

  return [state, dispatch] as const;
}

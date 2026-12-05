import { useEffect, useReducer } from 'react';
import type { CompositionItem } from '../lib/types';
import { createEditorState, editorReducer } from './compositionReducer';

export const DRAFT_PREFIX = 'stickerParty.draft.';

/**
 * Editor state that survives a page reload (or a dropped connection) during a round:
 * the draft is kept in session storage under a key unique to the round or turn.
 */
export function useDraftEditor(draftKey: string, initialItems: CompositionItem[] = []) {
  const [state, dispatch] = useReducer(editorReducer, undefined, () => {
    try {
      const saved = sessionStorage.getItem(draftKey);
      if (saved) return createEditorState(JSON.parse(saved) as CompositionItem[]);
    } catch {
      // ignore broken drafts
    }
    return createEditorState(initialItems);
  });

  useEffect(() => {
    sessionStorage.setItem(draftKey, JSON.stringify(state.items));
  }, [draftKey, state.items]);

  // Only the current round's draft is worth keeping; drop leftovers from rounds that timed out.
  useEffect(() => {
    for (const key of Object.keys(sessionStorage)) {
      if (key.startsWith(DRAFT_PREFIX) && key !== draftKey) sessionStorage.removeItem(key);
    }
  }, [draftKey]);

  const discardDraft = () => sessionStorage.removeItem(draftKey);

  return [state, dispatch, discardDraft] as const;
}

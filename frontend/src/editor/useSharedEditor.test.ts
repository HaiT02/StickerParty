import { act, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { CompositionEdit, CompositionItem } from '../lib/types';
import { useSharedEditor } from './useSharedEditor';

const sticker = (id: string, x = 0.5): CompositionItem => ({
  id,
  kind: 'sticker',
  stickerId: 'cat',
  x,
  y: 0.5,
  scale: 1,
  rotation: 0,
});

describe('useSharedEditor', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('sends changes, keeps others’ changes and only undoes your own', async () => {
    const send = vi.fn<(edit: CompositionEdit) => Promise<boolean>>().mockResolvedValue(true);
    const { result, rerender } = renderHook(
      ({ version, items }) => useSharedEditor({ version, items }, send),
      { initialProps: { version: 0, items: [sticker('a')] } },
    );

    act(() => result.current[1]({ type: 'update', id: 'a', patch: { x: 0.9 } }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(200);
    });
    expect(send).toHaveBeenCalledWith({ upserts: [sticker('a', 0.9)] });

    // The server confirms, and someone else adds "z".
    rerender({ version: 2, items: [sticker('a', 0.9), sticker('z')] });
    expect(result.current[0].items.map((i) => i.id)).toEqual(['a', 'z']);

    // Undo takes back the move but keeps "z".
    act(() => result.current[1]({ type: 'undo' }));
    expect(result.current[0].items).toEqual([sticker('a'), sticker('z')]);
  });

  it('keeps unsent changes when someone else changes the picture', () => {
    const send = vi.fn<(edit: CompositionEdit) => Promise<boolean>>().mockResolvedValue(true);
    const { result, rerender } = renderHook(
      ({ version, items }) => useSharedEditor({ version, items }, send),
      { initialProps: { version: 0, items: [sticker('a')] } },
    );

    act(() => result.current[1]({ type: 'add', item: sticker('mine') }));
    rerender({ version: 1, items: [sticker('a'), sticker('theirs')] });

    expect(result.current[0].items.map((i) => i.id)).toEqual(['a', 'theirs', 'mine']);
  });

  it('goes back to the server’s picture when a change is refused', async () => {
    const send = vi.fn<(edit: CompositionEdit) => Promise<boolean>>().mockResolvedValue(false);
    const { result } = renderHook(() => useSharedEditor({ version: 0, items: [sticker('a')] }, send));

    act(() => result.current[1]({ type: 'add', item: sticker('b') }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(200);
    });

    expect(result.current[0].items).toEqual([sticker('a')]);
  });
});

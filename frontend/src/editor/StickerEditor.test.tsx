import { act, fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useEffect, useReducer } from 'react';
import { beforeAll, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../components/Toasts';
import type { Sticker } from '../lib/types';
import { createEditorState, editorReducer, type EditorState } from './compositionReducer';
import { StickerEditor } from './StickerEditor';

const star: Sticker = { id: 'star', name: 'Star', category: 'Shapes', assetPath: null, emoji: '⭐' };

vi.mock('../hooks/useStickers', () => ({
  useStickers: () => ({ stickers: [star], byId: new Map([['star', star]]), loading: false, error: null }),
}));
vi.mock('../lib/sound', () => ({ playSound: vi.fn() }));
vi.mock('../lib/identity', () => ({ loadGuest: () => null }));

let latest: EditorState = createEditorState();

function Harness() {
  const [state, dispatch] = useReducer(editorReducer, undefined, () => createEditorState());
  useEffect(() => {
    latest = state;
  });
  return <StickerEditor state={state} dispatch={dispatch} label="A cat" allowCustomStickers={false} />;
}

const renderEditor = () =>
  render(
    <ToastProvider>
      <Harness />
    </ToastProvider>,
  );

// jsdom has no layout: give the canvas a size and allow pointer capture.
beforeAll(() => {
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
    return this.classList.contains('stage')
      ? ({ left: 0, top: 0, width: 400, height: 300, right: 400, bottom: 300 } as DOMRect)
      : ({ left: 0, top: 0, width: 0, height: 0, right: 0, bottom: 0 } as DOMRect);
  });
  HTMLElement.prototype.setPointerCapture = vi.fn();
});

const pointer = (x: number, y: number) => ({
  pointerId: 1,
  pointerType: 'mouse',
  button: 0,
  clientX: x,
  clientY: y,
});

describe('StickerEditor', () => {
  it('switches tools with tabs and draws a pen line on the canvas', async () => {
    renderEditor();
    const user = userEvent.setup();
    expect(screen.getByRole('tab', { name: /Stickers/ })).toHaveAttribute('aria-selected', 'true');

    await user.click(screen.getByRole('tab', { name: /Pen/ }));
    fireEvent.change(screen.getByRole('slider', { name: 'Colour' }), { target: { value: '24' } });
    fireEvent.change(screen.getByRole('slider', { name: 'Shade' }), { target: { value: '50' } });
    fireEvent.change(screen.getByRole('slider', { name: /Size/ }), { target: { value: '30' } });
    expect(screen.getByRole('slider', { name: 'Colour' })).toHaveAttribute('aria-valuetext', 'Red');
    const canvas = screen.getByRole('group', { name: 'Canvas: A cat' });
    fireEvent.pointerDown(canvas, pointer(40, 30));
    fireEvent.pointerMove(canvas, pointer(200, 150));
    fireEvent.pointerUp(canvas, pointer(200, 150));

    expect(latest.items).toHaveLength(1);
    expect(latest.items[0]).toMatchObject({ kind: 'drawing' });
    expect(latest.items[0]!.strokes![0]).toMatchObject({
      color: '#FF0000',
      width: 30,
      points: [100, 75, 500, 375],
    });
    expect(canvas.querySelector('.drawing-layer path')).not.toBeNull();

    await user.click(screen.getByRole('button', { name: 'Clear drawing' }));
    expect(latest.items).toHaveLength(0);
  });

  it('moves between tool tabs with the arrow keys', async () => {
    renderEditor();
    const user = userEvent.setup();
    screen.getByRole('tab', { name: /Stickers/ }).focus();
    await user.keyboard('{ArrowRight}');
    expect(screen.getByRole('tab', { name: /Text/ })).toHaveFocus();
    expect(screen.getByLabelText('Write something')).toBeInTheDocument();
  });

  it('drops a sticker dragged from the library where the pointer lets go', async () => {
    renderEditor();
    const button = screen.getByRole('button', { name: 'Add Star' });

    fireEvent.pointerDown(button, pointer(500, 500));
    fireEvent.pointerMove(window, pointer(480, 400));
    fireEvent.pointerMove(window, pointer(100, 150));
    expect(document.querySelector('.drag-ghost')).not.toBeNull();
    await act(async () => {
      fireEvent.pointerUp(window, pointer(100, 150));
    });
    fireEvent.click(button);

    expect(latest.items).toHaveLength(1);
    expect(latest.items[0]).toMatchObject({ kind: 'sticker', stickerId: 'star', x: 0.25, y: 0.5 });
    expect(document.querySelector('.drag-ghost')).toBeNull();
  });

  it('still adds a sticker with a plain click', async () => {
    renderEditor();
    await userEvent.setup().click(screen.getByRole('button', { name: 'Add Star' }));
    expect(latest.items).toHaveLength(1);
  });
});

import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { api, ApiError } from '../lib/api';
import { lookupSticker } from '../lib/customStickers';
import { giphyUrl } from '../lib/giphy';
import type { GifPage } from '../lib/types';
import { GifPicker } from './GifPicker';

vi.mock('../lib/identity', () => ({
  loadGuest: () => ({
    userId: 'me',
    nickname: 'Robin',
    avatar: 'cat',
    token: 'token',
    expiresAt: '2099-01-01',
  }),
}));

const page: GifPage = {
  results: [
    {
      stickerId: 'giphy:DH1Au7j1gCGxGOkvUm',
      title: 'Cat Sticker',
      previewUrl: 'https://media3.giphy.com/media/x/100w.webp',
      width: 200,
      height: 150,
    },
  ],
  nextOffset: 24,
};

beforeEach(() => vi.restoreAllMocks());

describe('GifPicker', () => {
  it('shows trending stickers, searches after typing stops and adds a GIF', async () => {
    const search = vi.spyOn(api, 'searchGifs').mockResolvedValue(page);
    const onPick = vi.fn();
    const { rerender } = render(<GifPicker search="" onPick={onPick} />);

    await screen.findByRole('button', { name: 'Add Cat Sticker' });
    expect(search).toHaveBeenCalledWith('token', 'stickers', '');
    expect(screen.getByText('Powered by GIPHY')).toBeInTheDocument();

    rerender(<GifPicker search="  dancing cat " onPick={onPick} />);
    await vi.waitFor(() => expect(search).toHaveBeenLastCalledWith('token', 'stickers', 'dancing cat'));

    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'Add Cat Sticker' }));
    expect(onPick).toHaveBeenCalledWith(
      expect.objectContaining({
        id: 'giphy:DH1Au7j1gCGxGOkvUm',
        assetPath: giphyUrl('giphy:DH1Au7j1gCGxGOkvUm'),
      }),
    );
  });

  it('switches to ordinary GIFs and loads more', async () => {
    const search = vi.spyOn(api, 'searchGifs').mockResolvedValue(page);
    render(<GifPicker search="" onPick={vi.fn()} />);
    const user = userEvent.setup();

    await user.click(screen.getByRole('button', { name: 'GIFs' }));
    await vi.waitFor(() => expect(search).toHaveBeenLastCalledWith('token', 'gifs', ''));
    await user.click(await screen.findByRole('button', { name: 'Load more' }));

    expect(search).toHaveBeenLastCalledWith('token', 'gifs', '', 24);
    expect(await screen.findAllByRole('button', { name: 'Add Cat Sticker' })).toHaveLength(2);
  });

  it('explains when GIFs are turned off on the server', async () => {
    vi.spyOn(api, 'searchGifs').mockRejectedValue(
      new ApiError('GIFs are not set up on this server.', 503, 'gifs_unavailable'),
    );
    render(<GifPicker search="" onPick={vi.fn()} />);

    expect(await screen.findByRole('alert')).toHaveTextContent('GIFs are not set up on this server.');
  });
});

describe('GIPHY sticker ids', () => {
  it('turn into a picture on GIPHY that only uses the id', () => {
    expect(giphyUrl('giphy:DH1Au7j1gCGxGOkvUm')).toBe(
      'https://i.giphy.com/media/DH1Au7j1gCGxGOkvUm/200w.webp',
    );
    expect(giphyUrl('giphy:../evil')).toBe('https://i.giphy.com/media/evil/200w.webp');
    expect(lookupSticker(new Map(), 'giphy:DH1Au7j1gCGxGOkvUm')).toMatchObject({
      name: 'GIF',
      category: 'GIFs',
    });
  });
});

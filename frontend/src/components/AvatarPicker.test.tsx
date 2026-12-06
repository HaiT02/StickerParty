import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import type { AvatarOption } from '../lib/types';
import { AvatarBadge } from './AvatarBadge';
import { AvatarPicker } from './AvatarPicker';

const avatars: AvatarOption[] = [
  {
    id: 'speedy-wheels',
    name: 'Speedy Wheels',
    description: 'A wheelchair racer in a sweatband, with streamers on the push handles.',
    assetPath: '/avatars/speedy-wheels.svg',
  },
  {
    id: 'toaster-bot',
    name: 'Toaster Bot',
    description: 'A robot toaster with two slices of toast popping out of its head.',
    assetPath: '/avatars/toaster-bot.svg',
  },
  { id: 'cat', name: 'Cat', description: 'The cat sticker.', assetPath: '/stickers/cat.svg' },
];

function Harness({ initial = 'speedy-wheels' }: { initial?: string }) {
  const [value, setValue] = useState(initial);
  return <AvatarPicker avatars={avatars} value={value} onChange={setValue} />;
}

describe('AvatarPicker', () => {
  it('shows the name and what the character looks like', () => {
    render(<Harness />);

    expect(screen.getByText('Speedy Wheels')).toBeInTheDocument();
    expect(screen.getByText(/wheelchair racer/)).toBeInTheDocument();
  });

  it('picks any character from the grid of all characters', async () => {
    const user = userEvent.setup();
    render(<Harness />);

    await user.click(screen.getByRole('button', { name: 'See all 3 characters' }));
    const grid = screen.getByRole('list');
    expect(within(grid).getByRole('button', { name: 'Speedy Wheels' })).toHaveAttribute(
      'aria-pressed',
      'true',
    );
    expect(within(grid).getByRole('button', { name: 'Toaster Bot' })).toHaveAccessibleDescription(
      /robot toaster/,
    );

    await user.click(within(grid).getByRole('button', { name: 'Toaster Bot' }));

    expect(screen.queryByRole('list')).not.toBeInTheDocument();
    expect(screen.getByText('Toaster Bot')).toBeInTheDocument();
  });
});

describe('AvatarBadge', () => {
  it('draws portraits from /avatars and the original characters from /stickers', () => {
    const { container } = render(
      <>
        <AvatarBadge avatar="paper-pirate" />
        <AvatarBadge avatar="frog" />
      </>,
    );
    const [portrait, sticker] = container.querySelectorAll('img');

    expect(portrait).toHaveAttribute('src', '/avatars/paper-pirate.svg');
    expect(portrait).toHaveClass('avatar__image--portrait');
    expect(sticker).toHaveAttribute('src', '/stickers/frog.svg');
    expect(sticker).not.toHaveClass('avatar__image--portrait');
  });
});

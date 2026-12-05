import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it } from 'vitest';
import { setSoundEnabled } from '../lib/sound';
import { SoundToggle } from './SoundToggle';

describe('SoundToggle', () => {
  afterEach(() => setSoundEnabled(true));

  it('turns sound effects off and on and remembers the choice', async () => {
    const user = userEvent.setup();
    render(<SoundToggle />);
    const button = screen.getByRole('button', { name: 'Sound effects' });
    expect(button).toHaveAttribute('aria-pressed', 'true');

    await user.click(button);
    expect(button).toHaveAttribute('aria-pressed', 'false');
    expect(localStorage.getItem('stickerParty.sound')).toBe('off');

    await user.click(button);
    expect(button).toHaveAttribute('aria-pressed', 'true');
    expect(localStorage.getItem('stickerParty.sound')).toBe('on');
  });
});

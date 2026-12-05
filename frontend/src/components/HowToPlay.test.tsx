import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { HowToPlay } from './HowToPlay';

describe('HowToPlay', () => {
  it('moves between steps with the arrows and the dots', async () => {
    const user = userEvent.setup();
    render(<HowToPlay autoPlay={false} />);

    expect(screen.getByRole('heading', { name: /^1\./ })).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Next step' }));
    expect(screen.getByRole('heading', { name: /^2\./ })).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /^Step 5:/ }));
    expect(screen.getByRole('heading', { name: /^5\./ })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Step 5:/ })).toHaveAttribute('aria-current', 'step');

    await user.click(screen.getByRole('button', { name: 'Previous step' }));
    expect(screen.getByRole('heading', { name: /^4\./ })).toBeInTheDocument();
  });

  it('can stop the automatic slides', async () => {
    const user = userEvent.setup();
    render(<HowToPlay />);

    await user.click(screen.getByRole('button', { name: 'Stop automatic slides' }));

    expect(screen.getByRole('button', { name: 'Play slides automatically' })).toBeInTheDocument();
  });
});

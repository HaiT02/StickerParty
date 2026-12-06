import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { PlayStartsAtContext } from '../hooks/useCountdown';
import { Countdown } from './Countdown';

describe('Countdown', () => {
  it('stays at the full round length while the start countdown runs', () => {
    const now = new Date();
    const playStartsAt = new Date(now.getTime() + 3000).toISOString();
    const endsAt = new Date(now.getTime() + 93000).toISOString();

    render(
      <PlayStartsAtContext.Provider value={playStartsAt}>
        <Countdown endsAt={endsAt} serverNow={now.toISOString()} />
      </PlayStartsAtContext.Provider>,
    );

    expect(screen.getByRole('timer')).toHaveTextContent('1:30');
  });

  it('counts the whole time left when there is no start countdown', () => {
    const now = new Date();
    const endsAt = new Date(now.getTime() + 93000).toISOString();

    render(<Countdown endsAt={endsAt} serverNow={now.toISOString()} />);

    expect(screen.getByRole('timer')).toHaveTextContent('1:33');
  });
});

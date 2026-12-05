import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { StartView } from './StartView';

function setup(props: Partial<Parameters<typeof StartView>[0]> = {}) {
  const onCreate = vi.fn().mockResolvedValue(undefined);
  const onJoin = vi.fn().mockResolvedValue(undefined);
  render(<StartView onCreate={onCreate} onJoin={onJoin} {...props} />);
  return { onCreate, onJoin, user: userEvent.setup() };
}

describe('StartView', () => {
  it('asks for a nickname in text before creating a room', async () => {
    const { onCreate, user } = setup();

    await user.click(screen.getByRole('button', { name: 'Create a room' }));

    expect(screen.getByText('Please enter a nickname.')).toBeInTheDocument();
    expect(screen.getByLabelText('Your nickname')).toHaveAttribute('aria-invalid', 'true');
    expect(onCreate).not.toHaveBeenCalled();
  });

  it('creates a room with a trimmed nickname', async () => {
    const { onCreate, user } = setup();

    await user.type(screen.getByLabelText('Your nickname'), '  Alex  ');
    await user.click(screen.getByRole('button', { name: 'Create a room' }));

    expect(onCreate).toHaveBeenCalledWith('Alex');
  });

  it('validates the room code format before joining', async () => {
    const { onJoin, user } = setup();

    await user.type(screen.getByLabelText('Your nickname'), 'Sam');
    await user.type(screen.getByLabelText('Room code'), 'ab1');
    await user.click(screen.getByRole('button', { name: 'Join room' }));

    expect(screen.getByText(/Room codes are 5 letters or digits/)).toBeInTheDocument();
    expect(onJoin).not.toHaveBeenCalled();
  });

  it('joins with an upper-cased code from an invite link', async () => {
    const { onJoin, user } = setup({ invitedCode: 'K7QXM' });

    expect(screen.getByText(/invited to room/)).toBeInTheDocument();
    await user.type(screen.getByLabelText('Your nickname'), 'Sam');
    await user.click(screen.getByRole('button', { name: 'Join room' }));

    expect(onJoin).toHaveBeenCalledWith('Sam', 'K7QXM');
  });

  it('shows server errors as an alert', async () => {
    const { user } = setup({ onCreate: vi.fn().mockRejectedValue(new Error('This room is full.')) });

    await user.type(screen.getByLabelText('Your nickname'), 'Sam');
    await user.click(screen.getByRole('button', { name: 'Create a room' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('This room is full.');
  });
});

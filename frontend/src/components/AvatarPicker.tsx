import { useId } from 'react';
import type { AvatarOption } from '../lib/types';
import { AvatarBadge } from './AvatarBadge';

interface AvatarPickerProps {
  avatars: AvatarOption[];
  value: string;
  onChange: (avatar: string) => void;
}

/** Big character portrait with previous/next arrows and a dice button for a random pick. */
export function AvatarPicker({ avatars, value, onChange }: AvatarPickerProps) {
  const nameId = useId();
  const index = Math.max(
    0,
    avatars.findIndex((a) => a.id === value),
  );
  const current = avatars[index];
  const ready = avatars.length > 1;

  const step = (delta: number) => {
    const next = avatars[(index + delta + avatars.length) % avatars.length];
    if (next) onChange(next.id);
  };

  const shuffle = () => {
    const others = avatars.filter((a) => a.id !== value);
    const pick = others[Math.floor(Math.random() * others.length)];
    if (pick) onChange(pick.id);
  };

  return (
    <div className="avatar-picker" role="group" aria-labelledby={nameId}>
      <button
        type="button"
        className="icon-btn avatar-picker__arrow"
        onClick={() => step(-1)}
        disabled={!ready}
        aria-label="Previous character"
      >
        <span aria-hidden="true">◀</span>
      </button>

      <div className="avatar-picker__portrait">
        <AvatarBadge avatar={value} size="large" />
        <button
          type="button"
          className="icon-btn avatar-picker__dice"
          onClick={shuffle}
          disabled={!ready}
          aria-label="Random character"
          title="Random character"
        >
          <span aria-hidden="true">🎲</span>
        </button>
      </div>

      <button
        type="button"
        className="icon-btn avatar-picker__arrow"
        onClick={() => step(1)}
        disabled={!ready}
        aria-label="Next character"
      >
        <span aria-hidden="true">▶</span>
      </button>

      <p id={nameId} className="avatar-picker__name" aria-live="polite">
        <span className="visually-hidden">Your character: </span>
        {current?.name ?? value}
      </p>
    </div>
  );
}

import { useSoundEnabled } from '../hooks/useSound';
import { playSound, setSoundEnabled } from '../lib/sound';

/** Turns the sound effects on or off. The choice is remembered on the device. */
export function SoundToggle({ className = '' }: { className?: string }) {
  const on = useSoundEnabled();

  return (
    <button
      type="button"
      className={`icon-btn icon-btn--large ${className}`}
      aria-label="Sound effects"
      aria-pressed={on}
      title={on ? 'Sound effects on' : 'Sound effects off'}
      onClick={() => {
        setSoundEnabled(!on);
        if (!on) playSound('pop');
      }}
    >
      <span aria-hidden="true">{on ? '🔊' : '🔇'}</span>
    </button>
  );
}

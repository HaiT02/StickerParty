/** "3, 2, 1, Go!" over the game when a match starts. Each number is slapped down like a sticker. */
export function StartCountdown({ beat, modeName }: { beat: number; modeName: string }) {
  const label = beat === 0 ? 'Go!' : String(beat);

  return (
    <div className="start-countdown">
      <p className="start-countdown__mode" aria-hidden="true">
        {modeName}
      </p>
      {/* A new key restarts the animation for every number. */}
      <span
        key={beat}
        className={`start-countdown__sticker start-countdown__sticker--${beat}`}
        aria-hidden="true"
      >
        {label}
      </span>
      <p className="visually-hidden" role="status" aria-live="assertive">
        {beat === 0 ? 'Go!' : `${modeName} starts in ${beat}`}
      </p>
    </div>
  );
}

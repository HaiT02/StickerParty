import { useEffect, useId, useState } from 'react';

interface Step {
  title: string;
  text: string;
  /** Sticker ids arranged as a small collage illustration. */
  art: [string, string, string];
}

const HOW_TO_PLAY_STEPS: Step[] = [
  {
    title: 'Gather your crew',
    text: 'Create a room and share the code or invite link. Hop on a voice call — it is twice the fun.',
    art: ['speech', 'smiley', 'sunglasses'],
  },
  {
    title: 'Get a silly prompt',
    text: 'Everyone gets the same prompt, like “The tiniest disaster”.',
    art: ['lightning', 'omg', 'cloud'],
  },
  {
    title: 'Stick it together',
    text: 'Drag, resize and rotate stickers and add text before the timer runs out.',
    art: ['cat', 'pizza', 'star'],
  },
  {
    title: 'Vote in secret',
    text: 'All creations are anonymous. Pick the funniest one, just not your own!',
    art: ['eyes', 'heart', 'wow'],
  },
  {
    title: 'Crown the champion',
    text: 'Votes become points. After the last round the best sticker artist takes the trophy.',
    art: ['trophy', 'crown', 'lol'],
  },
  {
    title: 'Or play Sticker Telephone',
    text: 'Pass one picture around. Each player only sees the last version, then the whole story is revealed.',
    art: ['rainbow', 'ghost', 'rocket'],
  },
];

const SLIDE_MS = 7000;

function prefersReducedMotion(): boolean {
  return (
    typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches
  );
}

interface HowToPlayProps {
  /** Rotate through the steps automatically (paused on hover, focus or with the pause button). */
  autoPlay?: boolean;
  /** Hide the visible title when the surrounding dialog already has one. */
  showTitle?: boolean;
}

/** "How to play" carousel following the WAI-ARIA carousel pattern. */
export function HowToPlay({ autoPlay = true, showTitle = true }: HowToPlayProps) {
  const titleId = useId();
  const [index, setIndex] = useState(0);
  const [playing, setPlaying] = useState(() => autoPlay && !prefersReducedMotion());
  const [hovered, setHovered] = useState(false);
  const [focused, setFocused] = useState(false);
  const rotating = playing && !hovered && !focused;

  useEffect(() => {
    if (!rotating) return;
    const timer = window.setTimeout(() => setIndex((i) => (i + 1) % HOW_TO_PLAY_STEPS.length), SLIDE_MS);
    return () => window.clearTimeout(timer);
  }, [rotating, index]);

  const go = (next: number) => setIndex((next + HOW_TO_PLAY_STEPS.length) % HOW_TO_PLAY_STEPS.length);
  const step = HOW_TO_PLAY_STEPS[index]!;

  return (
    <section
      className="how-to"
      aria-roledescription="carousel"
      aria-labelledby={titleId}
      onMouseEnter={() => setHovered(true)}
      onMouseLeave={() => setHovered(false)}
      onFocus={() => setFocused(true)}
      onBlur={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget)) setFocused(false);
      }}
    >
      <h2 id={titleId} className={showTitle ? 'how-to__title' : 'visually-hidden'}>
        How to play
      </h2>

      {/* Announce changes only when the user moves the carousel, not while it rotates by itself. */}
      <div className="how-to__viewport" aria-live={rotating ? 'off' : 'polite'}>
        <div
          key={index}
          className="how-to__slide"
          role="group"
          aria-roledescription="slide"
          aria-label={`${index + 1} of ${HOW_TO_PLAY_STEPS.length}`}
        >
          <div className="how-to__art" aria-hidden="true">
            {step.art.map((sticker, i) => (
              <img
                key={sticker}
                className={`how-to__sticker how-to__sticker--${i}`}
                src={`/stickers/${sticker}.svg`}
                alt=""
              />
            ))}
          </div>
          <h3 className="how-to__step-title">
            {index + 1}. {step.title}
          </h3>
          <p className="how-to__text">{step.text}</p>
        </div>
      </div>

      <div className="how-to__controls">
        <button type="button" className="icon-btn" onClick={() => go(index - 1)} aria-label="Previous step">
          <span aria-hidden="true">◀</span>
        </button>
        <ol className="how-to__dots">
          {HOW_TO_PLAY_STEPS.map((s, i) => (
            <li key={s.title}>
              <button
                type="button"
                className={`how-to__dot ${i === index ? 'how-to__dot--active' : ''} ${i === index && rotating ? 'how-to__dot--timing' : ''}`}
                style={{ ['--slide-ms' as string]: `${SLIDE_MS}ms` }}
                onClick={() => go(i)}
                aria-label={`Step ${i + 1}: ${s.title}`}
                aria-current={i === index ? 'step' : undefined}
              />
            </li>
          ))}
        </ol>
        <button type="button" className="icon-btn" onClick={() => go(index + 1)} aria-label="Next step">
          <span aria-hidden="true">▶</span>
        </button>
        {autoPlay && (
          <button
            type="button"
            className="icon-btn how-to__pause"
            onClick={() => setPlaying((p) => !p)}
            aria-label={playing ? 'Stop automatic slides' : 'Play slides automatically'}
          >
            <span aria-hidden="true">{playing ? '⏸' : '⏵'}</span>
          </button>
        )}
      </div>
    </section>
  );
}

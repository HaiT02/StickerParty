/** Decorative hand-drawn doodles around the page edges. Hidden from assistive tech. */
export function Doodles() {
  const stroke = {
    fill: 'none',
    stroke: '#2B2B2B',
    strokeWidth: 3,
    strokeLinecap: 'round',
    strokeLinejoin: 'round',
  } as const;
  return (
    <div className="doodles" aria-hidden="true">
      <svg className="doodle doodle--top-left" viewBox="0 0 120 120">
        <path {...stroke} d="M20 60c10-30 50-40 60-10s-30 40-40 20 20-40 50-30" />
        <path {...stroke} stroke="#E8574C" d="M90 20l6 12 13 2-10 9 3 13-12-7-12 7 3-13-10-9 13-2z" />
      </svg>
      <svg className="doodle doodle--top-right" viewBox="0 0 120 120">
        <path {...stroke} d="M30 90c20-10 30-40 20-60M50 30c20 10 40 30 40 60" />
        <circle {...stroke} stroke="#1F5FBF" cx="80" cy="30" r="12" />
        <path {...stroke} d="M15 30h14M22 23v14" />
      </svg>
      <svg className="doodle doodle--bottom-left" viewBox="0 0 120 120">
        <path {...stroke} stroke="#2E7D4F" d="M20 100c10-20 10-40 30-50s40 0 50-20" />
        <path {...stroke} d="M85 90l10 10M95 90l-10 10" />
      </svg>
      <svg className="doodle doodle--bottom-right" viewBox="0 0 120 120">
        <path {...stroke} d="M30 80c0-20 30-20 30 0s30 20 30 0" />
        <path {...stroke} stroke="#E8574C" d="M60 30c-8-12-26-4-16 10l16 14 16-14c10-14-8-22-16-10z" />
      </svg>
    </div>
  );
}

export function Logo({ size = 'small' }: { size?: 'small' | 'large' }) {
  return (
    <span className={`logo logo--${size}`}>
      <span className="logo__star" aria-hidden="true">
        ★
      </span>
      Sticker Party
    </span>
  );
}

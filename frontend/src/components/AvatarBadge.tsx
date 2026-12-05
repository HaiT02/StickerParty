interface AvatarBadgeProps {
  avatar: string;
  size?: 'small' | 'medium' | 'large';
  className?: string;
}

/** A player's character in a round frame. Decorative: the nickname next to it carries the meaning. */
export function AvatarBadge({ avatar, size = 'medium', className = '' }: AvatarBadgeProps) {
  return (
    <span className={`avatar avatar--${size} ${className}`} aria-hidden="true">
      <img className="avatar__image" src={`/stickers/${avatar}.svg`} alt="" draggable={false} />
    </span>
  );
}

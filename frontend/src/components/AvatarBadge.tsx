import { avatarImageSrc, isPortraitAvatar } from '../lib/avatars';

interface AvatarBadgeProps {
  avatar: string;
  size?: 'small' | 'medium' | 'large';
  className?: string;
}

/** A player's character in a round frame. Decorative: the nickname next to it carries the meaning. */
export function AvatarBadge({ avatar, size = 'medium', className = '' }: AvatarBadgeProps) {
  const portrait = isPortraitAvatar(avatar) ? ' avatar__image--portrait' : '';
  return (
    <span className={`avatar avatar--${size} ${className}`} aria-hidden="true">
      <img className={`avatar__image${portrait}`} src={avatarImageSrc(avatar)} alt="" draggable={false} />
    </span>
  );
}

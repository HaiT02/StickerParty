import { playerStatus } from '../lib/playerStatus';
import type { Player, RoomPhase } from '../lib/types';
import { AvatarBadge } from './AvatarBadge';

interface PlayerListProps {
  players: Player[];
  youId: string;
  phase: RoomPhase;
  showScores?: boolean;
  /** Free seats to draw after the players (lobby only). Purely visual: the heading has the count. */
  emptySlots?: number;
}

export function PlayerList({ players, youId, phase, showScores = false, emptySlots = 0 }: PlayerListProps) {
  const visible = players.filter((p) => !p.hasLeft || phase !== 'lobby');

  return (
    <ul className="player-list" aria-label="Players">
      {visible.map((player) => {
        const status = playerStatus(player, phase);
        const isYou = player.id === youId;
        return (
          <li
            key={player.id}
            className={`player-list__item ${player.isConnected ? '' : 'player-list__item--offline'} ${isYou ? 'player-list__item--you' : ''}`}
          >
            <AvatarBadge avatar={player.avatar} size="small" />
            <span className="player-list__name">
              {player.nickname}
              {isYou && <span className="muted"> (you)</span>}
            </span>
            {player.isHost && (
              <span className="badge badge--host">
                <span aria-hidden="true">👑</span> Host
              </span>
            )}
            <span className="player-list__status">
              <span aria-hidden="true">{status.icon}</span> {status.text}
            </span>
            {showScores && <span className="player-list__score">{player.score} pts</span>}
          </li>
        );
      })}
      {Array.from({ length: emptySlots }, (_, i) => (
        <li key={`empty-${i}`} className="player-list__item player-list__item--empty" aria-hidden="true">
          <span className="avatar avatar--small avatar--empty" />
          <span className="player-list__name">Empty seat</span>
        </li>
      ))}
    </ul>
  );
}

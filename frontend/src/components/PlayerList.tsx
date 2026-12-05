import { playerStatus } from '../lib/playerStatus';
import type { Player, RoomPhase } from '../lib/types';

interface PlayerListProps {
  players: Player[];
  youId: string;
  phase: RoomPhase;
  showScores?: boolean;
}

export function PlayerList({ players, youId, phase, showScores = false }: PlayerListProps) {
  const visible = players.filter((p) => !p.hasLeft || phase !== 'lobby');

  return (
    <ul className="player-list" aria-label="Players">
      {visible.map((player) => {
        const status = playerStatus(player, phase);
        return (
          <li
            key={player.id}
            className={`player-list__item ${player.isConnected ? '' : 'player-list__item--offline'}`}
          >
            <span className="player-list__avatar" aria-hidden="true">
              {player.nickname.slice(0, 1).toUpperCase()}
            </span>
            <span className="player-list__name">
              {player.nickname}
              {player.id === youId && <span className="muted"> (you)</span>}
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
    </ul>
  );
}

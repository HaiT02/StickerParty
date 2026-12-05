import { useEffect, useId, useState } from 'react';
import { PlayerList } from '../components/PlayerList';
import { useToasts } from '../components/Toasts';
import type { GameActions } from '../hooks/useGameSession';
import { api } from '../lib/api';
import { inviteLink } from '../lib/identity';
import {
  SETTINGS_LIMITS,
  type GameMode,
  type MatchSummary,
  type RoomSettings,
  type RoomState,
} from '../lib/types';

interface LobbyViewProps {
  room: RoomState;
  actions: GameActions;
}

const range = (min: number, max: number) => Array.from({ length: max - min + 1 }, (_, i) => min + i);

export function LobbyView({ room, actions }: LobbyViewProps) {
  const isHost = room.hostId === room.youId;
  const connectedPlayers = room.players.filter((p) => p.isConnected && !p.hasLeft).length;
  const canStart = isHost && connectedPlayers >= 2;

  return (
    <div className="lobby">
      <div className="lobby__column">
        <RoomCodeCard code={room.code} />
        <section className="card" aria-labelledby="players-title">
          <h3 id="players-title">
            Players{' '}
            <span className="muted">
              ({room.players.length}/{room.settings.maxPlayers})
            </span>
          </h3>
          <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
          {connectedPlayers < 2 && <p className="muted">Waiting for at least one more player to join…</p>}
        </section>
      </div>

      <div className="lobby__column">
        <SettingsForm settings={room.settings} isHost={isHost} onChange={actions.updateSettings} />

        <div className="lobby__start">
          {isHost ? (
            <>
              <button
                type="button"
                className="btn btn--primary btn--large"
                disabled={!canStart}
                onClick={() => void actions.startMatch()}
              >
                Start the match
              </button>
              {!canStart && <p className="muted">You need at least 2 connected players to start.</p>}
            </>
          ) : (
            <p className="waiting-note">
              <span aria-hidden="true">⏳</span> Waiting for the host to start the match…
            </p>
          )}
          <button type="button" className="btn btn--ghost" onClick={() => void actions.leaveRoom()}>
            Leave room
          </button>
        </div>

        <MatchHistory code={room.code} />
      </div>
    </div>
  );
}

function RoomCodeCard({ code }: { code: string }) {
  const { showInfo, showError } = useToasts();

  const copy = async (text: string, what: string) => {
    try {
      await navigator.clipboard.writeText(text);
      showInfo(`${what} copied!`);
    } catch {
      showError(`Could not copy. The ${what.toLowerCase()} is: ${text}`);
    }
  };

  return (
    <section className="card card--tape room-code" aria-labelledby="room-code-title">
      <h3 id="room-code-title">Room code</h3>
      <p className="room-code__value" aria-label={`Room code ${code.split('').join(' ')}`}>
        {code}
      </p>
      <div className="room-code__actions">
        <button type="button" className="btn btn--small" onClick={() => void copy(code, 'Room code')}>
          <span aria-hidden="true">📋</span> Copy code
        </button>
        <button
          type="button"
          className="btn btn--small btn--yellow"
          onClick={() => void copy(inviteLink(code), 'Invite link')}
        >
          <span aria-hidden="true">🔗</span> Copy invite link
        </button>
      </div>
    </section>
  );
}

interface SettingsFormProps {
  settings: RoomSettings;
  isHost: boolean;
  onChange: (settings: RoomSettings) => Promise<void>;
}

function SettingsForm({ settings, isHost, onChange }: SettingsFormProps) {
  const id = useId();
  const update = (patch: Partial<RoomSettings>) => void onChange({ ...settings, ...patch });
  const telephone = settings.mode === 'telephone';

  const modes: { value: GameMode; title: string; description: string }[] = [
    {
      value: 'competitive',
      title: 'Competitive',
      description: 'Same prompt for everyone, then vote for the best.',
    },
    { value: 'telephone', title: 'Sticker Telephone', description: 'Take turns adding to one shared story.' },
  ];

  return (
    <section className="card settings" aria-labelledby={`${id}-title`}>
      <h3 id={`${id}-title`}>Match settings</h3>
      {!isHost && <p className="muted">Only the host can change these.</p>}
      <fieldset className="settings__fieldset" disabled={!isHost}>
        <fieldset className="mode-picker">
          <legend className="field-label">Game mode</legend>
          {modes.map((mode) => (
            <label
              key={mode.value}
              className={`mode-option ${settings.mode === mode.value ? 'mode-option--active' : ''}`}
            >
              <input
                type="radio"
                name={`${id}-mode`}
                value={mode.value}
                checked={settings.mode === mode.value}
                onChange={() => update({ mode: mode.value })}
                aria-labelledby={`${id}-${mode.value}-title`}
                aria-describedby={`${id}-${mode.value}-description`}
              />
              <span id={`${id}-${mode.value}-title`} className="mode-option__title">
                {mode.title}
              </span>
              <span id={`${id}-${mode.value}-description`} className="mode-option__description">
                {mode.description}
              </span>
            </label>
          ))}
        </fieldset>

        <div className="settings__grid">
          <label className="field">
            <span className="field-label">{telephone ? 'Laps around the table' : 'Rounds'}</span>
            <select
              className="input"
              value={settings.rounds}
              onChange={(e) => update({ rounds: Number(e.target.value) })}
            >
              {range(SETTINGS_LIMITS.rounds.min, SETTINGS_LIMITS.rounds.max).map((n) => (
                <option key={n} value={n}>
                  {n}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            <span className="field-label">{telephone ? 'Time per turn' : 'Creation time'}</span>
            <select
              className="input"
              value={settings.creationSeconds}
              onChange={(e) => update({ creationSeconds: Number(e.target.value) })}
            >
              {SETTINGS_LIMITS.creationSeconds.map((s) => (
                <option key={s} value={s}>
                  {s} seconds
                </option>
              ))}
            </select>
          </label>
          {!telephone && (
            <label className="field">
              <span className="field-label">Voting time</span>
              <select
                className="input"
                value={settings.votingSeconds}
                onChange={(e) => update({ votingSeconds: Number(e.target.value) })}
              >
                {SETTINGS_LIMITS.votingSeconds.map((s) => (
                  <option key={s} value={s}>
                    {s} seconds
                  </option>
                ))}
              </select>
            </label>
          )}
          <label className="field">
            <span className="field-label">Max players</span>
            <select
              className="input"
              value={settings.maxPlayers}
              onChange={(e) => update({ maxPlayers: Number(e.target.value) })}
            >
              {range(SETTINGS_LIMITS.maxPlayers.min, SETTINGS_LIMITS.maxPlayers.max).map((n) => (
                <option key={n} value={n}>
                  {n}
                </option>
              ))}
            </select>
          </label>
        </div>
      </fieldset>
    </section>
  );
}

function MatchHistory({ code }: { code: string }) {
  const [matches, setMatches] = useState<MatchSummary[] | null>(null);

  useEffect(() => {
    let cancelled = false;
    api
      .getMatches(code)
      .then((m) => !cancelled && setMatches(m))
      .catch(() => !cancelled && setMatches([]));
    return () => {
      cancelled = true;
    };
  }, [code]);

  if (!matches || matches.length === 0) return null;

  return (
    <section className="card history" aria-labelledby="history-title">
      <h3 id="history-title">Earlier matches in this room</h3>
      <ul className="history__list">
        {matches.map((match) => {
          const winners = match.standings.filter((s) => s.placement === 1).map((s) => s.nickname);
          return (
            <li key={match.matchId}>
              <span className="badge">{match.mode === 'telephone' ? 'Telephone' : 'Competitive'}</span>{' '}
              {match.mode === 'telephone' ? (
                <span>{match.standings.length} players told a story together</span>
              ) : (
                <span>
                  <span aria-hidden="true">🏆</span> {winners.join(' & ')} won with{' '}
                  {match.standings[0]?.score ?? 0} points
                </span>
              )}{' '}
              <span className="muted small">
                {new Date(match.endedAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );
}

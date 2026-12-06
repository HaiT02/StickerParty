import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { Dialog } from '../components/Dialog';
import { ModeDetails } from '../components/ModeDetails';
import { MyStickersButton } from '../components/MyStickersButton';
import { PlayerList } from '../components/PlayerList';
import { QrCodeDialog } from '../components/QrCodeDialog';
import { TabPanel, Tabs } from '../components/Tabs';
import { useToasts } from '../components/Toasts';
import type { GameActions } from '../hooks/useGameSession';
import { api } from '../lib/api';
import { inviteLink, loadGuest } from '../lib/identity';
import {
  applyPreset,
  findPreset,
  canPlayersWritePrompts,
  isScored,
  isUntimed,
  minPlayersFor,
  MODE_INFO,
  parsePrompts,
  PRESETS,
  type Preset,
} from '../lib/presets';
import { SETTINGS_LIMITS, type MatchSummary, type RoomSettings, type RoomState } from '../lib/types';

interface LobbyViewProps {
  room: RoomState;
  actions: GameActions;
}

type SettingsTab = 'mode' | 'custom' | 'history';

const range = (min: number, max: number) => Array.from({ length: max - min + 1 }, (_, i) => min + i);

export function LobbyView({ room, actions }: LobbyViewProps) {
  const isHost = room.hostId === room.youId;
  const players = room.players.filter((p) => !p.hasLeft);
  const connectedPlayers = players.filter((p) => p.isConnected).length;
  const minPlayers = minPlayersFor(room.settings.mode);
  const canStart = isHost && connectedPlayers >= minPlayers;
  const [tab, setTab] = useState<SettingsTab>('mode');
  const [confirmLeave, setConfirmLeave] = useState(false);
  const tabsId = useId();
  const sizeId = useId();
  const [guest] = useState(loadGuest);

  return (
    <div className="lobby">
      <div className="lobby__topbar">
        <button type="button" className="btn btn--ghost btn--small" onClick={() => setConfirmLeave(true)}>
          <span aria-hidden="true">◀</span> Back
        </button>
        <MyStickersButton guest={guest} />
      </div>

      <div className="lobby__layout">
        <section className="card lobby__players" aria-labelledby="players-title">
          <h2 id="players-title" className="lobby__panel-title">
            Players {players.length}/{room.settings.maxPlayers}
          </h2>
          {isHost && (
            <div className="field lobby__size">
              <label htmlFor={sizeId} className="field-label">
                Room size
              </label>
              <select
                id={sizeId}
                className="input"
                value={room.settings.maxPlayers}
                onChange={(e) =>
                  void actions.updateSettings({ ...room.settings, maxPlayers: Number(e.target.value) })
                }
              >
                {range(
                  Math.max(SETTINGS_LIMITS.maxPlayers.min, players.length),
                  SETTINGS_LIMITS.maxPlayers.max,
                ).map((n) => (
                  <option key={n} value={n}>
                    {n} players
                  </option>
                ))}
              </select>
            </div>
          )}
          <div className="lobby__player-scroll">
            <PlayerList
              players={room.players}
              youId={room.youId}
              phase={room.phase}
              emptySlots={Math.max(0, room.settings.maxPlayers - players.length)}
            />
          </div>
        </section>

        <section className="lobby__settings" aria-label="Match settings">
          <Tabs
            label="Match settings"
            idPrefix={tabsId}
            selected={tab}
            onSelect={setTab}
            tabs={[
              { id: 'mode', label: 'Game mode' },
              { id: 'custom', label: 'Custom settings' },
              { id: 'history', label: 'Past games' },
            ]}
          />
          <TabPanel idPrefix={tabsId} id={tab} className="card lobby__tab-panel">
            {tab === 'mode' && (
              <GameModeGrid
                settings={room.settings}
                isHost={isHost}
                onChange={actions.updateSettings}
                onCustomize={() => setTab('custom')}
              />
            )}
            {tab === 'custom' && (
              <SettingsForm
                settings={room.settings}
                isHost={isHost}
                onChange={actions.updateSettings}
                onChangeMode={() => setTab('mode')}
              />
            )}
            {tab === 'history' && <MatchHistory code={room.code} />}
          </TabPanel>
        </section>

        <div className="lobby__actions">
          <InviteBar
            code={room.code}
            start={
              isHost ? (
                <button
                  type="button"
                  className="btn btn--start"
                  disabled={!canStart}
                  aria-describedby={canStart ? undefined : 'start-hint'}
                  onClick={() => void actions.startMatch()}
                >
                  <span className="btn--start__icon" aria-hidden="true">
                    ▶
                  </span>
                  Start
                </button>
              ) : (
                <p className="waiting-note">
                  <span aria-hidden="true">⏳</span> Waiting for the host…
                </p>
              )
            }
          />
          {isHost && !canStart && (
            <p id="start-hint" className="muted lobby__hint">
              {minPlayers > 2
                ? `${MODE_INFO[room.settings.mode].name} needs at least ${minPlayers} connected players: two to duel and someone to judge.`
                : 'You need at least 2 connected players to start. Invite someone!'}
            </p>
          )}
        </div>
      </div>

      <Dialog open={confirmLeave} onClose={() => setConfirmLeave(false)} title="Leave the room?">
        <p>
          {isHost
            ? 'Someone else will become the host. You can come back with the room code.'
            : 'You can come back with the room code while the room is open.'}
        </p>
        <div className="dialog__actions">
          <button type="button" className="btn" onClick={() => setConfirmLeave(false)}>
            Stay
          </button>
          <button type="button" className="btn btn--danger" onClick={() => void actions.leaveRoom()}>
            Leave room
          </button>
        </div>
      </Dialog>
    </div>
  );
}

function InviteBar({ code, start }: { code: string; start: ReactNode }) {
  const { showInfo, showError } = useToasts();
  const [qrOpen, setQrOpen] = useState(false);
  const link = inviteLink(code);

  const copy = async (text: string, what: string) => {
    try {
      await navigator.clipboard.writeText(text);
      showInfo(`${what} copied!`);
    } catch {
      showError(`Could not copy. The ${what.toLowerCase()} is: ${text}`);
    }
  };

  const invite = async () => {
    // Phones get the native share sheet; elsewhere the link is copied.
    const touch = typeof window.matchMedia === 'function' && window.matchMedia('(pointer: coarse)').matches;
    if (touch && typeof navigator.share === 'function') {
      try {
        await navigator.share({
          title: 'Sticker Party',
          text: `Join my Sticker Party room ${code}!`,
          url: link,
        });
        return;
      } catch {
        // Cancelled or unavailable: fall back to copying.
      }
    }
    await copy(link, 'Invite link');
  };

  return (
    <div className="invite-bar">
      <button
        type="button"
        className="room-chip"
        onClick={() => void copy(code, 'Room code')}
        aria-label={`Room code ${code.split('').join(' ')}. Copy room code`}
      >
        <span className="room-chip__label" aria-hidden="true">
          Code
        </span>
        <span className="room-chip__code" aria-hidden="true">
          {code}
        </span>
      </button>
      <button type="button" className="btn btn--invite" onClick={() => void invite()}>
        <span aria-hidden="true">🔗</span>
        <span className="invite-bar__label">Invite</span>
      </button>
      <button type="button" className="btn btn--qr" onClick={() => setQrOpen(true)} aria-label="Show QR code">
        <QrIcon />
        <span className="invite-bar__label" aria-hidden="true">
          QR
        </span>
      </button>
      {start}
      <QrCodeDialog open={qrOpen} onClose={() => setQrOpen(false)} code={code} link={link} />
    </div>
  );
}

interface GameModeGridProps {
  settings: RoomSettings;
  isHost: boolean;
  onChange: (settings: RoomSettings) => Promise<void>;
  onCustomize: () => void;
}

function GameModeGrid({ settings, isHost, onChange, onCustomize }: GameModeGridProps) {
  const current = findPreset(settings);
  const [details, setDetails] = useState<{ preset: Preset; anchor: HTMLElement } | null>(null);
  const timer = useRef<number | undefined>(undefined);

  const show = (preset: Preset, anchor: HTMLElement, delay: number) => {
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => setDetails({ preset, anchor }), delay);
  };
  const hide = () => {
    window.clearTimeout(timer.current);
    setDetails(null);
  };

  useEffect(() => {
    if (!details) return;
    // The details stay next to the card, so they go away when the cards scroll or Escape is pressed.
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && hide();
    window.addEventListener('scroll', hide, true);
    window.addEventListener('keydown', onKey);
    return () => {
      window.removeEventListener('scroll', hide, true);
      window.removeEventListener('keydown', onKey);
    };
  }, [details]);

  useEffect(() => () => window.clearTimeout(timer.current), []);

  return (
    <>
      {!isHost && <p className="muted">The host picks how to play.</p>}
      {!current && (
        <p className="muted small">
          You are playing a custom {MODE_INFO[settings.mode].name} game.{' '}
          {isHost && (
            <button type="button" className="link-btn" onClick={onCustomize}>
              Change the settings
            </button>
          )}
        </p>
      )}
      <ul className="presets">
        {PRESETS.map((preset) => {
          const active = current?.id === preset.id;
          return (
            <li
              key={preset.id}
              className="presets__item"
              onPointerEnter={(e) => e.pointerType === 'mouse' && show(preset, e.currentTarget, 250)}
              onPointerLeave={hide}
            >
              <button
                type="button"
                className={`preset ${active ? 'preset--active' : ''}`}
                aria-pressed={active}
                aria-describedby={details?.preset.id === preset.id ? 'mode-details' : undefined}
                onFocus={(e) =>
                  e.currentTarget.matches(':focus-visible') && show(preset, e.currentTarget.parentElement!, 0)
                }
                onBlur={hide}
                disabled={!isHost}
                onClick={() => void onChange(applyPreset(settings, preset))}
              >
                <img className="preset__icon" src={`/stickers/${preset.icon}.svg`} alt="" />
                <span className="preset__name">{preset.name}</span>
                <span className="preset__description">{preset.description}</span>
              </button>
              {active && isHost && (
                <button
                  type="button"
                  className="preset__gear"
                  onClick={onCustomize}
                  aria-label={`Change the settings for ${preset.name}`}
                  title="Change the settings"
                >
                  <span aria-hidden="true">⚙</span>
                </button>
              )}
            </li>
          );
        })}
      </ul>
      {details && <ModeDetails id="mode-details" preset={details.preset} anchor={details.anchor} />}
    </>
  );
}

interface SettingsFormProps {
  settings: RoomSettings;
  isHost: boolean;
  onChange: (settings: RoomSettings) => Promise<void>;
  onChangeMode: () => void;
}

/** The settings of the current game mode only; the mode itself is picked on the Game mode tab. */
function SettingsForm({ settings, isHost, onChange, onChangeMode }: SettingsFormProps) {
  const update = (patch: Partial<RoomSettings>) => void onChange({ ...settings, ...patch });
  const mode = MODE_INFO[settings.mode];
  const flow = mode.flow;
  const preset = findPreset(settings);
  // Solo has no rounds, timers or votes to set.
  const timed = !isUntimed(settings.mode);

  return (
    <div className="settings">
      <div className="settings__mode">
        <img className="settings__mode-icon" src={`/stickers/${preset?.icon ?? mode.icon}.svg`} alt="" />
        <div>
          <h3 className="settings__mode-name">
            {preset?.name ?? mode.name}
            {!preset && <span className="badge settings__custom-badge">Custom</span>}
          </h3>
          <p className="settings__mode-description">{mode.description}</p>
        </div>
        {isHost && (
          <button type="button" className="btn btn--small settings__mode-change" onClick={onChangeMode}>
            Change game mode
          </button>
        )}
      </div>
      {!isHost && <p className="muted">Only the host can change these.</p>}
      <fieldset className="settings__fieldset" disabled={!isHost}>
        <legend className="visually-hidden">Settings for {mode.name}</legend>
        <div className="settings__grid">
          {flow !== 'sections' && timed && (
            <label className="field">
              <span className="field-label">{flow === 'chain' ? 'Laps around the table' : 'Rounds'}</span>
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
          )}
          {timed && (
            <label className="field">
              <span className="field-label">
                {flow === 'chain' ? 'Time per turn' : flow === 'sections' ? 'Time per part' : 'Creation time'}
              </span>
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
          )}
          {flow === 'rounds' && timed && (
            <label className="field">
              <span className="field-label">
                {settings.mode === 'secretPrompt' ? 'Guessing time' : 'Voting time'}
              </span>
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
            <span className="field-label">Stickers per picture</span>
            <select
              className="input"
              value={settings.maxStickers}
              onChange={(e) => update({ maxStickers: Number(e.target.value) })}
            >
              {SETTINGS_LIMITS.maxStickers.map((n) => (
                <option key={n} value={n}>
                  {n === 0 ? 'No limit' : `At most ${n}`}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            <span className="field-label">Sticker pack</span>
            <select
              className="input"
              value={settings.stickerPackSize}
              onChange={(e) => update({ stickerPackSize: Number(e.target.value) })}
            >
              {SETTINGS_LIMITS.stickerPackSize.map((n) => (
                <option key={n} value={n}>
                  {n === 0 ? 'All stickers' : `${n} random stickers`}
                </option>
              ))}
            </select>
          </label>
        </div>
        <div className="settings__checks">
          {timed && (
            <label className="check">
              <input
                type="checkbox"
                checked={settings.fasterEachRound}
                onChange={(e) => update({ fasterEachRound: e.target.checked })}
              />{' '}
              Less time {flow === 'chain' ? 'each lap' : flow === 'sections' ? 'for each part' : 'each round'}
            </label>
          )}
          <label className="check">
            <input
              type="checkbox"
              checked={settings.allowText}
              onChange={(e) => update({ allowText: e.target.checked })}
            />{' '}
            Allow text
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={settings.allowCustomStickers}
              onChange={(e) => update({ allowCustomStickers: e.target.checked })}
            />{' '}
            Allow players&apos; own stickers and GIFs
          </label>
        </div>
        {settings.stickerPackSize > 0 && (
          <p className="muted small">
            Everyone gets the same {settings.stickerPackSize} random stickers each{' '}
            {!timed ? 'picture' : flow === 'rounds' ? 'round' : flow === 'chain' ? 'turn' : 'part'}, and only
            those can be used.
          </p>
        )}
      </fieldset>
      <OwnPrompts settings={settings} isHost={isHost} onChange={onChange} />
    </div>
  );
}

const PROMPT_HINTS: Record<'prompts' | 'sides' | 'ideas' | 'none', string> = {
  prompts:
    'Yours are used in random order, after the players’ prompts if they write them. When they run out, the game continues with ours.',
  sides:
    'In Versus, write two sides on each line, like “Cats vs Dogs”. Other lines are saved for other modes.',
  ideas: 'In Solo, yours are offered first as ideas. Nobody has to follow them.',
  none: 'This mode is built around pictures, not prompts, so your prompts wait for another mode.',
};

interface OwnPromptsProps {
  settings: RoomSettings;
  isHost: boolean;
  onChange: (settings: RoomSettings) => Promise<void>;
}

/** The host writes their own prompts; the others only see how many there are. */
function OwnPrompts({ settings, isHost, onChange }: OwnPromptsProps) {
  const saved = settings.customPrompts.join('\n');
  const [draft, setDraft] = useState(saved);
  const textId = useId();
  const hintId = useId();
  const use = MODE_INFO[settings.mode].prompts;
  const { max, maxLength } = SETTINGS_LIMITS.customPrompts;

  // Keep the box in step when the saved prompts change (for example cleaned up by the server).
  const [lastSaved, setLastSaved] = useState(saved);
  if (saved !== lastSaved) {
    setLastSaved(saved);
    setDraft(saved);
  }

  const prompts = parsePrompts(draft);
  const tooLong = prompts.find((p) => p.length > maxLength);
  const problem =
    prompts.length > max
      ? `At most ${max} prompts (you have ${prompts.length}).`
      : tooLong
        ? `“${tooLong.slice(0, 24)}…” is longer than ${maxLength} characters.`
        : null;
  const changed = prompts.join('\n') !== saved;
  const sides = prompts.filter((p) => / (vs\.?|versus|mot) /i.test(p)).length;

  const canWrite = canPlayersWritePrompts(settings.mode);
  const playersWrite = settings.playersWritePrompts && canWrite;

  if (!isHost) {
    const count = settings.customPromptCount ?? 0;
    return (
      <>
        {playersWrite && (
          <p className="settings__prompts-note">
            <span aria-hidden="true">📝</span> Everyone writes a prompt when the match starts.
          </p>
        )}
        {count > 0 && (
          <p className="settings__prompts-note">
            <span aria-hidden="true">✍️</span> The host wrote {count} prompt{count === 1 ? '' : 's'} for this
            game.
          </p>
        )}
      </>
    );
  }

  return (
    <section className="settings__prompts" aria-labelledby={`${textId}-title`}>
      <h3 id={`${textId}-title`} className="settings__prompts-title">
        Prompts
      </h3>
      {canWrite && (
        <label className="check settings__prompts-players">
          <input
            type="checkbox"
            checked={settings.playersWritePrompts}
            onChange={(e) => void onChange({ ...settings, playersWritePrompts: e.target.checked })}
          />{' '}
          <span>
            Players write the prompts
            <span className="muted small settings__prompts-players-hint">
              {use === 'sides'
                ? 'When the match starts, everyone writes two sides, like “Cats vs Dogs”. Those duels come first.'
                : 'When the match starts, everyone writes one prompt. Those are used first.'}
            </span>
          </span>
        </label>
      )}
      <h4 className="settings__prompts-subtitle">
        Your own prompts <span className="muted small">(optional)</span>
      </h4>
      <p id={hintId} className="muted small">
        One prompt per line. {PROMPT_HINTS[use]}
      </p>
      <label htmlFor={textId} className="visually-hidden">
        Your own prompts, one per line
      </label>
      <textarea
        id={textId}
        className="input settings__prompts-input"
        rows={4}
        value={draft}
        aria-describedby={hintId}
        placeholder={
          use === 'sides'
            ? 'Cats vs Dogs\nOur class vs the teachers'
            : 'Our teacher on holiday\nThe best pizza in town'
        }
        onChange={(e) => setDraft(e.target.value)}
      />
      <div className="settings__prompts-bar">
        <span className="muted small" aria-live="polite">
          {problem ??
            (use === 'sides'
              ? `${sides} of ${prompts.length} written as two sides`
              : `${prompts.length} / ${max} prompts`)}
        </span>
        {saved && (
          <button
            type="button"
            className="btn btn--small btn--ghost"
            onClick={() => void onChange({ ...settings, customPrompts: [] })}
          >
            Clear
          </button>
        )}
        <button
          type="button"
          className="btn btn--small btn--primary"
          disabled={!changed || problem !== null}
          onClick={() => void onChange({ ...settings, customPrompts: prompts })}
        >
          {changed ? 'Save prompts' : saved ? 'Saved' : 'Save prompts'}
        </button>
      </div>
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

  if (!matches) return <p className="muted">Loading…</p>;
  if (matches.length === 0) return <p className="muted">No finished matches in this room yet.</p>;

  return (
    <div className="history">
      <ul className="history__list">
        {matches.map((match) => {
          const winners = match.standings.filter((s) => s.placement === 1).map((s) => s.nickname);
          return (
            <li key={match.matchId}>
              <span className="badge">{MODE_INFO[match.mode]?.name ?? 'Game'}</span>{' '}
              {match.mode === 'solo' ? (
                <span>
                  {match.standings.length === 1
                    ? `${match.standings[0]!.nickname} made pictures with no timer`
                    : `${match.standings.length} players made pictures with no timer`}
                </span>
              ) : !isScored(match.mode) ? (
                <span>{match.standings.length} players made something together</span>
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
    </div>
  );
}

/** A small hand-drawn QR code symbol: three corner squares and a few dots. */
function QrIcon() {
  return (
    <svg className="btn--qr__icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <g fill="none" stroke="currentColor" strokeWidth="2" strokeLinejoin="round">
        <rect x="2.5" y="2.5" width="7" height="7" rx="1" />
        <rect x="14.5" y="2.5" width="7" height="7" rx="1" />
        <rect x="2.5" y="14.5" width="7" height="7" rx="1" />
      </g>
      <g fill="currentColor">
        <rect x="5" y="5" width="2" height="2" />
        <rect x="17" y="5" width="2" height="2" />
        <rect x="5" y="17" width="2" height="2" />
        <rect x="13" y="13" width="3" height="3" />
        <rect x="18" y="13" width="3" height="3" />
        <rect x="15.5" y="16" width="3" height="3" />
        <rect x="13" y="19" width="3" height="3" />
        <rect x="18.5" y="19" width="2.5" height="2.5" />
      </g>
    </svg>
  );
}

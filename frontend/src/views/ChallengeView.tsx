import { useCallback, useEffect, useState } from 'react';
import { AvatarBadge } from '../components/AvatarBadge';
import { CompositionView } from '../components/CompositionView';
import { useToasts } from '../components/Toasts';
import { StickerEditor } from '../editor/StickerEditor';
import { DRAFT_PREFIX, useDraftEditor } from '../editor/useDraftEditor';
import { useCountdown } from '../hooks/useCountdown';
import { api } from '../lib/api';
import { playSound } from '../lib/sound';
import { timeUntil } from '../lib/time';
import type { Challenge, ChallengeEntry, Guest } from '../lib/types';

interface ChallengeViewProps {
  guest: Guest;
  onBack: () => void;
}

/**
 * Community Challenge: one prompt a day for everyone. Make one picture without a room, then
 * look at what the others made and like your favourites.
 */
export function ChallengeView({ guest, onBack }: ChallengeViewProps) {
  const { showError } = useToasts();
  const [challenge, setChallenge] = useState<Challenge | null>(null);
  const [error, setError] = useState<string | null>(null);

  const fetchChallenge = useCallback(
    (isCurrent: () => boolean = () => true) =>
      api
        .challenge(guest.token)
        .then((next) => {
          if (!isCurrent()) return;
          setChallenge(next);
          setError(null);
        })
        .catch((e: unknown) => {
          if (isCurrent()) setError(e instanceof Error ? e.message : 'Could not load the challenge.');
        }),
    [guest.token],
  );
  const load = () => void fetchChallenge();

  useEffect(() => {
    let current = true;
    void fetchChallenge(() => current);
    return () => {
      current = false;
    };
  }, [fetchChallenge]);

  const like = async (entry: ChallengeEntry) => {
    const liked = !entry.likedByYou;
    const patch = (e: ChallengeEntry) =>
      e.id === entry.id ? { ...e, likedByYou: liked, likes: e.likes + (liked ? 1 : -1) } : e;
    // Shown at once, and put back if the server says no.
    setChallenge((c) => c && { ...c, entries: c.entries.map(patch) });
    if (liked) playSound('select');
    try {
      await api.likeChallengeEntry(guest.token, entry.id, liked);
    } catch (e) {
      showError(e instanceof Error ? e.message : 'Could not save your like.');
      load();
    }
  };

  return (
    <div className="challenge">
      <div className="lobby__topbar">
        <button type="button" className="btn btn--ghost btn--small" onClick={onBack}>
          <span aria-hidden="true">◀</span> Back
        </button>
      </div>

      <h2 className="game__title">Daily challenge</h2>

      {error && (
        <p className="form-error form-error--box" role="alert">
          <span aria-hidden="true">⚠️</span> {error}{' '}
          <button type="button" className="link-btn" onClick={load}>
            Try again
          </button>
        </p>
      )}

      {!challenge && !error && <p className="muted">Loading today’s prompt…</p>}

      {challenge && (
        <>
          <ChallengeBanner challenge={challenge} />
          {challenge.yourEntry ? (
            <div className="challenge__yours card">
              <div className="challenge__yours-picture">
                <CompositionView
                  composition={challenge.yourEntry.composition}
                  label="Your picture for today"
                />
              </div>
              <div>
                <p className="challenge__yours-title">
                  <span aria-hidden="true">✅</span> You’re in!
                </p>
                <p className="muted">
                  Your picture has {challenge.yourEntry.likes} like
                  {challenge.yourEntry.likes === 1 ? '' : 's'} so far. Come back tomorrow for a new prompt.
                </p>
              </div>
            </div>
          ) : (
            <ChallengeEditor
              key={challenge.day}
              challenge={challenge}
              guest={guest}
              onEntered={(entry) =>
                setChallenge(
                  (c) =>
                    c && {
                      ...c,
                      yourEntry: entry,
                      entries: [...c.entries, entry],
                      entryCount: c.entryCount + 1,
                    },
                )
              }
            />
          )}
          <ChallengeGallery challenge={challenge} onLike={(e) => void like(e)} onRefresh={load} />
          {challenge.yesterday && <YesterdaysBest yesterday={challenge.yesterday} />}
        </>
      )}
    </div>
  );
}

function ChallengeBanner({ challenge }: { challenge: Challenge }) {
  const left = useCountdown(challenge.endsAt, challenge.serverNow);

  return (
    <div className="prompt-banner">
      <div>
        <p className="prompt-banner__kicker">Today’s prompt · same for everyone</p>
        <p className="prompt-banner__prompt">“{challenge.prompt}”</p>
      </div>
      <p className="challenge__clock" role="timer" aria-label={`New prompt in ${timeUntil(left)}`}>
        <span aria-hidden="true">📅</span> New prompt in {timeUntil(left)}
      </p>
    </div>
  );
}

interface ChallengeEditorProps {
  challenge: Challenge;
  guest: Guest;
  onEntered: (entry: ChallengeEntry) => void;
}

function ChallengeEditor({ challenge, guest, onEntered }: ChallengeEditorProps) {
  const { showError } = useToasts();
  const [state, dispatch, discardDraft] = useDraftEditor(`${DRAFT_PREFIX}challenge.${challenge.day}`);
  const [sending, setSending] = useState(false);

  const send = async () => {
    if (sending || state.items.length === 0) return;
    setSending(true);
    try {
      const entry = await api.enterChallenge(guest.token, { items: state.items });
      discardDraft();
      playSound('reveal');
      onEntered(entry);
    } catch (e) {
      showError(e instanceof Error ? e.message : 'Could not hand in your picture.');
      setSending(false);
    }
  };

  return (
    <section aria-label="Make your picture">
      <p className="phase__hint">
        No room or friends needed: make one picture for today’s prompt. Everyone sees it in the gallery.
      </p>
      <StickerEditor state={state} dispatch={dispatch} label={challenge.prompt} disabled={sending} />
      <div className="submit-bar">
        <button
          type="button"
          className="btn btn--primary btn--large"
          disabled={sending || state.items.length === 0}
          onClick={() => void send()}
        >
          {sending ? 'Sending…' : 'Hand it in'}
        </button>
        {state.items.length === 0 && <p className="muted">Add a sticker, some text or a drawing first.</p>}
      </div>
    </section>
  );
}

interface ChallengeGalleryProps {
  challenge: Challenge;
  onLike: (entry: ChallengeEntry) => void;
  onRefresh: () => void;
}

function ChallengeGallery({ challenge, onLike, onRefresh }: ChallengeGalleryProps) {
  const { entries, entryCount } = challenge;

  return (
    <section className="challenge__gallery" aria-labelledby="challenge-gallery-title">
      <div className="challenge__gallery-head">
        <h3 id="challenge-gallery-title">
          Today’s gallery <span className="muted small">({entryCount})</span>
        </h3>
        <button type="button" className="btn btn--small btn--ghost" onClick={onRefresh}>
          <span aria-hidden="true">🔄</span> Refresh
        </button>
      </div>
      {entries.length === 0 ? (
        <p className="card muted">Nobody has made a picture yet today. Be the first!</p>
      ) : (
        <ul className="gallery">
          {entries.map((entry) => (
            <li key={entry.id} className="gallery__item card">
              <CompositionView composition={entry.composition} label={`Picture by ${entry.nickname}`} />
              <div className="gallery__footer">
                <span className="gallery__author challenge__author">
                  <AvatarBadge avatar={entry.avatar} size="small" />
                  {entry.nickname}
                  {entry.isYours && <span className="muted"> (you)</span>}
                </span>
                {entry.isYours ? (
                  <span className="challenge__likes">
                    <span aria-hidden="true">♥</span> {entry.likes}
                  </span>
                ) : (
                  <button
                    type="button"
                    className={`btn btn--small challenge__like ${entry.likedByYou ? 'challenge__like--on' : ''}`}
                    aria-pressed={entry.likedByYou}
                    aria-label={`Like the picture by ${entry.nickname} (${entry.likes} ${entry.likes === 1 ? 'like' : 'likes'})`}
                    onClick={() => onLike(entry)}
                  >
                    <span aria-hidden="true">{entry.likedByYou ? '♥' : '♡'}</span> {entry.likes}
                  </button>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function YesterdaysBest({ yesterday }: { yesterday: NonNullable<Challenge['yesterday']> }) {
  const medals = ['🥇', '🥈', '🥉'];

  return (
    <section className="challenge__yesterday card" aria-labelledby="challenge-yesterday-title">
      <h3 id="challenge-yesterday-title">Yesterday’s best</h3>
      <p className="muted">“{yesterday.prompt}”</p>
      <ol className="gallery">
        {yesterday.top.map((entry, i) => (
          <li key={entry.id} className="gallery__item card">
            <CompositionView composition={entry.composition} label={`Picture by ${entry.nickname}`} />
            <div className="gallery__footer">
              <span className="gallery__author">
                <span aria-label={`Place ${i + 1}`}>{medals[i]}</span> {entry.nickname}
              </span>
              <span className="challenge__likes">
                <span aria-hidden="true">♥</span> {entry.likes}
              </span>
            </div>
          </li>
        ))}
      </ol>
    </section>
  );
}

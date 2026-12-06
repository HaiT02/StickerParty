import { useEffect, useRef, useState } from 'react';
import { CompositionView } from '../components/CompositionView';
import { Dialog } from '../components/Dialog';
import { StickerEditor } from '../editor/StickerEditor';
import { useSharedEditor } from '../editor/useSharedEditor';
import type { GameActions } from '../hooks/useGameSession';
import { playSound } from '../lib/sound';
import type { CompositionEdit, RoomState, SoloPicture, SoloStudioState } from '../lib/types';

type SoloActions = Pick<
  GameActions,
  | 'newSoloPicture'
  | 'openSoloPicture'
  | 'editSoloPicture'
  | 'askToHelp'
  | 'answerHelp'
  | 'stopHelping'
  | 'finishSolo'
>;

interface SoloStudioViewProps {
  room: RoomState;
  studio: SoloStudioState;
  actions: SoloActions;
}

const EMPTY = { items: [] };

/** "Sam", "Sam and Kim", "Sam, Kim and Alex". */
function names(list: string[]): string {
  if (list.length <= 1) return list[0] ?? '';
  return `${list.slice(0, -1).join(', ')} and ${list.at(-1)}`;
}

/**
 * Solo: the picture you are working on, your gallery (go back to an old picture or start a new one),
 * and what everyone else is making right now, with a way to ask if you may help.
 */
export function SoloStudioView({ room, studio, actions }: SoloStudioViewProps) {
  const isHost = room.hostId === room.youId;
  const nickname = (id: string) => room.players.find((p) => p.id === id)?.nickname ?? 'Someone';
  const active = studio.pictures.find((p) => p.id === studio.yourPictureId) ?? null;
  const yours = studio.pictures.filter((p) => p.ownerId === room.youId);
  const helping = studio.pictures.filter((p) => p.ownerId !== room.youId && p.canEdit);
  const others = studio.pictures.filter(
    (p) => p.ownerId !== room.youId && !p.canEdit && p.workingIds.length > 0 && p.composition,
  );
  const canStartNew = yours.length < studio.maxPicturesEach;
  const [confirmFinish, setConfirmFinish] = useState(false);
  const [closer, setCloser] = useState<string | null>(null);
  const closerPicture = studio.pictures.find((p) => p.id === closer && p.composition) ?? null;

  // A soft sound when someone asks to help.
  const requests = studio.helpRequests.length;
  const previousRequests = useRef(requests);
  useEffect(() => {
    if (requests > previousRequests.current) playSound('select');
    previousRequests.current = requests;
  }, [requests]);

  return (
    <div className="phase solo">
      {studio.helpRequests.length > 0 && (
        <div className="solo__requests" role="status">
          {studio.helpRequests.map((r) => {
            const picture = studio.pictures.find((p) => p.id === r.pictureId);
            return (
              <div key={`${r.pictureId}-${r.requesterId}`} className="card help-request">
                <p>
                  <span aria-hidden="true">🙋 </span>
                  <strong>{r.requesterNickname}</strong> wants to help with your picture
                  {picture ? ` “${picture.idea}”` : ''}.
                </p>
                <div className="help-request__actions">
                  <button
                    type="button"
                    className="btn btn--primary btn--small"
                    onClick={() => void actions.answerHelp(r.pictureId, r.requesterId, true)}
                  >
                    Let them help
                  </button>
                  <button
                    type="button"
                    className="btn btn--ghost btn--small"
                    onClick={() => void actions.answerHelp(r.pictureId, r.requesterId, false)}
                  >
                    No thanks
                  </button>
                </div>
              </div>
            );
          })}
        </div>
      )}

      {active ? (
        <>
          <ActiveBanner
            picture={active}
            youId={room.youId}
            nickname={nickname}
            onStopHelping={(helperId) => void actions.stopHelping(active.id, helperId)}
          />
          <SharedPictureEditor
            key={active.id}
            picture={active}
            room={room}
            onEdit={(edit) => actions.editSoloPicture(active.id, edit)}
          />
        </>
      ) : (
        <div className="card solo__empty">
          <p>Pick a picture below, or start a new one.</p>
          <button type="button" className="btn btn--primary" onClick={() => void actions.newSoloPicture()}>
            Start a picture
          </button>
        </div>
      )}

      <section className="solo__section" aria-labelledby="solo-yours">
        <h3 id="solo-yours" className="solo__title">
          Your pictures <span className="muted small">· pick one to keep working on it</span>
        </h3>
        <ul className="solo-strip">
          {[...yours, ...helping].map((picture) => (
            <li key={picture.id}>
              <button
                type="button"
                className={`solo-thumb ${picture.id === studio.yourPictureId ? 'solo-thumb--active' : ''}`}
                aria-pressed={picture.id === studio.yourPictureId}
                onClick={() => void actions.openSoloPicture(picture.id)}
              >
                <CompositionView
                  composition={picture.composition ?? EMPTY}
                  label={`Picture: ${picture.idea}`}
                />
                <span className="solo-thumb__caption">
                  {picture.ownerId === room.youId ? picture.idea : `${picture.ownerNickname}’s · you help`}
                </span>
              </button>
            </li>
          ))}
          <li>
            <button
              type="button"
              className="solo-thumb solo-thumb--new"
              disabled={!canStartNew}
              onClick={() => void actions.newSoloPicture()}
            >
              <span aria-hidden="true" className="solo-thumb__plus">
                +
              </span>
              <span className="solo-thumb__caption">
                {canStartNew ? 'New picture' : `That's ${studio.maxPicturesEach}, the most`}
              </span>
            </button>
          </li>
        </ul>
      </section>

      {others.length > 0 && (
        <section className="solo__section" aria-labelledby="solo-others">
          <h3 id="solo-others" className="solo__title">
            Right now <span className="muted small">· what the others are making</span>
          </h3>
          <ul className="solo-others">
            {others.map((picture) => (
              <li key={picture.id} className="card solo-other">
                <button
                  type="button"
                  className="solo-other__picture"
                  onClick={() => setCloser(picture.id)}
                  aria-label={`Look closer at ${picture.ownerNickname}’s picture`}
                >
                  <CompositionView composition={picture.composition!} />
                </button>
                <p className="solo-other__who">
                  <strong>{picture.ownerNickname}</strong>
                  <span className="muted small"> · “{picture.idea}”</span>
                </p>
                {picture.workingIds.some((id) => id !== picture.ownerId) && (
                  <p className="muted small">{names(picture.workingIds.map(nickname))} are working on it.</p>
                )}
                <HelpButton picture={picture} onAsk={() => void actions.askToHelp(picture.id)} />
              </li>
            ))}
          </ul>
        </section>
      )}

      <div className="solo__footer">
        {isHost ? (
          <button type="button" className="btn btn--yellow" onClick={() => setConfirmFinish(true)}>
            Finish and show everything
          </button>
        ) : (
          <p className="muted">There is no timer. The host ends the game when everyone is done.</p>
        )}
      </div>

      <Dialog open={confirmFinish} onClose={() => setConfirmFinish(false)} title="End the game?">
        <p>Everyone’s pictures are shown, and nobody can change them after that.</p>
        <div className="dialog__actions">
          <button type="button" className="btn" onClick={() => setConfirmFinish(false)}>
            Keep making
          </button>
          <button
            type="button"
            className="btn btn--primary"
            onClick={() => {
              setConfirmFinish(false);
              void actions.finishSolo();
            }}
          >
            Finish and show everything
          </button>
        </div>
      </Dialog>

      <Dialog
        open={closerPicture !== null}
        onClose={() => setCloser(null)}
        title={closerPicture ? `${closerPicture.ownerNickname}’s picture` : 'Picture'}
      >
        {closerPicture && (
          <>
            <p className="muted">“{closerPicture.idea}” · it updates while they work.</p>
            <div className="solo-closer">
              <CompositionView composition={closerPicture.composition!} />
            </div>
            <HelpButton picture={closerPicture} onAsk={() => void actions.askToHelp(closerPicture.id)} />
          </>
        )}
      </Dialog>
    </div>
  );
}

/** What the viewer can do about helping with someone else's picture. */
function HelpButton({ picture, onAsk }: { picture: SoloPicture; onAsk: () => void }) {
  if (picture.yourRequest === 'pending') {
    return (
      <p className="muted small" role="status">
        Asked. Waiting for {picture.ownerNickname}…
      </p>
    );
  }

  return (
    <div className="solo-other__help">
      {picture.yourRequest === 'declined' && (
        <p className="muted small">{picture.ownerNickname} said no thanks this time.</p>
      )}
      <button type="button" className="btn btn--small" onClick={onAsk}>
        <span aria-hidden="true">🙋</span> {picture.yourRequest === 'declined' ? 'Ask again' : 'Ask to help'}
      </button>
    </div>
  );
}

interface ActiveBannerProps {
  picture: SoloPicture;
  youId: string;
  nickname: (id: string) => string;
  onStopHelping: (helperId: string) => void;
}

/** Whose picture this is, its idea, and who else is working on it. */
function ActiveBanner({ picture, youId, nickname, onStopHelping }: ActiveBannerProps) {
  const yours = picture.ownerId === youId;
  const here = picture.workingIds.filter((id) => id !== youId);

  return (
    <div className="prompt-banner solo__banner">
      <div>
        <p className="prompt-banner__kicker">
          {yours
            ? 'Your picture · an idea, if you want one'
            : `You’re helping ${picture.ownerNickname} · their idea`}
        </p>
        <p className="prompt-banner__prompt">“{picture.idea}”</p>
        {here.length > 0 && (
          <p className="small solo__here">
            <span aria-hidden="true">✏️ </span>
            {names(here.map(nickname))} {here.length === 1 ? 'is' : 'are'} working on it with you.
          </p>
        )}
      </div>
      <div className="solo__helpers">
        {yours ? (
          picture.helperIds.map((id) => (
            <button
              key={id}
              type="button"
              className="chip"
              title="Stop them helping"
              onClick={() => onStopHelping(id)}
            >
              {nickname(id)} helps <span aria-hidden="true">✕</span>
              <span className="visually-hidden"> – stop them helping</span>
            </button>
          ))
        ) : (
          <button type="button" className="btn btn--small btn--ghost" onClick={() => onStopHelping(youId)}>
            Stop helping
          </button>
        )}
      </div>
    </div>
  );
}

interface SharedPictureEditorProps {
  picture: SoloPicture;
  room: RoomState;
  onEdit: (edit: CompositionEdit) => Promise<boolean>;
}

/** The editor for a picture the server keeps; others' changes show up as they happen. */
function SharedPictureEditor({ picture, room, onEdit }: SharedPictureEditorProps) {
  const [state, dispatch] = useSharedEditor(
    { version: picture.version, items: picture.composition?.items ?? [] },
    onEdit,
  );

  return (
    <StickerEditor
      state={state}
      dispatch={dispatch}
      label={picture.idea}
      allowCustomStickers={room.settings.allowCustomStickers}
      allowText={room.settings.allowText}
      maxStickers={room.settings.maxStickers}
      stickerPack={picture.stickerPack ?? null}
    />
  );
}

/** Solo, at the end: every picture, with who made it and who helped. */
export function SoloGallery({ pictures, room }: { pictures: SoloPicture[]; room: RoomState }) {
  const nickname = (id: string) => room.players.find((p) => p.id === id)?.nickname ?? 'someone';
  return (
    <ul className="gallery">
      {pictures.map((picture) => (
        <li key={picture.id} className="gallery__item card">
          <p className="small muted">“{picture.idea}”</p>
          <CompositionView composition={picture.composition ?? EMPTY} />
          <div className="gallery__footer">
            <span className="gallery__author">
              {picture.ownerNickname}
              {picture.ownerId === room.youId && <span className="muted"> (you)</span>}
            </span>
            {picture.madeWithIds.length > 0 && (
              <span className="muted small">with {names(picture.madeWithIds.map(nickname))}</span>
            )}
          </div>
        </li>
      ))}
    </ul>
  );
}

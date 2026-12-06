import { CompositionView } from '../components/CompositionView';
import { Countdown } from '../components/Countdown';
import { PlayerList } from '../components/PlayerList';
import { DRAFT_PREFIX } from '../editor/useDraftEditor';
import type { GameActions } from '../hooks/useGameSession';
import { reachesBottom } from '../lib/composition';
import type { Composition, Creature, ExquisiteState, RoomState } from '../lib/types';
import { SubmitFlow } from './CreatingView';

const SECTION_HINTS: Record<string, string> = {
  head: 'Make the head. Let a neck reach down to the bottom edge, where the body joins on.',
  body: 'Make the body. Join it up with the neck at the top, and leave room for legs at the bottom.',
  legs: 'Make the legs and feet. Join them up with the body at the top.',
};

interface ExquisiteViewProps {
  room: RoomState;
  game: ExquisiteState;
  actions: Pick<GameActions, 'submit'>;
}

/** One step of Exquisite Stickers: make your part of a creature without seeing the rest. */
export function ExquisiteTurnView({ room, game, actions }: ExquisiteViewProps) {
  if (!game.section) {
    return (
      <div className="phase phase--centered">
        <p className="card">This match started before you joined. You can play in the next one!</p>
      </div>
    );
  }

  const section = game.section;

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">
            Part {game.step} of {game.totalSteps}: make the <strong>{section}</strong> of
          </p>
          <p className="prompt-banner__prompt">“{game.theme}”</p>
        </div>
        <Countdown endsAt={room.phaseEndsAt} serverNow={room.serverNow} />
      </div>

      {game.youSubmitted && game.yourPart ? (
        <div className="submitted">
          <div className="submitted__preview">
            <CompositionView composition={game.yourPart} label={`Your ${section}`} />
          </div>
          <div className="card">
            <h3>
              <span aria-hidden="true">✅</span> Sent! Waiting for the others…
            </h3>
            <PlayerList players={room.players} youId={room.youId} phase={room.phase} />
          </div>
        </div>
      ) : (
        <>
          <p className="phase__hint">{SECTION_HINTS[section] ?? 'Make your part of the creature.'}</p>
          <SubmitFlow
            room={room}
            draftKey={`${DRAFT_PREFIX}${room.code}.exquisite.${game.step}.${game.theme}`}
            promptLabel={`The ${section} of ${game.theme}`}
            submitLabel={`Send in the ${section} →`}
            onSubmit={actions.submit}
            stickerPack={game.stickerPack}
            above={game.partAbove ? <PartEdge composition={game.partAbove} /> : undefined}
          />
        </>
      )}
    </div>
  );
}

/** The bottom edge of the part above, so the parts line up without giving the rest away. */
function PartEdge({ composition }: { composition: Composition }) {
  if (!reachesBottom(composition)) {
    return (
      <p className="part-edge__label">
        <span aria-hidden="true">👀</span> Nothing from the part above reaches down to yours, so start however
        you like.
      </p>
    );
  }

  return (
    <div className="part-edge">
      <p className="part-edge__label">
        <span aria-hidden="true">👀</span> The bottom of the part above yours. Join it up!
      </p>
      <div className="part-edge__window" aria-hidden="true">
        <CompositionView composition={composition} className="part-edge__picture" />
      </div>
    </div>
  );
}

/** The creatures, one at a time. */
export function CreatureRevealView({
  room,
  game,
  actions,
}: {
  room: RoomState;
  game: ExquisiteState;
  actions: Pick<GameActions, 'advance'>;
}) {
  const isHost = room.hostId === room.youId;
  const allShown = game.revealedCreatures.length >= game.totalCreatures;

  return (
    <div className="phase">
      <div className="prompt-banner">
        <div>
          <p className="prompt-banner__kicker">The big reveal</p>
          <p className="prompt-banner__prompt">Meet the creatures!</p>
        </div>
        <Countdown
          endsAt={room.phaseEndsAt}
          serverNow={room.serverNow}
          label="Next creature in"
          urgent={false}
        />
      </div>
      <p className="phase__hint" aria-live="polite">
        Showing {game.revealedCreatures.length} of {game.totalCreatures}
      </p>
      <CreatureGallery creatures={game.revealedCreatures} />
      {isHost && (
        <button type="button" className="btn btn--primary btn--large" onClick={() => void actions.advance()}>
          {allShown ? 'Finish' : 'Next creature →'}
        </button>
      )}
    </div>
  );
}

export function CreatureGallery({ creatures }: { creatures: Creature[] }) {
  return (
    <ul className="creatures">
      {creatures.map((creature) => (
        <li key={creature.number} className="creature card">
          <p className="creature__theme">“{creature.theme}”</p>
          <div className="creature__body">
            {creature.parts.map((part) => (
              <div key={part.section} className="creature__part">
                {part.skipped ? (
                  <div className="stage stage--readonly creature__missing">
                    <span>
                      <span aria-hidden="true">⌛</span> No {part.section} in time
                    </span>
                  </div>
                ) : (
                  <CompositionView
                    composition={part.composition}
                    label={`The ${part.section}, by ${part.nickname}`}
                  />
                )}
              </div>
            ))}
          </div>
          <p className="creature__credits muted small">
            {creature.parts.map((part) => `${capitalize(part.section)}: ${part.nickname}`).join(' · ')}
          </p>
        </li>
      ))}
    </ul>
  );
}

const capitalize = (text: string) => text.charAt(0).toUpperCase() + text.slice(1);

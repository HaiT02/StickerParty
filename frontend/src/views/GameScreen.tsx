import { useEffect, useRef } from 'react';
import type { GameActions } from '../hooks/useGameSession';
import { StartCountdown } from '../components/StartCountdown';
import { PlayStartsAtContext } from '../hooks/useCountdown';
import { useGameSounds } from '../hooks/useSound';
import { useStartCountdown } from '../hooks/useStartCountdown';
import { MODE_INFO } from '../lib/presets';
import type { RoomState } from '../lib/types';
import { CreatingView } from './CreatingView';
import { CreatureRevealView, ExquisiteTurnView } from './ExquisiteViews';
import { LobbyView } from './LobbyView';
import { PromptWritingView } from './PromptWritingView';
import { MatchOverView, RoundResultsView } from './ResultsViews';
import { SoloStudioView } from './SoloStudioView';
import { ChainRevealView, TelephoneTurnView, TelephoneWaitingView } from './TelephoneViews';
import { VotingView } from './VotingView';

function phaseTitle(room: RoomState): string {
  const c = room.competitive;
  const t = room.telephone;
  const e = room.exquisite;
  const mode = room.matchMode ? MODE_INFO[room.matchMode].name : 'Sticker Telephone';
  switch (room.phase) {
    case 'lobby':
      return 'Lobby';
    case 'writingPrompts':
      return 'Write a prompt!';
    case 'creating':
      if (room.solo) return 'Solo: make anything!';
      if (e) return `Part ${e.step} of ${e.totalSteps}: ${e.section ?? 'create'}!`;
      if (t) return t.isYourTurn ? 'Your turn!' : mode;
      if (c?.versus) {
        return c.versus.yourSide
          ? `Round ${c.roundNumber} of ${c.totalRounds}: duel!`
          : `Round ${c.roundNumber} of ${c.totalRounds}: you judge`;
      }
      return c ? `Round ${c.roundNumber} of ${c.totalRounds}: create!` : 'Create!';
    case 'voting':
      if (room.matchMode === 'secretPrompt') return c ? `Round ${c.roundNumber}: guess!` : 'Guess!';
      if (room.matchMode === 'versus') return c ? `Round ${c.roundNumber}: pick the winners!` : 'Vote!';
      return c ? `Round ${c.roundNumber}: vote!` : 'Vote!';
    case 'roundResults':
      return 'Round results';
    case 'chainReveal':
      return 'The big reveal';
    case 'matchOver':
      return room.matchMode === 'solo' ? 'All the pictures' : 'Match over';
  }
}

/** Picks the view for the current phase and moves focus to its heading on phase changes. */
export function GameScreen({ room, actions }: { room: RoomState; actions: GameActions }) {
  const headingRef = useRef<HTMLHeadingElement>(null);
  const title = phaseTitle(room);
  const phaseKey = `${room.phase}-${room.competitive?.roundNumber ?? 0}-${room.telephone?.turnNumber ?? 0}-${room.exquisite?.step ?? 0}`;

  useEffect(() => {
    headingRef.current?.focus();
  }, [phaseKey]);

  useGameSounds(room);
  const countdown = useStartCountdown(room.playStartsAt, room.serverNow);
  // The game cannot be used under the numbers; from "Go!" on it can.
  const waiting = countdown.visible && countdown.beat > 0;

  return (
    <div className="game">
      <h2 ref={headingRef} tabIndex={-1} className="game__title">
        {title}
      </h2>
      <div className="game__phase" inert={waiting}>
        <PlayStartsAtContext.Provider value={room.playStartsAt ?? null}>
          {renderPhase(room, actions)}
        </PlayStartsAtContext.Provider>
      </div>
      {countdown.visible && (
        <StartCountdown
          beat={countdown.beat}
          modeName={MODE_INFO[room.matchMode ?? room.settings.mode].name}
        />
      )}
    </div>
  );
}

function renderPhase(room: RoomState, actions: GameActions) {
  const { competitive, telephone, exquisite } = room;

  switch (room.phase) {
    case 'lobby':
      return <LobbyView room={room} actions={actions} />;
    case 'writingPrompts':
      return (
        room.promptWriting && <PromptWritingView room={room} writing={room.promptWriting} actions={actions} />
      );
    case 'creating':
      if (room.solo) return <SoloStudioView room={room} studio={room.solo} actions={actions} />;
      if (exquisite) {
        return <ExquisiteTurnView key={exquisite.step} room={room} game={exquisite} actions={actions} />;
      }
      if (telephone) {
        return telephone.isYourTurn ? (
          <TelephoneTurnView key={telephone.turnNumber} room={room} chain={telephone} actions={actions} />
        ) : (
          <TelephoneWaitingView room={room} chain={telephone} />
        );
      }
      return (
        competitive && (
          <CreatingView key={competitive.roundNumber} room={room} game={competitive} actions={actions} />
        )
      );
    case 'voting':
      return competitive && <VotingView room={room} game={competitive} actions={actions} />;
    case 'roundResults':
      return competitive && <RoundResultsView room={room} game={competitive} actions={actions} />;
    case 'chainReveal':
      if (exquisite) return <CreatureRevealView room={room} game={exquisite} actions={actions} />;
      return telephone && <ChainRevealView room={room} chain={telephone} actions={actions} />;
    case 'matchOver':
      return <MatchOverView room={room} actions={actions} />;
  }
}

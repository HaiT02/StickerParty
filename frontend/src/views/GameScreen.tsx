import { useEffect, useRef } from 'react';
import type { GameActions } from '../hooks/useGameSession';
import { useGameSounds } from '../hooks/useSound';
import type { RoomState } from '../lib/types';
import { CreatingView } from './CreatingView';
import { LobbyView } from './LobbyView';
import { MatchOverView, RoundResultsView } from './ResultsViews';
import { ChainRevealView, TelephoneTurnView, TelephoneWaitingView } from './TelephoneViews';
import { VotingView } from './VotingView';

function phaseTitle(room: RoomState): string {
  const c = room.competitive;
  const t = room.telephone;
  switch (room.phase) {
    case 'lobby':
      return 'Lobby';
    case 'creating':
      if (t) return t.isYourTurn ? 'Your turn!' : 'Sticker Telephone';
      return c ? `Round ${c.roundNumber} of ${c.totalRounds}: create!` : 'Create!';
    case 'voting':
      return c ? `Round ${c.roundNumber}: vote!` : 'Vote!';
    case 'roundResults':
      return 'Round results';
    case 'chainReveal':
      return 'The big reveal';
    case 'matchOver':
      return 'Match over';
  }
}

/** Picks the view for the current phase and moves focus to its heading on phase changes. */
export function GameScreen({ room, actions }: { room: RoomState; actions: GameActions }) {
  const headingRef = useRef<HTMLHeadingElement>(null);
  const title = phaseTitle(room);
  const phaseKey = `${room.phase}-${room.competitive?.roundNumber ?? 0}-${room.telephone?.turnNumber ?? 0}`;

  useEffect(() => {
    headingRef.current?.focus();
  }, [phaseKey]);

  useGameSounds(room);

  return (
    <div className="game">
      <h2 ref={headingRef} tabIndex={-1} className="game__title">
        {title}
      </h2>
      {renderPhase(room, actions)}
    </div>
  );
}

function renderPhase(room: RoomState, actions: GameActions) {
  const { competitive, telephone } = room;

  switch (room.phase) {
    case 'lobby':
      return <LobbyView room={room} actions={actions} />;
    case 'creating':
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
      return telephone && <ChainRevealView room={room} chain={telephone} actions={actions} />;
    case 'matchOver':
      return <MatchOverView room={room} actions={actions} />;
  }
}

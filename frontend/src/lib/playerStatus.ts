import type { Player, RoomPhase } from './types';

/** Status is always written out in text (and an icon), never shown by colour alone. */
export function playerStatus(player: Player, phase: RoomPhase): { icon: string; text: string } {
  if (player.hasLeft) return { icon: '👋', text: 'Left' };
  if (!player.isConnected) return { icon: '📴', text: 'Offline' };
  switch (phase) {
    case 'writingPrompts':
      return player.hasSubmitted ? { icon: '✅', text: 'Written' } : { icon: '✏️', text: 'Writing…' };
    case 'creating':
      if (player.isActiveTurn) return { icon: '✏️', text: 'Their turn' };
      if (player.isJudge) return { icon: '⚖️', text: 'Judging' };
      return player.hasSubmitted ? { icon: '✅', text: 'Ready' } : { icon: '✂️', text: 'Creating…' };
    case 'voting':
      return player.hasVoted ? { icon: '🗳️', text: 'Voted' } : { icon: '🤔', text: 'Voting…' };
    default:
      return { icon: '🙂', text: 'Here' };
  }
}

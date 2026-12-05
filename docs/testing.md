# Testing

## Automated tests

| Suite | Count | What it covers |
| ----- | ----- | -------------- |
| `StickerParty.Domain.Tests` (xUnit) | 63 | Room codes, nicknames and avatars, joining/leaving, host hand-over, lobby pruning, settings validation, the full competitive phase flow, early advance, no self-votes, one vote per round, scoring and tie placements, composition sanitising, Telephone turn order, skipped turns and the chain reveal. |
| `StickerParty.Api.Tests` (xUnit + `WebApplicationFactory`) | 17 | REST endpoints with ProblemDetails codes (including avatars), auth requirements, room full, sticker search, static stickers and `/health`; two real SignalR clients playing a full match that is then read back from the database; rule violations over the hub; lobby updates and disconnects. |
| Frontend (Vitest + React Testing Library) | 42 | Start screen tabs and character picker, sound toggle and which game event plays which sound, how-to-play carousel, lobby presets and host-only controls, editor reducer (limits, clamping, undo of a whole drag, layers, spread-out placement), time and identity helpers, error messages, start-screen validation, player status text, voting view (no button for your own creation, vote locked after voting). |

Run everything:

```powershell
dotnet test
```

```powershell
cd frontend; npm test
```

The API tests use a temporary SQLite file per test class, so they need no database server. Domain tests inject
time, so timers are tested without waiting.

## Manual test checklist

Use two or more browser tabs (each tab is its own guest) or devices on the same network.

**Start screen and lobby**
- [ ] Pick a character (arrows and dice); it is remembered after a reload and shown to other players.
- [ ] On a phone: the menu, the "How to play" overlay and the pinned start button work.
- [ ] Create a room; the code, invite link and QR code can be used to join.
- [ ] Sound effects play when a player joins, a round starts, the last 5 seconds tick, votes are cast, results
      are revealed and the winner is crowned; the speaker button mutes them and the choice survives a reload.
- [ ] Join from a second tab with the code, and from a third with the invite link.
- [ ] A wrong code shows a clear error; a full room is refused.
- [ ] Only the host can pick presets or change settings; others see them update live.
- [ ] Start is disabled with fewer than two players.

**Competitive match**
- [ ] Everyone sees the same prompt and countdown (also with a skewed computer clock).
- [ ] Stickers can be added, moved, resized, rotated, layered, deleted and undone — with mouse, touch and keyboard.
- [ ] Ready ends the phase early when everyone has submitted; otherwise the work is auto-submitted at the deadline.
- [ ] Voting is anonymous, your own creation has no vote button, and a vote cannot be changed.
- [ ] Round results show authors, votes and points; the scoreboard is correct over several rounds.
- [ ] Final results show the podium; the host can start a rematch.

**Telephone**
- [ ] Only the first player sees the prompt; the next player sees only the previous picture.
- [ ] A player who times out is skipped and the picture carries forward.
- [ ] The reveal shows the prompt and every step in order.

**Resilience**
- [ ] Reloading a tab mid-game resumes in the same phase with the draft kept.
- [ ] Closing the host's tab passes the host role on after about 20 seconds.
- [ ] Stopping and starting the backend: the client reconnects and shows a status message.

**Accessibility and responsiveness**
- [ ] Every action works with the keyboard alone; focus is always visible.
- [ ] A screen reader announces phase changes, the timer at 10 seconds and errors.
- [ ] Status is understandable without colour (text and icons).
- [ ] Layout works at 360 px wide, on a tablet and on desktop; with `prefers-reduced-motion` animations stop.
- [ ] Lighthouse accessibility score of 95 or higher on the start, lobby and game screens.

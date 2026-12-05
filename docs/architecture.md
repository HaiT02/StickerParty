# Architecture

## Layers

```text
React SPA ──HTTP──▶ Controllers ─┐
    │                            ├─▶ RoomService ─▶ GameRoom (domain, in memory, per-room lock)
    └──SignalR──▶ GameHub ───────┘        │
                                          └─▶ IGameArchive ─▶ EF Core ─▶ PostgreSQL
GameLoopService (every 250 ms) ─▶ RoomService.TickAsync ─▶ GameRoom.Tick(now)
```

- **Domain** (`StickerParty.Domain`) has no dependencies. `GameRoom` is the aggregate: membership, settings, the phase
  state machine, submissions, votes, scoring, host hand-over and the Telephone chain. Every method receives the
  current time, so tests can jump through a whole match instantly.
- **Infrastructure** maps finished matches and lobby events to tables and serves the sticker library.
- **Api** wires it together. The hub and controllers are thin; `RoomService` owns locking, broadcasting and
  persistence. Each connected player gets a personal snapshot from `RoomStateMapper`.

## Phase flow

```text
Competitive: Lobby → Creating → Voting → RoundResults ─┬─▶ Creating (next round)
                                                       └─▶ MatchOver → Lobby (rematch)
Telephone:   Lobby → Creating (turn 1 … N, one player at a time) → ChainReveal → MatchOver
```

A phase ends when its deadline passes or early when every present player is done. The host can skip a timer. In
Telephone, a turn that times out adds a "skipped" link that carries the previous picture forward, and absent players
are skipped.

## Disconnects

- A player who disconnects is marked offline and keeps their seat. Rejoining (same token) resumes the game.
- In the lobby, an offline player is removed after 60 s.
- If the host is offline for 20 s (or leaves), the earliest-joined present player becomes host.
- A room with nobody present for 10 minutes is removed from memory.

## Database

Tables: `Users`, `GameRooms`, `RoomPlayers`, `Matches`, `MatchRounds`, `MatchParticipants`, `Submissions`,
`Votes`, `StickerAssets`. Compared with the original plan, three things were added:

- `MatchRounds` stores each round's prompt and number, so a submission belongs to a round rather than repeating the
  prompt.
- `MatchParticipants` stores final score and placement per player, so match history does not need to recompute
  standings.
- `StickerAssets.Emoji` lets the library mix drawn SVG stickers with emoji stickers.
- `Users.Avatar` stores the character a guest picked on the start screen (one of the drawn stickers).

Compositions are stored as a JSON document in `Submissions.CompositionJson`: a list of items with sticker id or text, position (0–1 of
the canvas), scale and rotation. The server sanitises every submission (max 40 items, known stickers only, clamped
values, max 60 characters of text).

## Security

- Guest JWTs signed with HMAC-SHA256; the key must come from configuration (user secrets / environment).
- Rate limiting on guest and room creation.
- Security headers (CSP, `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options`).
- Hidden information (authors during voting, the Telephone prompt) is never sent to clients that may not see it.
- React escapes all user text; nicknames reject control and formatting characters.

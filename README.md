# Sticker Party

A browser-based multiplayer party game. Friends join a private room, get a prompt and race the clock to build a
sticker collage. Everyone votes anonymously for their favourite (no voting for yourself), points are awarded and
the best sticker artist wins. A second, collaborative mode — **Sticker Telephone** — passes one canvas around the
group, where each player only sees the previous player's work and not the original prompt.

Built as a degree project with React + TypeScript, ASP.NET Core, SignalR and PostgreSQL.

## Features

- **Guest play or an account** – pick a character and a nickname and play, no account needed. An optional account
  (user name and password) keeps your name, character, custom stickers and stats on every device.
- **Your own stickers and GIFs** – upload PNG, JPEG, GIF or WebP pictures and use them in games. Accounts keep them on
  the server; guests keep them in their own browser.
- **Keeping it friendly** – nicknames and user names go through a word filter, and the host can turn off players'
  own pictures for the room.
- **Private rooms** – 5-character room codes (no ambiguous `0/O/1/I`) and invite links (`/join/K7QXM`).
- **Host settings** – one-click presets (Classic, Quick round, Speed run, Masterpiece, Telephone, Long distance) or
  custom settings: game mode, rounds (1–10), creation time (30–300 s), voting time (15–120 s), room size (2–12).
- **Real-time lobby** – players with their characters, free seats, host badge and connection status update live over
  SignalR. Invite with a link, the native share sheet on phones, or a QR code.
- **Sticker editor** – add, move, resize, rotate, layer, delete and undo; text stickers with colours; full keyboard
  support (arrow keys move, `+`/`-` resize, `[`/`]` rotate, `Delete` removes, `Ctrl+Z` undoes).
- **Server-controlled timers** – the server owns every deadline; clients only display a countdown that is corrected
  for clock drift. Phases end early when everyone is ready.
- **Anonymous voting and scoring** – 100 points per vote, +50 bonus to the round's top creation(s), shared
  placements on ties.
- **Results, match history and rematch** – round results with authors and votes, a final podium, and the room's
  recent matches stored in the database.
- **Disconnect handling** – reconnecting resumes the game; the host role passes on if the host is gone for 20 s;
  abandoned rooms are cleaned up.
- **Sticker Telephone** (stretch goal) – turn-based chain with a reveal at the end that shows how the prompt drifted.
- **Sound effects** – short jingles for joining, round start, the last seconds, voting, the reveal and the
  winner, synthesised with the Web Audio API (no audio files). A speaker button turns them off and the choice is
  remembered.
- **Accessibility** – labelled controls, status written in text (not colour alone), live regions for timers and
  phase changes, focus moved to the heading on each phase, visible focus rings, `prefers-reduced-motion` support.
- **Responsive** – usable from phone to desktop: on phones the start and lobby screens get a menu, a "How to play"
  overlay and the main button pinned to the bottom; the canvas scales with CSS container query units.

## Tech stack

| Layer     | Choice                                                                                        |
| --------- | --------------------------------------------------------------------------------------------- |
| Frontend  | React 19, TypeScript, Vite, `@microsoft/signalr`, plain CSS (sketchbook design system)        |
| Backend   | ASP.NET Core 8 Web API, SignalR, JWT bearer auth for guests, rate limiting, ProblemDetails     |
| Data      | PostgreSQL 16 via EF Core 8 (Npgsql); SQLite supported for quick local runs and tests         |
| Testing   | xUnit (domain + integration tests with `WebApplicationFactory` and a real SignalR client), Vitest + React Testing Library |
| Tooling   | VS Code workspace (tasks, debug configs), ESLint, Prettier, `.editorconfig`, GitHub Actions, Docker |

## Getting started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download) (any 8.0.1xx or newer; see `global.json`)
- [Node.js 22](https://nodejs.org/) (LTS)
- Optional: [Docker Desktop](https://www.docker.com/products/docker-desktop/) for PostgreSQL
- [VS Code](https://code.visualstudio.com/) – open the repository folder and accept the recommended extensions

```powershell
dotnet tool restore
cd frontend
npm ci
```

### Option A – quickest: SQLite, no database server

1. In VS Code, open **Run and Debug** and start **Full stack (SQLite + Edge)**.
   Or from two terminals:

   ```powershell
   dotnet run --project backend/src/StickerParty.Api --launch-profile "http (SQLite, no PostgreSQL)"
   ```

   ```powershell
   cd frontend; npm run dev
   ```

2. Open <http://localhost:5173>. To play against yourself, open a second **tab** — each tab is its own guest.

### Option B – PostgreSQL in Docker

```powershell
docker compose up -d db
```

Then start **Full stack (PostgreSQL + Edge)** in VS Code (or `dotnet run --project backend/src/StickerParty.Api`).
The API applies EF Core migrations on startup. The development connection string in `appsettings.Development.json`
points at `localhost:5433`.

To use your own PostgreSQL instead, keep the password out of the repository with user secrets:

```powershell
dotnet user-secrets --project backend/src/StickerParty.Api set "ConnectionStrings:StickerParty" "Host=localhost;Port=5432;Database=stickerparty;Username=...;Password=..."
```

### Option C – the whole app in Docker

```powershell
Copy-Item .env.example .env   # then edit the secrets
docker compose up --build
```

The app (API + SignalR + built frontend) runs on <http://localhost:8080>.

## Project structure

```text
StickerParty.sln
backend/
  src/
    StickerParty.Domain/          Game rules: GameRoom state machine, settings, scoring, compositions. No I/O.
    StickerParty.Infrastructure/  EF Core DbContext, entities, migrations, persistence adapters.
    StickerParty.Api/             Controllers, SignalR hub, room registry, game loop, auth, error handling.
  tests/
    StickerParty.Domain.Tests/    Unit tests for the rules (time is injected, so no waiting).
    StickerParty.Api.Tests/       Integration tests over HTTP and SignalR against a temporary SQLite database.
frontend/
  src/
    lib/        API client, SignalR connection, types, time and identity helpers.
    hooks/      useGameSession (connection + state), useCountdown, useStickers.
    editor/     Reducer-based sticker editor and palette.
    components/ Shared UI (player list, countdown, read-only composition view, toasts).
    views/      One view per phase: start, lobby, creating, voting, results, telephone.
scripts/check-hidden-chars.mjs   CI check for invisible/bidirectional Unicode characters.
docs/                            API, architecture and test documentation.
```

## Architecture in short

- **The server is authoritative.** `GameRoom` in the domain layer is a state machine
  (`Lobby → Creating → Voting → RoundResults → … → MatchOver`, or `Creating → ChainReveal` for Telephone). Every
  command validates phase, membership and permissions and throws a `GameRuleException` with a stable error code.
- **Time is an input.** Domain methods take `now`; a `BackgroundService` ticks every 250 ms and advances phases whose
  deadline has passed. This keeps the rules deterministic and fast to test.
- **Live games live in memory**, guarded by a per-room lock. Each player receives their own snapshot
  (`RoomStateDto`), so hidden information — authors during voting, the Telephone prompt — never reaches the browser.
- **The database is the record**: guests, rooms, room players, matches, rounds, participants, submissions, votes and
  sticker assets. Saving is best-effort so a database hiccup does not end a live game; failures are logged.

See [docs/architecture.md](docs/architecture.md) and [docs/api.md](docs/api.md) for details.

## Testing

```powershell
dotnet test
```

```powershell
cd frontend; npm test
```

```powershell
node scripts/check-hidden-chars.mjs
```

What is covered and the manual test checklist are in [docs/testing.md](docs/testing.md). CI
(`.github/workflows/ci.yml`) runs the build with warnings as errors, checks that migrations match the model, runs all
tests, lint, formatting, the hidden-character check and a Docker build.

## Configuration

| Key                              | Purpose                                         | Default                 |
| -------------------------------- | ----------------------------------------------- | ----------------------- |
| `Database:Provider`              | `Postgres` or `Sqlite`                          | `Postgres`              |
| `ConnectionStrings:StickerParty` | Database connection string                      | dev: `localhost:5433`   |
| `Jwt:SigningKey`                 | HMAC key for guest tokens, at least 32 chars    | dev-only key in Development |
| `Jwt:LifetimeHours`              | Guest token lifetime                            | `168`                   |
| `RateLimiting:PermitLimit`       | Requests per window per IP for guest/room creation | `20` per `60` s      |
| `RateLimiting:UploadPermitLimit` | Picture uploads per window per IP               | `30` per `60` s         |

Settings can be given as environment variables with `__` instead of `:` (for example `Jwt__SigningKey`). The app
refuses to start without a valid signing key outside Development.

## Known limitations

- Live rooms are held in memory in a single server process. Scaling to several instances would need a SignalR
  backplane (for example Redis) and shared room state.
- Guests are identified per browser tab (sessionStorage); accounts stay logged in on the device (localStorage).
- Tokens are stateless JWTs, so logging out only forgets the token on the device; it is not revoked on the server.
- Uploaded pictures are not checked automatically for nudity or violence; the host's switch and the name filter are
  the safeguards. An image moderation service would be the next step.
- Chat is out of scope.

## Future work

- More stickers from open-licensed packs (for example Microsoft Fluent Emoji, MIT; OpenMoji, CC BY-SA 4.0 —
  with attribution).
- Animated stickers through the GIPHY or KLIPY APIs via a server-side proxy that keeps the API key secret.
- Automatic image moderation (for example Azure AI Content Safety) and letting the host remove a player.
- Spectator mode and more Telephone variants.

## License

Code: MIT (see `LICENSE` if added). The bundled SVG stickers were drawn for this project.

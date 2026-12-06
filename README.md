# Sticker Party

A browser-based multiplayer party game. Friends join a private room, get a prompt and race the clock to build a
sticker collage. Everyone votes anonymously for their favourite (no voting for yourself), points are awarded and
the best sticker artist wins. Nine game modes change what you make and how it is judged — from finishing a
half-made scene or copying a picture from memory to building one creature together without seeing the other parts.

Built as a degree project with React + TypeScript, ASP.NET Core, SignalR and PostgreSQL.

## Features

- **Guest play or an account** – pick a character and a nickname and play, no account needed. There are 43
  characters: 27 shoulders-up portraits drawn for the game (people of many ages, skin tones and hair types, with
  glasses, beards, a hijab, a turban, a hearing aid, a cochlear implant and a wheelchair, plus animals, robots and
  creatures, each with a quirky detail) and the 16 original sticker characters. An optional account
  (user name and password) keeps your name, character, custom stickers and stats on every device.
- **Your own stickers and GIFs** – upload PNG, JPEG, GIF or WebP pictures and use them in games. Accounts keep them on
  the server; guests keep them in their own browser.
- **Keeping it friendly** – nicknames and user names go through a word filter, and the host can turn off players'
  own pictures for the room.
- **Private rooms** – 5-character room codes (no ambiguous `0/O/1/I`) and invite links (`/join/K7QXM`).
- **Game modes** – the host picks a card on the scrollable Game mode tab, then fine-tunes it under Custom settings,
  which only shows the settings that matter for that mode. Hovering a card (or tabbing to it) shows how the mode
  plays step by step, how many players it needs, how long it takes, how you win and what prompts it uses:

  | Mode | How it works | Judged by |
  | --- | --- | --- |
  | Competitive (Classic, Speed run, Masterpiece, Limited Edition) | Same prompt for everyone | Votes |
  | Complete the Picture | Everyone finishes the same half-made scene (a locked layer) | Votes |
  | Sticker Fashion | Dress up the same character for a theme | Votes |
  | Knock-Off | See a picture for a few seconds, then copy it from memory | Votes, next to the original |
  | Poster Battle | Movie posters, game covers and ads | Votes |
  | Secret Prompt | Everyone gets a different secret prompt | Guesses: 100 per right guess, 50 to the author per right guess |
  | Versus | Two players duel on opposite sides of a prompt (Cats vs Dogs, Hero vs Villain); the others judge. Needs 3 players; everyone takes a turn as judge | Votes per duel, +50 to the duel winner |
  | Exquisite Stickers | Head, body and legs of a creature, made by different players who only see a strip of the part above | Reveal |
  | Sticker Telephone | Take turns adding to one shared picture without the original prompt | Reveal |
  | Missing Piece | Pass a picture around; each turn take one thing away and add two | Reveal |
  | Story Mode | Picture, then a written "what happens next", then a picture of that, and so on | Reveal, page by page |
  | Solo | No timer and no votes: make whatever you want, alone or with friends. Everyone has a gallery of their own pictures (start a new one or go back to an old one, up to 12 each), sees what the others are making right now, and can ask to help; when the owner says yes, both work on the same picture at the same time. The host ends the game | Nothing: all pictures are shown at the end, with who helped |

- **Prompts to follow** – every mode that uses prompts has its own built-in deck (general prompts, posters, fashion
  themes, creatures, versus pairs and story openings). Under Custom settings the host can also write up to 40
  *own prompts* (one per line, max 100 characters, through the word filter), and turn on *players write the
  prompts*: the match then starts with 45 seconds where everyone writes one prompt (in Versus, two sides of a duel).
  The players' prompts are dealt first, then the host's, in random order, and the built-in deck takes over when they
  run out. In Versus an own prompt is written as two sides, `Tea vs Coffee`. Only the host sees the host's list;
  the other players see how many there are, and nobody sees who wrote which player prompt.
- **GIFs from GIPHY** – a *GIFs* tab in the sticker library searches GIPHY's animated stickers and GIFs (rated G
  only) through the server, so the API key never reaches the browser. Results are cached for 30 minutes, and only
  GIFs the server has shown in a search can be placed, so nobody can slip in one the rating filter left out. They
  follow the host's *allow players' own stickers and GIFs* switch, and are turned off when no key is set.
- **Daily challenge** – one prompt a day for everyone, the same in every room. Make one picture without a room,
  then look through the day's gallery and like your favourites; yesterday's top three are shown with medals.
- **Host settings** – rounds (1–10) or laps, creation time (30–300 s), voting or guessing time (15–120 s), room size
  (2–12), and rules inspired by party drawing games' custom settings: *less time each round* (20 % less per round,
  never under 20 s), *stickers per picture* (a cap), *sticker pack* (each round deals a random pack of 6–15 stickers),
  *allow text* and *allow players' own stickers and GIFs*. The server checks every rule when a picture is handed in.
- **Real-time lobby** – players with their characters, free seats, host badge and connection status update live over
  SignalR. Invite with a link, the native share sheet on phones, or a QR code.
- **Pen and eraser** – a *Pen* tab beside *Stickers* and *Text* draws on the canvas. A *Colour* slider (grey, then
  the colour wheel), a *Shade* slider (black → the colour → white) and a *Size* slider (2–60) pick any pen, with a
  preview of the line and its colour name for screen readers.
  The eraser only rubs out pen lines, never stickers or text. Lines are kept as simplified vector strokes (not
  pixels), so a drawing stays small, sharp at any size, and is checked by the server like everything else.
- **Drag stickers out** – stickers, own stickers and GIFs can be dragged from the library to where they should go on
  the canvas with a mouse or pen; clicking still adds them, and on phones a tap does.
- **Sticker editor** – add, move, resize, rotate, layer, delete and undo; text stickers with colours; full keyboard
  support (arrow keys move, `+`/`-` resize, `Q`/`E` rotate, `Delete` removes, `Ctrl+Z` undoes).
- **Server-controlled timers** – the server owns every deadline; clients only display a countdown that is corrected
  for clock drift. Phases end early when everyone is ready.
- **3, 2, 1, Go!** – a match starts with an animated countdown: each number slaps onto the screen like a sticker,
  with a wood-block tock, and the first timer only starts after "Go!". Every player sees the same beat, because the
  server sends when play starts.
- **Anonymous voting and scoring** – 100 points per vote, +50 bonus to the round's top creation(s), shared
  placements on ties.
- **Results, match history and rematch** – round results with authors and votes, a final podium, and the room's
  recent matches stored in the database.
- **Disconnect handling** – reconnecting resumes the game; the host role passes on if the host is gone for 20 s;
  abandoned rooms are cleaned up.
- **Reveals** – chain modes end with a step-by-step reveal of how the picture drifted; Exquisite Stickers stacks
  each creature's parts and credits who made them.
- **Craft-box sound effects** – a sticker slapped down and peeled off, a page turning when a round starts, pencil
  taps for the last seconds, scissor snips, a crayon mark when you vote, paper rustling at the reveal, a pen scribble
  and an eraser rub, and marimba notes and confetti for the winner. All are synthesised with the Web Audio API
  (filtered noise and short tones, no audio files). A speaker button turns them off and the choice is remembered.
- **Home** – the "Sticker Party" logo leads back to the start page; from a room it first asks whether to leave.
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
| `RateLimiting:GifPermitLimit`    | GIF searches per window per IP                  | `40` per `60` s         |
| `Giphy:ApiKey`                   | GIPHY API key; GIFs are off without one         | empty                   |
| `Giphy:Rating`                   | Highest GIPHY content rating shown              | `g`                     |
| `Giphy:CacheMinutes`             | How long search results are kept                | `30`                    |

Settings can be given as environment variables with `__` instead of `:` (for example `Jwt__SigningKey`). The app
refuses to start without a valid signing key outside Development.

Keep the GIPHY key out of the repository. Locally, store it in user secrets:

```bash
dotnet user-secrets --project backend/src/StickerParty.Api set "Giphy:ApiKey" "<your key>"
```

In Docker or production, set the `Giphy__ApiKey` environment variable (`GIPHY_API_KEY` in `docker-compose.yml`). A
GIPHY beta key allows 100 searches an hour; ask GIPHY for a production key before launch.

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
- KLIPY as a second GIF source next to GIPHY (it needs the site's domain, so it fits once the game is hosted).
- Automatic image moderation (for example Azure AI Content Safety) and letting the host remove a player.
- Spectator mode.
- Notifications when a new daily challenge prompt is out, and a weekly challenge with a longer deadline.

## License

Code: MIT (see `LICENSE` if added). The bundled SVG stickers were drawn for this project.

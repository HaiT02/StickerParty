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
  current time, so tests can jump through a whole match instantly. Random content (scenes, dress-up models,
  Knock-Off pictures, sticker packs) comes from `IGameContent`, which tests seed so every run is the same.
- **Infrastructure** maps finished matches and lobby events to tables and serves the sticker library.
- **Api** wires it together. The hub and controllers are thin; `RoomService` owns locking, broadcasting and
  persistence. Each connected player gets a personal snapshot from `RoomStateMapper`.

## Phase flow

Each game mode belongs to one of three flows (`GameModes.FlowOf`), and modes with the same flow share the state
machine and the screens:

```text
(any flow, optional)  Lobby → WritingPrompts (everyone writes a prompt) → the first round or turn below
Rounds   (Competitive, Complete the Picture, Sticker Fashion, Knock-Off, Poster Battle, Secret Prompt, Versus):
         Lobby → Creating → Voting → RoundResults ─┬─▶ Creating (next round)
                                                   └─▶ MatchOver → Lobby (rematch)
Chain    (Sticker Telephone, Missing Piece, Story Mode):
         Lobby → Creating (turn 1 … N, one player at a time) → ChainReveal → MatchOver
Sections (Exquisite Stickers):
         Lobby → Creating (head, then body, then legs; everyone at once) → ChainReveal (one creature at a time) → MatchOver
```

The modes differ in how a round is set up (`BeginRound`: a locked base layer, a reference that hides itself after
the peek, a different secret prompt per player, a sticker pack) and in how a creation is checked (`CheckRules`).
Secret Prompt replaces votes with guesses and scores them with `ScoreCalculator.CalculateGuessPoints`. In Exquisite
Stickers, player *i* works on creature (*i* + step) mod *n*, so nobody makes two parts of the same creature.

Versus pairs the present players into duels (`Duel(number, leftId, rightId)`) on the two sides of an `A vs B`
prompt. With an odd number of players, the one who has judged least sits out and judges; judges cannot hand in and
do not hold the phase up. Votes are kept per (voter, duel), nobody votes in their own duel, and
`ScoreCalculator.CalculateDuelPoints` gives 100 per vote, +50 to each duel's winner, and +50 to a player whose
opponent handed in nothing. Story Mode is a chain whose odd turns are writing turns (`SubmitStoryText`, at most
120 characters, shorter timer): a picture turn sees only the latest text (or the opening prompt) and starts from a
blank page; a writing turn sees only the latest picture. A saved story keeps each written page as a picture with one
text item.

**Solo.** Solo is a studio, not a round-based mode (`MatchFlow.Studio`): no timers, no votes, and it can start with
one player (`GameModes.MinPlayers`). The match keeps a `SoloStudio` with every `SoloPicture` (owner, an idea from the
prompt deck, the picture, a `Version`, the helpers the owner let in and everyone who changed it) and which picture
each player has open. Players start new pictures (up to `GameTiming.MaxSoloPicturesPerPlayer`) or go back to old
ones; the snapshot shows the others' open pictures live, so friends can watch and ask to help. The owner answers;
a "no thanks" is remembered until they ask again. The phase stays `Creating` with no `PhaseEndsAt` until the host
calls `FinishSolo`; the pictures with something on them are archived as the match's submissions. Solo matches count
no wins or points in account stats.

Several people can change one picture at the same time, so `EditSoloPicture` sends a `CompositionEdit` (what
changed) instead of the whole picture. The server applies it to its current picture: whole items are last write wins,
but pen lines have their own ids and are merged one by one, so two people drawing on the same layer keep both lines;
a reorder only moves the items it names. The browser (`useSharedEditor`) keeps one change in flight at a time, sent at
most every 150 ms. When a newer picture arrives it works out what the others changed since its last send and lays its
own unsent changes on top, so nobody's work flickers away; undo only takes back your own steps. If the server refuses
a change (a room rule), the editor goes back to the server's picture.

**Prompts.** Prompts come from an `IPromptSource` with a deck per kind (general, posters, fashion themes,
creatures, versus pairs, story openings), each shuffled and dealt without repeats. When the host has written own
prompts, `StartMatch` wraps the deck in a `CustomFirstPromptSource` for that match: the host's prompts are dealt
first in random order, then the built-in deck takes over. Versus only takes own prompts that `VersusSides.TryParse`
can split (`vs`, `versus` or `mot`).

**Players write the prompts.** With `PlayersWritePrompts` on, and in a mode that uses prompts, `StartMatch` creates
the match but stops in `WritingPrompts`. The phase ends when every present player has written one, when its 45
seconds run out, or when the host skips it; `BeginPlay` then deals the players' prompts first, then the host's, then
the built-in deck.

**GIFs.** `GiphyGifSearch` calls the GIPHY API from the server (typed `HttpClient`, request logging turned off
because the URL holds the key), caches each result page in `IMemoryCache` and remembers the GIF ids it showed.
`CompositionInput` only accepts `giphy:` ids from that set, so the G rating cannot be bypassed by sending an id by
hand. Compositions store only the id; browsers load the picture from GIPHY.

**Daily challenge.** `DailyChallenge.PromptFor(day)` picks the day's prompt from a fixed shuffle of the general and
poster decks, so every server gives the same prompt without storing it; a day is a UTC date. The challenge lives
outside rooms: `ChallengeController` stores one entry per player and day (`ChallengeEntries`, unique on day and user)
and likes in `ChallengeLikes`. Entries go through the same composition clean-up as the hub (`CompositionInput`).

**Start countdown.** `StartMatch` sets `PlayStartsAt` three seconds ahead (`GameTiming.StartCountdown`) and starts
the first phase's timer from there, so the countdown takes no time from the first round or the prompt writing. The
snapshot carries `playStartsAt` while it lies ahead; each browser works out the beat from it with the same clock
offset it uses for timers, keeps the game screen `inert` until "Go!", and shows the round timer at its full length
until then. Tests set `StartCountdown` to zero.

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
`Votes`, `StickerAssets`, `UploadedImages`, `SavedStickers`, `ChallengeEntries`, `ChallengeLikes`. Compared with the original plan, these things were added:

- `MatchRounds` stores each round's prompt and number, so a submission belongs to a round rather than repeating the
  prompt.
- `MatchParticipants` stores final score and placement per player, so match history does not need to recompute
  standings.
- `StickerAssets.Emoji` lets the library mix drawn SVG stickers with emoji stickers.
- `Users.Avatar` stores the character a guest picked on the start screen: one of the shoulders-up portraits in
  `wwwroot/avatars`, or one of the original characters, which reuse the sticker drawings.
- Optional accounts live in the same `Users` table: `Username`, `NormalizedUsername` (unique, for case-insensitive
  log in) and `PasswordHash`. Guests leave them empty. Creating an account while playing as a guest fills them in
  for that guest, so the match history is kept.
- `UploadedImages` holds player pictures (bytes, real content type, SHA-256 so the same picture is stored once per
  player). `SavedStickers` is an account's library of them. A guest's library is kept in the browser (IndexedDB)
  instead; a picture is only uploaded when it is placed on a canvas, because the other players must be able to see it.
  Compositions place an uploaded picture with the sticker id `custom:<image id>`.

Compositions are stored as a JSON document in `Submissions.CompositionJson`: a list of items with sticker id or text, position (0–1 of
the canvas), scale and rotation, or a drawing layer with pen strokes. The server sanitises every submission (max 40
items, known stickers only, clamped values, max 60 characters of text, at most 400 strokes and 6 000 points).

**Drawing.** The pen draws vector strokes, not pixels. While drawing, points closer than 2 units are skipped, and
when the stroke ends it is simplified (Ramer–Douglas–Peucker, 1.2 units), which keeps a picture far below the hub's
128 KB message limit. Ink goes on the drawing layer at the top of the picture, or on a new layer when a sticker or
text is on top, so layering works as with stickers. The eraser is a stroke too: `DrawingLayer` renders each eraser
as an SVG mask over the ink drawn before it, so it never touches stickers or text, and undo works stroke by stroke.
In Missing Piece and the chain modes a layer with new strokes counts as something new (`SameContentAs`).

**A token whose user is gone.** A guest token stays valid for 7 days, so after a development database is reset its
user row can be missing, and saving anything for that player (an uploaded picture, a challenge entry) would fail on
the foreign key. `KnownUser` runs when a token is validated: a missing guest row is made again from the token's
name and character, an account that no longer exists is turned away with 401, and known users are remembered for 30
minutes so this costs one lookup per player.

## Security

- Guest and account JWTs signed with HMAC-SHA256; the key must come from configuration (user secrets / environment).
- Passwords are hashed with ASP.NET Core Identity's `PasswordHasher` (salted PBKDF2, HMAC-SHA512); old hashes are
  upgraded on log in. A wrong user name and a wrong password get the same answer and take the same time.
- Uploaded pictures: only PNG, JPEG, GIF and WebP (no SVG, which can carry scripts). The format and size are read from
  the file's bytes, not its name; pictures over 2 MB or 2048 × 2048 px are refused. They are served with
  `nosniff` and `Content-Security-Policy: default-src 'none'; sandbox`.
- Moderation: nicknames and user names go through a word filter (slurs, sexual words and strong swearing in English
  and Swedish, including tricks like `f.u.c.k` and `b1tch`). The host can turn off players' own pictures for a room.
- Rate limiting on guest, account, log-in and room creation, and a separate limit for picture uploads.
- Security headers (CSP, `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options`).
- Hidden information (authors during voting, the Telephone prompt) is never sent to clients that may not see it.
- React escapes all user text; nicknames reject control and formatting characters.

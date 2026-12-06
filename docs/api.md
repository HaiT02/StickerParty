# API reference

All JSON uses camelCase; enums are camelCase strings (`"competitive"`, `"voting"`). Errors are
[RFC 9457 ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) with an extra `code` that the frontend can rely on.

## Authentication

`POST /api/guests` returns a signed JWT for a guest, and `POST /api/accounts` or `POST /api/accounts/login` one for
an account. Send it as `Authorization: Bearer <token>` to REST endpoints. Account tokens also carry a `username`
claim, and every response that hands out a token includes `username` (null for guests).
The SignalR client sends it as the `access_token` query parameter, which the server only accepts on `/hubs/*`
(WebSockets cannot set headers). The token's `sub` claim is the player id.

## REST endpoints

| Method | Path                         | Auth | Description                                                       | Success |
| ------ | ---------------------------- | ---- | ----------------------------------------------------------------- | ------- |
| POST   | `/api/guests`                | –    | Create a guest `{ nickname, avatar? }` → `{ userId, nickname, avatar, token, expiresAt }`. Rate limited. | 201 |
| PUT    | `/api/guests/me`             | yes  | Change nickname and/or avatar, returns a new token.               | 200     |
| POST   | `/api/accounts`              | optional | Create an account `{ username, password, nickname?, avatar? }`. Called with a guest token, that guest becomes the account and keeps its history. Rate limited. | 201 |
| POST   | `/api/accounts/login`        | –    | Log in `{ username, password }` (user name is case-insensitive). Rate limited. | 200 |
| GET    | `/api/accounts/me`           | account | `{ userId, username, nickname, avatar, createdAt, stats: { matchesPlayed, wins, totalPoints } }`. 404 for guests. | 200 |
| GET    | `/api/accounts/me/stickers`  | account | The account's saved custom stickers.                          | 200     |
| POST   | `/api/accounts/me/stickers`  | account | Multipart `file` (+ `name`): upload a picture and save it to the account. | 201 |
| DELETE | `/api/accounts/me/stickers/{id}` | account | Remove a sticker from the library (the picture stays for old matches). | 204 |
| POST   | `/api/images`                | yes  | Multipart `file`: upload a picture to use in a game → `{ imageId, stickerId, url }`. PNG, JPEG, GIF or WebP, max 2 MB and 2048 × 2048 px. Rate limited. | 201 |
| GET    | `/api/images/{id}`           | –    | The picture, cached for a year, served with a sandboxing CSP.     | 200     |
| GET    | `/api/avatars`               | –    | Characters to pick from: `[{ id, name, description, assetPath }]`. Portraits are served from `/avatars`, the original characters from `/stickers`. | 200     |
| POST   | `/api/rooms`                 | yes  | Create a room; the caller becomes host. Rate limited.             | 201     |
| GET    | `/api/rooms/{code}`          | –    | Room summary `{ code, playerCount, maxPlayers, phase, isJoinable }`. | 200  |
| POST   | `/api/rooms/{code}/players`  | yes  | Join a room (checked before the SignalR connection is opened).    | 200     |
| GET    | `/api/rooms/{code}/matches`  | –    | Recent finished matches with final standings.                     | 200     |
| GET    | `/api/challenge`             | yes  | Today's daily challenge: `{ day, prompt, endsAt, serverNow, yourEntry, entries, entryCount, yesterday }`. `entries` is the day's gallery (newest 60, with `likes`, `likedByYou`, `isYours`); `yesterday` is `{ day, prompt, top }` with the three most liked. | 200 |
| POST   | `/api/challenge/entries`     | yes  | Hand in today's picture `{ composition }`; one per player and day. | 201     |
| PUT    | `/api/challenge/entries/{id}/like` | yes | Like a picture from today (not your own). Liking twice is still one like. | 204 |
| DELETE | `/api/challenge/entries/{id}/like` | yes | Take the like back.                                         | 204     |
| GET    | `/api/gifs?search=&kind=&offset=` | yes | GIPHY search through the server (`kind` is `stickers` or `gifs`; trending when `search` is empty) → `{ results: [{ stickerId, title, previewUrl, width, height }], nextOffset }`. Rated G, cached, rate limited. 503 `gifs_unavailable` without a key or when GIPHY fails. | 200 |
| GET    | `/api/stickers?search=&category=` | – | Sticker library, cached for 5 minutes.                          | 200     |
| GET    | `/health`                    | –    | Liveness plus a database check.                                   | 200     |

## SignalR hub: `/hubs/game`

Client → server methods. Every method requires a guest token. Rule violations come back as a `HubException` whose
message is safe to show to the player.

| Method                          | Who          | When                    |
| ------------------------------- | ------------ | ----------------------- |
| `JoinRoom(code)` → `RoomState`  | room member  | any time (also used to resume after a reload) |
| `LeaveRoom()`                   | member       | any time                |
| `UpdateSettings(settings)`      | host         | lobby (see settings below) |
| `StartMatch()`                  | host         | lobby, at least 2 players present (Versus: 3, Solo: 1) |
| `SubmitComposition(composition)`| player       | creating (chain modes: only on your turn; Exquisite Stickers: once per part) |
| `SubmitWrittenPrompt(prompt)`   | player       | writingPrompts phase, once: a prompt for the match (max 100 characters, word filter; Versus: `A vs B`) |
| `SubmitStoryText(text)`         | player       | Story Mode, on your writing turn: what happens next (max 120 characters) |
| `CastVote(submissionId)`        | player       | voting; not your own submission, once per round; not in Secret Prompt. Versus: one vote per duel, never in your own duel |
| `GuessPrompt(submissionId, option)` | player   | Secret Prompt voting phase: index into `promptOptions`; not your own, once per creation |
| `Advance()`                     | host         | skip the rest of the current timer (also starts the match early while prompts are written); does nothing in Solo |
| `NewSoloPicture()` → `pictureId` | player      | Solo: start a new picture of your own (at most 12 each) and work on it |
| `OpenSoloPicture(pictureId)`    | player       | Solo: work on one of your pictures again, or on one you were let in to help with |
| `EditSoloPicture(pictureId, edit)` | owner or helper | Solo: a change to a picture, merged with what the others changed (see below) |
| `AskToHelp(pictureId)`          | player       | Solo: ask the owner of a picture someone is working on whether you may help |
| `AnswerHelp(pictureId, requesterId, allow)` | owner | Solo: say yes or no to a request |
| `StopHelping(pictureId, helperId)` | owner, or the helper themself | Solo: end someone's helping; they go back to their own latest picture |
| `FinishSolo()`                  | host         | Solo: end the match and show every picture with something on it |
| `ReturnToLobby()`               | host         | match over (rematch)    |

Server → client event: **`roomState`** – a full snapshot for *that* player. It includes `serverNow` and
`phaseEndsAt` so the client can show an accurate countdown, and `playStartsAt` while a new match is in its
three-second "3, 2, 1" start countdown (`null` otherwise; the first `phaseEndsAt` already counts from it). It only contains what the player may see: during
voting, submissions are anonymous (`authorId` is `null`, `isYours` marks your own); in Telephone, the prompt is only
sent to the first contributor and during the reveal. Mode-specific parts of the snapshot: `competitive.base` (the
locked scene or character), `competitive.reference` and `referenceVisibleUntil` (Knock-Off; the reference is left out
once the peek is over and comes back when voting), `competitive.stickerPack`, `competitive.promptOptions` (Secret
Prompt, from voting on; each player's own `prompt` is on their submission), and `exquisite` (the current section,
your creature's part above and, during the reveal, the finished creatures), `competitive.versus` (`left`, `right`,
`yourSide` and the `duels` with `isYours`, `canVote` and `yourVote`; submissions carry `duel` and `side`, players
`isJudge`) and `telephone.story` (`isTextTurn`, the `textToIllustrate` or `pictureToContinue` for the player whose
turn it is, and the `opening` during the reveal; written pages are chain links with `text`). `matchMode` is the mode
of the running match. In the `writingPrompts` phase (before the first round, when the host turned on
`playersWritePrompts`), `promptWriting` holds `yourPrompt`, `written`, `writers` and `sides` (Versus), and a
player's `hasSubmitted` means they have written theirs.

In Solo, `solo` holds `yourPictureId` (the picture you are working on), `maxPicturesEach`, the `helpRequests` waiting
for *your* answer, and the `pictures`. Each picture has `ownerId`, `idea`, `version` (goes up with every change),
`helperIds` (who may change it now), `madeWithIds` (everyone besides the owner who changed it, also after they
stopped helping), `workingIds` (who has it open), `canEdit` and `yourRequest` (`"pending"`, `"declined"` or `null`).
Its `composition` is only sent when you may change it, when someone is working on it (so the others can watch), or
when the match is over; at the end, empty pictures are left out.

`EditSoloPicture` takes a change, not a whole picture, so two people can work at the same time without
overwriting each other: `{ upserts, removes, strokes, order }`. `upserts` are whole items to add or replace (a pen
layer that already exists keeps the lines that are only on the server), `removes` are item ids, `strokes` are
`{ itemId, add, remove }` to add or take away single pen lines by their `id`, and `order` lists item ids in their new
order (only those items move, inside the places they had). Applying the same change twice changes nothing, and the
merged picture is checked against the room's rules like any other.

**Settings** (`RoomSettingsDto`): `mode` (`competitive`, `completeThePicture`, `stickerFashion`, `knockOff`,
`posterBattle`, `secretPrompt`, `versus`, `exquisiteStickers`, `telephone`, `story`, `missingPiece`), `rounds` 1–10, `creationSeconds`
30–300, `votingSeconds` 15–120, `maxPlayers` 2–12, `allowCustomStickers`, `allowText`, `maxStickers` (0 = no limit,
otherwise up to 40; Missing Piece needs at least 2), `stickerPackSize` (0 = whole library, otherwise 4–30) and
`fasterEachRound` (20 % less creation time per round or lap, never under 20 s). The rules are checked on the server
when a creation is handed in; only newly added items count, so locked layers and earlier turns never break them.
`customPrompts` is the host's own prompt list (at most 40, each at most 100 characters, through the word filter;
tidied and de-duplicated when saved). It is only sent to the host; everyone else gets `customPromptCount`.
`playersWritePrompts` starts the match with everyone writing a prompt; those are dealt before the host's.

**Pen drawings** are items with `kind: "drawing"`: a layer over the whole canvas with a list of `strokes`, each
`{ color, width, erase, points }`. Points are `x, y` pairs of whole numbers on a 1000 × 750 canvas; `width` is 2–120
in the same units. An `erase` stroke rubs out the ink drawn before it in that layer (its colour is ignored). The
server clamps points and widths, keeps the layer at the centre without scale or rotation, and allows at most 400
strokes and 6 000 points per picture. Hub messages may be up to 128 KB for this.

**Stickers in a composition** are built-in sticker ids, `custom:<image id>` for an uploaded picture, or
`giphy:<GIPHY id>` for a GIF. A GIF is only accepted if a search on this server showed it in the last 12 hours, and
like uploaded pictures it follows `allowCustomStickers`. Browsers load GIFs from `https://i.giphy.com`, which the
Content-Security-Policy allows.

## Error codes

| `code`                | HTTP | Meaning                                         |
| --------------------- | ---- | ----------------------------------------------- |
| `invalid_nickname`    | 400  | Empty, too long (20+), contains control characters, or caught by the name filter |
| `invalid_username`    | 400  | Not 3–20 characters of A–Z, digits, `_` and `-`, or caught by the name filter |
| `invalid_password`    | 400  | Shorter than 8 or longer than 128 characters     |
| `invalid_image`       | 400  | Not a PNG, JPEG, GIF or WebP, or too big         |
| `invalid_credentials` | 401  | Wrong user name or password (same answer for both) |
| `account_required`    | 403  | Sticker libraries are for accounts; guests keep theirs in the browser |
| `username_taken`      | 409  | Another account has that user name               |
| `already_has_account` | 409  | The caller is already logged in to an account    |
| `sticker_library_full`| 409  | An account keeps at most 60 custom stickers      |
| `invalid_avatar`      | 400  | Not one of the characters from `/api/avatars`   |
| `invalid_room_code`   | 400  | Not 5 characters from the room-code alphabet    |
| `invalid_settings`    | 400  | A setting is outside its allowed range          |
| `invalid_composition` | 400  | Empty or malformed creation, or it breaks a room rule (text, own stickers, pack, sticker cap, Missing Piece) |
| `not_enough_players`  | 400  | Fewer than 2 present players (Versus: 3)        |
| `not_in_room`         | 400  | Caller is not a member of the room              |
| `not_your_turn`       | 400  | Telephone: another player is creating; Versus: the judge cannot hand in |
| `unknown_submission`  | 400  | Vote for a submission that does not exist       |
| `self_vote`           | 400  | Vote for (or guess, or like) your own creation, or vote in your own duel |
| `invalid_guess`       | 400  | Not a Secret Prompt round, or the option does not exist |
| `invalid_prompt`      | 400  | A written prompt is empty, too long, not allowed by the word filter, or (Versus) not two sides |
| `not_host`            | 403  | Host-only action                                |
| `room_not_found`      | 404  | No such room (or it was cleaned up)             |
| `entry_not_found`     | 404  | No daily challenge picture with that id today   |
| `room_full`           | 409  | Room has reached max players                    |
| `match_in_progress`   | 409  | New players cannot join mid-match               |
| `nickname_taken`      | 409  | Someone in the room already uses that nickname  |
| `wrong_phase`         | 409  | Action not allowed in the current phase         |
| `already_submitted`   | 409  | Creation already sent this round                |
| `already_voted`       | 409  | Vote already cast this round (or in this duel)  |
| `already_entered`     | 409  | You already handed in today's challenge picture |
| `gifs_unavailable`    | 503  | No GIPHY key is set, or GIPHY could not be reached |
| –                     | 429  | Rate limit exceeded (`Retry-After` header)      |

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
| GET    | `/api/avatars`               | –    | Characters to pick from: `[{ id, name, assetPath }]`.             | 200     |
| POST   | `/api/rooms`                 | yes  | Create a room; the caller becomes host. Rate limited.             | 201     |
| GET    | `/api/rooms/{code}`          | –    | Room summary `{ code, playerCount, maxPlayers, phase, isJoinable }`. | 200  |
| POST   | `/api/rooms/{code}/players`  | yes  | Join a room (checked before the SignalR connection is opened).    | 200     |
| GET    | `/api/rooms/{code}/matches`  | –    | Recent finished matches with final standings.                     | 200     |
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
| `StartMatch()`                  | host         | lobby, at least 2 players present |
| `SubmitComposition(composition)`| player       | creating (chain modes: only on your turn; Exquisite Stickers: once per part) |
| `CastVote(submissionId)`        | player       | voting; not your own submission, once per round; not in Secret Prompt |
| `GuessPrompt(submissionId, option)` | player   | Secret Prompt voting phase: index into `promptOptions`; not your own, once per creation |
| `Advance()`                     | host         | skip the rest of the current timer |
| `ReturnToLobby()`               | host         | match over (rematch)    |

Server → client event: **`roomState`** – a full snapshot for *that* player. It includes `serverNow` and
`phaseEndsAt` so the client can show an accurate countdown, and it only contains what the player may see: during
voting, submissions are anonymous (`authorId` is `null`, `isYours` marks your own); in Telephone, the prompt is only
sent to the first contributor and during the reveal. Mode-specific parts of the snapshot: `competitive.base` (the
locked scene or character), `competitive.reference` and `referenceVisibleUntil` (Knock-Off; the reference is left out
once the peek is over and comes back when voting), `competitive.stickerPack`, `competitive.promptOptions` (Secret
Prompt, from voting on; each player's own `prompt` is on their submission), and `exquisite` (the current section,
your creature's part above and, during the reveal, the finished creatures). `matchMode` is the mode of the running
match.

**Settings** (`RoomSettingsDto`): `mode` (`competitive`, `completeThePicture`, `stickerFashion`, `knockOff`,
`posterBattle`, `secretPrompt`, `exquisiteStickers`, `telephone`, `missingPiece`), `rounds` 1–10, `creationSeconds`
30–300, `votingSeconds` 15–120, `maxPlayers` 2–12, `allowCustomStickers`, `allowText`, `maxStickers` (0 = no limit,
otherwise up to 40; Missing Piece needs at least 2), `stickerPackSize` (0 = whole library, otherwise 4–30) and
`fasterEachRound` (20 % less creation time per round or lap, never under 20 s). The rules are checked on the server
when a creation is handed in; only newly added items count, so locked layers and earlier turns never break them.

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
| `not_enough_players`  | 400  | Fewer than 2 present players                    |
| `not_in_room`         | 400  | Caller is not a member of the room              |
| `not_your_turn`       | 400  | Telephone: another player is creating           |
| `unknown_submission`  | 400  | Vote for a submission that does not exist       |
| `self_vote`           | 400  | Vote for (or guess) your own creation           |
| `invalid_guess`       | 400  | Not a Secret Prompt round, or the option does not exist |
| `not_host`            | 403  | Host-only action                                |
| `room_not_found`      | 404  | No such room (or it was cleaned up)             |
| `room_full`           | 409  | Room has reached max players                    |
| `match_in_progress`   | 409  | New players cannot join mid-match               |
| `nickname_taken`      | 409  | Someone in the room already uses that nickname  |
| `wrong_phase`         | 409  | Action not allowed in the current phase         |
| `already_submitted`   | 409  | Creation already sent this round                |
| `already_voted`       | 409  | Vote already cast this round                    |
| –                     | 429  | Rate limit exceeded (`Retry-After` header)      |

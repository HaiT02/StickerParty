# Testing

## Automated tests

| Suite | Count | What it covers |
| ----- | ----- | -------------- |
| `StickerParty.Domain.Tests` (xUnit) | 180 | Room codes, nicknames and avatars (unique ids, a name, a description and a picture for every character, the original sticker characters still valid), user name and password rules, the name filter (blocked words and look-alike tricks, without blocking names like "Scunthorpe" or "Peacock"), image format and size detection from the bytes, the host's custom-sticker switch, joining/leaving, host hand-over, lobby pruning, settings validation, the full competitive phase flow, early advance, no self-votes, one vote per round, scoring and tie placements, composition sanitising, Telephone turn order, skipped turns and the chain reveal; every game mode: scene and model layers, the Knock-Off reference hiding after the peek, sticker packs and caps, text and custom sticker rules, the faster timer, Secret Prompt options and guess scoring, Missing Piece (take one, add two) and Exquisite Stickers rotation, skipped parts and creature reveal; own prompts (used first, tidied, filtered, max length), splitting `A vs B` prompts, Versus pairing, judges, per-duel votes, duel scoring, walkovers and judge rotation; Story Mode turns that alternate pictures and writing, blank pages, a missed writing turn and saved stories; the daily challenge prompt; players writing the prompts (the phase, the order prompts are dealt in, checks, skipping and time running out, modes without prompts); GIPHY sticker ids and the host's switch for them; pen drawings (clamped points and widths, a layer that always covers the canvas, the eraser, whole points only, the detail limit over all layers, new strokes counting as new); the first timer (a round or the prompt writing) starting after the three-second start countdown; Solo (one player can start it, no timer, a picture and an idea for everyone, new pictures and going back to old ones, the per-player limit, helping only after the owner says yes, a remembered no thanks, a helper sent back to their own picture, two people drawing on one layer keeping both lines, undo of one line, moving and reordering without losing someone else's new sticker, the room's rules on merged pictures, no handing in, only the host finishing, empty pictures left out). |
| `StickerParty.Api.Tests` (xUnit + `WebApplicationFactory`) | 58 | REST endpoints with ProblemDetails codes (including avatars: every character's picture is served, new portraits and the original sticker characters can both be picked), accounts (sign-up, unique names, hashed passwords, log in from another device, same answer for wrong name and wrong password, a guest keeping its id when it signs up, stats), picture uploads (served back with a sandbox CSP, de-duplicated, SVG disguised as PNG refused), account sticker libraries, a game that uses an uploaded sticker, auth requirements, room full, sticker search, static stickers and `/health`; two real SignalR clients playing a full match that is then read back from the database; rule violations over the hub; lobby updates and disconnects; a Secret Prompt match with guesses over the hub and an Exquisite Stickers match from start to reveal; Story Mode and Versus matches over the hub; own prompts that only the host can read; the daily challenge (one picture a day, likes, no liking your own, unknown entries, guest token required); players writing prompts over the hub; the GIPHY search against a fake GIPHY (only GIPHY media, paging, caching, an error without the key, only GIFs that were shown can be placed) and GIFs turned off without a key; a guest token whose user row is gone can still upload, an account that is gone gets 401; a pen drawing saved and read back in the JSON the browser sends; the snapshot's `playStartsAt` when a match starts; a Solo match over the hub (no timer, a friend watching live, asking to help and the owner's yes, both drawing on one layer, only the host finishes, empty pictures left out and the helper credited). |
| Frontend (Vitest + React Testing Library) | 127 | Account dialog (log in, wrong password, sign-up from a guest, stats and log out), custom sticker helpers, the host's custom-sticker switch, start screen tabs and character picker (the description, picking from the grid of all characters, portraits from `/avatars` and the original characters from `/stickers`), sound toggle and which game event plays which sound, how-to-play carousel, lobby presets and host-only controls, editor reducer (limits, clamping, undo of a whole drag, layers, spread-out placement), time and identity helpers, error messages, start-screen validation, player status text, voting view (no button for your own creation, vote locked after voting), game mode cards and per-mode custom settings, Secret Prompt guessing, the Knock-Off original next to the copies, the Missing Piece check and the Exquisite Stickers gallery; own prompts in Custom settings (host and non-host), the Versus player minimum, duel voting and results, the judge view, Story writing turns and story pages, the daily challenge page (prompt, gallery, likes, your entry); game mode details on hover; the players-write-prompts switch and the writing screen (one prompt, two sides in Versus, waiting, the host starting early); the GIF picker (trending, search after typing stops, kinds, load more, GIFs turned off) and GIPHY sticker ids; the drawing helpers (slider colours and their names, canvas points, skipping and simplifying points, smooth paths, which layer ink goes on, the eraser, limits, undo and clear) and the editor's tool tabs (arrow keys), drawing a line, clearing it, and dragging a sticker from the library onto the canvas; the "3, 2, 1, Go!" beat (server clock, never above 3), no phase sound during it, and the round timer held at its full length until play starts; Solo (first-row card order, starting alone, no timer settings); merging picture changes (pen lines by id, reorders, the same change twice) and the shared editor (sending changes, others' changes arriving while you work, going back after a refused change); the Solo studio (your gallery, a new picture, the others' pictures, asking to help, answering, stopping a helper, only the host finishing) and the final gallery crediting helpers. |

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

**Accounts and custom stickers**
- [ ] Create an account from the start screen; the top button shows the user name. Reload: still logged in.
- [ ] Log out, then log in again (user name in any case). A wrong password shows "Wrong user name or password."
- [ ] As a guest, add a picture under Menu → My stickers: it says "Saved in this browser only".
- [ ] Logged in, the same dialog says "Saved to your account" and offers to move the browser's stickers over.
- [ ] Place your own sticker in a round; the other players see it when voting.
- [ ] A nickname like `f.u.c.k` is refused; "Peacock" is fine.
- [ ] The host unticks "Allow players' own stickers and GIFs": "My stickers" disappears from the editor.

**Start screen and lobby**
- [ ] Pick a character (arrows and dice); it is remembered after a reload and shown to other players.
- [ ] "See all characters" opens a grid of every character (people, animals, robots and creatures); picking one
      closes it, and the name and description under the portrait change.
- [ ] The shoulders-up portraits fill their round frame in the lobby, the scoreboard, the final scores and the
      winner banner; a saved profile or account with an original character (for example the cat) still works.
- [ ] On a phone: the menu, the "How to play" overlay and the pinned start button work.
- [ ] Create a room; the code, invite link and QR code can be used to join.
- [ ] Sound effects play when a player joins, a round starts, the last 5 seconds tick, votes are cast, results
      are revealed and the winner is crowned; they sound like paper, scissors, pencils and stickers; the speaker
      button mutes them and the choice survives a reload.
- [ ] The "Sticker Party" logo in a room asks "Leave the room?"; Stay keeps you there, "Leave and go home" opens
      the start page and the other players see you leave.
- [ ] Join from a second tab with the code, and from a third with the invite link.
- [ ] A wrong code shows a clear error; a full room is refused.
- [ ] Only the host can pick presets or change settings; others see them update live.
- [ ] Start is disabled with fewer than two players.

**Competitive match**
- [ ] Starting shows "3, 2, 1, Go!" with the mode name in every tab at the same time, with a tock per number; the
      canvas cannot be used until "Go!"; the round timer stays at its full length until then.
- [ ] Everyone sees the same prompt and countdown (also with a skewed computer clock).
- [ ] Stickers can be added, moved, resized, rotated, layered, deleted and undone — with mouse, touch and keyboard.
- [ ] Ready ends the phase early when everyone has submitted; otherwise the work is auto-submitted at the deadline.
- [ ] Voting is anonymous, your own creation has no vote button, and a vote cannot be changed.
- [ ] Round results show authors, votes and points; the scoreboard is correct over several rounds.
- [ ] Final results show the podium; the host can start a rematch.

**Game modes**
- [ ] The Game mode tab scrolls inside its box and shows all 15 cards (Classic, Story Mode and Solo on the first line); the gear on the selected card opens Custom
      settings, which only show that mode's settings.
- [ ] Limited Edition: only the dealt pack is offered, the counter stops at 5 stickers and the server refuses more.
- [ ] Speed run: each round has less time than the last, never under 20 s.
- [ ] Complete the Picture and Sticker Fashion: the scene or character is a locked layer under your stickers.
- [ ] Knock-Off: the original disappears after the peek and is shown next to the copies when voting.
- [ ] Secret Prompt: each player gets a different prompt; guessing replaces voting; right guesses give 100 to the
      guesser and 50 to the author.
- [ ] Exquisite Stickers: head, body and legs are made by different players who only see a strip of the part above;
      the reveal stacks each creature and a missed part says so.
- [ ] Missing Piece: passing on needs one thing taken away and two added.
- [ ] Versus: Start needs 3 players; two players get opposite sides, the odd one out judges and can only vote;
      duelists cannot vote in their own duel; the winner gets +50; everyone judges once before anyone judges twice.
- [ ] Solo: Start works alone and there is no timer; "+ New picture" starts a fresh canvas and an old picture
      opens again with everything on it; with a friend, their picture shows up live under "Right now"; "Ask to help"
      reaches the owner, who can say yes or no; after a yes, both see each other's stickers and lines as they work, and
      lines drawn at the same time are both kept; the host's "Finish and show everything" shows every picture with who
      helped.
- [ ] Story Mode: picture and writing turns alternate; the writer sees only the last picture, the next player only
      the text; the reveal shows the story as pages.
- [ ] Own prompts: the host saves prompts under Custom settings; they are used first; the other players only see
      how many there are; in Versus only `A vs B` lines are used.
- [ ] Hovering a game mode card (or tabbing to it) shows its steps, players, length, how you win and its prompts,
      next to the card and never cut off; it also works for players who are not the host.
- [ ] Players write the prompts: with the switch on, the match starts with a writing screen (two sides in Versus);
      the players' prompts come first; the host can start without waiting; time running out starts the match.
- [ ] Pen: the colour, shade and size sliders change the preview and the next line (black, white and greys at the
      start of the colour slider and the ends of the shade slider); lines go over stickers added before; a sticker added after goes on
      top; the eraser cuts lines but not stickers; Undo takes back one line; "Clear drawing" keeps the stickers; the
      other players see the drawing when voting.
- [ ] Drag a sticker, an own sticker and a GIF from the library onto the canvas: it lands where it was dropped; a
      plain click still adds it in the middle.
- [ ] GIFs: the GIFs tab shows trending animated stickers, searching works, a GIF can be placed and handed in; with
      the host's switch off the tab is gone and the server refuses GIFs; without a key the tab says GIFs are off.
- [ ] Daily challenge: open it from the start screen, hand in one picture, see it in the gallery; a second player
      can like it; you cannot like your own or hand in twice.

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

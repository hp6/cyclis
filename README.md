# Cyclis

A falling-block game on a ring: pieces fall from the center to the wall. Fill a whole ring to clear it. If the stack reaches the center, the game is over.

| Action | Keyboard | Mouse | Touch |
|---|---|---|---|
| Move counterclockwise / clockwise (hold to repeat) | Left / Right or A / D | Left / right third of the screen | Drag around the ring |
| Rotate | Up, W or X | Middle third, top half (or right click) | Tap |
| Soft drop | Down or S | | Pull outward and hold |
| Hard drop | Space | Middle third, bottom half | Flick outward |
| Pause menu (resume, restart, sound, back to title) | P or Esc | Pause button | Pause button |
| Sound on / off | M | Sound button | Sound button |
| Top scores (Left / Right: mine or the world's) | T (start and game over screens) | Top scores button | Top scores button |
| Back to the start screen | Pause menu, or Esc on the game over screen | Title button | Title button |
| Start, restart | Space or Enter | Click | Tap |

The reasons for the design of the game (the space of the ring, the controls, the difficulty curve, the music and the sound) are in [docs/design-decisions.md](docs/design-decisions.md).

The title screen shows a landscape around the ring (`RingLandscape.cs`, drawn in code) and a demo game inside it (`DemoPlayer.cs`).

Music: `music/game` (made by `tools/make_music.py`, variant 3, voices removed); the web copy is `src/Cyclis.Web/wwwroot/music.mp3`.
The glow around the ring moves with `music/game/music.levels` (made by `tools/make_music_levels.py`; make it again when the music changes).
Brick sounds: `sounds/brick` (one for each color, cut from the music by `tools/make_music_sfx.py`, set 4).
Ring clear sound: `sounds/clear` (option 7, Bass drop, with a kick and clap from the music; `1.wav` to `4.wav` for one to four rings at once, played at 80% volume). All ten options are in `sounds/clear-variations`, made by `tools/make_clear_sounds.py music/stems sounds/clear-variations`.
Font: Days One (`fonts/DaysOne-Regular.ttf`, SIL Open Font License in `fonts/OFL.txt`), with Cyrillic look-alike letters (Я for R, И for N, Д for A, Ш for W, Ц for U; key names keep their real letters). `tools/make_font.py fonts/DaysOne-Regular.ttf fonts/days-one.font` draws its letters onto the sheet the game embeds; run it again after changing the font or the letters it covers.

World top 10: a game that makes the world list asks for a three-letter name (typed, or the arrows) and sends it to the score server in `server/` (Cloudflare Worker and D1, see `server/README.md`). The live server is https://scores.cyclis.workers.dev (`WorldScores.Address`; null there keeps only local scores).

Difficulty: the fall speed follows `World.SpeedAfter`, set in `Tuning.cs`. `tools/DifficultySim` measures it with simulated players.

## Commands

    dotnet run --project src/Cyclis.Desktop      # desktop (MonoGame)
    dotnet run --project src/Cyclis.Web          # web (KNI), http://localhost:5259
    dotnet test tests/Cyclis.Tests
    dotnet publish src/Cyclis.Web -c Release -o publish/web   # static files in publish/web/wwwroot

## Layout

- `src/Cyclis.Core`: rules, no graphics. All gameplay numbers are in `Tuning.cs`.
- `src/Cyclis.Game`: shared drawing and input source, compiled by both hosts.
  Rings are log-polar (`RingRadius`), so pieces keep their shape; slots and rings together set the hub size. The size is `Tuning.Board` (48 x 12).
- `src/Cyclis.Desktop`, `src/Cyclis.Web`: the hosts.
- `server`: the world top 10 (JavaScript, Cloudflare Workers).

Do not set `PreferMultiSampling`: the desktop game then fails to create a graphics device on the development machine.

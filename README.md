# Cyclis

Cyclis is a game on a ring, with blocks that fall. The pieces fall from the center to the wall. When a ring is full, the game removes it. When the stack touches the center, the game stops.

This README is in ASD-STE100 Simplified Technical English.

## Controls

| Action | Keyboard | Mouse | Touch |
|---|---|---|---|
| Move counterclockwise or clockwise (hold to move again and again) | Left or Right, A or D | Push in the left third or the right third of the screen | Drag around the ring |
| Turn the piece | Up, W or X | Push in the top half of the center third, or push the right button | Tap |
| Soft drop | Down or S | | Move the finger slowly outward and hold it |
| Hard drop | Space | Push in the bottom half of the center third | Move the finger quickly outward |
| Pause menu (continue, start again, sound, title screen) | P or Esc | Pause button | Pause button |
| Sound on or off | M | Sound button | Sound button |
| Top scores (Left or Right: your scores or the world scores) | T (on the start screen and the game over screen) | Top scores button | Top scores button |
| Go back to the start screen | Pause menu, or Esc on the game over screen | Title button | Title button |
| Start, start again | Space or Enter | Push the mouse button | Tap |

## Design

The reasons for the design of the game are in [docs/design-decisions.md](docs/design-decisions.md). Examples are the space of the ring, the controls, the difficulty curve, the music and the sound.

## Parts of the game

**Title screen.** The title screen shows a landscape around the ring and a demo game inside the ring. The code draws the landscape (`RingLandscape.cs`). The demo player is `DemoPlayer.cs`.

**Music.** The music is in `music/game`. `tools/make_music.py` made it. It is version 3, with no vocals. The web version uses a copy, `src/Cyclis.Web/wwwroot/music.mp3`.

**Glow.** The glow around the ring moves with the data in `music/game/music.levels`. `tools/make_music_levels.py` makes this file. When you change the music, make the file again.

**Brick sounds.** The brick sounds are in `sounds/brick`, one sound for each color. `tools/make_music_sfx.py` cut them from the music. They are set 4.

**Ring clear sound.** The ring clear sound is in `sounds/clear`. It is option 7, the bass drop, with a kick drum and a clap from the music. The files `1.wav` to `4.wav` are for a clear of 1 to 4 rings at the same time. The game plays them at 80% volume. The ten options are in `sounds/clear-variations`. To make them again, use this command:

    tools/make_clear_sounds.py music/stems sounds/clear-variations

**Font.** The font is Days One (`fonts/DaysOne-Regular.ttf`). Its license is the SIL Open Font License, in `fonts/OFL.txt`. Some letters show as Cyrillic letters that look almost the same: Я for R, И for N, Д for A, Ш for W, and Ц for U. The names of the keys keep their real letters. The game uses a sheet with an image of each letter. To make the sheet, use this command:

    tools/make_font.py fonts/DaysOne-Regular.ttf fonts/days-one.font

When you change the font or its letters, make the sheet again.

**World top 10.** If a game is good enough for the world list, the game asks for a name of three letters. The player can type the name or use the arrows. Then the game sends the score to the score server in `server/`. The server is a Cloudflare Worker with a D1 database. For more data, refer to `server/README.md`.

The address of the live server is https://scores.cyclis.workers.dev. The address is in `WorldScores.Address`. If you set this value to null, the game keeps only the local scores.

**Difficulty.** The fall speed follows `World.SpeedAfter`. Its values are in `Tuning.cs`. `tools/DifficultySim` measures the difficulty with simulated players.

## Commands

    dotnet run --project src/Cyclis.Desktop      # desktop version (MonoGame)
    dotnet run --project src/Cyclis.Web          # web version (KNI), at http://localhost:5259
    dotnet test tests/Cyclis.Tests               # tests
    dotnet publish src/Cyclis.Web -c Release -o publish/web   # static files in publish/web/wwwroot

## Layout

- `src/Cyclis.Core`: the rules, with no graphics. All the numbers that control the game are in `Tuning.cs`.
- `src/Cyclis.Game`: the shared source files for the graphics and the input. The desktop version and the web version compile them.
  - The rings are log-polar (`RingRadius`). Thus, the pieces keep their shape.
  - The quantity of slots and rings sets the size of the hub. The size of the board is `Tuning.Board` (48 × 12).
- `src/Cyclis.Desktop`, `src/Cyclis.Web`: the desktop version and the web version.
- `server`: the world top 10 (JavaScript, Cloudflare Workers).

**Caution:** Do not set `PreferMultiSampling`. If you set it, the desktop game cannot make a graphics device on the development computer.

## Credits

**Game.** hp6 made Cyclis. The concept comes from Tetris, by Alexey Pajitnov.

**Music.** The music is "Phonk Aura" by mondamusic, from [Pixabay](https://pixabay.com/music/phonk-phonk-phonk-aura-542549/). `tools/make_music.py` changed it to an 8-bit version with no vocals. The brick sounds and the kick drum and clap in the ring clear sound come from this track.

**Sound tools.** Demucs divided the track into drums, bass and other sounds. The tools in `tools/` made the other parts of the ring clear sound.

**Font.** Days One, by Jovanny Lemonad (http://www.jovanny.ru). The license is the SIL Open Font License 1.1 (`fonts/OFL.txt`).

**Engines and services.**

- [MonoGame](https://monogame.net): the desktop version.
- [KNI](https://github.com/kniEngine/kni), by nkast: the web version, on Blazor WebAssembly (.NET).
- [Cloudflare Workers and D1](https://developers.cloudflare.com/workers/): the world top 10.

**Research.** The difficulty simulation uses the reaction times from two studies by Woods et al. (2015):

- [Simple reaction time](https://www.frontiersin.org/journals/human-neuroscience/articles/10.3389/fnhum.2015.00131/full)
- [Choice reaction time](https://www.frontiersin.org/journals/human-neuroscience/articles/10.3389/fnhum.2015.00193/full)

**Licenses.** The MIT license in `LICENSE` applies to the code. It does not apply to the music, or to the sounds that come from the music. These keep the license of the original track, the [Pixabay Content License](https://pixabay.com/service/license-summary/). The font keeps its own license.

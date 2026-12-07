# Cyclis

Cyclis is a game on a ring, with blocks that fall. The pieces fall from the center to the wall. When a ring is full, the game removes it. When the stack touches the center, the game stops.

**The name.** "Cyclis" comes from the Greek word *kyklos* (κύκλος). *Kyklos* means "circle", "ring" or "wheel", the shape of the board. The name uses the same logic as the name Tetris. Tetris is *tetra* (Greek for "four", the four cells of each piece) plus the *-is* of "tennis". Cyclis is *kyklos* plus the same *-is*.

This README is in ASD-STE100 Simplified Technical English.

![The title screen of Cyclis. A Soviet landscape is around the ring, and a demo game plays inside the ring.](docs/images/title.webp)

<p>
<img src="docs/images/game.webp" width="620" alt="A game at level 2. A small piece falls near the hub, and its ghost shows where it will land.">
<img src="docs/images/phone.webp" width="180" alt="The title screen on a phone, with the touch controls.">
</p>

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

- Inspiration: [Tetris](https://en.wikipedia.org/wiki/Tetris), by Alexey Pajitnov
- Music: ["Phonk Aura" by mondamusic](https://pixabay.com/music/phonk-phonk-phonk-aura-542549/), [Pixabay Content License](https://pixabay.com/service/license-summary/)
- Vocal removal: [Demucs](https://github.com/facebookresearch/demucs)
- Font: [Days One by Jovanny Lemonad](https://fonts.google.com/specimen/Days+One), [SIL Open Font License 1.1](fonts/OFL.txt)
- Desktop engine: [MonoGame](https://monogame.net)
- Web engine: [KNI by nkast](https://github.com/kniEngine/kni)
- World top 10: [Cloudflare Workers and D1](https://developers.cloudflare.com/workers/)
- Reaction times: Woods et al. 2015, [simple reaction](https://www.frontiersin.org/journals/human-neuroscience/articles/10.3389/fnhum.2015.00131/full) and [choice reaction](https://www.frontiersin.org/journals/human-neuroscience/articles/10.3389/fnhum.2015.00193/full)

The [MIT license](LICENSE) applies to the code only. The music and the sounds from the music keep the Pixabay Content License.

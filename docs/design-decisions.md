# Cyclis: design decisions

This document gives the decisions that set the design of Cyclis. Each section gives the selection, the alternatives, and the data. The numbers that control the game are in [`Tuning.cs`](../src/Cyclis.Core/Tuning.cs).


## The game space: a log-polar board

On a usual polar grid, all the rings have the same depth. But the cells become wider near the wall. At the wall, a cell was approximately five times wider than its depth. A turn of a piece changes its width into its depth. Thus, the pieces changed their shape when they turned.

A **log-polar** grid corrects this problem. Each ring is thinner than the ring outside it, by a constant factor:

```
radius(ring) = e^(−ring · 2π / slots)      (as a fraction of the wall radius)
```

This map keeps all angles the same. Thus, each cell is almost square. When a piece turns, its shape stays the same. Only its size changes. A piece is small at the hub and becomes larger when it falls. The rules and the collision checks do not change. Only the graphics change ([`BoardSize.Radius`](../src/Cyclis.Core/BoardSize.cs)).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="charts/cell-shape-dark.svg">
  <img src="charts/cell-shape-light.svg" width="720" alt="A line chart of the width of a cell divided by its depth, for each ring of a board of 48 slots and 12 rings. On a plain polar grid, the value is 1.9 at the wall and 0.5 at the hub. On the log-polar grid, the value is 1 at all rings.">
</picture>

On the 48 × 12 board, a plain polar grid has cells that are 1.9 times wider than their depth at the wall. At the hub, the cells are half as wide as their depth. The log-polar cells are square at all rings.

![A game at level 2. Near the hub, the piece that falls is small. Its ghost at the wall shows the same shape at full size.](images/game.webp)

The disadvantage: the quantity of rings is not free. The quantity of slots and the size of the hub set it:

```
rings ≈ slots / 2π · ln(1 / hub)
```

We did a test of nine board sizes, from 18 × 6 to 60 × 22. The comparison page is [`board-sizes.html`](board-sizes.html). The selected size is **48 slots × 12 rings**:

| Property | 48 × 12 |
|---|---|
| Hub | e^(−π/2), approximately **21%** of the radius. New pieces are sufficiently large to see clearly. |
| Minimum pieces for one ring | 12 (48 cells ÷ 4) |
| Comparison with 48 × 17 | The circle is the same, but it has five fewer small rings near the hub. |

Small boards, for example 24 × 6 and 18 × 6, had many ring clears. But they became full too quickly. On these boards, a simple bot lost most of its games.

**Other decisions about the space:**

- A new piece starts at the **angle of the last piece**, not at a fixed position. Thus, the player does not move each piece back from the top.
- When a piece touches the stack, the player has 0.5 seconds to move it. The maximum is 15 resets of this time. Thus, the player cannot stop the game.
- If a piece turns into a narrow space, the game moves it 1 or 2 slots to the side.
- The pieces come from a random set of all seven shapes. Thus, a long time without one shape cannot occur.

## Controls

### Keys and mouse: point to a place

On a circle, "right" on the screen is clockwise at the top of the ring. At the bottom of the ring, it is counterclockwise. This was the most difficult problem of the controls.

**First round.** We made and did a test of three solutions:

1. **The keys follow the screen.** After a short pause or a new piece, the Right key moved the piece to the right on the screen. A player moved a piece around a side, dropped it, and pushed Right again. Then the new piece moved in the opposite direction. On a circle, no time rule can prevent this problem.
2. **The board turns.** The board turns to keep the piece at the bottom. The keys always agree with the screen. But all of the board moves, and this movement can cause dizziness.
3. **Fixed keys.** Right (or D) is always clockwise. Left (or A) is always counterclockwise. At the bottom of the ring, Right moves the piece to the left on the screen.

The first selection was fixed keys.

**Hints did not solve it.** With fixed keys, players still moved pieces the wrong way at the bottom of the ring. The eyes and the hands work in screen directions, and a fast decision follows the screen. We tried twenty hints: arrows, key tags, lights and particles in two colors, and a legend of the colors. The hints made the directions clear, but the players were still confused. The problem was the relation between the keys and the movement on the screen. It was not a lack of data.

**Second round.** We did a test of four control modes in the game:

| Mode | How it works |
|---|---|
| Classic | Fixed keys, as before. |
| Point | The keys point to a place on the screen. The piece goes there. |
| Turning | The board turns all the time, so the piece stays at the bottom. Left and right agree with the screen. |
| Spawn turn | The board turns each new piece to the top, where clockwise is right. Then the board stays still. |

**The result: two control sets.** The game keeps the fixed keys as the default (CLASSIC) and gives Point as an option. The player changes it in the pause menu (KEYS), and the game keeps the selection.

**Point** uses the method of the arcade game *Gyruss* for a ship on a ring. The player never thinks "clockwise" ([`Pointing.cs`](../src/Cyclis.Core/Pointing.cs)):

- W A S D or the arrows point to a side of the screen. Two keys together point to a diagonal, for example S and D for the bottom right.
- The piece goes to that place by the short way around the ring, and stops there.
- A short push moves the piece one slot toward that side.
- The arrows and W A S D only point. Thus, Space turns the piece, Z or J makes it fall faster, and Shift drops it.
- The mouse also points. The piece goes to the side of the ring where the mouse is. A click turns the piece, and a right click drops it.

A key that the player holds moves the piece quickly. The first step is immediate. After 0.11 seconds, the piece moves 50 slots each second until it is at the place. A half turn of the ring takes approximately 0.6 seconds.

**CLASSIC** uses the fixed keys ([`Steering.cs`](../src/Cyclis.Core/Steering.cs)). D or Right is always clockwise. The code has no memory and no time rules, so it cannot reverse a key. One more reversal came from the overlap of two fingers: the player pushed Right while Left was down, and then released Right first. Then the piece moved one step back. Now the game waits 0.17 seconds (`MoveReturn`) before it moves back to a key that the player still holds. A test pushes random keys that overlap, and fails if a piece moves one step back.

### Touch: drag around the ring

The first touch controls used three areas of the screen: the left third, the right third, and the center. The turn control and the drop control were adjacent. Also, at the bottom of the ring, left and right were in the opposite direction. The touch controls now use the circle ([`RingDrag.cs`](../src/Cyclis.Core/RingDrag.cs)):

| Gesture | Action |
|---|---|
| Drag around the ring | The piece turns in the same direction as the finger, 3 to 7 times as far. |
| Tap | The piece turns 90 degrees. |
| Quick stroke outward | Hard drop |
| Slow stroke outward, then hold | Soft drop |

The piece follows the finger. Thus, left and right always agree with the finger. Near the center, a small movement of the finger has less effect. Thus, the piece does not jump. A drag does not drop a piece.

**Touch speed.** In the first version, the piece turned through the same angle as the finger. On a phone, this was too slow. We did a test of ten options on a phone, in two rounds of five. The selection:

- A slow finger turns the piece 3 times as far as the finger. "Slow" is a quarter turn in 1.2 seconds or more.
- A fast finger turns the piece 7 times as far. "Fast" is a quarter turn in 0.2 seconds or less.
- Between these speeds, the multiplier changes smoothly. The game measures the speed of the finger over approximately 0.05 seconds.

Thus, a slow drag is precise, and a quick stroke can move the piece far around the ring.

<img src="images/phone.webp" width="240" alt="The title screen on a phone. The help text shows the touch gestures.">

## Difficulty: a curve toward a human limit

The difficulty curve increases slowly toward the **maximum speed for the top 10% of human players**. The curve does not touch this limit. We measured the limit. We did not estimate it.

**The human model.** [`tools/DifficultySim`](../tools/DifficultySim/Program.cs) is a simulated player with human limits. The simulated player uses the real rules of the game.

| Limit | Average | Top 10% | Source |
|---|---|---|---|
| Simple reaction | 231 ms | **196 ms** | Woods et al. 2015, 1,469 adults |
| Reaction with a choice | 472 ms | 397 ms | Woods et al. 2015, ages 18 to 24 |
| Variation from one key push to the next | 40 ms | 40 ms | Woods et al. 2015 |
| Key pushes each second | Approximately 6 | Approximately 8 | We did not measure this value. A change from 6 to 10 had almost no effect on the result. |

The simulated player selects a position as well as the demo player of the game. It selects only a position that it can reach in the available time, with a margin. Its key pushes have random time errors. Sometimes it misses a position and must correct it.

**The limit.** The first test used fixed speeds. At **14 rings each second**, the top-10% player completed 93% of the games. At 15 rings each second, it completed only 38%. This player selects the position of each piece before the piece appears. At 14 rings each second, a piece moves from the hub to the wall in approximately 0.75 seconds. A player who selected a position only after the piece appeared had a limit of approximately 10.

After this test, the held moves became 1.5 times faster. The chart shows a new test with the current controls, with 96 games at each speed. Now the top-10% player completes 92% of the games at 14 and 82% at 15. Its decrease occurs between 18 and 20. Thus, the current controls make the game easier at each speed. The limit in the game is still 14.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="charts/survival-dark.svg">
  <img src="charts/survival-light.svg" width="720" alt="A line chart of the games completed at each fixed fall speed, for four simulated players. The top-10% player who plans ahead completes 92% at 14 rings each second and 21% at 20. The average player who decides late completes 38% at 10 and 1% at 15.">
</picture>

<details>
<summary>The data in the chart</summary>

| Speed (rings each second) | 8 | 10 | 12 | 13 | 14 | 15 | 16 | 18 | 20 |
|---|---|---|---|---|---|---|---|---|---|
| Top 10%, plans ahead | 100% | 100% | 99% | 96% | 92% | 82% | 73% | 62% | 21% |
| Top 10%, decides late | 100% | 97% | 93% | 82% | 78% | 55% | 56% | 50% | 11% |
| Average, plans ahead | 98% | 93% | 79% | 74% | 58% | 33% | 31% | 25% | 7% |
| Average, decides late | 65% | 38% | 16% | 22% | 20% | 1% | 1% | 1% | 0% |

</details>

**The curve.** The speed increases after each ring clear. It does not increase in steps:

```
speed = 14 · (1.85 / 14) ^ e^(−rings / 16)
```

The speed increases slowly at the start, more quickly in the middle, and slowly again near 14 ([`World.SpeedAfter`](../src/Cyclis.Core/World.cs)).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="charts/difficulty-curve-dark.svg">
  <img src="charts/difficulty-curve-light.svg" width="720" alt="A line chart of the fall speed after each ring for the values 12, 16 and 20. All three start at 1.85 rings each second and increase toward the limit of 14. Value 12 is the fastest, and value 20 is the slowest.">
</picture>


| Rings removed | 0 | 4 | 8 | 12 | 18 | 24 | 36 | 48 | 59 |
|---|---|---|---|---|---|---|---|---|---|
| Speed (rings each second) | 1.9 | 2.9 | 4.1 | 5.4 | 7.3 (50%) | 8.9 | 11.3 | 12.7 (90%) | 13.3 (95%) |

**The reason for 16.** The last number in the formula sets the rate of increase.

| Value | Time to 50% of the limit | Time to 95% of the limit | Result |
|---|---|---|---|
| 12 | 4.3 minutes | 12.8 minutes | The first value |
| **16** | **5.9 minutes** | **16.7 minutes** | The selection |
| 20 | 7.2 minutes | 20.9 minutes | A test for an easier game. Then we changed it to 16. |

These times are for the simulated top-10% player, with 0.8 seconds of thought for each piece. They come from the first test, before the held moves became faster. A real player uses more pieces for each ring and needs approximately 30% more time. Thus, a real player needs approximately 8 minutes to 50% of the limit, and 22 minutes to 95%. We think that most games will stop near the middle of the curve. Only very good players will reach the top.

![A game at level 5, after 16 rings. The stack is high, and pieces fall more quickly.](images/game-level-5.webp)

**The warm-up.** A new player needs time to learn the ring and the controls. Thus, a second curve limits the speed for the first three minutes of each game. This curve has the same shape as the main curve, but it uses the time of play instead of the rings:

```
limit = 14 · (1.3 / 14) ^ e^(−seconds / 336)
```

- At the start, the limit is 1.3 rings each second. A piece moves from the hub to the wall in approximately 8 seconds.
- After 180 seconds, the limit is 3.48 rings each second.
- In the game, the speed is the lower of the limit and the main curve.
- After 180 seconds, the limit stops. In the next 30 seconds, the speed increases smoothly to the main curve. Thus, the speed does not jump.

The clock counts only the time of play. A pause does not use the warm-up time. This example is for a player who removes a ring each 20 seconds:

| Time of play | 0 s | 60 s | 120 s | 180 s | 195 s | 210 s | 300 s |
|---|---|---|---|---|---|---|---|
| Rings removed | 0 | 3 | 6 | 9 | 9 | 10 | 15 |
| Speed without the warm-up | 1.85 | 2.61 | 3.48 | 4.42 | 4.42 | 4.74 | 6.34 |
| Speed with the warm-up | 1.30 | 1.92 | 2.65 | 3.48 | 4.06 | 4.74 | 6.34 |

The values are in `Tuning.WarmUpSpeed`, `Tuning.WarmUpEnd`, `Tuning.WarmUpEndSpeed` and `Tuning.WarmUpRelease`.

**Levels** change after each 4 rings. The level has no effect on the speed, because the curve sets the speed. The level multiplies the ring bonus. Each piece gives 10 points. A clear of 1, 2, 3 or 4 rings at the same time gives 100, 300, 500 or 800 points. The level multiplies these points.

## Music and sound

### How the music agrees with the game

The background music is a phonk track by mondamusic (*Phonk Aura*). [`tools/make_music.py`](../tools/make_music.py) made ten versions of it. Examples are "slowed", "lo-fi tape", 8-bit chip versions, and "Soviet radio". The comparison page is [`music.html`](music.html), and the files are in [`music/`](music/).

- **The loop agrees with the beat.** The tool finds the tempo (89 BPM) and cuts exactly 32 full bars. Thus, the rhythm does not break at the loop point. A fade of 4 ms removes the click at the loop point.
- **The vocals are removed.** Demucs divided the track into drums, bass and the other sounds. All the versions use only the drums, the bass and the synthesizers.
- **The music is quieter than the original.** The level of each version is −19 LUFS. Thus, the brick sounds are easy to hear.
- **The selection is version 3, *Crushed 8-bit*.** It is the real recording at 11 kHz and 5 bits. Thus, it keeps the original rhythm, but it sounds like an old game console.

### Brick sounds from the music

The first brick sound was a wood block. The sound came from a recording, with a different pitch for each color. It did not agree with the 8-bit music. Thus, the brick sounds now come **from the music** ([`tools/make_music_sfx.py`](../tools/make_music_sfx.py)):

- The tool cuts seven drum hits from the drum track. It selects the hits that are the most different from each other.
- The hits go from dull to bright. Yellow has the dullest hit, and cyan has the brightest hit. Thus, the sound tells the player which piece landed.
- The hits have **the same 11 kHz, 5-bit effect** as the music. Thus, they sound like a part of the music.

We compared ten sets of sounds with the music. The selection is set 4, the drum kit.

### The ring clear: a bass drop in the key of the music

When a ring is full, the game plays a deep 808 bass drop. A kick drum and a clap from the music are in it ([`tools/make_clear_sounds.py`](../tools/make_clear_sounds.py)):

- The pitch of each sound agrees with the key of the music, **D♯ minor**. The pitch also agrees with the recording, which is approximately 4 cents flat.
- There are four versions, for 1, 2, 3 and 4 rings at the same time. A clear of more rings has a longer and stronger sound.
- The volume is 80%. At 100%, the bass drop, a brick sound and the loud part of the music can clip together.

![A full ring flashes white before the game removes it.](images/ring-clear.webp)

### Light that agrees with the music

[`tools/make_music_levels.py`](../tools/make_music_levels.py) measures the loudness of 16 frequency bands of the music, 30 times each second. It writes the data to `music/game/music.levels`. The game reads the data for the current time. Thus, the light agrees with the sound, on the desktop and on the web.

- **The glow of the ring** ([`RingGlow.cs`](../src/Cyclis.Game/RingGlow.cs)) has the colors of the bricks near the wall. It changes like an equalizer: the bass is at the bottom, and the high sounds are at the top.
- **The windows** of the buildings on the title screen come on, floor by floor, with their band of the music. When the sound is off, the windows are dark.
- **The Aurora** in the sky moves with the music. Each star follows its own band.
- The tool compares each band with its own quiet and loud levels, in a 12-second window. Thus, the quiet start of the track also moves the lights.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="charts/music-light-dark.svg">
  <img src="charts/music-light-light.svg" width="720" alt="Two line charts with the same time axis. The top chart shows the loudness of the music. For the first 21 seconds, it is approximately −25 to −29 dBFS. Then it increases to approximately −17 to −22 dBFS. The bottom chart shows the mean light level of the 16 bands. It stays between 0.2 and 0.5 for all of the loop.">
</picture>

The top chart shows that the first 21 seconds of the track are quieter. The bottom chart shows that the light level stays almost the same, because the tool compares each band with its own levels.

<p>
<img src="images/title-sound-off.webp" width="400" alt="The title screen with the sound off. The windows are dark.">
<img src="images/title.webp" width="400" alt="The title screen with the sound on. The windows come on with the music, and the glow is brighter.">
</p>

Left: the sound is off. Right: the sound is on.

### The sound is off at the start

A browser does not play sound before the player uses the page. Thus, the game starts with no sound. The game does not show a "click to enter" screen. Instead, the sound button flashes gold and jumps at intervals until the player uses it. When the player sets the sound to on, the music starts from the start of the track.

## Appearance

- **Bricks** have one color gradient across all of the board. The gradient is light at the hub and dark at the wall. Thus, a piece becomes darker when it falls. The thin line inside each brick has the same curve as the ring. The game draws all of this in code. Thus, the bricks are sharp at all sizes.
- **A Soviet landscape is outside the ring.** It has a cathedral with onion domes, a Kremlin tower, apartment blocks, a TV tower, a factory, birch trees and a Ferris wheel. The buildings stand on the wall and point to the hub, in the same curved space as the game. The demo game plays inside the ring.
- **The landscape is calm.** We added movement to the clock hands, the crane, the rocket flame, a flag and the trees. Then we removed it, because all of it together was too much. Only the Ferris wheel, the smoke from the chimneys and the windows move.
- **Tall screens.** On a phone, the text and the buttons were at the top and bottom edges, far from the ring. Now, on a tall screen, they move in to a band near the ring. The band leaves a gap around the ring, the glow and the towers.
- **The moon** is a full moon with its dark areas (the seas). Before, it was a large circle with a smaller circle on it. That shape is an eclipse, not a moon phase.
- **The font** is Days One, a round font in the style of 1970s sports posters. In the big titles, some letters show as Cyrillic letters that look almost the same. These are Я for R, И for N, Д for A, Ш for W, and Ц for U. Thus, PAUSED shows as PДЦSED. At first, all the text used these letters. Feedback showed that the small labels, for example RINGS and SOUND OFF, are faster to read with the usual letters. Now only five titles use them: CYCLIS, PAUSED, GAME OVER (or TOP SCORE), TOP SCORES and WORLD TOP 10.

![The title screen. The landscape is outside the ring, and the demo game plays inside it.](images/title.webp)

## World top 10

itch.io has no score service. Thus, the world list is on a small **Cloudflare Worker** with a D1 (SQLite) database ([`server/`](../server/README.md)). At this size, the service costs nothing. It has no server to maintain. It can send the headers that the game frame on itch.io must have.

**The cheat check is not complete.** The best check plays each game again. The rules give the same score from the same seed and the same inputs. But a Worker uses JavaScript. Thus, a replay check must have a JavaScript copy of the rules. Now the server only rejects scores that **the rules cannot give**:

- The score must be 10 for each piece, plus a ring bonus that is a multiple of 100.
- The bonus must be between the minimum and the maximum that the rings can give.
- There must be sufficient pieces for the rings (12 for each ring).
- The quantity of pieces must not be more than approximately 12 hard drops each second.

A careful person can still send a score that is false but possible. But a random number fails these checks. A test plays real games and makes sure that they pass the same checks. Thus, the game and the server stay in agreement. When the score rules change, increase `Tuning.ScoreBoard` and `BOARD` in the server code together. Then a new list starts.

![The world top 10 on the scores screen.](images/world-top-10.webp)

A name has three letters or digits, as on arcade machines. The player can type the name, or use the arrows. The server keeps no accounts and no email addresses. It keeps only a salted hash of each address, for one day. With these hashes, it limits each address to 6 games in 10 minutes.

## Engine

On the desktop, Cyclis uses **MonoGame**. In the browser, it uses **KNI**, a version of MonoGame that operates on Blazor WebAssembly. The rules ([`Cyclis.Core`](../src/Cyclis.Core)) do not use an engine. Thus, the tests and the difficulty simulation can use the rules without a window. The graphics code and the input code ([`Cyclis.Game`](../src/Cyclis.Game)) are shared source files. Both versions compile them. The game does not use a content pipeline. The game draws the shapes in code. The sounds, the music data and the font sheet are inside the program.

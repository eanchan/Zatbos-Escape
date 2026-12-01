# Letter platformer (working title): plan

Status: **playable start to finish** in placeholder art (grey boxes + glyphs): 6 levels on the shift rules, title / pause / options / level select / custom
levels / level-complete card, saved progress, synth SFX + music, and a level editor that ships in every build (the team
makes levels in the web build and sends them over). Jam: GitHub Game Off 2026, closes ~Dec 1; a second entry is
allowed (separate from GLYPH WAR).

Direction (Nov 19): hand-crafted levels, slow-paced and gentle, a bit more story with very small cut-scenes. A new art
direction is coming, so visuals stay placeholder (no neon, no post-processing, TMP's default font) until then.

## Pitch

You are a letter. The world is made of type. SHIFT changes what you are, and with it what you can do, so getting from
the start to the exit is the puzzle. It's a puzzle platformer, not a speedrun or an action game.

## Rules

- **Shifts are pickups** (`!`, drawn ↑). a becomes A exactly on the pickup's spot with no momentum (mid-air: straight
  down; landing hard breaks `+`).
- **A is a turret.** No walking or jumping. Hold ← / → to lean; held long enough (0.45 s) it tips over that way, a slow
  0.7 s fall pivoting on its foot (about 1.6 tiles). Letting go settles it; pushing the other way steadies it. It can't
  get back up; mostly over an edge it topples off; something in the way stops the lean at a wobble. **Shift fires** out
  of the tip (never while leaning or falling) and turns you back into a. Shots break `+`, destroy numbers, and knock a crate 2 tiles (sideways it slides,
  pushing crates in the way; from below it pops up 2 tiles and falls back).
- **z is a spring.** A shift winds it up: small (0.6 x 0.3) with a bobbing ↑; only a wound z fits under a low ceiling
  `=` (a 0.4-tall gap; a is 0.7, z 0.6). **Shift** lets it go: tall Z fires crates above it up (~5 tiles), breaks `+`, and squishes numbers against a roof
  within 2 tiles, including a number riding a crate it fires (the crate then falls back in place). Z settles slowly
  back to z (1.1 s).
- **Water and updrafts hold things steady** (no bobbing). In water a small letter only swim-jumps (about 1.9 tiles);
  off a floating crate or an updraft it's a full jump. crates and small letters float with their centre just under
  the water's surface, or hover on top of an updraft column, and you can stand on a floating crate. A big letter on a
  floating crate sinks it. A crate in an updraft column (or sitting on its base) blocks the air above it; the carets
  drift up only where the air flows.
- **Numbers**: `1`-`6` static, `7` patrols, `8` up/down, `0` rolls, `9` charges (waits until it sees you on its level,
  then runs at you, even off an edge). A falling or sliding crate squashes a number (a rising one carries it). Walking
  numbers step up/down half a tile, so they cross a raft of floating crates; `7` still turns at edges and water, `0`
  and `9` fall in and sink. Numbers weigh down plates; crates block a `9`'s view; doors won't close on a number.
  (`Sim/WorldNumbers.cs`, tests `NumberRulesTests`.) The full letter × tile cross-reference with puzzle seeds is the
  "Shift Crossings" page (Nov 25).
- **Plates and doors are wired**: `wire N: x y, ...` in the level header; a door opens while every plate on its wire is
  pressed. Unwired ones form one group (all unwired plates open all unwired doors).
- **Notes** can wait: `note x y after 2: text` only appears once you've collected 2 shifts.
  `note x y at c r [w h]: text` only appears once the player touches that area (column/row from the top-left like the
  note, spreading right and down) and then stays; both can combine (`after 1 at 5 3`). Editor: select a note,
  **pick spot**, drag over the area. The HUD's restart chip (top right, clickable) nudges after 5 s standing still.
- **b/B is brawn.** A shift grows b into B: heavy (walks, hops ~1.5, pushes crates, holds plates, breaks `+` landing
  hard, sinks). Touching a number knocks it out instead of killing you, but only once: it shrinks back into b. In a
  2-tall tunnel little b can't hop a number, so every punch counts. A crate B (or O) shoves into a number squashes it.
- **t/T glides.** A shift grows t into T (light, wide, hops 2). Hold jump while falling and it drifts down at 1.5
  tiles/s (about 3.7 across per tile down). Light, so updrafts hold it up and it can jump off one.
  Landing shrinks T back into t: a T grown on the ground gets one jump, one grown in the air glides once.
- **o/O is a boulder.** A shift grows o into O (heavy, no jump). One press of ← / → rolls it (fast: 15 tiles/s) that way until something
  stops it (wall, closed door, a crate that won't move); keys do nothing mid-roll. Rolling, it flattens numbers,
  bursts `+` walls, shoves crates and rolls over one-tile gaps (it drops into wider ones and keeps rolling). Standing
  still, a number still kills it. **Shift** shrinks it back to o where it is.
- Stations (ghost letters, one use each) only take a lowercase letter: shifted (a capital or a wound z) you're stuck as you are until you unshift. A rolling O that hits something it can't move unrolls to o. l/L are gone.
- Code: `Sim/WorldTurret.cs`; tests `Tests/EditMode/StandardRulesTests.cs`.

| # | Level | Teaches |
|---|---|---|
| 01 | first shot | grow on the ground, shoot up through a crack, jump through; (note appears) lean, tip, shoot a wall (was point and shoot) |
| 02 | drop in | (designer) jump into a shift: A drops through cracks; a `9` charges from the left; tip, fire, exit right (was heavy drop) |
| 03 | bait | a `9` in a low hall: let it see you across a pit and it runs in (was lure) |
| 04 | float | knock a crate into the water: from the water you only swim-jump, from the floating crate you reach the ledge (was raft) |
| 05 | timber | (designer) stones over spikes to the far shift, shoot the cracks by the start, come back, topple through, knock the crate onto the plate (was topple) |
| 06 | trapdoor | as A, shoot a crate down a hole: it squashes a spike and becomes a stepping stone over the pit (was drop it) |
| 07 | coil | (designer) wind up, slide under `=`, fire the crates up; wind up again, burst the cracks from below (was wind up) |
| 08 | liftoff | a crate on a shelf is fired up through a one-way bridge onto a plate; the door opens (was launch) |
| 09 | low roof | (designer) spring up through the shift, drop from the bridge's end, fire the crate under the 7 into the roof (was squish) |
| 10 | fork | a or z at the top: the obvious a route only breaks one of two cracked walls; z goes away and crawls back (was two ways) |
| 11 | swap | (designer) springs, the pillar shift as A to knock the crate under the plate, then z fires it up three levels (was a to z) |
| 12 | tiptoe | the 9 runs at whatever it sees: keep high over it on the bridges, show yourself only from the far side so it runs into the plate well (was unseen) |
| 13 | anchor | A lands on a floating crate and sinks with it; at the bottom it fires through a window onto a plate (was sink) |
| 14 | crossing | crates hide you from a `9`; shoot them into the canal as a raft; it crosses into a plate well and holds the door (was ferry) |
| 15 | rolling zero | shoot a `0`'s cracked wall; it rolls out into a plate well; the door opens (was roller well) |
| 16 | line up | (showcase of the art) (was gallery) |
| 17 | knuckles | B punches the tunnel's 1 and is b again; only b can jump up to the exit (was brawn) |
| 18 | shove | B shoves the crate through the first 1 into a well and saves its punch for the second (was battering ram) |
| 19 | hold back | B shoves the crate through the first 1 into a hole, saves its punch for the second, shrinks to fit the gap (was save the punch) |
| 20 | sink or swim | B sinks and walks under the wall; punching the 1 on the bottom turns it into b, which floats up to the exit (was deep end) |
| 21 | kite | T jumps off the ledge and glides over a pit of spikes (was glide) |
| 22 | thermal | the updraft lifts t into the shift; T hovers, then glides (was updraft) |
| 23 | rollout | O rolls over holes, through 1s and a cracked wall; shift back to o and climb (was boulder) |
| 24 | brake | hop the crate, grow, roll back: O shoves it onto the plate by the wall (was stopper) |
| 25 | small change | o jumps into the shift over the pool; O sinks and rolls along the bottom (half speed is still fast enough) to smash the cracked wall into a dry pocket; back to o, the z station, wind up, crawl under the low ceiling to the exit (was pocket change) |
| 26 | zigzag | two shifts: roll right, climb, roll left, climb (was switchback) |
| 27 | catapult | (24x14) t bounces on a spring into a shift in mid-air, and T glides over 13 spikes (was high and far) |
| 28 | standoff | lure the top 9 into a pit as b; grow and let the bottom 9 charge into B's punch (was two chargers) |
| 29 | keyring | two wires: a shot crate into a well, then z fires a crate up onto the other plate (was two keys) |
| 30 | set up | (24x14) B shoves the crate to the cliff first, then punches the 1 to be b and climbs (punch first and b can't push; ram the 1 and B can't climb) (was last punch) |
| 31 | double duty | two wind-ups: squish the 7 on the roof, then fire a crate onto the plate (was squish and launch) |
| 32 | stay small | (24x14) stay a: hop the z ghost and the early ↑, grow only at the last ↑ to shoot the cracked wall by the exit (was a all the way) |
| 33 | hand off | ferry a 9 into a plate well; then knock a crate into the pool as a step (was relay) |
| 34 | spelling bee | (32x18) every letter shifts once, up three floors: A shoots, z squeezes and bursts, B punches, O rolls, T glides (was alphabet soup) |
| 35 | tilted | (Nami's, 32x18) four shifts: shoot a crate onto a plate, crack the wall, dodge the 9, ride the updraft, B under the 8s and sink to the exit (was nami's ragebait) |

The first prototype's 14 levels (free Shift, l/L) are in `LevelArchive/classic/` (not loaded).

## Level structure

- Levels are one fixed 16×9 screen (zoomed in on the art); `screen: 32x18` in the header gives a level big screens. Multi-screen levels slide the camera between fixed screens (one
  CinemachineCamera per screen, priority switch, 0.5 s ease).
- Flow: **Start** → level 1 → finishing one loads the next → "the end". **Continue** resumes at the first unfinished
  level; **level select** unlocks a level once the previous one is done.

## Level file format

Text files in `Assets/Resources/Levels/` (whole screens of 16×9, or of the `screen: WxH` size). Header lines, `---`, then the grid (top row first).

```
title: mind the gap
start: a
music: woodylite                    (optional: a track in Resources/Music; default woodylite)
note 6 9: text shown in the level   (column, row from the top-left)
note 6 8 after 2: shown once you've collected 2 shifts
note 6 7 at 20 3 2 2: shown once you've reached that 2x2 area
wire 1: 5 1, 12 1                   (plate/door cells x y from the bottom-left on wire 1)
---
################################
#*.............#.....#........>#
################################
```

Music (`Audio/MusicPlayer.cs`, `MusicChoice`): woodylite loops everywhere; a `music:` header can pick another
track from `Resources/Music` (cross-fades).

Legend rule: **symbols = terrain, letters = swap stations, digits = hazards.** Unknown glyphs fail parsing (and tests).

| Glyph | Meaning | Glyph | Meaning |
|---|---|---|---|
| `.` | empty | `#` | solid |
| `+` | cracked | `&` | crate |
| `_` | one-way bridge (down to drop) | `"` | spring (light letters) |
| `^` | updraft (light letters) | `~` | water |
| `-` | pressure plate | `\|` | door (open while every plate on its wire is pressed) |
| `*` | start | `>` | exit |
| `a` `z` `b` `t` `o` | swap station | `0`–`9` | hazard (`9` charges) |
| `!` | shift pickup (↑) | `=` | low ceiling (0.4 gap: wound z only) |

Levels are made in the in-game **level editor** (`docs/LEVEL_EDITOR.md`): paint, Tab to test, pause/edit/resume
mid-run, test from any cell as any letter, jump arcs, save states, and a clean run to the exit saves itself as the
solution. Drafts live in `Assets/LevelDrafts`.

Every level has a solution script in `Assets/Tests/Solutions/<id>.txt` (see `Sim/SolutionRunner.cs`); EditMode tests
replay each one and require a finish with no deaths.

## Next

Notes from the designer (Nov 20, to do):
- 04 wind up: make the player go left and jump up onto a platform first to get the shift.
- 05 squish: the number should patrol in the way of the jump-up point, so you have to go past it, squish the number
  first, then come back and jump up.

Later:
- Playtest pass (human): difficulty curve, notes wording.
- More levels; a word-puzzle finale (letters on plates spell a word); bridges (`_`) and water still unused.
- ~~Name the game~~: Zatbo's Escape (Nov 30).
- Art pass once the new art direction is decided (placeholder until then).

# Second game: letter platformer (draft plan)

Status: **project created** (Unity 6.3 URP 2D, repo `letter-platformer`); gameplay not started. Moved here from GLYPH WAR's `docs/PLATFORMER_PLAN.md`.

## Setup recommendation

| Question | Recommendation | Why |
|---|---|---|
| Same project or new? | **New Unity project + new GitHub repo** (e.g. `game-off-2026-platformer`) | Separate builds, itch pages and history; no risk to GLYPH WAR; one Editor per project. |
| Reuse from here | Copy, don't link (for the jam) | `Tools/gen_glyphs.py`, `Tools/gen_sfx.py`, `Tools/run-tests.sh`, `Tools/poll-playmode.sh`, `Tools/compress-video.sh`, the `GameContentBuilder` pattern, `LetterCharacter`/`LetterForm` data, `GameSettings` + options menu, `Palette` (or a new one). |
| Two jam entries? | **Check the Game Off rules / itch jam page** | If only one entry is allowed: ship the platformer as the main game with GLYPH WAR as an unlockable "Arcade" mode (scene in the same build). |

Steps that need you: name the game; approve creating the project folder, the Unity project (`unity projects create`, URP 2D template, Unity 6.3) and the GitHub repo.

## Pitch

You are a letter. The world is made of type. SHIFT changes what you are — and what you can do — so getting from A to B is the puzzle.

- **Lowercase / UPPERCASE as the core verb.** Shift toggles form (no meter, or a limited number of shifts per room).
  - `a`: small, light, jumps high, fits through gaps, gets blown by wind, can't push.
  - `A`: big, heavy, short jumps, sinks in water, pushes blocks, holds down switches, smashes cracked tiles.
- **Letters as characters, picked per level or swapped at "keys":** `o` rolls and bounces (momentum puzzles); `l` is thin and tall (wedges, reaches high ledges); `i`'s dot detaches (a remote switch); `j`/`f` hook onto ledges; `T` is a platform for nothing else.
- **Words are the puzzles.** Doors open when the letters on pressure plates spell a word; carry/rearrange letters (`A`, `T`, `C` → `CAT`). Typography as level art: underscores are bridges, periods are buttons, quotation marks are springs, brackets `( )` are halfpipes.
- **Numbers are hazards, not hordes.** Fewer enemies: a `7` patrols, a `0` rolls, a `%` orbits; mostly obstacles to route around. GLYPH WAR's symbols can return as hazards (the `^` streak, `@` pull, `( )` beams).
- **Pace:** short single-screen rooms (30–90 s), quick restart, ~15–25 rooms for the jam.

## First milestone (one sitting)

1. Project + repo + CI script copied from here; tests running.
2. Character controller (2D physics, coyote time, jump buffer) for `a`/`A` with the Shift toggle; tests for jump heights and that `A` can't fit a 1-tile gap that `a` can.
3. Tilemap room loader (rooms authored as text files of glyphs — very on-theme and easy for an agent to edit and test).
4. Three rooms: a gap only `a` fits, a block only `A` can push, both together.
5. Same polish floor as GLYPH WAR: title/options/pause, music, SFX.

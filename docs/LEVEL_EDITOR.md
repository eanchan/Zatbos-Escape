# Level editor

![The level editor at a glance](images/level-editor-guide.png)

An in-game editor: you paint with the game's own art and Tab straight into a test run. It's built for puzzle work:
set a room up, test one section from any spot as any letter, pause, nudge a wall, carry on from the same moment. It
ships in every build, so the team can make levels in the web build and send them over.

## Opening it

- **Unity menu `LetterPlatformer/Level Editor`** (Cmd/Ctrl+Shift+L). It enters Play mode in the editor, on the level file
  selected in the Project window (or the first level).
- **F1 while playing a level.** The editor opens on that level with your run paused, and Tab carries on from there.
- **Title screen → level editor**, or **custom levels → level editor**.

## The loop

1. Paint (left-drag), erase (right-drag). The palette on the left is every glyph in the level format, from
   `Sim/Legend.cs`. A new tile/station/hazard shows up there once it's added to the legend and parser.
2. **Tab** to test. **Tab** again (or Esc) pauses the run and drops you back in the editor with the player shown as a
   ghost. Edit anything, then **Tab** to carry on from the same moment in the edited room. Speed, broken cracks and
   pushed crates all carry over; crates/hazards are matched by spawn cell.
3. **T** tests from the hovered cell as the *test letter* (`[` `]` or the panel to change it). Good for the third puzzle
   in a level without replaying the first two.
4. **F5 / F9** save and load a state mid-test (also across edits). Use it to retry one jump.
5. Reach the exit in a clean run from the start and press **Enter**. The run is saved as the level's solution (recorded
   `frames` lines, replayed exactly by the tests). It's verified before it's written. A run doesn't count if you used
   god mode, teleport, forced letters, started mid-level or edited the level mid-run; loading an F5 state from the same
   run is fine.

## How the game plays (what you're designing for)

- You grow only by collecting a **shift** `!` (shown as ↑). **a** becomes **A** exactly on the shift's spot with no
  momentum (in mid-air it drops straight down; landing hard breaks `+`).
- **A** can't walk or jump. **Hold ← / →** and it leans, then tips over that way (0.7 s, pivoting on its foot, about 1.6
  tiles). Letting go settles it; pushing the other way steadies it. Once down it stays down; mostly over an edge it
  topples off; anything in the way stops it leaning past a wobble. **Shift fires** out of the tip (not while leaning or
  falling) and you're **a** again. Shots break `+`, destroy numbers, and knock a crate 2 tiles
  (sideways it slides; from below it pops up and falls back).
- **z** + a shift winds up: small (0.6 x 0.3), it fits under a **low ceiling** `=` (solid except a 0.4-tall gap at
  the bottom: no other letter fits). **Shift** lets it
  go: tall **Z** fires crates above it upwards, breaks `+`, and squishes numbers (or a number riding a crate it fires)
  against a roof within 2 tiles. Z settles slowly back into z.
- Water and updrafts hold crates and small letters steady; small letters can stand on a floating crate, a big one
  sinks it. A crate in (or on the base of) an updraft blocks the air above it.
- Numbers: `1`-`6` stay put, `7` patrols, `8` goes up and down, `0` rolls, `9` **charges**: it waits until it sees you
  on its level, then runs at you.
- **Plates and doors** are wired (wire tool): a door opens while every plate on its wire is pressed. Unwired ones work
  as one group.
- **R** restarts the screen (shown in the corner while playing).

## Controls

| Editing | |
|---|---|
| left-drag / right-drag | paint / erase |
| Shift+click (brush) | straight line from the end of the last stroke |
| Alt+click or I | pick the glyph under the cursor |
| B R G V W N | paint, box (Shift: outline), fill (Shift+click: replace every cell like it), select, wire, notes (a note can wait for shifts, or for the player to reach a spot: **pick spot** and drag) |
| 1–0, Q / E | hotbar `# + & - \| ^ ~ " _ >`, previous / next glyph |
| V then drag | select; drag inside the selection to move it |
| Ctrl+C / X / V / D | copy, cut, paste (click stamps, repeatable; Esc stops), duplicate |
| H, Shift+H | flip horizontally / vertically (selection, or the paste you're holding) |
| Del, Ctrl+A, Esc | clear selection, select all, cancel |
| Ctrl+Z, Ctrl+Shift+Z / Ctrl+Y | undo, redo (whole strokes) |
| Ctrl+H | history: every undo step this session (click to jump) and every saved version (click to restore) |
| Ctrl+S, Ctrl+Shift+S | save, save as (new id; you keep editing the copy) |
| Ctrl+O, Ctrl+N | open, new |
| Ctrl+I, Ctrl+E | import, export |
| wheel, middle-drag / Space+drag / arrows, + −, F | zoom, pan, zoom, frame level / screen |
| P, T, Tab | test from start, test here, resume the paused run |
| J | jump arcs for the test letter from the hovered spot (standing + full-speed running jumps; red = dies) |
| K | replay the saved solution against the level as it is now and draw its path |
| F1 | help |

| While testing | |
|---|---|
| Tab / Esc | back to editing (run pauses) |
| Backspace | restart this test (same start spot and letter) |
| R | restart the screen, as in the game |
| F5 / F9 | save / load state |
| 1–4 | become a A z Z |
| G | god mode (hazards don't hurt) |
| T | speed 1 → ½ → ¼ → 0.1 |
| F, `.` | freeze, step one frame |
| C | free camera (wheel, middle-drag) |
| Ctrl+click | teleport |
| Enter (at the exit) | save the run as the solution |

Text copied out of a level file pastes in as a stamp, and a copied selection pastes into a text editor as level rows.
Pasting a whole level (or a share file) opens the import dialog.

## Stamps and cut-scenes (hidden for now)

Both still work in the level format and the code, but their panels are hidden to keep the editor simple. Stamps
were saved selections to reuse; cut-scenes are `scene` blocks in the level header (below).

### Cut-scenes

The SCENES panel adds small cut-scenes to a level. Each has a trigger (**start**, the **exit**, or walking into an
**area**: select an area with V and press "= selection") and a few steps, one per line:

```
say a: where is everyone?     (who: text; or just "say text" for narration)
card chapter one              (big centred title)
look 40 6                     (the camera glides to that cell; x, y from the bottom-left as the status bar shows)
wait 1.5
back                          (camera back to the player)
walk 3                        (the player walks 3 tiles; walk -2 goes left)
jump
```

Each scene plays once per attempt. The game waits while people talk; Space/Enter/click advances, holding it skips.
`walk` and `jump` are fed to the sim as ordinary inputs, so a recorded solution includes them. "play scenes while
testing" turns them off in test runs (walks and jumps still happen, instantly); "▶ preview" plays one right away.

## Files and sharing

- **Game levels** `Assets/Resources/Levels/*.txt`: in the game, in file-name order. Rename (the id field) to reorder;
  the solution file is renamed with it. In a build they're read-only: editing one and saving makes your own copy.
- **Drafts** `Assets/LevelDrafts/*.txt` (Unity Editor only): not in the game or the tests.
- **Custom levels**: made in a build or imported, kept on that computer/browser, played from title → custom levels.
  The Unity Editor has its own custom folder too (persistentDataPath/custom).
- Solutions: `Assets/Tests/Solutions/<id>.txt` for game levels and drafts; custom ones sit next to the custom levels.
- Every save keeps a dated copy (history, Ctrl+H). Unsaved edits are mirrored every couple of seconds and offered back
  next time you open that level (crash, closed tab, Unity stopped Play mode). If the file changes on disk, the editor
  reloads it; if you also have unsaved edits, it asks which to keep.

**Sending levels.** *export* copies the level (and its solution) to the clipboard and saves it as a `.txt` file (a
download in the browser); *export all* does every custom level in one file. It's plain text, safe to paste into chat.
**import** loads such a file (or a pasted one, or a bare level file); every level gets a free id. In the Unity Editor
you choose where imports go (drafts, custom, or straight into the game); `LetterPlatformer/Import Levels Into
Drafts...` does it without entering Play mode.

**Hosting the editor for the team**: see [SHARING.md](SHARING.md).

## Code

- `Scripts/Authoring/`: `LevelDoc` (editable grid, notes, scenes, text round-trip, resize, regions), `DocHistory` (undo +
  timeline), `InputRecording` (runs → `frames` scripts), `ReachPreview` (jump arcs via the real sim), `LevelFiles`
  (folders, recovery, revisions, stamps), `LevelShare` (the share file format). Pure C#, covered by
  `Tests/EditMode/AuthoringTests.cs` and `EditorModelTests.cs`.
- `Scripts/Sim/WorldEditing.cs`: `PlacePlayer`, `FindSpot`, `Fork`, `CopyStateFrom` (carry a run onto an edited level),
  `Invulnerable`, fired scenes. `WorldTurret.cs`: the standard rules (pickups, tipping, shots). `Cutscene.cs`: the scene
  format.
- `Scripts/Game/LevelEditor*.cs` (state/files/testing, input, IMGUI panels), `DocView` (draws the document with
  `TileArt`, the same tile art as `LevelView`), `CutscenePlayer` (plays scenes for `LevelView`), `WebBridge` (clipboard,
  files and storage in the browser; `Assets/Plugins/WebGL/LetterBridge.jslib`). PlayMode tests in
  `Tests/PlayMode/LevelEditorTests.cs`.

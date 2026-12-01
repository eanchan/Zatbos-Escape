# Zatbo's Escape

A puzzle platformer about SHIFT, made for [GitHub Game Off 2026](https://itch.io/jam/game-off-2026) (theme: **SHIFT**).

You are a letter in a world of hand-drawn crossword squares. Shift pickups grow you into your capital, and every capital
does something different:

- **a → A** is a turret: lean, tip over, and fire to break cracked walls and knock crates.
- **z → Z** is a spring: wind up to squeeze under low ceilings, then launch crates and squish numbers.
- **b → B** is brawn: push crates, hold down plates, and punch out one number.
- **t → T** glides.
- **o → O** is a boulder that rolls until something stops it.

Ghost letters change you into another letter (lowercase only: shifted, you're stuck as you are until you unshift),
and the numbers are out to stop you: 7s patrol, 9s charge at whatever they see, 8s bob up and down.
Getting from the start to the exit is the puzzle. 35 levels, all open from the start.

![Zatbo's Escape](docs/screenshot.png)

**Play:** https://ean-with-an-e.itch.io/letter-shift-platformer (in the browser)

**Controls:**

| Action | Keys |
|---|---|
| Move | arrows / A D |
| Jump | space |
| Shift | Shift / X |
| Restart the level | R |
| Pause | Esc |

The game includes a level editor (title screen → **level editor**, or F1 mid-level). Levels are plain text files:
*export* in the editor copies one to share. Made a level you like? Post it (or a screenshot) in the itch.io comments.

## Credits

- Art: Nami Liu
- Music: "woodylite" by Andrew Koh
- Levels: the team (Nami's level 35, tilted; her remixes of 01–05 are in `LevelArchive/nami_remix`)
- Code, rules and tools: Ean Chan
- Fonts: Patrick Hand and Space Mono (SIL Open Font License)

## Building

Unity 6.3 (6000.3.20f1). Open the project, then use `LetterPlatformer/Build WebGL`. The output goes to `Builds/WebGL/`.
`docs/PLAN.md` describes how the project is laid out.

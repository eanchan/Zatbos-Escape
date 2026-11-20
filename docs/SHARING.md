# Putting the editor up for the team

The web build is the whole game with the level editor in it. Teammates open a link, make levels in their browser,
and send you the files.

## Build and upload

1. Build: Unity menu `LetterPlatformer/Build WebGL`. Output: `Builds/WebGL/`.
2. Zip it: `Tools/package-web.sh` makes `Builds/letter-platformer-web.zip`.
3. Upload to itch.io (simplest):
   - New project → Kind: **HTML** → upload the zip → tick **This file will be played in the browser**.
   - Embed options: viewport **1600 × 900** (or click-to-launch in fullscreen), tick **Fullscreen button**.
   - Visibility: **Restricted** (only people you invite) or **Draft + password**.
   - Re-uploading a new build keeps everyone's saved levels (they're stored under a fixed name in the browser, not
     tied to the upload).

## What teammates do

1. Open the link, click into the game, pick **level editor** (or **custom levels → level editor**).
2. **new** makes a level; **Ctrl+S** saves it in their browser. Test with **Tab** / **P**.
3. Reach the exit cleanly and press **Enter** to attach a solution (optional, but it proves the level works).
4. **export** downloads `<id>.txt` and copies it to the clipboard. Send the file (or paste the text) to you.
   **export all** (LEVEL panel) puts every level they've made in one file.

Their levels live in the browser's storage for that site. Clearing site data or a private window loses them, so
exporting is also the backup.

## What you do with a level someone sent

- **In Unity, without Play mode:** `LetterPlatformer/Import Levels Into Drafts...` → choose the file. Levels land in
  `Assets/LevelDrafts`, solutions in `Assets/Tests/Solutions`. Open one in the editor and **move to → game** when it's
  ready (it then plays in file-name order and its solution is tested).
- **In the editor (any build or Play mode):** **import** → load the file or paste the text → choose drafts / custom /
  game. Custom levels show up under title → **custom levels** on that machine.

## Browser notes

- Ctrl+N / Cmd+N opens a new browser window in Chrome (it can't be stopped from the page): use the **new** button.
- F1, F5, Ctrl+S and friends are kept away from the browser while the game has focus.
- Closing the tab with unsaved edits asks first; unsaved edits are also recovered next time.
- Desktop builds work the same; exports go to a folder the game opens, and imports come from its `import` folder.

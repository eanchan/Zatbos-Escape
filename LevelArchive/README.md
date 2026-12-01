# Level archive

Levels taken out of the game but kept for reference.

- `classic/`: the first prototype's 14 levels (free Shift between a/A, plus l/L). Removed Nov 20 2026 when the game
  moved to shift pickups. They use the old `rules: classic` header and l/L stations, which the current parser no longer
  accepts, so they won't load as-is.
- `pre_nami_remix/`: our first versions of levels 01–05 (and their solutions). Replaced Nov 29 2026 by Nami's
  crossword-style remixes, then back in the game Nov 30 (copies of these files are in `Assets/Resources/Levels`).
- `nami_remix/`: Nami's crossword-style remixes of 01–05, in the game Nov 29–30 2026. Taken out because the open edges
  and scattered black squares read as a maze in the first five (tutorial) levels.
- `shifted_swaps/`: `26_two_jobs`, which needed a ghost letter to change you while shifted (T into B). Taken out Dec 1
  2026 when the rule became "no changing letter while shifted: unshift first".

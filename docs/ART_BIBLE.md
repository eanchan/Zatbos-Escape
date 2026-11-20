> **Not in use for letter-platformer.** This is GLYPH WAR's art bible. letter-platformer is in placeholder art
> (`Assets/Scripts/Core/Palette.cs`) until its own art direction is decided.

# Art bible — "Neon Type"

1. **Style:** flat typographic glyphs on a near-black court; everything that fights, glows (URP bloom, light
   vignette, a touch of chromatic aberration). Characters, enemies and the backdrop *are* type — one font,
   Space Mono Bold (OFL), rendered to sprites by `Tools/gen_glyphs.py`.
2. **Palette** (source of truth: `Assets/Scripts/Core/Palette.cs`): ink background `#0A0C18`, grid `#252E58`,
   walls `#3A4785` · you: `a` cyan `#19D3F0` / `A` ice `#8CF5FF`, `o` lime `#C6FF4D` / `O` `#E9FFB0` · numbers by
   value violet `#7A5CF0` (1) → magenta `#F037A5` (9), orange `#FF6A2B` (0) · powered-up symbols hot red `#FF3355` ·
   SHIFT keys mint `#5CF08A` · money `#FFD24A`, CAPS LOCK / titles gold `#FFC93C` · shots yellow, enemy shots orange
   `#FF7A45` · beams `#7FE7FF` · text `#E8ECFF` · danger `#FF4D6D`.
3. **Mood:** no light source — the glyphs are the light. A faint field of drifting letters floats behind the court
   (letters only, so nothing in the background reads as an enemy).

**Motion:** title/banners pop in (OutBack), screens fade (0.35 s), hits flash and punch, kills burst and shake.
**Audio:** synthesized only (`Tools/gen_sfx.py`): SFX plus an 8-bar A-minor synth loop (`music_loop`).
No AI art.

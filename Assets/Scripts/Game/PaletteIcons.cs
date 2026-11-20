using System.Collections;
using System.Collections.Generic;
using LetterPlatformer.Core;
using TMPro;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Pictures of each palette glyph, taken from the game's own tile art (<see cref="TileArt"/>), so the level editor's
    /// palette shows exactly what a tile looks like in play (and keeps matching when the art changes). Rendered once,
    /// off-screen, by a temporary camera.
    /// </summary>
    public static class PaletteIcons
    {
        public const int Size = 64;
        /// <summary>World units per icon (a tile is 1): a little margin round each tile.</summary>
        private const float Spacing = 1.3f;

        private static readonly Dictionary<char, Texture2D> Icons = new Dictionary<char, Texture2D>();

        public static Texture2D Get(char g) => Icons.TryGetValue(g, out Texture2D t) ? t : null;

        public static bool Ready { get; private set; }

        public static IEnumerator Build(IReadOnlyList<char> glyphs, TMP_FontAsset font, Material mat)
        {
            if (Ready) yield break;
            var stage = new GameObject("Palette icon stage").transform;
            stage.position = new Vector3(-5000f, -5000f, 0f);
            int n = glyphs.Count;
            for (int i = 0; i < n; i++)
            {
                char g = glyphs[i];
                if (g == '.') continue;
                var slot = new GameObject(g.ToString()).transform;
                slot.SetParent(stage, false);
                slot.localPosition = new Vector3(i * Spacing, 0f, 0f);
                TileArt.ForGlyph(slot, g, 0, 0, true, 'a', font, mat);
            }

            // One wide shot of the row: slice i is Spacing wide, centred on glyph i's cell.
            var camGo = new GameObject("Palette icon camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Background;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            var rt = new RenderTexture(Size * n, Size, 16, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.aspect = n;
            cam.orthographicSize = Spacing * 0.5f;
            camGo.transform.position = stage.position + new Vector3(0.5f - Spacing * 0.5f + n * Spacing * 0.5f, 0.5f, -10f);

            // TMP builds its meshes on the next update; give it a couple of frames.
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            for (int i = 0; i < n; i++)
            {
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "icon " + glyphs[i], hideFlags = HideFlags.HideAndDontSave };
                tex.ReadPixels(new Rect(i * Size, 0, Size, Size), 0, 0);
                tex.Apply();
                Icons[glyphs[i]] = tex;
            }
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.Destroy(camGo);
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(stage.gameObject);
            Ready = true;
        }
    }
}

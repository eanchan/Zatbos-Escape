using UnityEditor;

namespace LetterPlatformer.Editor
{
    /// <summary>
    /// Import settings for the artist's character art in <c>Assets/Resources/Art/&lt;key&gt;/&lt;layer&gt;.png</c>: crisp
    /// pixel-art sprites, one canvas = one unit, readable so <c>CharacterArt</c> can make the boil frames at load.
    /// Drop new layers into a folder and they import right. Tiles in <c>Assets/Resources/Tiles</c> (one 450px canvas = one
    /// cell) are plain sprites: shrunk to 256px, mipmapped and compressed, since the game only ever shows them small.
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        private const string Folder = "Assets/Resources/Art/";
        private const string TileFolder = "Assets/Resources/Tiles/";

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(TileFolder))
            {
                var tt = (TextureImporter)assetImporter;
                tt.textureType = TextureImporterType.Sprite;
                tt.spriteImportMode = SpriteImportMode.Single;
                tt.spritePixelsPerUnit = 450f;
                tt.maxTextureSize = 256;
                tt.mipmapEnabled = true;
                tt.filterMode = UnityEngine.FilterMode.Trilinear;
                tt.textureCompression = TextureImporterCompression.Compressed;
                tt.alphaIsTransparency = true;
                // The paper and wall textures repeat across tiled sprites.
                string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
                tt.wrapMode = file == "clear" || file == "solid" ? UnityEngine.TextureWrapMode.Repeat : UnityEngine.TextureWrapMode.Clamp;
                var ts = new TextureImporterSettings();
                tt.ReadTextureSettings(ts);
                ts.spriteMeshType = UnityEngine.SpriteMeshType.FullRect;
                ts.spriteAlignment = (int)UnityEngine.SpriteAlignment.Center;
                tt.SetTextureSettings(ts);
                return;
            }
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 450f;
            ti.filterMode = UnityEngine.FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.isReadable = true;
            ti.alphaIsTransparency = true;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = UnityEngine.SpriteMeshType.FullRect;
            s.spriteAlignment = (int)UnityEngine.SpriteAlignment.Center;
            ti.SetTextureSettings(s);
        }
    }
}

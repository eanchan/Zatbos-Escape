using UnityEditor;

namespace LetterPlatformer.Editor
{
    /// <summary>
    /// Import settings for the artist's character art in <c>Assets/Resources/Art/&lt;key&gt;/&lt;layer&gt;.png</c>: crisp
    /// pixel-art sprites, one canvas = one unit, readable so <c>CharacterArt</c> can make the boil frames at load.
    /// Drop new layers into a folder and they import right.
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        private const string Folder = "Assets/Resources/Art/";

        private void OnPreprocessTexture()
        {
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

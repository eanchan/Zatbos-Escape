using UnityEditor;
using UnityEngine;

namespace LetterPlatformer.Editor
{
    /// <summary>Import settings for <c>Assets/Resources/Music</c>: decompressed on load so loops are gapless (compressed
    /// streams can pad the seam), Vorbis in the build to keep the download small.</summary>
    public sealed class MusicImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Music/")) return;
            var ai = (AudioImporter)assetImporter;
            AudioImporterSampleSettings s = ai.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.preloadAudioData = true;
            ai.defaultSampleSettings = s;
            ai.forceToMono = false;
            ai.loadInBackground = false;
        }
    }
}

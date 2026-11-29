using UnityEditor;
using UnityEngine;

namespace LetterPlatformer.Editor
{
    /// <summary>Import settings for <c>Assets/Resources/Music</c>: intro/loop pairs decompressed on load so loops are gapless (compressed
    /// streams can pad the seam), whole songs compressed in memory, Vorbis in the build to keep the download small.</summary>
    public sealed class MusicImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Music/")) return;
            var ai = (AudioImporter)assetImporter;
            AudioImporterSampleSettings s = ai.defaultSampleSettings;
            // Intro/loop pairs need sample-exact seams; whole-song tracks (Andrew's beats) loop through a fade, so they
            // can stay compressed in memory (a couple of minutes decoded is ~25 MB each).
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool seamed = file.EndsWith("_intro") || file.EndsWith("_loop");
            s.loadType = seamed ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.preloadAudioData = true;
            ai.defaultSampleSettings = s;
            ai.forceToMono = false;
            ai.loadInBackground = false;
        }
    }
}

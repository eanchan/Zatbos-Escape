using UnityEngine;

namespace LetterPlatformer.Audio
{
    public enum SfxId
    {
        None,
        Jump,
        Land,
        ShiftUp,
        ShiftDown,
        Blocked,
        Break,
        Spring,
        Bounce,
        Die,
        Respawn,
        Exit,
        Door,
        Station,
        Splash,
        CrateLand,
        UiClick,
        Rev,
    }

    /// <summary>Clip table for <see cref="SfxId"/>. Clips are synthesized by Tools/gen_sfx.py; filled by ProjectSetup.</summary>
    [CreateAssetMenu(menuName = "LetterPlatformer/Audio Library", fileName = "AudioLibrary")]
    public sealed class AudioLibrary : ScriptableObject
    {
        public AudioClip[] clips = new AudioClip[System.Enum.GetValues(typeof(SfxId)).Length];

        public AudioClip Get(SfxId id)
        {
            int i = (int)id;
            return clips != null && i >= 0 && i < clips.Length ? clips[i] : null;
        }

        /// <summary>File name (without extension) in Assets/Audio for an effect: sfx_shift_up etc.</summary>
        public static string FileName(SfxId id)
        {
            string s = id.ToString();
            var sb = new System.Text.StringBuilder("sfx");
            foreach (char c in s)
            {
                if (char.IsUpper(c)) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
    }
}

using LetterPlatformer.Core;
using UnityEngine;

namespace LetterPlatformer.Audio
{
    /// <summary>
    /// Background music: <c>Resources/Music/&lt;track&gt;_intro</c> plays once, then <c>&lt;track&gt;_loop</c> repeats
    /// forever. Both are scheduled on the audio clock so the hand-over and every loop are sample-exact (the loop file's
    /// last 0.15 s is already cross-faded into what comes before its start, so the seam is smooth). Volume follows
    /// <see cref="GameSettings.MusicVolume"/>.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        public const string Track = "woodylite";
        /// <summary>Music sits under the sound effects.</summary>
        private const float BaseVolume = 0.55f;

        private AudioSource _intro, _loop;

        private void Start()
        {
            AudioClip intro = Resources.Load<AudioClip>("Music/" + Track + "_intro");
            AudioClip loop = Resources.Load<AudioClip>("Music/" + Track + "_loop");
            if (loop == null) return;
            _intro = Source(intro, false);
            _loop = Source(loop, true);
            double t = AudioSettings.dspTime + 0.2;
            if (intro != null)
            {
                _intro.PlayScheduled(t);
                t += (double)intro.samples / intro.frequency;
            }
            _loop.PlayScheduled(t);
            Apply();
            GameSettings.Changed += Apply;
        }

        private void OnDestroy() => GameSettings.Changed -= Apply;

        private AudioSource Source(AudioClip clip, bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.priority = 0;
            return s;
        }

        private void Apply()
        {
            float v = GameSettings.MusicVolume * BaseVolume;
            if (_intro != null) _intro.volume = v;
            if (_loop != null) _loop.volume = v;
        }
    }
}

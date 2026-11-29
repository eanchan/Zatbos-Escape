using System.Collections;
using LetterPlatformer.Core;
using UnityEngine;

namespace LetterPlatformer.Audio
{
    /// <summary>
    /// Background music. A track is either one file <c>Resources/Music/&lt;track&gt;</c> that loops whole (Andrew's
    /// beats), or <c>&lt;track&gt;_intro</c> played once then <c>&lt;track&gt;_loop</c> repeating, scheduled on the audio
    /// clock so the seams are sample-exact (woodylite). <see cref="Play"/> cross-fades to another track; asking for the
    /// one already playing does nothing, so menus and levels can call it freely. Volume follows
    /// <see cref="GameSettings.MusicVolume"/>. Which track plays where is <see cref="MusicChoice"/>.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        public static MusicPlayer Instance { get; private set; }

        /// <summary>Music sits under the sound effects.</summary>
        private const float BaseVolume = 0.55f;
        private const float FadeSeconds = 0.8f;

        private sealed class Deck
        {
            public AudioSource Intro, Loop;
            public float Gain;
            public string Track;
        }

        private Deck _current, _old;
        private Coroutine _fade;
        private static string s_pending;

        public string Current => _current?.Track;

        private void Awake() => Instance = this;

        private void Start()
        {
            GameSettings.Changed += Apply;
            if (_current == null) Play(s_pending ?? MusicChoice.Menu);
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            if (Instance == this) Instance = null;
        }

        /// <summary>Switch to <paramref name="track"/> (cross-fades; a no-op if it's already playing or doesn't exist).</summary>
        public void Play(string track)
        {
            if (string.IsNullOrEmpty(track) || track == _current?.Track) return;
            AudioClip single = Resources.Load<AudioClip>("Music/" + track);
            AudioClip intro = single == null ? Resources.Load<AudioClip>("Music/" + track + "_intro") : null;
            AudioClip loop = single != null ? single : Resources.Load<AudioClip>("Music/" + track + "_loop");
            if (loop == null) { Debug.LogWarning("no music track '" + track + "'"); return; }

            if (_old != null) Kill(_old);
            _old = _current;
            var d = new Deck { Track = track, Gain = _old == null ? 1f : 0f, Loop = Source(loop, true) };
            double t = AudioSettings.dspTime + 0.1;
            if (intro != null)
            {
                d.Intro = Source(intro, false);
                d.Intro.PlayScheduled(t);
                t += (double)intro.samples / intro.frequency;
            }
            d.Loop.PlayScheduled(t);
            _current = d;
            Apply();
            if (_old != null)
            {
                if (_fade != null) StopCoroutine(_fade);
                _fade = StartCoroutine(CrossFade());
            }
        }

        private IEnumerator CrossFade()
        {
            for (float e = 0f; e < FadeSeconds; e += Time.unscaledDeltaTime)
            {
                float k = e / FadeSeconds;
                _current.Gain = k;
                if (_old != null) _old.Gain = 1f - k;
                Apply();
                yield return null;
            }
            _current.Gain = 1f;
            if (_old != null) Kill(_old);
            _old = null;
            Apply();
            _fade = null;
        }

        private void Kill(Deck d)
        {
            // Unload the clips too: Andrew's beats are a couple of minutes each, so don't keep every one decoded.
            if (d.Intro != null) { AudioClip c = d.Intro.clip; Destroy(d.Intro); if (c != null) Resources.UnloadAsset(c); }
            if (d.Loop != null) { AudioClip c = d.Loop.clip; Destroy(d.Loop); if (c != null) Resources.UnloadAsset(c); }
            if (_old == d) _old = null;
        }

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
            foreach (Deck d in new[] { _current, _old })
            {
                if (d == null) continue;
                if (d.Intro != null) d.Intro.volume = v * d.Gain;
                if (d.Loop != null) d.Loop.volume = v * d.Gain;
            }
        }

        /// <summary>Play a track, or remember it for when the player starts (safe before the audio service exists).</summary>
        public static void Request(string track)
        {
            if (Instance != null && Instance._current != null) Instance.Play(track);
            else s_pending = track;
        }
    }

    /// <summary>Which track plays where. Menus get Andrew's "angels beat"; levels go in chapters of eight, each with its
    /// own beat; the level editor keeps woodylite; a level's <c>music:</c> header overrides its chapter.</summary>
    public static class MusicChoice
    {
        public const string Menu = "angels_beat";
        public const string Editor = "woodylite";
        public static readonly string[] Chapters = { "class_act", "kpop_model", "dont_breathe" };
        public const int LevelsPerChapter = 8;

        /// <summary><paramref name="index"/> is the level's place in the game (0-based), or -1 for a custom level.</summary>
        public static string ForLevel(string header, int index)
        {
            if (!string.IsNullOrWhiteSpace(header)) return header.Trim();
            if (index < 0) return Chapters[0];
            return Chapters[(index / LevelsPerChapter) % Chapters.Length];
        }
    }
}

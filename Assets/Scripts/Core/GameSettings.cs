using System;
using UnityEngine;

namespace LetterPlatformer.Core
{
    /// <summary>Player options, saved with PlayerPrefs. Audio and feel systems listen to <see cref="Changed"/>.</summary>
    public static class GameSettings
    {
        private const string MusicKey = "lp.music";
        private const string SfxKey = "lp.sfx";
        private const string ShakeKey = "lp.shake";

        private static bool _loaded;
        private static float _music = 0.6f, _sfx = 0.6f;
        private static bool _shake = true;

        public static event Action Changed;

        public static float MusicVolume
        {
            get { Load(); return _music; }
            set { Load(); _music = Mathf.Clamp01(value); Save(); }
        }

        public static float SfxVolume
        {
            get { Load(); return _sfx; }
            set { Load(); _sfx = Mathf.Clamp01(value); Save(); }
        }

        public static bool ScreenShake
        {
            get { Load(); return _shake; }
            set { Load(); _shake = value; Save(); }
        }

        /// <summary>Volume steps used by the options menu (0..10).</summary>
        public static int ToSteps(float v) => Mathf.RoundToInt(v * 10f);
        public static float FromSteps(int steps) => Mathf.Clamp(steps, 0, 10) / 10f;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = PlayerPrefs.GetFloat(MusicKey, _music);
            _sfx = PlayerPrefs.GetFloat(SfxKey, _sfx);
            _shake = PlayerPrefs.GetInt(ShakeKey, _shake ? 1 : 0) == 1;
        }

        private static void Save()
        {
            PlayerPrefs.SetFloat(MusicKey, _music);
            PlayerPrefs.SetFloat(SfxKey, _sfx);
            PlayerPrefs.SetInt(ShakeKey, _shake ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}

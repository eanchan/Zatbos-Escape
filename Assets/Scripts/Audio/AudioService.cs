using LetterPlatformer.Core;
using UnityEngine;

namespace LetterPlatformer.Audio
{
    /// <summary>
    /// A small pool of 2D sources for sound effects, plus the background music (<see cref="MusicPlayer"/>). Volumes come from <see cref="GameSettings"/> and update
    /// live. Static calls are no-ops when no service exists (tests).
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        [SerializeField] private AudioLibrary library;
        [SerializeField, Min(1)] private int voices = 12;

        private AudioSource[] _pool;
        private int _next;

        public static AudioService Instance { get; private set; }
        public int PlayCount { get; private set; }
        public SfxId LastPlayed { get; private set; }

        public void Init(AudioLibrary lib) => library = lib;

        public static void Play(SfxId id, float volume = 1f, float pitchJitter = 0.06f, float pitch = 1f)
        {
            if (Instance != null) Instance.PlayInternal(id, volume, pitchJitter, pitch);
        }

        private void Awake()
        {
            _pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _pool[i] = s;
            }
            gameObject.AddComponent<MusicPlayer>();
        }

        private void OnEnable()
        {
            Instance = this;
            GameSettings.Changed += ApplyVolumes;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            GameSettings.Changed -= ApplyVolumes;
        }

        private void ApplyVolumes() { }

        private void PlayInternal(SfxId id, float volume, float pitchJitter, float pitch)
        {
            LastPlayed = id;
            PlayCount++;
            if (library == null) return;
            AudioClip clip = library.Get(id);
            if (clip == null) return;
            AudioSource s = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            s.pitch = pitch + Random.Range(-pitchJitter, pitchJitter);
            s.PlayOneShot(clip, volume * GameSettings.SfxVolume);
        }
    }
}

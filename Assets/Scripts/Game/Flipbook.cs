using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>Flips a sprite between hand-drawn frames (a crate's or cracked tile's two scribbles), in step with the
    /// characters' boil (<see cref="ArtRig.BoilSeconds"/>).</summary>
    public sealed class Flipbook : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private Sprite[] _frames;
        private int _shown = -1;

        public static void Add(SpriteRenderer sr, Sprite[] frames)
        {
            if (frames == null || frames.Length < 2) return;
            var f = sr.gameObject.AddComponent<Flipbook>();
            f._sr = sr;
            f._frames = frames;
        }

        private void Update()
        {
            int i = (int)(Time.unscaledTime / ArtRig.BoilSeconds) % _frames.Length;
            if (i == _shown) return;
            _shown = i;
            _sr.sprite = _frames[i];
        }
    }
}

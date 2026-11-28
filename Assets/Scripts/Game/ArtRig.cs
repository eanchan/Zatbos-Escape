using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// One character's stacked art layers (see <see cref="CharacterArt"/>): flips between the two boil frames, fits the
    /// body into a box (horns, wings and teeth hang outside it), and moves the pupils to look where it's going.
    /// </summary>
    public sealed class ArtRig : MonoBehaviour
    {
        /// <summary>Seconds per boil frame (two frames, back and forth).</summary>
        public const float BoilSeconds = 0.16f;
        /// <summary>Animated layers (teeth gnash, wings flap, eyes blink) play this frame pattern, one beat each: mostly
        /// still, then two quick snaps, rather than a steady A/B.</summary>
        public static readonly int[] Rhythm = { 0, 0, 0, 1, 0, 1, 0 };
        public const float BeatSeconds = 0.22f;
        /// <summary>How fast the pupils slide across, in art pixels per second.</summary>
        private const float LookSpeed = 60f;

        private CharacterArt.Set _set;
        private SpriteRenderer[] _layers;
        private int _frame = -1;
        private Transform _pupils;
        private int _facing = 1;
        private float _lookUp;
        private Vector2 _pupilsAt;
        private float _phase;
        private Vector3 _fitPos;

        public void Init(CharacterArt.Set set, Material mat, int order)
        {
            _set = set;
            int n = set.Layers.Length;
            _layers = new SpriteRenderer[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject(set.Layers[i].Name);
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                if (mat != null) sr.sharedMaterial = mat;
                sr.sortingOrder = order + (n - 1 - i);
                _layers[i] = sr;
                if (set.Layers[i].Name == "pupils") _pupils = go.transform;
            }
            // Each animated character keeps its own time, so a row of numbers doesn't gnash in unison.
            _phase = set.Animated ? Random.value * Rhythm.Length * BeatSeconds : 0f;
            SetFrame(0, 0);
        }

        /// <summary>Scale and place the art so its body sits on the bottom of, and fills, a box (in the parent's space),
        /// then squash it to <paramref name="squashY"/> of its height (a wound-up z), still standing on the bottom.</summary>
        public void Fit(Vector2 boxCenter, Vector2 boxSize, float squashY = 1f)
        {
            Rect b = _set.Body;
            float s = Mathf.Min(boxSize.y / b.height, boxSize.x / b.width * 1.25f);
            float sx = s, sy = s * squashY;
            transform.localScale = new Vector3(sx, sy, 1f);
            transform.localRotation = Quaternion.identity;
            var bottom = new Vector2(boxCenter.x, boxCenter.y - boxSize.y * 0.5f);
            transform.localPosition = bottom - new Vector2(b.center.x * sx, b.yMin * sy);
            _fitPos = transform.localPosition;
        }

        /// <summary>After <see cref="Fit"/>: turn the art <paramref name="degrees"/> (anticlockwise) about
        /// <paramref name="pivot"/> (parent space), then move that pivot to <paramref name="to"/>. A rolling o spins about
        /// its middle; a fallen A lies in its sideways box.</summary>
        public void Pose(Vector2 pivot, float degrees, Vector2 to)
        {
            Quaternion r = Quaternion.Euler(0f, 0f, degrees);
            transform.localRotation = r;
            transform.localPosition = (Vector3)to + r * (_fitPos - (Vector3)pivot);
        }

        /// <summary>Face left (-1) or right (1, as drawn), looking up (1) or down (-1) as far as the eyes allow. Only art
        /// with pupils does anything.</summary>
        public void Look(int facing, float up)
        {
            if (facing != 0) _facing = facing;
            _lookUp = Mathf.Clamp(up, -1f, 1f);
        }

        public void SetColor(Color c)
        {
            foreach (SpriteRenderer sr in _layers) sr.color = c;
        }

        private void SetFrame(int anim, int boil)
        {
            int f = anim * 2 + boil;
            if (f == _frame) return;
            _frame = f;
            for (int i = 0; i < _layers.Length; i++)
            {
                Sprite[][] frames = _set.Layers[i].Frames;
                _layers[i].sprite = frames[Mathf.Min(anim, frames.Length - 1)][boil];
            }
        }

        private void Update()
        {
            int anim = _set.Animated ? Rhythm[(int)((Time.unscaledTime + _phase) / BeatSeconds) % Rhythm.Length] : 0;
            SetFrame(anim, (int)(Time.unscaledTime / BoilSeconds) & 1);
            if (_pupils == null) return;
            const float unit = CharacterArt.ArtPixel / 450f;
            var target = new Vector2(_facing < 0 ? _set.LookLeft : 0f, _lookUp > 0f ? _lookUp * _set.LookUp : _lookUp * _set.LookDown);
            _pupilsAt = Vector2.MoveTowards(_pupilsAt, target, LookSpeed * unit * Time.unscaledDeltaTime);
            // Snap to whole art pixels so the pupils stay on the pixel grid.
            _pupils.localPosition = new Vector3(Mathf.Round(_pupilsAt.x / unit) * unit, Mathf.Round(_pupilsAt.y / unit) * unit, 0f);
        }
    }
}

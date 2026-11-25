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
        /// <summary>How far pupils move to look up or down, in art pixels.</summary>
        private const float LookUpPixels = 1.5f;
        /// <summary>How fast the pupils slide across, in art pixels per second.</summary>
        private const float LookSpeed = 60f;

        private CharacterArt.Set _set;
        private SpriteRenderer[] _layers;
        private int _frame = -1;
        private Transform _pupils;
        private int _facing = 1;
        private float _lookUp;
        private Vector2 _pupilsAt;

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
            SetFrame(0);
        }

        /// <summary>Scale and place the art so its body sits on the bottom of, and fills, a box (in the parent's space).
        /// <paramref name="stretch"/> squashes it to the box's shape (a wound-up z) instead of keeping its proportions.</summary>
        public void Fit(Vector2 boxCenter, Vector2 boxSize, bool stretch = false)
        {
            Rect b = _set.Body;
            float sy = boxSize.y / b.height, sx = boxSize.x / b.width;
            if (!stretch) sx = sy = Mathf.Min(sy, sx * 1.25f);
            transform.localScale = new Vector3(sx, sy, 1f);
            transform.localRotation = Quaternion.identity;
            var bottom = new Vector2(boxCenter.x, boxCenter.y - boxSize.y * 0.5f);
            transform.localPosition = bottom - new Vector2(b.center.x * sx, b.yMin * sy);
        }

        /// <summary>Face left (-1) or right (1, as drawn), glancing up or down by <paramref name="up"/> (-1..1). Only art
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

        private void SetFrame(int f)
        {
            if (f == _frame) return;
            _frame = f;
            for (int i = 0; i < _layers.Length; i++) _layers[i].sprite = _set.Layers[i].Frames[f];
        }

        private void Update()
        {
            SetFrame((int)(Time.unscaledTime / BoilSeconds) & 1);
            if (_pupils == null) return;
            const float unit = CharacterArt.ArtPixel / 450f;
            var target = new Vector2(_facing < 0 ? _set.LookLeft : 0f, _lookUp * LookUpPixels * unit);
            _pupilsAt = Vector2.MoveTowards(_pupilsAt, target, LookSpeed * unit * Time.unscaledDeltaTime);
            // Snap to whole art pixels so the pupils stay on the pixel grid.
            _pupils.localPosition = new Vector3(Mathf.Round(_pupilsAt.x / unit) * unit, Mathf.Round(_pupilsAt.y / unit) * unit, 0f);
        }
    }
}

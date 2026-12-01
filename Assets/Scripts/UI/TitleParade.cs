using System.Collections.Generic;
using LetterPlatformer.Game;
using UnityEngine;
using UnityEngine.UI;

namespace LetterPlatformer.UI
{
    /// <summary>
    /// The title screen's little show: pencil-grey ghosts of z a t b o stand in a row, and Zatbo walks along it, turning
    /// into each letter as he reaches its ghost (card-flip) and walking on as it. The numbers hang around the edges,
    /// bobbing in Nami's gnash/flap/blink rhythm. Built from the characters' art as UI images.
    /// </summary>
    public sealed class TitleParade : MonoBehaviour
    {
        private const string Word = "zatbo";
        private const float Spacing = 290f, Baseline = 50f, CapHeight = 160f, SmallHeight = 80f, WalkSpeed = 260f;
        private static readonly Color Ghost = new Color(1f, 1f, 1f, 0.8f);

        private sealed class Figure
        {
            public RectTransform Root;
            public Image[] Layers;
            public CharacterArt.Set Set;
            public char Glyph;
        }

        private readonly List<Figure> _ghosts = new List<Figure>();
        private readonly List<(Figure f, float phase)> _numbers = new List<(Figure, float)>();
        private Figure _walker;
        private float _x, _hold, _flip = -1f, _wait, _spin;
        private const float RollSpeed = 150f;
        private int _next;
        private char _pending;

        private float SpotX(int i) => (i - (Word.Length - 1) * 0.5f) * Spacing;

        public void Show()
        {
            gameObject.SetActive(true);
            if (_ghosts.Count == 0) Build();
            Restart();
        }

        public void Hide() => gameObject.SetActive(false);

        private void Build()
        {
            for (int i = 0; i < Word.Length; i++)
            {
                Figure g = Make(Word[i], SmallHeight * 1.4f, true);
                if (g == null) continue;
                Place(g, SpotX(i), Ghost);
                _ghosts.Add(g);
            }
            // The numbers, around the edges.
            (char d, Vector2 at, float h)[] nums =
            {
                ('9', new Vector2(-820f, 330f), 110f), ('1', new Vector2(830f, 300f), 100f), ('7', new Vector2(-860f, -60f), 95f),
                ('8', new Vector2(860f, -120f), 105f), ('0', new Vector2(-720f, -400f), 90f), ('1', new Vector2(740f, -410f), 85f),
                ('9', new Vector2(-560f, -470f), 70f), ('7', new Vector2(-470f, -300f), 70f),
            };
            foreach (var (d, at, h) in nums)
            {
                Figure f = Make(d, h);
                if (f == null) continue;
                f.Root.anchoredPosition = at;
                _numbers.Add((f, at.x * 0.013f + at.y * 0.007f));
            }
        }

        private void Restart()
        {
            _x = -1150f;
            _next = 0;
            _hold = 0f;
            _wait = 0f;
            _flip = -1f;
            SetWalker('o'); // rolls in as a small o, and becomes each letter in turn from the z on
            _spin = 0f;
            foreach (Figure g in _ghosts) g.Root.gameObject.SetActive(true);
        }

        private Figure Make(char glyph, float height, bool grey = false) => Build(transform, glyph, height, grey);

        /// <summary>A character's art as stacked UI images, sized so its ink is <paramref name="height"/> tall.</summary>
        private static Figure Build(Transform parent, char glyph, float height, bool grey)
        {
            CharacterArt.Set set = CharacterArt.Get((grey ? CharacterArt.GreyPrefix : "") + CharacterArt.KeyFor(glyph));
            if (set == null) return null;
            var go = new GameObject("Figure " + glyph, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            // The art is a square texture; size it so the ink (the body rect) is `height` tall.
            float side = height / Mathf.Max(0.1f, set.Body.height);
            rt.sizeDelta = new Vector2(side, side);
            var f = new Figure { Root = rt, Set = set, Glyph = glyph, Layers = new Image[set.Layers.Length] };
            // Layer 0 is the front (pupils): add from the back so later siblings draw on top.
            for (int i = set.Layers.Length - 1; i >= 0; i--)
            {
                var lg = new GameObject(set.Layers[i].Name, typeof(RectTransform));
                lg.transform.SetParent(rt, false);
                var lrt = (RectTransform)lg.transform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = lrt.offsetMax = Vector2.zero;
                var img = lg.AddComponent<Image>();
                img.sprite = set.Layers[i].Frames[0][0];
                img.raycastTarget = false;
                img.preserveAspect = true;
                f.Layers[i] = img;
            }
            return f;
        }

        /// <summary>Stand <paramref name="f"/> on the baseline at <paramref name="x"/>.</summary>
        private static void Place(Figure f, float x, Color c)
        {
            float side = f.Root.sizeDelta.y;
            f.Root.anchoredPosition = new Vector2(x - f.Set.Body.center.x * side, Baseline - f.Set.Body.yMin * side);
            foreach (Image img in f.Layers) img.color = c;
        }

        private void SetWalker(char glyph)
        {
            if (_walker != null) Destroy(_walker.Root.gameObject);
            _walker = Make(glyph, SmallHeight * 1.4f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            int boil = Mathf.FloorToInt(t / ArtRig.BoilSeconds) % 2;
            int beatNow = Mathf.FloorToInt(t / ArtRig.BeatSeconds);
            if (beatNow != _lastBeat) { _lastBeat = beatNow; _shownBoil = -1; }

            foreach (var (nf, phase) in _numbers)
            {
                RectTransform rt = nf.Root;
                rt.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(t * 1.7f + phase));
                rt.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(t * 2.3f + phase));
            }
            foreach (Figure g in _ghosts)
                g.Root.localScale = new Vector3(1f, 1f + 0.02f * Mathf.Sin(t * 2f + g.Glyph), 1f);
            SetBoil(boil);

            if (_walker == null) return;
            if (_wait > 0f) { _wait -= dt; if (_wait <= 0f) Restart(); return; }

            float scaleX = 1f, scaleY = 1f;
            if (_flip >= 0f)
            {
                // Card-flip: squeeze to nothing, swap letters at the middle, open back up.
                _flip += dt;
                float k = Mathf.Clamp01(_flip / 0.3f);
                if (k >= 0.5f && _pending != '\0') { SetWalker(_pending); _pending = '\0'; }
                scaleX = Mathf.Abs(Mathf.Cos(k * Mathf.PI));
                scaleY = 1f + 0.12f * Mathf.Sin(k * Mathf.PI);
                if (k >= 1f) _flip = -1f;
            }
            else if (_hold > 0f)
            {
                _hold -= dt;
                if (_hold <= 0f)
                {
                    // Done showing off: become the next letter's lowercase and walk on.
                    _ghosts[_next - 1].Root.gameObject.SetActive(true);
                    _flip = -1f;
                }
            }
            else
            {
                bool rolling = _next == 0;
                _x += (rolling ? RollSpeed : WalkSpeed) * dt;
                if (rolling) _spin -= RollSpeed * dt / (SmallHeight * 0.7f) * Mathf.Rad2Deg;
                if (_next < Word.Length && _x >= SpotX(_next))
                {
                    _x = SpotX(_next);
                    _ghosts[_next].Root.gameObject.SetActive(false);
                    Flip(Word[_next]);
                    _next++;
                    _hold = 0.9f;
                }
                else if (_next >= Word.Length && _x > 1150f) _wait = 1.2f;
            }

            bool walking = _flip < 0f && _hold <= 0f && _next > 0;
            float hop = walking ? Mathf.Abs(Mathf.Sin(t * 9f)) * 10f : 0f;
            Place(_walker, _x, Color.white);
            _walker.Root.anchoredPosition += new Vector2(0f, hop);
            _walker.Root.localScale = new Vector3(scaleX, scaleY, 1f);
            if (_walker.Glyph == 'o' && _next == 0)
            {
                // Roll about the o's middle (the art's ink centre, not the square canvas's).
                float side = _walker.Root.sizeDelta.y;
                Vector2 mid = _walker.Set.Body.center * side;
                Quaternion r = Quaternion.Euler(0f, 0f, _spin);
                _walker.Root.localRotation = r;
                _walker.Root.anchoredPosition += mid - (Vector2)(r * mid);
            }
            else _walker.Root.localRotation = Quaternion.identity;
        }

        private void Flip(char to)
        {
            _pending = to;
            _flip = 0f;
        }

        private int _shownBoil = -1, _lastBeat = -1;

        private void SetBoil(int boil)
        {
            if (boil == _shownBoil) return;
            _shownBoil = boil;
            void Apply(Figure f)
            {
                for (int i = 0; i < f.Layers.Length; i++)
                {
                    Sprite[][] frames = f.Set.Layers[i].Frames;
                    f.Layers[i].sprite = frames[0][boil];
                }
            }
            foreach (Figure g in _ghosts) Apply(g);
            // Numbers: Nami's rhythm (normal, normal, normal, gnash/flap/blink, normal, gnash/flap/blink, normal).
            int beat = Mathf.FloorToInt(Time.unscaledTime / ArtRig.BeatSeconds) % ArtRig.Rhythm.Length;
            foreach (var (nf, _) in _numbers)
                for (int i = 0; i < nf.Layers.Length; i++)
                {
                    Sprite[][] frames = nf.Set.Layers[i].Frames;
                    nf.Layers[i].sprite = frames[Mathf.Min(ArtRig.Rhythm[beat], frames.Length - 1)][boil];
                }
            if (_walker != null) Apply(_walker);
        }
    }
}

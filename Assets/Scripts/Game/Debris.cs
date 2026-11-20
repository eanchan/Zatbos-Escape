using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>A chip that flies out, falls, shrinks and fades (breaking tiles, deaths).</summary>
    public sealed class Debris : MonoBehaviour
    {
        private Vector2 _velocity;
        private float _life, _age;
        private SpriteRenderer _sr;
        private Color _color;
        private Vector3 _scale;

        public static void Burst(Transform parent, Vector2 pos, Color color, int count, float speed, Material mat)
        {
            for (int i = 0; i < count; i++)
            {
                SpriteRenderer sr = Glyphs.Quad(parent, "Debris", pos + Random.insideUnitCircle * 0.3f, Vector2.one * Random.Range(0.12f, 0.28f), color, mat, 20);
                var d = sr.gameObject.AddComponent<Debris>();
                d._velocity = Random.insideUnitCircle.normalized * Random.Range(speed * 0.4f, speed) + Vector2.up * speed * 0.4f;
                d._life = Random.Range(0.35f, 0.6f);
                d._sr = sr;
                d._color = color;
                d._scale = sr.transform.localScale;
            }
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = _life > 0f ? _age / _life : 1f;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            _velocity += Vector2.down * 30f * Time.deltaTime;
            transform.localPosition += (Vector3)(_velocity * Time.deltaTime);
            transform.localScale = _scale * (1f - t * 0.6f);
            _sr.color = new Color(_color.r, _color.g, _color.b, _color.a * (1f - t));
        }
    }
}

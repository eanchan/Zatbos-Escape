using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// The hand-drawn "boil" for art that has only one frame: steps between two slightly different poses (a nudge, a
    /// hair of rotation, a little stretch) in time with the characters' boil, so bridges, low ceilings and updrafts
    /// twitch like the rest of the page instead of sitting dead still.
    /// </summary>
    public sealed class Jitter : MonoBehaviour
    {
        private Vector3 _home, _scale;
        private Vector2 _nudge;
        private float _turn, _stretch, _phase;
        private int _shown = -1;

        public static Jitter Add(Component target, Vector2 nudge, float turnDegrees, float stretch = 0.03f, float phase = 0f)
        {
            var j = target.gameObject.AddComponent<Jitter>();
            j._home = target.transform.localPosition;
            j._scale = target.transform.localScale;
            j._nudge = nudge;
            j._turn = turnDegrees;
            j._stretch = stretch;
            j._phase = phase;
            return j;
        }

        private void Update()
        {
            int i = (int)(Time.unscaledTime / ArtRig.BoilSeconds + _phase) % 2;
            if (i == _shown) return;
            _shown = i;
            float s = i == 0 ? 0f : 1f;
            transform.localPosition = _home + (Vector3)(_nudge * s);
            transform.localRotation = Quaternion.Euler(0f, 0f, _turn * s);
            transform.localScale = new Vector3(_scale.x, _scale.y * (1f + _stretch * s), _scale.z);
        }
    }
}

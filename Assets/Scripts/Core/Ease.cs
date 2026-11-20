using System;
using System.Collections;
using UnityEngine;

namespace LetterPlatformer.Core
{
    /// <summary>Easing curves (easings.net formulas) and a coroutine tween. Unscaled time so UI moves while paused.</summary>
    public static class Ease
    {
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
            {
                apply(ease(t));
                yield return null;
            }
            apply(1f);
        }
    }
}

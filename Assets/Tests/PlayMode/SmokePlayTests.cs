using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LetterPlatformer.Tests
{
    public class SmokePlayTests
    {
        [UnityTest]
        public IEnumerator FramesAdvanceInPlayMode()
        {
            Assert.That(Application.isPlaying, Is.True);
            int start = Time.frameCount;
            yield return null;
            yield return null;
            Assert.That(Time.frameCount, Is.GreaterThan(start));
        }

        [UnityTest]
        public IEnumerator Physics2DGravityPullsABodyDown()
        {
            var go = new GameObject("Probe", typeof(Rigidbody2D));
            float y0 = go.transform.position.y;
            yield return new WaitForSeconds(0.2f);
            Assert.That(go.transform.position.y, Is.LessThan(y0));
            Object.Destroy(go);
        }
    }
}

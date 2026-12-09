using NUnit.Framework;
using RackAndRun.Visuals;
using UnityEngine;

namespace RackAndRun.EditorTools
{
    public class EnemyVisualsTests
    {
        [Test]
        public void BraceDrop_ZeroAtRestAndGrowsWithBend()
        {
            Assert.AreEqual(0f, EnemyAnimator.BraceDrop(1f, 0f), 1e-5f);
            Assert.AreEqual(0.5f, EnemyAnimator.BraceDrop(1f, 60f), 1e-5f);
        }

        [Test]
        public void DebrisStep_FallsThenRestsOnFloor()
        {
            Vector2 position = new Vector2(0f, 1f);
            Vector2 velocity = new Vector2(2f, 0f);
            Assert.IsFalse(EnemyDeathDebris.Step(ref position, ref velocity, 20f, 0f, 0.3f, 6f, 0.02f));
            Assert.Less(velocity.y, 0f);

            for (int i = 0; i < 200; i++)
            {
                EnemyDeathDebris.Step(ref position, ref velocity, 20f, 0f, 0.3f, 6f, 0.02f);
                Assert.GreaterOrEqual(position.y, 0f);
            }

            // Posé : plus de rebond ni de glissade.
            Assert.AreEqual(0f, position.y, 1e-5f);
            Assert.AreEqual(0f, velocity.y, 1e-5f);
            Assert.Less(Mathf.Abs(velocity.x), 0.01f);
        }

        [Test]
        public void DebrisStep_BouncesWhenHittingFast()
        {
            Vector2 position = new Vector2(0f, 0.05f);
            Vector2 velocity = new Vector2(0f, -10f);
            Assert.IsTrue(EnemyDeathDebris.Step(ref position, ref velocity, 0f, 0f, 0.3f, 6f, 0.02f));
            Assert.AreEqual(3f, velocity.y, 1e-4f);
        }

        [Test]
        public void DebrisStep_NoFloorKeepsFalling()
        {
            Vector2 position = Vector2.zero;
            Vector2 velocity = Vector2.zero;
            Assert.IsFalse(EnemyDeathDebris.Step(ref position, ref velocity, 20f, float.NegativeInfinity, 0.3f, 6f, 0.1f));
            Assert.Less(position.y, 0f);
        }
    }
}

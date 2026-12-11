using NUnit.Framework;
using RackAndRun.UI;

namespace RackAndRun.EditorTools
{
    public class EnemyHealthBarTests
    {
        [Test]
        public void FilledPixels_ProportionalAndClamped()
        {
            Assert.AreEqual(14, EnemyHealthBar.FilledPixels(1f, 14, true));
            Assert.AreEqual(7, EnemyHealthBar.FilledPixels(0.5f, 14, true));
            Assert.AreEqual(14, EnemyHealthBar.FilledPixels(2f, 14, true));
            Assert.AreEqual(0, EnemyHealthBar.FilledPixels(0f, 14, false));
        }

        [Test]
        public void FilledPixels_AliveKeepsOneColumn()
        {
            Assert.AreEqual(1, EnemyHealthBar.FilledPixels(0.01f, 14, true));
            Assert.AreEqual(0, EnemyHealthBar.FilledPixels(0.01f, 14, false));
        }

        [Test]
        public void StepLag_WaitsThenFallsWithoutPassingTarget()
        {
            // Pendant le délai, la partie perdue reste en place.
            Assert.AreEqual(1f, EnemyHealthBar.StepLag(1f, 0.5f, 0.1f, 0.4f, 1f, 0.1f), 1e-5f);
            // Après le délai, elle descend à la vitesse donnée...
            Assert.AreEqual(0.9f, EnemyHealthBar.StepLag(1f, 0.5f, 0.5f, 0.4f, 1f, 0.1f), 1e-5f);
            // ... sans passer sous la vie réelle.
            Assert.AreEqual(0.5f, EnemyHealthBar.StepLag(0.55f, 0.5f, 1f, 0.4f, 1f, 0.1f), 1e-5f);
        }

        [Test]
        public void StepLag_HealSnapsUp()
        {
            Assert.AreEqual(0.8f, EnemyHealthBar.StepLag(0.5f, 0.8f, 0f, 0.4f, 1f, 0.1f), 1e-5f);
        }
    }
}

using NUnit.Framework;
using RackAndRun.UI;

namespace RackAndRun.EditorTools
{
    public class PixelHudTests
    {
        private static HeartFill[] Hearts(float current, float max)
        {
            HeartFill[] buffer = null;
            int count = PixelHud.ComputeHearts(current, max, ref buffer);
            var result = new HeartFill[count];
            System.Array.Copy(buffer, result, count);
            return result;
        }

        [Test]
        public void ComputeHearts_OneHeartPerTwoHealth()
        {
            const HeartFill F = HeartFill.Full, H = HeartFill.Half, E = HeartFill.Empty;
            CollectionAssert.AreEqual(new[] { F, F, F, F, F }, Hearts(10f, 10f));
            CollectionAssert.AreEqual(new[] { F, F, H, E, E }, Hearts(5f, 10f));
            CollectionAssert.AreEqual(new[] { E, E, E, E, E }, Hearts(0f, 10f));
        }

        [Test]
        public void ComputeHearts_OddMaxEndsWithHalfSlot()
        {
            CollectionAssert.AreEqual(new[] { HeartFill.Full, HeartFill.HalfSlotFull }, Hearts(3f, 3f));
            CollectionAssert.AreEqual(new[] { HeartFill.Full, HeartFill.HalfSlotEmpty }, Hearts(2f, 3f));
            CollectionAssert.AreEqual(new[] { HeartFill.Half, HeartFill.HalfSlotEmpty }, Hearts(1f, 3f));
        }

        [Test]
        public void ComputeHearts_AliveAlwaysShowsSomething()
        {
            CollectionAssert.AreEqual(new[] { HeartFill.Half, HeartFill.Empty }, Hearts(0.1f, 4f));
            // Vie max non entière : arrondie (3,4 donne 3 PV, soit 2 cœurs).
            Assert.AreEqual(2, Hearts(3.4f, 3.4f).Length);
        }
    }
}

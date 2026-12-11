using NUnit.Framework;
using RackAndRun.Combat;
using UnityEngine;

namespace RackAndRun.EditorTools
{
    public class HealthHealTests
    {
        private GameObject _go;
        private Health _health;
        private float _healed;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("HealthTest");
            _health = _go.AddComponent<Health>();
            // En EditMode, Awake n'est pas appelé : on part de la vie pleine (3 PV par défaut).
            _health.ResetHealth();
            _healed = 0f;
            _health.Healed += amount => _healed += amount;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
        }

        [Test]
        public void Heal_IsCappedAtMax()
        {
            _health.TakeDamage(2f);
            _health.Heal(4f);
            Assert.AreEqual(_health.Max, _health.Current);
            Assert.AreEqual(2f, _healed);
        }

        [Test]
        public void Heal_PartialHealRaisesEventWithAmount()
        {
            _health.TakeDamage(2f);
            _health.Heal(1f);
            Assert.AreEqual(_health.Max - 1f, _health.Current);
            Assert.AreEqual(1f, _healed);
        }

        [Test]
        public void Heal_IgnoredWhenDead()
        {
            _health.Kill();
            _health.Heal(4f);
            Assert.IsTrue(_health.IsDead);
            Assert.AreEqual(0f, _healed);
        }

        [Test]
        public void Heal_IgnoredForZeroOrNegativeAmount()
        {
            _health.TakeDamage(2f);
            float before = _health.Current;
            _health.Heal(0f);
            _health.Heal(-1f);
            Assert.AreEqual(before, _health.Current);
            Assert.AreEqual(0f, _healed);
        }

        [Test]
        public void Heal_NoEventWhenAlreadyFull()
        {
            _health.Heal(4f);
            Assert.AreEqual(_health.Max, _health.Current);
            Assert.AreEqual(0f, _healed);
        }
    }
}

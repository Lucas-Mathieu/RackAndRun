using NUnit.Framework;
using RackAndRun.Enemies;

namespace RackAndRun.EditorTools
{
    public class EnemyStateTests
    {
        // Arguments : mort, distance, portée de détection, portée d'attaque, ruée activée, joueur occupé.
        [Test]
        public void Evaluate_ReturnsExpectedState()
        {
            Assert.AreEqual(EnemyState.Dead, Enemy.Evaluate(true, 1f, 10f, 2f, true, true));
            Assert.AreEqual(EnemyState.Idle, Enemy.Evaluate(false, 11f, 10f, 2f, true, true));
            Assert.AreEqual(EnemyState.Idle, Enemy.Evaluate(false, float.PositiveInfinity, 10f, 2f, false, false));
            Assert.AreEqual(EnemyState.Chase, Enemy.Evaluate(false, 5f, 10f, 2f, false, false));
            Assert.AreEqual(EnemyState.Attack, Enemy.Evaluate(false, 2f, 10f, 2f, false, false));
        }

        [Test]
        public void Evaluate_RushesOnlyWhenEnabledAndPlayerBusy()
        {
            Assert.AreEqual(EnemyState.Rush, Enemy.Evaluate(false, 5f, 10f, 2f, true, true));
            Assert.AreEqual(EnemyState.Chase, Enemy.Evaluate(false, 5f, 10f, 2f, true, false));
            Assert.AreEqual(EnemyState.Chase, Enemy.Evaluate(false, 5f, 10f, 2f, false, true));
            // Au contact, l'attaque passe avant la ruée.
            Assert.AreEqual(EnemyState.Attack, Enemy.Evaluate(false, 1f, 10f, 2f, true, true));
        }
    }
}

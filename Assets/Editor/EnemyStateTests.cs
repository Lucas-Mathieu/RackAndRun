using NUnit.Framework;
using RackAndRun.Enemies;

namespace RackAndRun.EditorTools
{
    public class EnemyStateTests
    {
        // Arguments : mort, en alerte, joueur en vue, distance, portée d'attaque, distance minimale,
        // portée d'approche quand il profite de l'arme occupée, profite de l'arme occupée.
        [Test]
        public void Evaluate_ReturnsExpectedState()
        {
            Assert.AreEqual(EnemyState.Dead, Enemy.Evaluate(true, true, true, 1f, 2f, 0f, 2f, true));
            Assert.AreEqual(EnemyState.Idle, Enemy.Evaluate(false, false, false, 5f, 2f, 0f, 2f, false));
            Assert.AreEqual(EnemyState.Chase, Enemy.Evaluate(false, true, true, 5f, 2f, 0f, 2f, false));
            Assert.AreEqual(EnemyState.Attack, Enemy.Evaluate(false, true, true, 2f, 2f, 0f, 2f, false));
        }

        [Test]
        public void Evaluate_SearchesWhenAlertedWithoutSight()
        {
            Assert.AreEqual(EnemyState.Search, Enemy.Evaluate(false, true, false, 5f, 7f, 3f, 3.5f, false));
            // Même à portée : sans voir le joueur, on ne tire pas.
            Assert.AreEqual(EnemyState.Search, Enemy.Evaluate(false, true, false, 1f, 7f, 3f, 3.5f, true));
        }

        [Test]
        public void Evaluate_RangedKeepsItsDistance()
        {
            Assert.AreEqual(EnemyState.Retreat, Enemy.Evaluate(false, true, true, 2f, 7f, 3f, 3.5f, false));
            Assert.AreEqual(EnemyState.Attack, Enemy.Evaluate(false, true, true, 5f, 7f, 3f, 3.5f, false));
            Assert.AreEqual(EnemyState.Chase, Enemy.Evaluate(false, true, true, 9f, 7f, 3f, 3.5f, false));
        }

        [Test]
        public void Evaluate_PressesWhilePlayerIsBusy()
        {
            // Corps à corps : ruée jusqu'au contact, où l'attaque passe avant la ruée.
            Assert.AreEqual(EnemyState.Rush, Enemy.Evaluate(false, true, true, 5f, 2f, 0f, 2f, true));
            Assert.AreEqual(EnemyState.Attack, Enemy.Evaluate(false, true, true, 1f, 2f, 0f, 2f, true));
            // Tireur : s'approche plus près que sa portée habituelle, et ne recule plus.
            Assert.AreEqual(EnemyState.Rush, Enemy.Evaluate(false, true, true, 5f, 7f, 3f, 3.5f, true));
            Assert.AreEqual(EnemyState.Attack, Enemy.Evaluate(false, true, true, 2f, 7f, 3f, 3.5f, true));
        }
    }
}

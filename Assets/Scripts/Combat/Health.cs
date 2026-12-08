using System;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>Points de vie, communs aux ennemis et au joueur.</summary>
    public class Health : MonoBehaviour
    {
        [SerializeField] private float _maxHealth = 3f;

        public float Max => _maxHealth;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        public event Action Died;

        private void Awake()
        {
            Current = _maxHealth;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead)
            {
                return;
            }

            Current -= amount;
            if (IsDead)
            {
                Died?.Invoke();
            }
        }
    }
}

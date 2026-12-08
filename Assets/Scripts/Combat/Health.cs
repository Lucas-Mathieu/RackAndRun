using System;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>
    /// Points de vie génériques (ennemis, plus tard le joueur et le décor destructible).
    /// Ne gère que les chiffres : les réactions (clignotement, mort, respawn) sont faites
    /// par les autres composants via les événements <see cref="Damaged"/> et <see cref="Died"/>.
    /// </summary>
    public class Health : MonoBehaviour
    {
        [Tooltip("Points de vie au départ et après un ResetHealth.")]
        [SerializeField, Min(1)] private int _maxHealth = 3;

        /// <summary>Déclenché à chaque dégât encaissé (paramètre : dégâts reçus).</summary>
        public event Action<int> Damaged;

        /// <summary>Déclenché une seule fois quand les points de vie atteignent 0.</summary>
        public event Action Died;

        public int MaxHealth => _maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDead => CurrentHealth <= 0;

        private void Awake()
        {
            CurrentHealth = _maxHealth;
        }

        /// <summary>Retire des points de vie. Sans effet si déjà mort ou si le montant est nul.</summary>
        public void TakeDamage(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            Damaged?.Invoke(amount);

            if (IsDead)
            {
                Died?.Invoke();
            }
        }

        /// <summary>Remet les points de vie au maximum (respawn, checkpoint…).</summary>
        public void ResetHealth()
        {
            CurrentHealth = _maxHealth;
        }
    }
}

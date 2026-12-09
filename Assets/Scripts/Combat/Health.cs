using System;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>
    /// Points de vie génériques : ennemis, joueur et, plus tard, décor destructible.
    /// Ne gère que les chiffres. Les réactions (clignotement, mort, respawn, barre de vie) sont faites
    /// par les autres composants via les événements <see cref="Damaged"/> et <see cref="Died"/>.
    /// En flottants : les dégâts varient selon l'attaque.
    /// </summary>
    public class Health : MonoBehaviour
    {
        [Tooltip("Points de vie au départ et après un ResetHealth.")]
        [SerializeField, Min(0.01f)] private float _maxHealth = 3f;

        /// <summary>Déclenché à chaque dégât encaissé (paramètre : dégâts reçus).</summary>
        public event Action<float> Damaged;

        /// <summary>Déclenché une seule fois quand les points de vie atteignent 0.</summary>
        public event Action Died;

        public float Max => _maxHealth;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        /// <summary>Vrai pendant une invulnérabilité temporaire (après un dégât du joueur) : les dégâts sont ignorés.</summary>
        public bool IsInvulnerable => Time.time < _invulnerableUntil;

        private float _invulnerableUntil = float.NegativeInfinity;

        private void Awake()
        {
            Current = _maxHealth;
        }

        /// <summary>Retire des points de vie. Sans effet si déjà mort, invulnérable ou si le montant est nul.</summary>
        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f || IsInvulnerable)
            {
                return;
            }

            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount);

            if (IsDead)
            {
                Died?.Invoke();
            }
        }

        /// <summary>Mort immédiate, même pendant une invulnérabilité (chute hors de l'écran, eau).</summary>
        public void Kill()
        {
            if (IsDead)
            {
                return;
            }

            float amount = Current;
            Current = 0f;
            Damaged?.Invoke(amount);
            Died?.Invoke();
        }

        /// <summary>Ignore les dégâts pendant cette durée (prolonge une invulnérabilité en cours, ne la raccourcit pas).</summary>
        public void SetInvulnerable(float duration)
        {
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + duration);
        }

        /// <summary>Remet les points de vie au maximum (respawn, checkpoint…).</summary>
        public void ResetHealth()
        {
            Current = _maxHealth;
        }
    }
}

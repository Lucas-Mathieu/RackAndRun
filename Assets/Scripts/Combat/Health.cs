using System;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>
    /// Points de vie génériques (ennemis, joueur, plus tard décor destructible). Ne gère que les chiffres : les autres
    /// composants réagissent via Damaged et Died. En flottants, car les dégâts varient selon l'attaque.
    /// </summary>
    public class Health : MonoBehaviour
    {
        [Tooltip("Points de vie au départ et après un ResetHealth.")]
        [SerializeField, Min(0.01f)] private float _maxHealth = 3f;

        /// <summary>Paramètre : dégâts reçus.</summary>
        public event Action<float> Damaged;

        /// <summary>Une seule fois, quand les points de vie atteignent 0.</summary>
        public event Action Died;

        /// <summary>Paramètre : points de vie réellement rendus (plafonnés au maximum).</summary>
        public event Action<float> Healed;

        public float Max => _maxHealth;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        /// <summary>Invulnérabilité temporaire, après un dégât du joueur.</summary>
        public bool IsInvulnerable => Time.time < _invulnerableUntil;

        private float _invulnerableUntil = float.NegativeInfinity;

        /// <summary>À la mort, c'est elle qui choisit l'animation.</summary>
        public DeathType LastDamageType { get; private set; } = DeathType.Bullet;

        /// <summary>Faux si le dernier dégât demande une mort sans animation (chute hors de l'écran).</summary>
        public bool LastDamagePlaysAnimation { get; private set; } = true;

        /// <summary>Centre d'une explosion par exemple, null si inconnue.</summary>
        public Vector2? LastDamagePosition { get; private set; }

        private void Awake()
        {
            Current = _maxHealth;
        }

        /// <summary>Cause par défaut : balles. Sans effet si déjà mort, invulnérable ou si le montant est nul.</summary>
        public void TakeDamage(float amount)
        {
            TakeDamage(amount, DeathType.Bullet);
        }

        /// <summary>
        /// La cause choisit l'animation si le coup est mortel. playDeathAnimation à faux : mort sans animation (chute
        /// hors de l'écran). sourcePosition : d'où vient le coup, le joueur est projeté dans l'autre sens.
        /// </summary>
        public void TakeDamage(float amount, DeathType cause, bool playDeathAnimation = true, Vector2? sourcePosition = null)
        {
            if (IsDead || amount <= 0f || IsInvulnerable)
            {
                return;
            }

            LastDamageType = cause;
            LastDamagePlaysAnimation = playDeathAnimation;
            LastDamagePosition = sourcePosition;
            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount);

            if (IsDead)
            {
                Died?.Invoke();
            }
        }

        /// <summary>Mort immédiate, même pendant une invulnérabilité. Paramètres comme pour TakeDamage.</summary>
        public void Kill(DeathType cause = DeathType.Bullet, bool playDeathAnimation = true, Vector2? sourcePosition = null)
        {
            if (IsDead)
            {
                return;
            }

            LastDamageType = cause;
            LastDamagePlaysAnimation = playDeathAnimation;
            LastDamagePosition = sourcePosition;
            float amount = Current;
            Current = 0f;
            Damaged?.Invoke(amount);
            Died?.Invoke();
        }

        /// <summary>Prolonge une invulnérabilité en cours, ne la raccourcit jamais.</summary>
        public void SetInvulnerable(float duration)
        {
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + duration);
        }

        /// <summary>Rend des points de vie, sans dépasser le maximum. Sans effet si mort ou si le montant est nul.</summary>
        public void Heal(float amount)
        {
            float healed = Mathf.Min(amount, _maxHealth - Current);
            if (IsDead || healed <= 0f)
            {
                return;
            }

            Current += healed;
            Healed?.Invoke(healed);
        }

        /// <summary>Reprend une vie gardée d'un niveau au suivant, sans déclencher Damaged ni Died.</summary>
        public void Restore(float amount)
        {
            Current = Mathf.Clamp(amount, 0.01f, _maxHealth);
        }

        public void ResetHealth()
        {
            Current = _maxHealth;
        }
    }
}

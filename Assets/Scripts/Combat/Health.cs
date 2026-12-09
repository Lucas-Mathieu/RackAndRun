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

        /// <summary>Cause du dernier dégât reçu : à la mort, c'est celle qui choisit l'animation.</summary>
        public DeathType LastDamageType { get; private set; } = DeathType.Bullet;

        /// <summary>Faux si le dernier dégât demande une mort sans animation (chute hors de l'écran).</summary>
        public bool LastDamagePlaysAnimation { get; private set; } = true;

        /// <summary>Position de la source du dernier dégât (centre d'une explosion), si elle est connue.</summary>
        public Vector2? LastDamagePosition { get; private set; }

        private void Awake()
        {
            Current = _maxHealth;
        }

        /// <summary>Retire des points de vie, cause par défaut (balles). Sans effet si déjà mort, invulnérable ou si le montant est nul.</summary>
        public void TakeDamage(float amount)
        {
            TakeDamage(amount, DeathType.Bullet);
        }

        /// <summary>
        /// Retire des points de vie en précisant leur cause, qui servira d'animation si le coup est mortel.
        /// <paramref name="playDeathAnimation"/> à faux : mort sans animation (chute dans le vide, hors de l'écran).
        /// <paramref name="sourcePosition"/> : d'où vient le coup (le joueur est projeté dans l'autre sens).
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

        /// <summary>
        /// Mort immédiate, même pendant une invulnérabilité (chute hors de l'écran, eau). Même sens des paramètres
        /// que <see cref="TakeDamage(float, DeathType, bool, Vector2?)"/>.
        /// </summary>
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

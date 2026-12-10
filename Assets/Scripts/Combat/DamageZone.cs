using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>
    /// Zone de danger du décor (eau, épines) : blesse ou tue tout ce qui porte un <see cref="Health"/> et s'y trouve.
    /// À poser sur un collider trigger. Ne gère que les dégâts : la mort et le respawn restent aux autres composants.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DamageZone : MonoBehaviour
    {
        [Tooltip("Tue sur le coup (eau, vide). Sinon inflige les dégâts ci-dessous à intervalle régulier tant qu'on reste dedans.")]
        [SerializeField] private bool _instantKill;
        [Tooltip("Dégâts infligés à chaque intervalle (ignoré si mort immédiate ou si une part de la vie max est donnée).")]
        [SerializeField, Min(0f)] private float _damage = 1f;
        [Tooltip("Dégâts en part de la vie maximale de la cible (0,5 = moitié de la barre). 0 = utiliser Damage.")]
        [SerializeField, Range(0f, 1f)] private float _maxHealthFraction;
        [Tooltip("Temps entre deux dégâts sur la même cible (s).")]
        [SerializeField, Min(0.05f)] private float _interval = 0.75f;

        [Header("Mort")]
        [Tooltip("Animation de mort si cette zone porte le coup fatal. Épines : Spikes si elles pointent vers le haut " +
                 "(on tombe dessus), SpikesHead si elles pointent vers le bas (plafond).")]
        [SerializeField] private DeathType _deathType = DeathType.Spikes;
        [Tooltip("Décocher pour une mort sans animation (vide sous la map, hors de l'écran) : le niveau recommence aussitôt.")]
        [SerializeField] private bool _playDeathAnimation = true;

        private readonly Dictionary<Health, float> _nextHitTime = new Dictionary<Health, float>();

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryHit(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryHit(other);
        }

        private void TryHit(Collider2D other)
        {
            // Les triggers (projectiles, autres zones) ne sont pas des corps : ils ne prennent pas de dégâts.
            if (other.isTrigger)
            {
                return;
            }

            Health health = other.GetComponentInParent<Health>();
            if (health == null || health.IsDead)
            {
                return;
            }

            if (_instantKill)
            {
                // Mort même pendant l'invulnérabilité qui suit un dégât (chute, eau).
                health.Kill(_deathType, _playDeathAnimation);
                return;
            }

            // Pendant l'invulnérabilité le coup serait perdu : on n'arme pas le délai pour autant.
            if (health.IsInvulnerable || (_nextHitTime.TryGetValue(health, out float nextTime) && Time.time < nextTime))
            {
                return;
            }

            _nextHitTime[health] = Time.time + _interval;
            health.TakeDamage(_maxHealthFraction > 0f ? health.Max * _maxHealthFraction : _damage, _deathType, _playDeathAnimation);
        }
    }
}

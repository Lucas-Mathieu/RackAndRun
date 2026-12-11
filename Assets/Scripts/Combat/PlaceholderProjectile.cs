using System.Collections.Generic;
using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>
    /// Balle du joueur, en ligne droite. La collision est testée par raycast entre deux positions, pour qu'une balle
    /// rapide ne traverse pas un ennemi fin entre deux frames. Sans Rigidbody2D ni collider, rien ne peut la pousser.
    /// Les plateformes one-way sont traversées.
    /// </summary>
    public class PlaceholderProjectile : MonoBehaviour
    {
        [Tooltip("Vitesse de la balle (unités/s).")]
        [SerializeField] private float _speed = 28f;
        [Tooltip("Dégâts infligés au premier Health touché.")]
        [SerializeField, Min(0)] private int _damage = 1;
        [Tooltip("Durée de vie maximale avant destruction (s).")]
        [SerializeField] private float _lifetime = 1.5f;
        [Tooltip("Layers que la balle peut toucher (sol et ennemis). Ne pas inclure le layer du tireur.")]
        [SerializeField] private LayerMask _hitLayers;

        private Vector2 _direction = Vector2.right;
        private float _age;
        private float _damageOverride = -1f;
        private Vector2? _sweepFrom;
        private ContactFilter2D _filter;
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);

        public void Launch(Vector2 direction)
        {
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;

            float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>
        /// Dégâts du profil balistique de l'arme à la place de ceux du prefab, vitesse modulée pour varier les plombs
        /// d'une même gerbe.
        /// </summary>
        public void Launch(Vector2 direction, float damage, float speedMultiplier = 1f)
        {
            Launch(direction);
            _damageOverride = damage;
            _speed *= Mathf.Max(0.1f, speedMultiplier);
        }

        // La balle naît un peu devant le canon : sans ça, un ennemi collé au joueur se trouverait dans le
        // trou entre le canon et la balle et ne serait jamais touché. Le premier raycast part donc d'ici.
        public void SweepFrom(Vector2 origin)
        {
            _sweepFrom = origin;
        }

        /// <summary>Durée de vie recalculée pour parcourir cette distance, quelle que soit la vitesse.</summary>
        public void SetMaxRange(float range)
        {
            _lifetime = range / Mathf.Max(0.1f, _speed);
        }

        private void Awake()
        {
            _filter.useTriggers = true; // Les ennemis placeholder ont des colliders trigger.
            _filter.SetLayerMask(_hitLayers);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= _lifetime)
            {
                Destroy(gameObject);
                return;
            }

            Vector2 position = transform.position;
            Vector2 start = _sweepFrom ?? position;
            float distance = Vector2.Distance(start, position) + _speed * Time.deltaTime;
            _sweepFrom = null;

            if (TryFindHit(start, distance, out RaycastHit2D hit))
            {
                Health health = hit.collider.GetComponentInParent<Health>();
                if (health != null)
                {
                    health.TakeDamage(_damageOverride >= 0f ? _damageOverride : _damage);
                    GameSfx.Play(ImpactSfx.Body(health), hit.point);
                }
                else
                {
                    GameSfx.Play(ImpactSfx.Surface(hit.collider), hit.point);
                }

                Destroy(gameObject);
                return;
            }

            transform.position = position + _direction * _speed * Time.deltaTime;
        }

        // Premier obstacle valable sur le trajet de cette frame (one-way et morts ignorés).
        private bool TryFindHit(Vector2 start, float distance, out RaycastHit2D closest)
        {
            closest = default;
            float closestDistance = float.MaxValue;

            int count = Physics2D.Raycast(start, _direction, _filter, _hits, distance);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = _hits[i];

                if (IsOneWayPlatform(hit.collider))
                {
                    continue;
                }

                Health health = hit.collider.GetComponentInParent<Health>();
                if (health != null && health.IsDead)
                {
                    continue;
                }

                // Un trigger sans Health (zone, détecteur…) ne doit pas arrêter la balle.
                if (hit.collider.isTrigger && health == null)
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                    closest = hit;
                }
            }

            return closestDistance < float.MaxValue;
        }

        private static bool IsOneWayPlatform(Collider2D collider)
        {
            return collider.usedByEffector
                   && collider.TryGetComponent(out PlatformEffector2D effector)
                   && effector.enabled
                   && effector.useOneWay;
        }
    }
}

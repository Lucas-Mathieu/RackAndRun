using System.Collections.Generic;
using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>
    /// Projectile soumis à la gravité : grenade lancée en cloche ou charge larguée d'en haut.
    /// À l'impact, il peut exploser (dégâts de zone) et/ou laisser une HazardZone au sol.
    /// La gravité se règle sur son Rigidbody2D (Gravity Scale).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class LobbedProjectile : MonoBehaviour
    {
        [Tooltip("Rayon des dégâts à l'impact (m). 0 = pas d'explosion.")]
        [SerializeField, Min(0f)] private float _explosionRadius = 2f;
        [Tooltip("Animation de mort du joueur si l'explosion le tue (projeté loin du point d'impact).")]
        [SerializeField] private DeathType _deathType = DeathType.Grenade;
        [Tooltip("Effet visuel instancié à l'impact (facultatif).")]
        [SerializeField] private GameObject _impactEffectPrefab;
        [Tooltip("Objet laissé au sol à l'impact, par exemple une HazardZone (facultatif).")]
        [SerializeField] private GameObject _groundSpawnPrefab;
        [Tooltip("Repère affiché au point de chute pendant le vol, pour que le joueur puisse esquiver (facultatif).")]
        [SerializeField] private GameObject _landingMarkerPrefab;

        [Header("Sons")]
        [Tooltip("Lancer en cloche (le largage d'un frelon a son propre son, joué par le frelon).")]
        [SerializeField] private string _launchSound = "grenade_throw";
        [Tooltip("Alerte à l'endroit visé, quand le repère au sol apparaît.")]
        [SerializeField] private string _warningSound = "grenade_warning";
        [Tooltip("Contact avec le sol, juste avant l'impact (grenade qui tinte). Vide = aucun.")]
        [SerializeField] private string _groundHitSound = "grenade_bounce";
        [Tooltip("Impact : explosion, pot qui se brise…")]
        [SerializeField] private string _impactSound = "explosion_grenade";
        [Tooltip("Second son d'impact, juste après le premier (feu qui prend, glu qui s'étale). Vide = aucun.")]
        [SerializeField] private string _impactFollowSound = "";
        [Tooltip("Délai avant que le projectile puisse percuter (s), pour ne pas éclater sur son lanceur.")]
        [SerializeField, Min(0f)] private float _armDelay = 0.1f;
        [Tooltip("Durée de vie maximale (s) : il éclate en l'air s'il n'a rien touché.")]
        [SerializeField, Min(0.1f)] private float _maxLifetime = 6f;
        [Tooltip("Layers du sol, pour poser la zone laissée à l'impact. Vide = layer « Ground ».")]
        [SerializeField] private LayerMask _groundLayer;
        [Tooltip("Distance maximale sous l'impact où l'on cherche le sol pour y poser la zone (m).")]
        [SerializeField, Min(0f)] private float _groundSnapDistance = 6f;

        private static readonly List<Collider2D> OverlapHits = new List<Collider2D>(16);
        private static readonly HashSet<Health> DamagedThisBlast = new HashSet<Health>();
        private const float BlastEyeBackOffset = 0.3f;

        private Rigidbody2D _body;
        private float _damage;
        private string _ownerTag = "Untagged";
        private float _launchTime;
        private GameObject _marker;
        private bool _launched;
        private bool _done;

        /// <summary>Gravité subie (m/s², positive), lue par les lanceurs pour estimer le temps de chute.</summary>
        public float Gravity => Mathf.Abs(Physics2D.gravity.y) * GetComponent<Rigidbody2D>().gravityScale;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            if (_groundLayer.value == 0)
            {
                _groundLayer = LayerMask.GetMask("Ground");
            }
        }

        /// <summary>Lancer en cloche : le projectile atteint target au bout de flightTime secondes.</summary>
        public void Launch(Vector2 target, float flightTime, float damage, GameObject owner)
        {
            flightTime = Mathf.Max(0.05f, flightTime);
            Vector2 delta = target - (Vector2)transform.position;
            float gravity = Physics2D.gravity.y * _body.gravityScale;
            var velocity = new Vector2(delta.x / flightTime, delta.y / flightTime - 0.5f * gravity * flightTime);

            Begin(velocity, damage, owner);
            ShowMarker(target);
            GameSfx.Play(_launchSound, transform.position);
        }

        public void Drop(Vector2 initialVelocity, float damage, GameObject owner)
        {
            Begin(initialVelocity, damage, owner);

            // Repère à la verticale : un largage n'a pas de vitesse horizontale notable.
            RaycastHit2D ground = Physics2D.Raycast(transform.position, Vector2.down, 50f, _groundLayer);
            if (ground.collider != null)
            {
                ShowMarker(ground.point);
            }
        }

        private void Begin(Vector2 velocity, float damage, GameObject owner)
        {
            _damage = damage;
            _ownerTag = owner != null ? owner.tag : "Untagged";
            _launchTime = Time.time;
            _launched = true;
            _body.linearVelocity = velocity;
        }

        private void ShowMarker(Vector2 position)
        {
            if (_landingMarkerPrefab != null)
            {
                _marker = Instantiate(_landingMarkerPrefab, position, Quaternion.identity);
                GameSfx.Play(_warningSound, position);
            }
        }

        private void FixedUpdate()
        {
            if (_launched && !_done && Time.time - _launchTime >= _maxLifetime)
            {
                Impact();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryImpact(other);
        }

        // Stay aussi : un projectile encore dans le décor à la fin du délai d'armement doit quand même éclater.
        private void OnTriggerStay2D(Collider2D other)
        {
            TryImpact(other);
        }

        private void TryImpact(Collider2D other)
        {
            if (!_launched || _done || other.isTrigger || Time.time - _launchTime < _armDelay)
            {
                return;
            }

            // Une planche one-way se traverse par en dessous, comme pour le joueur et ses balles.
            if (_body.linearVelocity.y > 0f && IsOneWayPlatform(other))
            {
                return;
            }

            Health health = other.GetComponentInParent<Health>();
            if (health != null && health.CompareTag(_ownerTag))
            {
                return;
            }

            if (health == null)
            {
                GameSfx.Play(_groundHitSound, transform.position);
            }

            Impact();
        }

        private void Impact()
        {
            _done = true;
            Vector2 position = transform.position;

            // Centre du souffle vu d'un peu avant l'impact : le projectile peut s'être enfoncé dans le mur qu'il a touché.
            Vector2 velocity = _body.linearVelocity;
            Vector2 blastEye = velocity.sqrMagnitude > 0.0001f
                ? position - velocity.normalized * BlastEyeBackOffset
                : position + Vector2.up * BlastEyeBackOffset;

            if (_explosionRadius > 0f)
            {
                var filter = new ContactFilter2D { useTriggers = false };
                int count = Physics2D.OverlapCircle(position, _explosionRadius, filter, OverlapHits);
                DamagedThisBlast.Clear();
                for (int i = 0; i < count; i++)
                {
                    Health health = OverlapHits[i].GetComponentInParent<Health>();
                    if (health != null && !health.CompareTag(_ownerTag) && !DamagedThisBlast.Contains(health)
                        && IsExposedToBlast(blastEye, OverlapHits[i]))
                    {
                        DamagedThisBlast.Add(health);
                        health.TakeDamage(_damage, _deathType, true, position);
                    }
                }
            }

            if (_impactEffectPrefab != null)
            {
                Instantiate(_impactEffectPrefab, position, Quaternion.identity);
            }

            GameSfx.Play(_impactSound, position);
            GameSfx.PlayDelayed(_impactFollowSound, position, 0.08f);

            if (_groundSpawnPrefab != null)
            {
                // Un peu au-dessus de l'impact : le projectile peut s'être légèrement enfoncé dans le sol.
                RaycastHit2D ground = Physics2D.Raycast(position + Vector2.up * 0.5f, Vector2.down,
                    _groundSnapDistance + 0.5f, _groundLayer);
                if (ground.collider != null)
                {
                    GameObject spawned = Instantiate(_groundSpawnPrefab, ground.point, Quaternion.identity);
                    if (spawned.TryGetComponent(out HazardZone zone))
                    {
                        zone.SetIgnoredTag(_ownerTag);
                    }
                }
            }

            if (_marker != null)
            {
                Destroy(_marker);
            }

            Destroy(gameObject);
        }

        private static bool IsOneWayPlatform(Collider2D collider)
        {
            return collider.usedByEffector
                   && collider.TryGetComponent(out PlatformEffector2D effector)
                   && effector.enabled
                   && effector.useOneWay;
        }

        // Un mur ou un sol entre l'explosion et la cible la protège : une grenade éclatée sur le plancher du dessus
        // ne tue pas le joueur en dessous. Exposée si son centre ou le haut de son corps est à découvert.
        private bool IsExposedToBlast(Vector2 eye, Collider2D target)
        {
            Bounds bounds = target.bounds;
            Vector2 center = bounds.center;
            Vector2 upper = new Vector2(bounds.center.x, bounds.min.y + bounds.size.y * 0.8f);
            return !Physics2D.Linecast(eye, center, _groundLayer) || !Physics2D.Linecast(eye, upper, _groundLayer);
        }

        private void OnDestroy()
        {
            if (_marker != null)
            {
                Destroy(_marker);
            }
        }
    }
}

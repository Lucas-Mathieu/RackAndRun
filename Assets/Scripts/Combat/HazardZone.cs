using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>
    /// Zone temporaire laissée au sol par un ennemi (feu, glu…) : blesse à intervalle régulier et/ou ralentit le joueur
    /// tant qu'il reste dedans, puis disparaît. Sert au contrôle de zone des unités de soutien.
    /// À poser sur un collider trigger, pivot au niveau du sol.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class HazardZone : MonoBehaviour
    {
        [Tooltip("Durée de vie de la zone (s).")]
        [SerializeField, Min(0.1f)] private float _lifetime = 5f;
        [Tooltip("Dégâts infligés à chaque intervalle. 0 = la zone ne blesse pas.")]
        [SerializeField, Min(0f)] private float _damage = 0.5f;
        [Tooltip("Temps entre deux dégâts sur la même cible (s).")]
        [SerializeField, Min(0.05f)] private float _interval = 0.5f;
        [Tooltip("Multiplicateur de vitesse du joueur dans la zone. 1 = pas de ralentissement.")]
        [SerializeField, Range(0.1f, 1f)] private float _speedMultiplier = 1f;
        [Tooltip("Durée de la disparition en fin de vie : la zone rétrécit (s).")]
        [SerializeField, Min(0f)] private float _fadeTime = 0.6f;
        [Tooltip("Tag du camp épargné par la zone. Renseigné par le projectile qui la pose.")]
        [SerializeField] private string _ignoredTag = "Untagged";

        [Header("Sons")]
        [Tooltip("Boucle tant que la zone est active (feu, glu).")]
        [SerializeField] private string _loopSound = "fire_zone_loop";
        [Tooltip("Joué quand la zone commence à disparaître.")]
        [SerializeField] private string _fadeSound = "hazard_fade";
        [Tooltip("Joué quand le joueur entre dans la zone et se retrouve ralenti.")]
        [SerializeField] private string _slowSound = "player_slowed";

        private GameSfxLoop _loop;
        private bool _fading;

        private readonly Dictionary<Health, float> _nextHitTime = new Dictionary<Health, float>();
        private readonly HashSet<PlayerController> _slowed = new HashSet<PlayerController>();
        private readonly HashSet<PlayerController> _inside = new HashSet<PlayerController>();
        private readonly List<Collider2D> _hits = new List<Collider2D>(8);
        private readonly List<PlayerController> _left = new List<PlayerController>(2);

        private Collider2D _collider;
        private ContactFilter2D _filter;
        private Vector3 _baseScale;
        private float _age;

        public void SetIgnoredTag(string ignoredTag)
        {
            _ignoredTag = ignoredTag;
        }

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void Awake()
        {
            _collider = GetComponent<Collider2D>();
            _filter = ContactFilter2D.noFilter;
            _filter.useTriggers = false;
            _baseScale = transform.localScale;
            _loop = GameSfxLoop.Attach(gameObject, _loopSound);
        }

        private void FixedUpdate()
        {
            _age += Time.fixedDeltaTime;
            if (_age >= _lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float remaining = _lifetime - _age;
            if (_fadeTime > 0f && remaining < _fadeTime)
            {
                if (!_fading)
                {
                    _fading = true;
                    GameSfx.Play(_fadeSound, transform.position);
                    if (_loop != null)
                    {
                        _loop.On = false;
                    }
                }

                transform.localScale = _baseScale * Mathf.Max(0.05f, remaining / _fadeTime);
            }

            // Recherche directe plutôt que les callbacks de trigger (corps endormis, matrice de collision…).
            _inside.Clear();
            Bounds bounds = _collider.bounds;
            int count = Physics2D.OverlapBox(bounds.center, bounds.size, 0f, _filter, _hits);
            for (int i = 0; i < count; i++)
            {
                Affect(_hits[i]);
            }

            _left.Clear();
            foreach (PlayerController player in _slowed)
            {
                if (!_inside.Contains(player))
                {
                    _left.Add(player);
                }
            }

            foreach (PlayerController player in _left)
            {
                _slowed.Remove(player);
                if (player != null)
                {
                    player.ClearSpeedModifier(this);
                }
            }
        }

        private void Affect(Collider2D other)
        {
            if (other.isTrigger)
            {
                return;
            }

            Health health = other.GetComponentInParent<Health>();
            if (health != null && (health.IsDead || health.CompareTag(_ignoredTag)))
            {
                return;
            }

            if (_speedMultiplier < 1f)
            {
                var player = other.GetComponentInParent<PlayerController>();
                if (player != null)
                {
                    _inside.Add(player);
                    if (_slowed.Add(player))
                    {
                        GameSfx.Play(_slowSound, player.transform.position);
                        player.SetSpeedModifier(this, _speedMultiplier);
                    }
                }
            }

            if (health == null || _damage <= 0f)
            {
                return;
            }

            if (health.IsInvulnerable || (_nextHitTime.TryGetValue(health, out float nextTime) && Time.time < nextTime))
            {
                return;
            }

            _nextHitTime[health] = Time.time + _interval;
            health.TakeDamage(_damage);
        }

        private void OnDisable()
        {
            foreach (PlayerController player in _slowed)
            {
                if (player != null)
                {
                    player.ClearSpeedModifier(this);
                }
            }

            _slowed.Clear();
        }
    }
}

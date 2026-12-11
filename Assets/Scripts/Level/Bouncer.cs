using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Champignon rebondissant : propulse vers le haut le joueur qui entre dans son trigger (posé sur le chapeau).
    /// Le sprite passe brièvement en version écrasée.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Bouncer : MonoBehaviour
    {
        [Tooltip("Hauteur atteinte par les pieds au-dessus du point de rebond (m).")]
        [SerializeField, Min(0f)] private float _bounceHeight = 9f;
        [Tooltip("Délai avant qu'un même joueur puisse rebondir à nouveau (s) : évite un double rebond en sortant du trigger.")]
        [SerializeField, Min(0f)] private float _cooldown = 0.2f;
        [Tooltip("Vitesse verticale au-dessus de laquelle on ne rebondit pas (on traverse le trigger en montant).")]
        [SerializeField] private float _maxUpwardSpeed = 2f;

        [Header("Visuel")]
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Sprite _idleSprite;
        [SerializeField] private Sprite _squashedSprite;

        [Header("Sons")]
        [Tooltip("Rebond (champignon, méduse…).")]
        [SerializeField] private string _bounceSound = "bounce_mushroom";
        [SerializeField, Min(0f)] private float _squashTime = 0.15f;

        private float _squashTimer;
        private float _nextBounceTime;
        private Collider2D _collider;
        private ContactFilter2D _filter;
        private readonly List<Collider2D> _hits = new List<Collider2D>(8);

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer != null)
            {
                _idleSprite = _renderer.sprite;
            }
        }

        private void Awake()
        {
            _collider = GetComponent<Collider2D>();
            _filter = ContactFilter2D.noFilter;
            _filter.useTriggers = false;

            if (_renderer == null)
            {
                _renderer = GetComponent<SpriteRenderer>();
            }

            if (_renderer != null && _idleSprite == null)
            {
                _idleSprite = _renderer.sprite;
            }
        }

        private void Update()
        {
            if (_squashTimer <= 0f)
            {
                return;
            }

            _squashTimer -= Time.deltaTime;
            if (_squashTimer <= 0f && _renderer != null && _idleSprite != null)
            {
                _renderer.sprite = _idleSprite;
            }
        }

        private void FixedUpdate()
        {
            // On cherche nous-mêmes ce qui chevauche le chapeau, sans dépendre des callbacks de trigger
            // (layers, matrice de collision, corps endormis…).
            if (_collider == null || !_collider.enabled || Time.time < _nextBounceTime)
            {
                return;
            }

            Bounds bounds = _collider.bounds;
            int count = Physics2D.OverlapBox(bounds.center, bounds.size, 0f, _filter, _hits);
            for (int i = 0; i < count; i++)
            {
                if (TryBounce(_hits[i]))
                {
                    break;
                }
            }
        }

        private bool TryBounce(Collider2D other)
        {
            if (other == _collider || other.isTrigger)
            {
                return false;
            }

            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || player.Velocity.y > _maxUpwardSpeed)
            {
                return false;
            }

            var health = player.GetComponent<Health>();
            if (health != null && health.IsDead)
            {
                return false;
            }

            player.Bounce(_bounceHeight);
            _nextBounceTime = Time.time + _cooldown;
            GameSfx.Play(_bounceSound, transform.position);

            if (_renderer != null && _squashedSprite != null)
            {
                _renderer.sprite = _squashedSprite;
                _squashTimer = _squashTime;
            }

            return true;
        }
    }
}

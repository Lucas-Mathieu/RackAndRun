using System.Collections;
using RackAndRun.Combat;
using UnityEngine;

namespace RackAndRun.Enemies
{
    /// <summary>
    /// PLACEHOLDER : cible mobile très simple pour tester le tir.
    ///
    /// Fait des allers-retours horizontaux autour de sa position de départ, clignote quand
    /// il est touché, disparaît à la mort puis réapparaît après un délai (pratique pour tester).
    /// N'attaque pas et ne bloque pas le joueur (collider en trigger).
    ///
    /// Les vrais ennemis (infanterie, assaillants…) remplaceront ce script.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlaceholderEnemy : MonoBehaviour
    {
        [Header("Patrouille")]
        [Tooltip("Distance parcourue de chaque côté de la position de départ (unités). 0 = immobile.")]
        [SerializeField, Min(0f)] private float _patrolDistance = 2.5f;
        [Tooltip("Vitesse de patrouille (unités/s).")]
        [SerializeField, Min(0f)] private float _moveSpeed = 2f;

        [Header("Retour visuel")]
        [Tooltip("Rendu à faire clignoter quand l'ennemi est touché.")]
        [SerializeField] private SpriteRenderer _renderer;
        [Tooltip("Couleur affichée brièvement à chaque impact.")]
        [SerializeField] private Color _hitFlashColor = Color.white;
        [Tooltip("Durée du clignotement à l'impact (s).")]
        [SerializeField, Min(0f)] private float _hitFlashDuration = 0.08f;

        [Header("Mort")]
        [Tooltip("Délai avant réapparition à la position de départ (s). 0 = ne réapparaît pas (détruit).")]
        [SerializeField, Min(0f)] private float _respawnDelay = 2f;

        private Health _health;
        private Rigidbody2D _rigidbody;
        private Collider2D[] _colliders;
        private Vector2 _startPosition;
        private int _direction = 1;
        private Color _baseColor;
        private Coroutine _flashRoutine;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _rigidbody = GetComponent<Rigidbody2D>();
            _colliders = GetComponentsInChildren<Collider2D>();

            // Corps cinématique : déplacé par script, insensible à la gravité et aux poussées.
            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            _rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;

            _startPosition = _rigidbody.position;
            if (_renderer != null)
            {
                _baseColor = _renderer.color;
            }
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
        }

        private void FixedUpdate()
        {
            if (_health.IsDead || _patrolDistance <= 0f || _moveSpeed <= 0f)
            {
                return;
            }

            Vector2 position = _rigidbody.position;
            position.x += _direction * _moveSpeed * Time.fixedDeltaTime;

            // Demi-tour aux extrémités de la zone de patrouille.
            float offset = position.x - _startPosition.x;
            if (Mathf.Abs(offset) >= _patrolDistance)
            {
                position.x = _startPosition.x + Mathf.Sign(offset) * _patrolDistance;
                _direction = -_direction;
            }

            _rigidbody.MovePosition(position);

            if (_renderer != null)
            {
                _renderer.flipX = _direction < 0;
            }
        }

        private void OnDamaged(float amount)
        {
            if (_renderer == null || _hitFlashDuration <= 0f)
            {
                return;
            }

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }
            _flashRoutine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            _renderer.color = _hitFlashColor;
            yield return new WaitForSeconds(_hitFlashDuration);
            _renderer.color = _baseColor;
            _flashRoutine = null;
        }

        private void OnDied()
        {
            if (_respawnDelay <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            StartCoroutine(RespawnRoutine());
        }

        /// <summary>Cache l'ennemi, attend, puis le remet en place avec toute sa vie.</summary>
        private IEnumerator RespawnRoutine()
        {
            SetVisible(false);
            yield return new WaitForSeconds(_respawnDelay);

            _rigidbody.position = _startPosition;
            transform.position = _startPosition;
            _direction = 1;
            _health.ResetHealth();
            if (_renderer != null)
            {
                _renderer.color = _baseColor;
            }
            SetVisible(true);
        }

        private void SetVisible(bool visible)
        {
            if (_renderer != null)
            {
                _renderer.enabled = visible;
            }

            foreach (Collider2D col in _colliders)
            {
                col.enabled = visible;
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Zone de patrouille dans la vue Scene.
            Vector3 center = Application.isPlaying ? (Vector3)_startPosition : transform.position;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(center + Vector3.left * _patrolDistance, center + Vector3.right * _patrolDistance);
        }
    }
}

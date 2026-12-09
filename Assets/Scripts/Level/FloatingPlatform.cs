using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Plateforme portée par des bulles : monte et descend doucement autour de sa position de départ.
    /// Corps cinématique déplacé par MovePosition : le joueur posé dessus est porté par la physique.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class FloatingPlatform : MonoBehaviour
    {
        [Tooltip("Écart maximal au-dessus et au-dessous de la position de départ (m).")]
        [SerializeField, Min(0f)] private float _amplitude = 1.2f;
        [Tooltip("Durée d'un aller-retour complet (s).")]
        [SerializeField, Min(0.1f)] private float _period = 3.5f;
        [Tooltip("Position dans le cycle au lancement (0..1) : décale les plateformes voisines.")]
        [SerializeField, Range(0f, 1f)] private float _phase = 0f;

        private Rigidbody2D _rigidbody;
        private Vector2 _origin;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            _rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
            _origin = _rigidbody.position;
        }

        private void FixedUpdate()
        {
            float angle = (Time.time / _period + _phase) * Mathf.PI * 2f;
            _rigidbody.MovePosition(_origin + Vector2.up * (Mathf.Sin(angle) * _amplitude));
        }
    }
}

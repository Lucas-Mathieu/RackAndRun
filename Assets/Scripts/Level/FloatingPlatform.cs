using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Plateforme portée par des bulles : monte et descend doucement autour de sa position de départ.
    /// Corps cinématique déplacé par sa vitesse : le joueur posé dessus est porté par la physique, et la vitesse
    /// de la plateforme reste lisible (le joueur s'en sert pour savoir s'il est posé dessus pendant la montée).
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

        private void OnDrawGizmosSelected()
        {
            // course de la plateforme (en jeu, elle part de sa position actuelle dans la scène)
            Vector3 o = Application.isPlaying ? (Vector3)_origin : transform.position;
            Gizmos.color = new Color(0.6f, 1f, 0.8f, 0.8f);
            Gizmos.DrawWireCube(o + Vector3.up * _amplitude, new Vector3(3f, 0.75f, 0f));
            Gizmos.DrawWireCube(o - Vector3.up * _amplitude, new Vector3(3f, 0.75f, 0f));
            Gizmos.DrawLine(o + Vector3.up * _amplitude, o - Vector3.up * _amplitude);
        }

        private void FixedUpdate()
        {
            // Position visée à la fin du pas de physique qui commence.
            float time = Time.fixedTime + Time.fixedDeltaTime;
            float angle = (time / _period + _phase) * Mathf.PI * 2f;
            Vector2 target = _origin + Vector2.up * (Mathf.Sin(angle) * _amplitude);
            // Vitesse qui l'amène pile à sa position au prochain pas : MovePosition laisserait linearVelocity à zéro.
            _rigidbody.linearVelocity = (target - _rigidbody.position) / Time.fixedDeltaTime;
        }
    }
}

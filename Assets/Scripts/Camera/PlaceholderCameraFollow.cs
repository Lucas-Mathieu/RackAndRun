using UnityEngine;

namespace RackAndRun.CameraSystem
{
    /// <summary>
    /// PLACEHOLDER : caméra qui suit le joueur, pour pouvoir tester une map plus grande
    /// que l'écran. Remplaçable par la vraie caméra du jeu.
    ///
    /// Horizontal : zone morte centrée sur le joueur, la caméra ne bouge que quand il en sort
    /// (à gauche comme à droite, conformément à la référence gameplay).
    /// Vertical : suivi amorti avec un décalage, pour voir un peu plus au-dessus du joueur.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PlaceholderCameraFollow : MonoBehaviour
    {
        [Tooltip("Cible suivie (le joueur).")]
        [SerializeField] private Transform _target;

        [Header("Horizontal (zone morte)")]
        [Tooltip("Largeur de la zone morte horizontale (unités).")]
        [SerializeField, Min(0f)] private float _deadZoneWidth = 3f;
        [Tooltip("Décalage horizontal de la zone morte par rapport au centre de l'écran (unités).")]
        [SerializeField] private float _deadZoneOffsetX;

        [Header("Vertical")]
        [Tooltip("Décalage vertical de la caméra par rapport à la cible (unités).")]
        [SerializeField] private float _verticalOffset = 1.5f;
        [Tooltip("Temps d'amortissement du suivi vertical (s). 0 = suivi immédiat.")]
        [SerializeField, Min(0f)] private float _verticalSmoothTime = 0.15f;

        private float _verticalVelocity;

        private void LateUpdate()
        {
            if (_target == null)
            {
                return;
            }

            Vector3 position = transform.position;
            Vector3 target = _target.position;

            // Horizontal : on ne déplace la caméra que de ce qui dépasse de la zone morte.
            float zoneCenter = position.x + _deadZoneOffsetX;
            float halfWidth = _deadZoneWidth * 0.5f;
            float delta = target.x - zoneCenter;
            if (delta > halfWidth)
            {
                position.x += delta - halfWidth;
            }
            else if (delta < -halfWidth)
            {
                position.x += delta + halfWidth;
            }

            // Vertical : suivi amorti.
            float targetY = target.y + _verticalOffset;
            position.y = _verticalSmoothTime > 0f
                ? Mathf.SmoothDamp(position.y, targetY, ref _verticalVelocity, _verticalSmoothTime)
                : targetY;

            transform.position = position;
        }

        private void OnDrawGizmosSelected()
        {
            // Zone morte dans la vue Scene.
            Vector3 center = transform.position + new Vector3(_deadZoneOffsetX, 0f, 0f);
            center.z = 0f;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(center, new Vector3(_deadZoneWidth, 4f, 0f));
        }
    }
}

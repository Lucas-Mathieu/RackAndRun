using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Niveau sous l'eau : le joueur y est plus lent, prend son élan et s'arrête avec un peu d'inertie, saute plus
    /// lentement et coule au lieu de tomber (voir <see cref="MovementMedium"/>). Les hauteurs de saut, de rebond
    /// (méduses) et de geyser ne changent pas, et les sauts portent plus loin : tout passage du niveau reste faisable.
    /// À poser une fois dans la scène. Par défaut tout le niveau est immergé ; avec une surface, seul ce qui est
    /// en dessous l'est (en sortir en plein saut garde la hauteur prévue).
    /// </summary>
    public class UnderwaterZone : MonoBehaviour
    {
        [SerializeField] private MovementMedium _medium = new MovementMedium();
        [Tooltip("Limiter l'eau à ce qui est sous la surface. Sinon, tout le niveau est sous l'eau.")]
        [SerializeField] private bool _hasSurface;
        [Tooltip("Hauteur de la surface (m), comparée à la position du joueur.")]
        [SerializeField] private float _surfaceY = 100f;

        private PlayerController _player;
        private bool _applied;

        private void FixedUpdate()
        {
            if (_player == null)
            {
                _applied = false;
                GameObject go = GameObject.FindGameObjectWithTag("Player");
                if (go == null || !go.TryGetComponent(out _player))
                {
                    return;
                }
            }

            bool inside = !_hasSurface || _player.transform.position.y < _surfaceY;
            if (inside != _applied)
            {
                _player.SetMedium(inside ? _medium : null);
                _applied = inside;
            }
        }

        private void OnDisable()
        {
            if (_applied && _player != null && _player.Medium == _medium)
            {
                _player.SetMedium(null);
            }

            _applied = false;
        }

        private void OnValidate()
        {
            // Réglages modifiés en Play mode : appliqués tout de suite.
            if (Application.isPlaying && _applied && _player != null)
            {
                _player.SetMedium(_medium);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!_hasSurface)
            {
                return;
            }

            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
            Vector3 center = new Vector3(transform.position.x, _surfaceY, 0f);
            Gizmos.DrawLine(center + Vector3.left * 50f, center + Vector3.right * 50f);
        }
    }
}

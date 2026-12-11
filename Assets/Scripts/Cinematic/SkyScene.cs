using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Racine de la phase B (la chute dans le ciel). La caméra reste fixe : c'est le décor qui défile. On garde ici la
    /// vitesse de chute du joueur (la « vitesse du regard ») ; chaque élément du ciel en déduit son mouvement à
    /// l'écran : plus il tombe lentement que le joueur, plus il monte (nuages, parachutistes déjà sous voile), plus il
    /// tombe vite, plus il descend (soldat touché, arme perdue).
    /// </summary>
    public class SkyScene : MonoBehaviour
    {
        [Tooltip("Vitesse de chute du joueur au départ (m/s, en unités de la scène).")]
        [SerializeField, Min(0f)] private float _startSpeed = 6f;

        private float _speed;
        private float _from;
        private float _target;
        private float _blend;
        private float _blendDuration;

        /// <summary>Vitesse de chute actuelle du joueur.</summary>
        public float ViewerSpeed => _speed;

        private void Awake()
        {
            _speed = _target = _startSpeed;
        }

        /// <summary>Change la vitesse de chute du joueur, en douceur sur la durée donnée (0 = tout de suite).</summary>
        public void SetViewerSpeed(float speed, float duration)
        {
            _from = _speed;
            _target = speed;
            _blendDuration = duration;
            _blend = 0f;
            if (duration <= 0f)
            {
                _speed = speed;
            }
        }

        private void Update()
        {
            if (_blendDuration > 0f && _blend < 1f)
            {
                _blend = Mathf.Clamp01(_blend + Time.deltaTime / _blendDuration);
                _speed = Mathf.Lerp(_from, _target, 1f - (1f - _blend) * (1f - _blend));
            }
        }
    }
}

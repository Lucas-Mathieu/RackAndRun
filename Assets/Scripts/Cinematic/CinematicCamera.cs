using System.Collections;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Caméra de la cinématique : travelling d'un point à un autre, suivi d'un acteur, secousses (impact) et
    /// tremblement continu (avion touché). La position est calée sur la grille des pixels du décor.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CinematicCamera : MonoBehaviour
    {
        [Tooltip("Pixels par unité du décor : la caméra se cale sur cette grille.")]
        [SerializeField, Min(1f)] private float _pixelsPerUnit = 16f;
        [Tooltip("Garde le centre de la caméra entre ces abscisses (le décor ne doit pas finir à l'écran).")]
        [SerializeField] private bool _clampX;
        [SerializeField] private Vector2 _xLimits = new Vector2(0f, 20f);

        private Vector3 _base;
        private float _shake;
        private float _shakeDecay;
        private float _rumble;
        private Transform _follow;
        private Vector2 _followOffset;
        private float _followLerp;
        private bool _followY;

        private void Awake()
        {
            _base = transform.position;
        }

        /// <summary>Position de base, sans secousse.</summary>
        public Vector2 Position => _base;

        /// <summary>Place la caméra tout de suite.</summary>
        public void SetPosition(Vector2 position)
        {
            _follow = null;
            _base = new Vector3(position.x, position.y, _base.z);
        }

        /// <summary>Travelling lissé jusqu'à la position donnée.</summary>
        public IEnumerator PanTo(Vector2 position, float duration)
        {
            _follow = null;
            Vector3 from = _base;
            var to = new Vector3(position.x, position.y, _base.z);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                _base = Vector3.Lerp(from, to, k);
                yield return null;
            }

            _base = to;
        }

        /// <summary>
        /// Suit un objet (décalage en unités) ; lerp = vitesse de rattrapage, followY = suivre aussi la hauteur.
        /// Null arrête le suivi.
        /// </summary>
        public void Follow(Transform target, Vector2 offset, float lerp = 6f, bool followY = false)
        {
            _follow = target;
            _followY = followY;
            _followOffset = offset;
            _followLerp = lerp;
        }

        /// <summary>Secousse brève d'amplitude donnée (unités), qui s'éteint en duration secondes.</summary>
        public void Shake(float amplitude, float duration)
        {
            _shake = Mathf.Max(_shake, amplitude);
            _shakeDecay = amplitude / Mathf.Max(0.01f, duration);
        }

        /// <summary>Active ou coupe la limite horizontale (coupée pendant la chute, loin de la soute).</summary>
        public void SetClampX(bool on)
        {
            _clampX = on;
        }

        /// <summary>Tremblement continu (0 = aucun), par exemple l'avion en perdition.</summary>
        public void SetRumble(float amplitude)
        {
            _rumble = amplitude;
        }

        private void LateUpdate()
        {
            if (_follow != null)
            {
                float y = _followY ? _follow.position.y + _followOffset.y : _base.y;
                Vector3 goal = new Vector3(_follow.position.x + _followOffset.x, y, _base.z);
                _base = Vector3.Lerp(_base, goal, 1f - Mathf.Exp(-_followLerp * Time.deltaTime));
            }

            if (_clampX)
            {
                _base.x = Mathf.Clamp(_base.x, _xLimits.x, _xLimits.y);
            }

            float amplitude = _shake + _rumble;
            Vector3 offset = Vector3.zero;
            if (amplitude > 0f)
            {
                offset = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * amplitude;
            }

            _shake = Mathf.MoveTowards(_shake, 0f, _shakeDecay * Time.deltaTime);
            Vector3 p = _base + offset;
            p.x = Mathf.Round(p.x * _pixelsPerUnit) / _pixelsPerUnit;
            p.y = Mathf.Round(p.y * _pixelsPerUnit) / _pixelsPerUnit;
            transform.position = p;
        }
    }
}

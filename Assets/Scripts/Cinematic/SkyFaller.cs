using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Objet qui tombe dans le ciel de la phase B (avion, arme perdue, jungle au loin). Son mouvement à l'écran vient
    /// de l'écart entre sa vitesse de chute et celle du joueur (<see cref="SkyScene"/>), multiplié par la parallaxe
    /// (1 = au plan du joueur, plus petit = plus loin). Il peut aussi dériver à l'horizontale et tourner sur lui-même.
    /// </summary>
    public class SkyFaller : MonoBehaviour
    {
        [Tooltip("Vitesse de chute propre (m/s). 0 = immobile (le sol).")]
        [SerializeField] private float _fallSpeed = 6f;
        [Tooltip("Dérive horizontale à l'écran (m/s).")]
        [SerializeField] private float _drift;
        [Tooltip("1 = au plan du joueur ; plus petit = plus loin, défile moins vite.")]
        [SerializeField, Range(0f, 2f)] private float _parallax = 1f;
        [Tooltip("Rotation sur lui-même (degrés par seconde).")]
        [SerializeField] private float _spin;
        [Tooltip("Arrête l'objet à une hauteur donnée (position locale), par exemple la jungle qui ne monte pas plus haut.")]
        [SerializeField] private bool _stopAtHeight;
        [SerializeField] private float _stopHeight;

        private SkyScene _scene;

        public float FallSpeed
        {
            get => _fallSpeed;
            set => _fallSpeed = value;
        }

        public float Drift
        {
            get => _drift;
            set => _drift = value;
        }

        public float Spin
        {
            get => _spin;
            set => _spin = value;
        }

        private void Awake()
        {
            _scene = GetComponentInParent<SkyScene>();
        }

        private void Update()
        {
            float viewer = _scene != null ? _scene.ViewerSpeed : 0f;
            float dt = Time.deltaTime;
            Vector3 p = transform.localPosition;
            p.x += _drift * dt;
            p.y += (viewer - _fallSpeed) * _parallax * dt;
            if (_stopAtHeight && p.y > _stopHeight)
            {
                p.y = _stopHeight;
            }

            transform.localPosition = p;
            if (_spin != 0f)
            {
                transform.Rotate(0f, 0f, _spin * dt);
            }
        }
    }
}

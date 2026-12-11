using System.Collections;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Parachutiste de la phase B : un soldat de cinématique (<see cref="CinematicActor"/>) suspendu sous sa voile.
    /// La racine de cet objet est le centre de la voile : le soldat se balance dessous. Il peut être en chute libre
    /// (voile fermée, sac sur le dos), ouvrir sa voile, ou être touché par les tirs du sol : la voile se déchire, le
    /// soldat pend, inerte, et tombe beaucoup plus vite.
    /// Le mouvement à l'écran vient de l'écart avec la chute du joueur (<see cref="SkyScene"/>).
    /// </summary>
    public class Paratrooper : MonoBehaviour
    {
        [SerializeField] private CinematicActor _actor;
        [SerializeField] private SpriteRenderer _canopy;
        [SerializeField] private Sprite _tornCanopy;
        [Tooltip("Sac de parachute sur le dos pendant la chute libre (caché quand la voile s'ouvre).")]
        [SerializeField] private ParachutePack _pack;

        [Header("Chute (m/s)")]
        [SerializeField, Min(0f)] private float _freeFallSpeed = 6f;
        [SerializeField, Min(0f)] private float _canopySpeed = 1.8f;
        [SerializeField, Min(0f)] private float _hitFallSpeed = 9f;
        [Tooltip("Dérive horizontale à l'écran (m/s).")]
        [SerializeField] private float _drift;
        [SerializeField] private bool _startOpen = true;

        [Header("Balancement")]
        [SerializeField, Min(0f)] private float _swayAngle = 5f;
        [SerializeField, Min(0f)] private float _swayFrequency = 0.35f;
        [Tooltip("Basculement en chute libre (degrés).")]
        [SerializeField, Min(0f)] private float _tumbleAngle = 8f;

        [Header("Ouverture")]
        [SerializeField, Min(0.05f)] private float _openDuration = 0.3f;

        private SkyScene _scene;
        private float _fallSpeed;
        private float _speedTarget;
        private float _seed;
        private bool _open;
        private float _swayBoost = 1f;

        public bool IsHit { get; private set; }

        public bool IsOpen => _open;

        public CinematicActor Actor => _actor;

        /// <summary>Point visé par les tirs : le torse du soldat.</summary>
        public Vector3 Target => _actor != null && _actor.Torso != null ? _actor.Torso.position : transform.position;

        public float Drift
        {
            get => _drift;
            set => _drift = value;
        }

        private void Awake()
        {
            _scene = GetComponentInParent<SkyScene>();
            _seed = Random.value * 10f;
            _open = _startOpen;
            _fallSpeed = _speedTarget = _open ? _canopySpeed : _freeFallSpeed;
            if (_canopy != null)
            {
                _canopy.enabled = _open;
            }

            if (_pack != null)
            {
                _pack.gameObject.SetActive(!_open);
            }
        }

        private IEnumerator Start()
        {
            // Le sac se fixe sur le dos une fois les os du soldat en place.
            yield return null;
            if (_pack != null && !_open)
            {
                yield return _pack.AttachTo(_actor, true);
            }

            if (_actor != null)
            {
                _actor.SetPose(_open ? ActorPose.Hang : ActorPose.Fall, true);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _fallSpeed = Mathf.MoveTowards(_fallSpeed, _speedTarget, 12f * dt);
            float viewer = _scene != null ? _scene.ViewerSpeed : _fallSpeed;
            Vector3 p = transform.localPosition;
            p.x += _drift * dt;
            p.y += (viewer - _fallSpeed) * dt;
            transform.localPosition = p;

            float t = Time.time + _seed;
            float angle = _open
                ? Mathf.Sin(t * _swayFrequency * Mathf.PI * 2f) * _swayAngle * _swayBoost
                : Mathf.Sin(t * 1.7f) * _tumbleAngle;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>Ouvre la voile : elle se déploie, le sac disparaît et le soldat se suspend aux élévateurs.</summary>
        public IEnumerator Open()
        {
            if (_open)
            {
                yield break;
            }

            _open = true;
            _speedTarget = _canopySpeed;
            if (_pack != null)
            {
                _pack.gameObject.SetActive(false);
            }

            if (_actor != null)
            {
                _actor.SetPose(ActorPose.Hang);
                _actor.Jolt(1f);
            }

            if (_canopy == null)
            {
                yield break;
            }

            _canopy.enabled = true;
            Transform canopy = _canopy.transform;
            Vector3 scale = canopy.localScale;
            float time = 0f;
            while (time < _openDuration)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / _openDuration);
                // La voile se gonfle : d'abord en hauteur (corolle), puis en largeur, avec un léger dépassement.
                float overshoot = 1f + Mathf.Sin(k * Mathf.PI) * 0.12f;
                canopy.localScale = new Vector3(scale.x * Mathf.Lerp(0.15f, 1f, k * k) * overshoot, scale.y * Mathf.Lerp(0.4f, 1f, k), scale.z);
                yield return null;
            }

            canopy.localScale = scale;
        }

        /// <summary>Touché par les tirs du sol : voile déchirée, soldat inerte, chute rapide.</summary>
        public void Hit()
        {
            if (IsHit)
            {
                return;
            }

            IsHit = true;
            _speedTarget = _open ? _hitFallSpeed : _freeFallSpeed * 1.4f;
            _swayBoost = 2.2f;
            if (_canopy != null && _tornCanopy != null && _open)
            {
                _canopy.sprite = _tornCanopy;
            }

            if (_actor != null)
            {
                _actor.SetPose(ActorPose.Limp);
                _actor.Jolt(1f);
            }
        }
    }
}

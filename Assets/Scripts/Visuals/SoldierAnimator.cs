using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Anime le soldat en cubes par rotation de ses articulations : course quand il se déplace au sol,
    /// position accroupie (un genou en avant, buste penché) quand il s'accroupit. Purement visuel :
    /// lit l'état du <see cref="PlayerController"/> sans jamais le modifier.
    /// </summary>
    /// <remarks>
    /// Passe avant <see cref="PixelArtStyle"/> pour que le calage sur la grille de pixels se fasse sur la pose finale.
    /// </remarks>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(PlayerController))]
    public class SoldierAnimator : MonoBehaviour
    {
        // Longueurs des segments de jambe du modèle (SoldierModelBuilder), en unités du modèle.
        private const float ThighLength = 0.206f;
        private const float ShinLength = 0.229f;
        private const float TorsoLength = 0.95f;
        private const float ModelHeight = 1.8f;

        [Tooltip("Racine visuelle du soldat (celle que le contrôleur retourne et écrase).")]
        [SerializeField] private Transform _visual;

        [Header("Course")]
        [Tooltip("Distance parcourue pendant un cycle complet de foulée (deux pas).")]
        [SerializeField, Min(0.1f)] private float _strideLength = 1.4f;
        [Tooltip("Vitesse à laquelle la foulée atteint son amplitude maximale.")]
        [SerializeField, Min(0.1f)] private float _fullStrideSpeed = 7f;
        [SerializeField] private float _legSwing = 34f;
        [SerializeField] private float _kneeBend = 55f;
        [SerializeField] private float _armSwing = 30f;
        [SerializeField] private float _runLean = 7f;
        [Tooltip("Rebond du bassin à chaque pas.")]
        [SerializeField] private float _bounce = 0.04f;

        [Header("Accroupi")]
        [Tooltip("Descente du bassin en position accroupie, en unités du modèle.")]
        [SerializeField, Range(0f, 0.4f)] private float _crouchHipDrop = 0.28f;
        [SerializeField, Range(0f, 45f)] private float _crouchLean = 25f;

        [Tooltip("Vitesse de passage d'une pose à l'autre.")]
        [SerializeField, Min(1f)] private float _blendSpeed = 14f;

        private PlayerController _controller;
        private BoxCollider2D _collider;
        private Joint _hips, _torso, _head;
        private Joint _thighR, _thighL, _shinR, _shinL, _footR, _footL;
        private Joint _armR, _armL, _forearmR, _forearmL;
        private Vector3 _visualBaseScale;
        private float _phase;
        private float _run;
        private float _crouch;

        // Articulation et sa pose de repos, pour poser les angles par-dessus sans dériver.
        private class Joint
        {
            public Transform Transform;
            public Quaternion RestRotation;
            public Vector3 RestPosition;

            public void Pose(float angle, float lift = 0f)
            {
                if (Transform == null)
                {
                    return;
                }

                Transform.localRotation = RestRotation * Quaternion.Euler(0f, 0f, angle);
                Transform.localPosition = RestPosition + new Vector3(0f, lift, 0f);
            }
        }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _collider = GetComponent<BoxCollider2D>();
            if (_visual == null)
            {
                _visual = transform.Find("Visual");
            }

            _visualBaseScale = _visual != null ? _visual.localScale : Vector3.one;
            _hips = Find("Hips");
            _torso = Find("Torso");
            _head = Find("Head");
            _thighR = Find("Thigh_R");
            _thighL = Find("Thigh_L");
            _shinR = Find("Shin_R");
            _shinL = Find("Shin_L");
            _footR = Find("Foot_R");
            _footL = Find("Foot_L");
            _armR = Find("UpperArm_R");
            _armL = Find("UpperArm_L");
            _forearmR = Find("Forearm_R");
            _forearmL = Find("Forearm_L");
        }

        private void LateUpdate()
        {
            if (_visual == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float speed = Mathf.Abs(_controller.Velocity.x);
            bool running = _controller.IsGrounded && !_controller.IsCrouching && speed > 0.2f;
            float blend = 1f - Mathf.Exp(-_blendSpeed * dt);
            _run = Mathf.Lerp(_run, running ? Mathf.Clamp01(speed / _fullStrideSpeed) : 0f, blend);
            _crouch = Mathf.Lerp(_crouch, _controller.IsCrouching ? 1f : 0f, blend);

            if (running)
            {
                _phase = Mathf.Repeat(_phase + speed * dt / _strideLength * Mathf.PI * 2f, Mathf.PI * 2f);
            }

            float s = Mathf.Sin(_phase);
            float run = _run;
            float crouch = _crouch;

            // Jambe côté caméra (R) : genou levé en avant. Jambe opposée (L) : genou au sol.
            float thighR = run * _legSwing * s + crouch * 75f;
            float thighL = -run * _legSwing * s - crouch * 5f;
            float shinR = -run * _kneeBend * Mathf.Max(0f, -Mathf.Cos(_phase)) - crouch * 138f;
            float shinL = -run * _kneeBend * Mathf.Max(0f, Mathf.Cos(_phase)) - crouch * 95f;

            _thighR.Pose(thighR);
            _thighL.Pose(thighL);
            _shinR.Pose(shinR);
            _shinL.Pose(shinL);
            // Le pied reste à plat : il annule la rotation cumulée de la jambe.
            _footR.Pose(-(thighR + shinR) * (1f - run * 0.5f));
            _footL.Pose(-(thighL + shinL) * (1f - run * 0.5f));

            _armR.Pose(-run * _armSwing * s + crouch * 15f);
            _armL.Pose(run * _armSwing * s + crouch * 15f);
            _forearmR.Pose(run * 35f);
            _forearmL.Pose(run * 35f);

            _torso.Pose(-run * _runLean - crouch * _crouchLean);
            _head.Pose(crouch * _crouchLean * 0.4f + run * _runLean * 0.5f);
            _hips.Pose(0f, run * _bounce * Mathf.Abs(Mathf.Cos(_phase)) - crouch * _crouchHipDrop);

            ApplyCrouchHeight(crouch);
        }

        /// <summary>
        /// Le contrôleur écrase le visuel à la hauteur de la boîte de collision accroupie. La pose accroupie
        /// fait déjà une partie du chemin : on n'écrase plus que le reste, pour que le visuel garde la hauteur
        /// de la boîte (les tirs qui passent au-dessus doivent passer au-dessus du dessin aussi).
        /// </summary>
        private void ApplyCrouchHeight(float crouch)
        {
            Vector3 scale = _visual.localScale;
            float squash = Mathf.Abs(scale.y / _visualBaseScale.y);
            if (crouch <= 0.001f || squash >= 0.999f)
            {
                return;
            }

            float leanLoss = TorsoLength * (1f - Mathf.Cos(_crouchLean * crouch * Mathf.Deg2Rad));
            float posedHeight = ModelHeight - _crouchHipDrop * crouch - leanLoss;
            float newSquash = Mathf.Min(1f, squash * ModelHeight / posedHeight);

            // Le contrôleur descend le visuel de (1 - écrasement) × demi-hauteur debout de la boîte pour garder les
            // pieds au sol : on refait le même calcul avec notre écrasement. Boîte accroupie = debout × écrasement.
            float standingHeight = _collider.size.y / squash;
            Vector3 position = _visual.localPosition;
            position.y += standingHeight * (newSquash - squash) * 0.5f;
            scale.y = Mathf.Sign(scale.y) * Mathf.Abs(_visualBaseScale.y) * newSquash;
            _visual.localScale = scale;
            _visual.localPosition = position;
        }

        private Joint Find(string name)
        {
            Transform bone = FindDeep(_visual, name);
            return new Joint
            {
                Transform = bone,
                RestRotation = bone != null ? bone.localRotation : Quaternion.identity,
                RestPosition = bone != null ? bone.localPosition : Vector3.zero
            };
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}

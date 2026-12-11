using System.Collections;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>Poses d'un soldat de cinématique.</summary>
    public enum ActorPose
    {
        Stand,
        Sit,
        SitLookDown,   // assis, regarde ce qu'il tient dans les mains (la photo)
        PocketItem,    // debout, range quelque chose dans sa poche de poitrine
        Brace,         // debout, jambes fléchies, une main au câble du plafond
        Panic,         // debout, bras levés
        ReachUp,       // attrape quelque chose en hauteur
        Walk,
        Jump,
        Fall,
        Hang,          // suspendu sous la voile, mains aux élévateurs
        Limp,          // touché, inerte : tête basse, bras et jambes ballants
    }

    /// <summary>Réglages d'un saut par la porte de la soute (voir CinematicActor.ExitThroughDoor).</summary>
    [System.Serializable]
    public struct DoorExit
    {
        [Tooltip("Abscisse du milieu de l'ouverture.")]
        public float CenterX;
        [Tooltip("Hauteur du seuil (le plancher) : le soldat disparaît dessous.")]
        public float SillY;
        [Tooltip("Ordre de rendu pendant le saut : entre le ciel de la porte et le bas de la paroi.")]
        public int SortingOrder;
        [Min(0f)] public float HopHeight;
        [Min(0.05f)] public float HopDuration;
        [Tooltip("Taille finale dans l'ouverture (le soldat s'éloigne).")]
        [Range(0.3f, 1f)] public float DepthScale;
        [Min(1f)] public float Gravity;
        [Tooltip("Distance de chute sous le seuil avant de cacher le soldat.")]
        [Min(0.5f)] public float FallDistance;
        public bool HideAtEnd;

        public static DoorExit Default => new DoorExit
        {
            CenterX = 18.1f, SillY = 1.25f, SortingOrder = -48, HopHeight = 0.45f, HopDuration = 0.35f,
            DepthScale = 0.8f, Gravity = 22f, FallDistance = 3f, HideAtEnd = true,
        };
    }

    /// <summary>
    /// Soldat de cinématique : le même modèle en cubes que le joueur (os Hips, Torso, Head, bras et jambes), posé par
    /// code. On choisit une pose, l'acteur s'y rend en douceur ; il peut aussi marcher jusqu'à un point ou sauter.
    /// Les angles suivent les conventions de SoldierAnimator : positif = membre vers l'avant, tibia négatif = genou plié.
    /// </summary>
    public class CinematicActor : MonoBehaviour
    {
        [Tooltip("Racine visuelle (enfant Visual). Vide = recherche par nom.")]
        [SerializeField] private Transform _visual;
        [SerializeField] private ActorPose _startPose = ActorPose.Stand;
        [Tooltip("Regarde vers la gauche au départ.")]
        [SerializeField] private bool _faceLeft;

        [Header("Mouvement")]
        [SerializeField, Min(1f)] private float _blendSpeed = 9f;
        [SerializeField, Min(0.1f)] private float _walkSpeed = 3.2f;
        [SerializeField, Min(0.1f)] private float _strideLength = 1.4f;
        [Tooltip("Petit mouvement de respiration au repos (degrés).")]
        [SerializeField, Min(0f)] private float _idleSway = 1.5f;

        private struct Angles
        {
            public float HipsLift, Torso, Head, ThighR, ThighL, ShinR, ShinL, ArmR, ArmL, ForeR, ForeL;

            public static Angles Lerp(Angles a, Angles b, float t)
            {
                return new Angles
                {
                    HipsLift = Mathf.Lerp(a.HipsLift, b.HipsLift, t),
                    Torso = Mathf.Lerp(a.Torso, b.Torso, t),
                    Head = Mathf.Lerp(a.Head, b.Head, t),
                    ThighR = Mathf.Lerp(a.ThighR, b.ThighR, t),
                    ThighL = Mathf.Lerp(a.ThighL, b.ThighL, t),
                    ShinR = Mathf.Lerp(a.ShinR, b.ShinR, t),
                    ShinL = Mathf.Lerp(a.ShinL, b.ShinL, t),
                    ArmR = Mathf.Lerp(a.ArmR, b.ArmR, t),
                    ArmL = Mathf.Lerp(a.ArmL, b.ArmL, t),
                    ForeR = Mathf.Lerp(a.ForeR, b.ForeR, t),
                    ForeL = Mathf.Lerp(a.ForeL, b.ForeL, t),
                };
            }
        }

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

        private Joint _hips, _torso, _head, _thighR, _thighL, _shinR, _shinL, _footR, _footL, _armR, _armL, _foreR, _foreL;
        private Angles _current;
        private float _sitDrop;
        private float _phase;
        private float _jolt;
        private float _seed;
        private bool _moving;

        public ActorPose Pose { get; private set; }

        /// <summary>Os du torse (là où l'on fixe le sac de parachute).</summary>
        public Transform Torso => _torso != null ? _torso.Transform : null;

        private void Awake()
        {
            if (_visual == null)
            {
                _visual = transform.Find("Visual");
            }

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
            _foreR = Find("Forearm_R");
            _foreL = Find("Forearm_L");

            // Assis, cuisse à l'horizontale : la hanche descend de la longueur de la cuisse pour que le pied touche le sol.
            if (_thighR.Transform != null && _shinR.Transform != null)
            {
                _sitDrop = _thighR.Transform.position.y - _shinR.Transform.position.y;
            }

            _seed = Random.value * 10f;
            Face(_faceLeft);
            SetPose(_startPose, true);
        }

        /// <summary>Change de pose ; instant = sans transition.</summary>
        public void SetPose(ActorPose pose, bool instant = false)
        {
            Pose = pose;
            if (instant)
            {
                _current = Target(pose);
                Apply(_current);
            }
        }

        /// <summary>Tourne l'acteur vers la gauche ou la droite.</summary>
        public void Face(bool left)
        {
            if (_visual == null)
            {
                return;
            }

            Vector3 scale = _visual.localScale;
            scale.x = Mathf.Abs(scale.x) * (left ? -1f : 1f);
            _visual.localScale = scale;
        }

        /// <summary>Secousse : le haut du corps est bousculé puis se remet (impact, turbulences).</summary>
        public void Jolt(float strength)
        {
            _jolt = Mathf.Max(_jolt, strength);
        }

        /// <summary>Marche jusqu'à l'abscisse donnée, puis reprend la pose finale.</summary>
        public IEnumerator WalkTo(float x, ActorPose endPose = ActorPose.Stand, float speedMultiplier = 1f)
        {
            _moving = true;
            Face(x < transform.position.x);
            SetPose(ActorPose.Walk);
            float speed = _walkSpeed * speedMultiplier;
            while (Mathf.Abs(transform.position.x - x) > 0.02f)
            {
                Vector3 p = transform.position;
                p.x = Mathf.MoveTowards(p.x, x, speed * Time.deltaTime);
                transform.position = p;
                _phase = Mathf.Repeat(_phase + speed * Time.deltaTime / _strideLength * Mathf.PI * 2f, Mathf.PI * 2f);
                yield return null;
            }

            _moving = false;
            SetPose(endPose);
        }

        /// <summary>Saut balistique (vitesse de départ, gravité), pendant la durée donnée. L'acteur se cache à la fin si demandé.</summary>
        public IEnumerator JumpOut(Vector2 velocity, float gravity, float duration, bool hideAtEnd)
        {
            _moving = true;
            SetPose(ActorPose.Jump);
            float t = 0f;
            while (t < duration)
            {
                float dt = Time.deltaTime;
                t += dt;
                velocity.y -= gravity * dt;
                transform.position += (Vector3)(velocity * dt);
                if (velocity.y < 0f && Pose == ActorPose.Jump)
                {
                    SetPose(ActorPose.Fall);
                }

                yield return null;
            }

            _moving = false;
            if (hideAtEnd)
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>Change l'ordre de rendu de tout l'acteur (pièces, contours et ce qu'il porte).</summary>
        public void SetSortingOrder(int order)
        {
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                renderer.sortingOrder = order;
            }
        }

        /// <summary>
        /// Saute par la porte du fond de la soute : petit bond vers l'ouverture en s'éloignant (l'acteur rapetisse),
        /// puis chute dans le vide, caché sous le seuil. L'ordre de rendu passe entre le ciel de la porte et le seuil.
        /// </summary>
        public IEnumerator ExitThroughDoor(DoorExit exit)
        {
            _moving = true;
            SetPose(ActorPose.Jump);
            SetSortingOrder(exit.SortingOrder);
            Vector3 start = transform.position;
            Vector3 startScale = transform.localScale;
            float t = 0f;
            while (t < exit.HopDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / exit.HopDuration);
                Vector3 p = start;
                p.x = Mathf.Lerp(start.x, exit.CenterX, Mathf.SmoothStep(0f, 1f, k));
                p.y = start.y + Mathf.Sin(k * Mathf.PI) * exit.HopHeight;
                transform.position = p;
                transform.localScale = startScale * Mathf.Lerp(1f, exit.DepthScale, k);
                yield return null;
            }

            // Chute : on garde l'abscisse au centre de la porte pour rester dans l'ouverture.
            SetPose(ActorPose.Fall);
            float velocity = 0f;
            while (transform.position.y > exit.SillY - exit.FallDistance)
            {
                velocity -= exit.Gravity * Time.deltaTime;
                transform.position += new Vector3(0f, velocity * Time.deltaTime, 0f);
                yield return null;
            }

            _moving = false;
            if (exit.HideAtEnd)
            {
                gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            Angles target = Target(Pose);
            float blend = 1f - Mathf.Exp(-_blendSpeed * Time.deltaTime);
            _current = Angles.Lerp(_current, target, blend);

            Angles shown = _current;
            // Respiration au repos, et bousculade après une secousse.
            float t = Time.time + _seed;
            if (!_moving)
            {
                shown.Torso += Mathf.Sin(t * 1.6f) * _idleSway;
                shown.Head += Mathf.Sin(t * 1.1f + 1f) * _idleSway;
            }

            if (_jolt > 0.001f)
            {
                shown.Torso += Mathf.Sin(t * 37f) * 12f * _jolt;
                shown.Head += Mathf.Sin(t * 29f + 2f) * 14f * _jolt;
                shown.ArmR += Mathf.Sin(t * 23f) * 20f * _jolt;
                shown.ArmL += Mathf.Sin(t * 19f + 1f) * 20f * _jolt;
                _jolt = Mathf.MoveTowards(_jolt, 0f, Time.deltaTime * 1.5f);
            }

            Apply(shown);
        }

        private Angles Target(ActorPose pose)
        {
            float s = Mathf.Sin(_phase);
            switch (pose)
            {
                case ActorPose.Sit:
                    return new Angles { HipsLift = -_sitDrop, Torso = -4f, ThighR = 90f, ThighL = 88f, ShinR = -92f, ShinL = -90f, ArmR = 30f, ArmL = 24f, ForeR = 35f, ForeL = 30f };
                case ActorPose.SitLookDown:
                    return new Angles { HipsLift = -_sitDrop, Torso = -14f, Head = -22f, ThighR = 90f, ThighL = 88f, ShinR = -92f, ShinL = -90f, ArmR = 62f, ArmL = 55f, ForeR = 70f, ForeL = 72f };
                case ActorPose.PocketItem:
                    return new Angles { Torso = -6f, Head = -12f, ArmR = 40f, ForeR = 120f, ArmL = 8f, ForeL = 10f };
                case ActorPose.Brace:
                    return new Angles { HipsLift = -0.08f, Torso = -12f, Head = 6f, ThighR = 32f, ThighL = -6f, ShinR = -50f, ShinL = -30f, ArmR = 165f, ForeR = 10f, ArmL = 40f, ForeL = 50f };
                case ActorPose.Panic:
                    return new Angles { Torso = 4f, Head = 10f, ThighR = 8f, ThighL = -8f, ShinR = -10f, ShinL = -10f, ArmR = 150f, ArmL = 140f, ForeR = 25f, ForeL = 30f };
                case ActorPose.ReachUp:
                    return new Angles { Torso = 6f, Head = 18f, ArmR = 170f, ForeR = 5f, ArmL = 150f, ForeL = 10f };
                case ActorPose.Walk:
                    return new Angles
                    {
                        HipsLift = 0.03f * Mathf.Abs(Mathf.Cos(_phase)),
                        Torso = -7f, Head = 3f,
                        ThighR = 34f * s, ThighL = -34f * s,
                        ShinR = -55f * Mathf.Max(0f, -Mathf.Cos(_phase)), ShinL = -55f * Mathf.Max(0f, Mathf.Cos(_phase)),
                        ArmR = -30f * s, ArmL = 30f * s, ForeR = 35f, ForeL = 35f,
                    };
                case ActorPose.Jump:
                    return new Angles { Torso = -10f, Head = 8f, ThighR = 42f, ThighL = -20f, ShinR = -65f, ShinL = -45f, ArmR = 120f, ArmL = 100f, ForeR = 20f, ForeL = 20f };
                case ActorPose.Hang:
                    return new Angles { Torso = -3f, Head = 6f, ThighR = 12f, ThighL = -4f, ShinR = -18f, ShinL = -10f, ArmR = 165f, ArmL = 160f, ForeR = 12f, ForeL = 18f };
                case ActorPose.Limp:
                    return new Angles { Torso = 14f, Head = -38f, ThighR = 18f, ThighL = -12f, ShinR = -35f, ShinL = -20f, ArmR = 25f, ArmL = -18f, ForeR = 20f, ForeL = 10f };
                case ActorPose.Fall:
                    return new Angles { Torso = 8f, Head = 12f, ThighR = -10f, ThighL = 20f, ShinR = -40f, ShinL = -30f, ArmR = 150f, ArmL = 130f, ForeR = 30f, ForeL = 40f };
                default:
                    return new Angles();
            }
        }

        private void Apply(Angles a)
        {
            _hips.Pose(0f, a.HipsLift);
            _torso.Pose(a.Torso);
            _head.Pose(a.Head);
            _thighR.Pose(a.ThighR);
            _thighL.Pose(a.ThighL);
            _shinR.Pose(a.ShinR);
            _shinL.Pose(a.ShinL);
            // Le pied reste à plat : il annule la rotation cumulée de la jambe.
            _footR.Pose(-(a.ThighR + a.ShinR));
            _footL.Pose(-(a.ThighL + a.ShinL));
            _armR.Pose(a.ArmR);
            _armL.Pose(a.ArmL);
            _foreR.Pose(a.ForeR);
            _foreL.Pose(a.ForeL);
        }

        private Joint Find(string name)
        {
            Transform bone = FindDeep(_visual, name);
            return new Joint
            {
                Transform = bone,
                RestRotation = bone != null ? bone.localRotation : Quaternion.identity,
                RestPosition = bone != null ? bone.localPosition : Vector3.zero,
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

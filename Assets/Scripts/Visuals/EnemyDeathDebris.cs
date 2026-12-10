using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Corps d'un ennemi mort, d'un seul bloc : le soldat bascule en arrière, le cafard se retourne sur le dos
    /// en agitant les pattes, le frelon tombe en vrille. Il reste au sol, clignote, puis disparaît.
    /// Purement visuel : ni collider, ni Rigidbody, aucun effet sur le jeu.
    /// </summary>
    /// <remarks>
    /// Objet séparé, car l'ennemi est détruit dès sa mort. Passe avant <see cref="PixelArtStyle"/>,
    /// qui cale le corps sur la grille de pixels et lui garde un contour. Rotations autour de z seulement,
    /// pour que ces contours restent à plat face à la caméra.
    /// </remarks>
    [DefaultExecutionOrder(-50)]
    public class EnemyDeathDebris : MonoBehaviour
    {
        private const float Bounce = 0.2f;
        private const float GroundFriction = 6f;
        // En dessous de cette vitesse de rebond, le corps reste posé au lieu de trembler sur le sol.
        private const float SettleSpeed = 1f;
        private const float FloorSearchDistance = 30f;
        private const float FallAngle = 88f;
        private const float FlyingSpin = 540f;
        private const float LegWiggleAngle = 25f;
        private const float LegWiggleRate = 14f;

        private enum Kind { Soldier, Cafard, Flying }

        private Kind _kind;
        private MeshRenderer[] _renderers;
        private Transform[] _legs;
        private Quaternion[] _legRestRotations;
        private float _facing;
        private float _floor;
        private float _gravity;
        private float _fallTime;
        private float _blinkTime;
        private float _startTime;
        private float _endTime;
        private Vector2 _position;
        private Vector2 _velocity;
        private float _angle;
        private bool _landed;

        /// <summary>
        /// Crée le corps à partir des cubes visibles sous <paramref name="model"/>, dans leur pose et à leur place actuelles.
        /// </summary>
        public static void Spawn(Transform enemy, Transform model, Vector2 velocity, float duration, float fallTime,
            float gravity, float blinkTime)
        {
            MeshRenderer[] parts = model.GetComponentsInChildren<MeshRenderer>(false);
            Kind kind = FindDeep(model, "Wing_R") != null ? Kind.Flying
                : FindDeep(model, "Leg0_R") != null ? Kind.Cafard : Kind.Soldier;

            // Sol sous l'ennemi (le frelon meurt en l'air) ; sans sol, le corps tombe hors de l'écran.
            RaycastHit2D ground = Physics2D.Raycast((Vector2)enemy.position + Vector2.up * 0.1f, Vector2.down,
                FloorSearchDistance, LayerMask.GetMask("Ground"));
            float floor = ground.collider != null ? ground.point.y : float.NegativeInfinity;

            var root = new GameObject(enemy.name + "_Corpse");
            var renderers = new MeshRenderer[parts.Length];
            var legs = new Transform[parts.Length];
            int count = 0, legCount = 0;
            Vector3 center = Vector3.zero;
            foreach (MeshRenderer part in parts)
            {
                if (IsCopyable(part))
                {
                    center += part.transform.position;
                    count++;
                }
            }

            if (count == 0)
            {
                Destroy(root);
                return;
            }

            // Pivot aux pieds pour un soldat qui bascule, au centre pour un corps qui tourne sur lui-même.
            center /= count;
            root.transform.position = kind == Kind.Soldier ? enemy.position : new Vector3(center.x, center.y, enemy.position.z);

            count = 0;
            foreach (MeshRenderer part in parts)
            {
                if (!IsCopyable(part))
                {
                    continue;
                }

                var piece = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer));
                piece.transform.SetParent(root.transform, false);
                piece.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
                piece.transform.localScale = part.transform.lossyScale;
                piece.GetComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;

                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = part.sharedMaterials;
                renderer.shadowCastingMode = part.shadowCastingMode;
                renderer.receiveShadows = part.receiveShadows;
                renderer.sortingLayerID = part.sortingLayerID;
                renderer.sortingOrder = part.sortingOrder;
                renderers[count++] = renderer;

                // Pattes du cafard : les cubes de ses os « Leg… », qui gigotent une fois sur le dos.
                if (kind == Kind.Cafard && part.transform.parent != null && part.transform.parent.name.StartsWith("Leg"))
                {
                    legs[legCount++] = piece.transform;
                }
            }

            System.Array.Resize(ref renderers, count);
            System.Array.Resize(ref legs, legCount);
            var corpse = root.AddComponent<EnemyDeathDebris>();
            corpse.Init(kind, renderers, legs, Mathf.Sign(model.right.x), floor, velocity, gravity, fallTime, blinkTime, duration);
            root.AddComponent<PixelArtStyle>();
            Destroy(root, duration);
        }

        private static bool IsCopyable(MeshRenderer part)
        {
            // Les contours générés par PixelArtStyle ne sont pas copiés : le PixelArtStyle du corps refait les siens.
            var filter = part.GetComponent<MeshFilter>();
            return part.enabled && (part.gameObject.hideFlags & HideFlags.DontSave) == 0
                   && filter != null && filter.sharedMesh != null;
        }

        private void Init(Kind kind, MeshRenderer[] renderers, Transform[] legs, float facing, float floor, Vector2 velocity,
            float gravity, float fallTime, float blinkTime, float duration)
        {
            _kind = kind;
            _renderers = renderers;
            _legs = legs;
            _legRestRotations = new Quaternion[legs.Length];
            for (int i = 0; i < legs.Length; i++)
            {
                _legRestRotations[i] = legs[i].localRotation;
            }

            _facing = facing == 0f ? 1f : facing;
            _floor = floor;
            _gravity = gravity;
            _fallTime = Mathf.Max(0.05f, fallTime);
            _blinkTime = blinkTime;
            _startTime = Time.time;
            _endTime = Time.time + duration;
            _position = transform.position;
            // Le soldat bascule sur place ; les autres gardent un peu d'élan, et le cafard fait un petit saut en se retournant.
            _velocity = kind == Kind.Soldier ? Vector2.zero : velocity + (kind == Kind.Cafard ? Vector2.up * 3f : Vector2.zero);
        }

        private void LateUpdate()
        {
            if (_renderers == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float t = Mathf.Clamp01((Time.time - _startTime) / _fallTime);

            switch (_kind)
            {
                case Kind.Soldier:
                    // Bascule en arrière, de plus en plus vite comme une chute.
                    _angle = FallAngle * _facing * t * t;
                    // Tué en l'air (petit bond, plateforme qui bouge) : il retombe au sol au lieu de rester suspendu.
                    if (_position.y > _floor)
                    {
                        Step(ref _position, ref _velocity, _gravity, _floor, 0f, GroundFriction, dt);
                    }
                    break;
                case Kind.Cafard:
                    _angle = 180f * _facing * Mathf.SmoothStep(0f, 1f, t);
                    _landed |= Step(ref _position, ref _velocity, _gravity, _floor, Bounce, GroundFriction, dt);
                    break;
                default:
                    _landed |= Step(ref _position, ref _velocity, _gravity, _floor, Bounce, GroundFriction, dt);
                    if (!_landed)
                    {
                        _angle += FlyingSpin * _facing * dt;
                    }
                    break;
            }

            transform.SetPositionAndRotation(new Vector3(_position.x, _position.y, transform.position.z),
                Quaternion.Euler(0f, 0f, _angle));
            RestOnFloor();
            WiggleLegs();

            bool hidden = _blinkTime > 0f && _endTime - Time.time < _blinkTime && Mathf.Repeat(Time.time * 15f, 1f) < 0.5f;
            foreach (MeshRenderer renderer in _renderers)
            {
                renderer.enabled = !hidden;
            }
        }

        // Une fois couché, le corps repose sur sa face la plus basse : on le remonte s'il s'enfonce dans le sol.
        private void RestOnFloor()
        {
            if (float.IsNegativeInfinity(_floor))
            {
                return;
            }

            float lowest = float.PositiveInfinity;
            foreach (MeshRenderer renderer in _renderers)
            {
                lowest = Mathf.Min(lowest, renderer.bounds.min.y);
            }

            if (lowest < _floor)
            {
                float lift = _floor - lowest;
                transform.position += Vector3.up * lift;
                _position.y += lift;
            }
        }

        private void WiggleLegs()
        {
            for (int i = 0; i < _legs.Length; i++)
            {
                float wiggle = Mathf.Sin(Time.time * LegWiggleRate + i * 1.7f) * LegWiggleAngle;
                _legs[i].localRotation = _legRestRotations[i] * Quaternion.Euler(0f, 0f, wiggle);
            }
        }

        /// <summary>
        /// Avance d'un pas : gravité, puis sol en <paramref name="floorY"/> avec petit rebond et frottement.
        /// Renvoie vrai si le corps touche le sol.
        /// </summary>
        public static bool Step(ref Vector2 position, ref Vector2 velocity, float gravity, float floorY, float bounce,
            float friction, float dt)
        {
            velocity.y -= gravity * dt;
            position += velocity * dt;
            if (position.y > floorY)
            {
                return false;
            }

            position.y = floorY;
            velocity.y = velocity.y < 0f ? -velocity.y * bounce : velocity.y;
            if (velocity.y < SettleSpeed)
            {
                velocity.y = 0f;
            }

            velocity.x *= Mathf.Max(0f, 1f - friction * dt);
            return true;
        }

        private static Transform FindDeep(Transform root, string name)
        {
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

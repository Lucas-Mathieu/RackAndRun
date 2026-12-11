using System;
using System.Collections;
using RackAndRun.Weapon;
using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Le soldat de la cinématique de fin : la même figurine en cubes que dans le jeu, animée ici sans contrôleur.
    /// Le metteur en scène le place et l'oriente ; ce script pose le corps (marche lente ou course selon la vitesse,
    /// regard en arrière, émerveillement, élan, plongeon, allongé dans l'or) et gère l'arme choisie au menu, tenue
    /// basse puis lâchée. Les poses se mélangent et glissent en douceur vers les valeurs demandées.
    /// </summary>
    public sealed class EndingHero : MonoBehaviour
    {
        /// <summary>Hauteur du bassin au-dessus des pieds, debout : pivot du corps quand il plonge ou s'allonge.</summary>
        public const float HipsHeight = 0.686f;

        [Header("Marche")]
        [Tooltip("Longueur d'un cycle de pas en marchant (m).")]
        [SerializeField, Min(0.2f)] private float _walkStride = 1.15f;
        [Tooltip("Longueur d'un cycle de pas en courant (m).")]
        [SerializeField, Min(0.2f)] private float _runStride = 2.1f;
        [Tooltip("Vitesse à partir de laquelle il court (m/s).")]
        [SerializeField, Min(0.5f)] private float _runSpeed = 2.4f;
        [SerializeField, Min(1f)] private float _blendSpeed = 4f;

        [Header("Ombre")]
        [Tooltip("Tache d'ombre posée à plat sous le bassin (le décor n'a pas d'ombres portées).")]
        [SerializeField] private Transform _blobShadow;
        [Tooltip("Hauteur du sol hors des tas d'or.")]
        [SerializeField] private float _groundY;
        [SerializeField, Min(0.1f)] private float _shadowSize = 0.9f;

        [Header("Pose visée (réglée par la cinématique)")]
        [Tooltip("Vitesse d'avancée (m/s) : donne le rythme des pas.")]
        public float Speed;
        [Tooltip("Regard tourné sur le côté (°) : positif = vers sa droite, 120 = par-dessus l'épaule.")]
        public float LookYaw;
        [Tooltip("Tête levée (+) ou baissée (−), en degrés.")]
        public float LookPitch;
        [Range(0f, 1f)] public float Amaze;
        [Range(0f, 1f)] public float Crouch;
        [Range(0f, 1f)] public float Dive;
        [Range(0f, 1f)] public float Lie;
        [Tooltip("Épaules affaissées, tête basse : la fatigue des premiers plans.")]
        [Range(0f, 1f)] public float Slump;
        [Tooltip("Épaules secouées par l'émotion.")]
        [Range(0f, 1f)] public float Sob;

        /// <summary>Un pied touche le sol (pour le bruit de pas).</summary>
        public event Action Footstep;

        /// <summary>L'arme lâchée touche le sol (vitesse d'impact en m/s).</summary>
        public event Action<float> WeaponLanded;

        private Joint _hips, _torso, _head, _thighR, _thighL, _shinR, _shinL, _footR, _footL;
        private Joint _armR, _armL, _forearmR, _forearmL;
        private Transform _weapon;
        private bool _holdingWeapon;
        private float _phase;
        private float _speed, _lookYaw, _lookPitch, _amaze, _crouch, _dive, _lie, _slump, _sob;

        private class Joint
        {
            public Transform Transform;
            public Quaternion RestRotation;
            public Vector3 RestPosition;

            public void Pose(Vector3 euler, float lift = 0f)
            {
                if (Transform == null)
                {
                    return;
                }

                Transform.localRotation = RestRotation * Quaternion.Euler(euler);
                Transform.localPosition = RestPosition + new Vector3(0f, lift, 0f);
            }
        }

        /// <summary>Orientation de la racine pour que le soldat (modelé face à +X) regarde dans cette direction.</summary>
        public static Quaternion Facing(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
            {
                direction = Vector3.forward;
            }

            return Quaternion.LookRotation(direction.normalized) * Quaternion.Euler(0f, -90f, 0f);
        }

        /// <summary>Direction vers laquelle regarde le soldat.</summary>
        public Vector3 Forward => transform.right;

        /// <summary>Position de la tête dans le monde (pour la mise au point de la caméra).</summary>
        public Vector3 HeadPosition => _head.Transform != null
            ? _head.Transform.TransformPoint(new Vector3(0.05f, 0.18f, 0f))
            : transform.position + Vector3.up * 1.55f;

        /// <summary>Position du bassin dans le monde.</summary>
        public Vector3 HipsPosition => _hips.Transform != null ? _hips.Transform.position : transform.position + Vector3.up * 0.7f;

        private void Awake()
        {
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
            _weapon = FindDeep(transform, "WeaponPivot");
            ApplyWeaponChoice();
        }

        /// <summary>Passe immédiatement à la pose visée (début d'un plan, sans transition).</summary>
        public void Snap()
        {
            _speed = Speed;
            _lookYaw = LookYaw;
            _lookPitch = LookPitch;
            _amaze = Amaze;
            _crouch = Crouch;
            _dive = Dive;
            _lie = Lie;
            _slump = Slump;
            _sob = Sob;
        }

        /// <summary>Remet toutes les poses à zéro (debout, immobile).</summary>
        public void ResetPose()
        {
            Speed = LookYaw = LookPitch = Amaze = Crouch = Dive = Lie = Slump = Sob = 0f;
            Snap();
        }

        // L'arme tenue est celle de la difficulté choisie au menu (M16 si la partie a été lancée depuis l'éditeur).
        private void ApplyWeaponChoice()
        {
            if (_weapon == null)
            {
                return;
            }

            string chosen = WeaponSelection.WeaponPrefab ?? string.Empty;
            string gun = chosen.StartsWith("Glock") ? "Gun_G17" : chosen.StartsWith("M590") ? "Gun_M590" : "Gun_M16";
            foreach (Transform child in _weapon)
            {
                child.gameObject.SetActive(child.name == gun);
            }

            _holdingWeapon = true;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-_blendSpeed * dt);
            _speed = Mathf.Lerp(_speed, Speed, 1f - Mathf.Exp(-_blendSpeed * 2f * dt));
            _lookYaw = Mathf.Lerp(_lookYaw, LookYaw, k);
            _lookPitch = Mathf.Lerp(_lookPitch, LookPitch, k);
            _amaze = Mathf.Lerp(_amaze, Amaze, k);
            _crouch = Mathf.Lerp(_crouch, Crouch, 1f - Mathf.Exp(-_blendSpeed * 2f * dt));
            _dive = Mathf.Lerp(_dive, Dive, 1f - Mathf.Exp(-_blendSpeed * 2.5f * dt));
            _lie = Mathf.Lerp(_lie, Lie, k);
            _slump = Mathf.Lerp(_slump, Slump, k);
            _sob = Mathf.Lerp(_sob, Sob, k);

            float speed = Mathf.Max(0f, _speed);
            float walk = Mathf.Clamp01(speed / 0.25f) * (1f - _dive) * (1f - _lie);
            float run = Mathf.Clamp01((speed - 1.2f) / (_runSpeed - 1.2f));
            float stride = Mathf.Lerp(_walkStride, _runStride, run);

            float previous = _phase;
            if (walk > 0.01f)
            {
                _phase = Mathf.Repeat(_phase + speed * dt / stride * Mathf.PI * 2f, Mathf.PI * 2f);
                // Un pas à chaque demi-cycle.
                if ((previous < Mathf.PI && _phase >= Mathf.PI) || _phase < previous)
                {
                    Footstep?.Invoke();
                }
            }

            float s = Mathf.Sin(_phase);
            float c = Mathf.Cos(_phase);
            float t = Time.time;
            float legSwing = Mathf.Lerp(22f, 42f, run);
            float kneeBend = Mathf.Lerp(30f, 75f, run);
            float armSwing = Mathf.Lerp(12f, 45f, run);
            float breath = Mathf.Sin(t * 1.7f) * (1f - walk) * (1f - _dive);
            float sob = _sob * (Mathf.Sin(t * 13f) + 0.6f * Mathf.Sin(t * 21f));

            // Jambes : cycle de marche, élan accroupi, jambes tendues en plongeon, écartées une fois allongé.
            float thighR = walk * legSwing * s + _crouch * 50f - _dive * 8f + _lie * 6f;
            float thighL = -walk * legSwing * s + _crouch * 38f - _dive * 2f + _lie * 10f;
            float shinR = -walk * kneeBend * Mathf.Max(0f, -c) - _crouch * 85f - _lie * 12f;
            float shinL = -walk * kneeBend * Mathf.Max(0f, c) - _crouch * 70f - _lie * 20f;
            float footFlat = 1f - run * 0.5f;
            _thighR.Pose(new Vector3(_lie * 12f, 0f, thighR));
            _thighL.Pose(new Vector3(-_lie * 12f, 0f, thighL));
            _shinR.Pose(new Vector3(0f, 0f, shinR));
            _shinL.Pose(new Vector3(0f, 0f, shinL));
            _footR.Pose(new Vector3(0f, 0f, -(thighR + shinR) * footFlat * (1f - _dive) * (1f - _lie) - _dive * 30f));
            _footL.Pose(new Vector3(0f, 0f, -(thighL + shinL) * footFlat * (1f - _dive) * (1f - _lie) - _dive * 30f));

            // Bras : balancement (le droit tient l'arme basse), bras ballants d'émerveillement, élan vers l'arrière,
            // tendus vers l'avant en plongeon, écartés dans l'or.
            float armRZ, forearmRZ;
            if (_holdingWeapon)
            {
                armRZ = 10f - walk * armSwing * 0.3f * s;
                forearmRZ = 32f;
            }
            else
            {
                armRZ = -walk * armSwing * s;
                forearmRZ = 8f + run * 60f;
            }

            float armLZ = walk * armSwing * s;
            float forearmLZ = 8f + run * 60f;
            float amazeArms = _amaze * (1f - _dive);
            armRZ = Mathf.Lerp(armRZ, 4f, amazeArms * (_holdingWeapon ? 0.4f : 1f)) - _crouch * 40f;
            armLZ = Mathf.Lerp(armLZ, 4f, amazeArms) - _crouch * 40f;
            armRZ = Mathf.Lerp(armRZ, 165f, _dive);
            armLZ = Mathf.Lerp(armLZ, 165f, _dive);
            armRZ = Mathf.Lerp(armRZ, 40f, _lie);
            armLZ = Mathf.Lerp(armLZ, 40f, _lie);
            float armOut = 8f * amazeArms + 75f * _lie;
            _armR.Pose(new Vector3(armOut, 0f, armRZ + sob * 1.5f));
            _armL.Pose(new Vector3(-armOut, 0f, armLZ + sob * 1.5f));
            _forearmR.Pose(new Vector3(0f, 0f, Mathf.Lerp(forearmRZ * (1f - amazeArms * 0.6f), 0f, _dive) + _lie * 20f));
            _forearmL.Pose(new Vector3(0f, 0f, Mathf.Lerp(forearmLZ * (1f - amazeArms * 0.6f), 0f, _dive) + _lie * 20f));

            // Buste et tête : léger penché en avant à la marche, affaissé de fatigue, redressé d'émerveillement.
            float yaw = Mathf.Clamp(_lookYaw, -150f, 150f);
            float torsoZ = -(3f * walk + 12f * run) - 6f * _slump + 5f * _amaze - 22f * _crouch + breath * 1.2f + sob * 0.8f;
            _torso.Pose(new Vector3(0f, yaw * 0.4f, torsoZ));
            float headZ = (3f * walk + 7f * run) * 0.6f - 12f * _slump + 9f * _amaze + 12f * _crouch + 35f * _dive
                          - 8f * _lie + _lookPitch + breath * 0.6f;
            _head.Pose(new Vector3(0f, yaw * 0.6f, headZ));

            // Bassin : rebond des pas, descente de l'élan, corps à l'horizontale en plongeon ou allongé sur le dos.
            float bounce = walk * Mathf.Lerp(0.02f, 0.06f, run) * Mathf.Abs(c);
            float hipsZ = -85f * _dive + 90f * _lie;
            _hips.Pose(new Vector3(0f, 0f, hipsZ), bounce - _crouch * 0.18f);
            PlaceShadow();
        }

        // L'ombre reste à plat sur le sol (ou l'or) sous le bassin et rapetisse quand il saute.
        private void PlaceShadow()
        {
            if (_blobShadow == null)
            {
                return;
            }

            Vector3 hips = HipsPosition;
            float ground = GoldPile.SurfaceAt(hips, _groundY);
            float height = Mathf.Max(0f, hips.y - ground - Mathf.Lerp(0.69f, 0.15f, Mathf.Max(_lie, _dive)));
            float size = _shadowSize / (1f + height * 0.8f);
            float length = Mathf.Lerp(1f, 2.1f, Mathf.Max(_lie, _dive));
            _blobShadow.position = new Vector3(hips.x, ground + 0.02f, hips.z);
            _blobShadow.rotation = Quaternion.LookRotation(Vector3.down, Forward);
            _blobShadow.localScale = new Vector3(size, size * length, 1f);
        }

        /// <summary>
        /// Le héros lâche son arme : elle tombe devant lui, rebondit une fois puis se couche au sol (hauteur
        /// <paramref name="floorY"/>, ou la surface de l'or si elle tombe dessus).
        /// </summary>
        public void DropWeapon(float floorY)
        {
            if (_weapon == null || !_holdingWeapon)
            {
                return;
            }

            _holdingWeapon = false;
            _weapon.SetParent(transform.parent, true);
            StartCoroutine(FallRoutine(_weapon, floorY));
        }

        private IEnumerator FallRoutine(Transform gun, float floorY)
        {
            Vector3 velocity = Forward * 0.5f + Vector3.up * 0.4f;
            Vector3 spin = new Vector3(0f, 0f, -260f);
            bool bounced = false;
            const float rest = 0.035f;
            while (true)
            {
                float dt = Time.deltaTime;
                velocity += Physics.gravity * dt;
                gun.position += velocity * dt;
                gun.rotation = Quaternion.Euler(spin * dt) * gun.rotation;
                float ground = GoldPile.SurfaceAt(gun.position, floorY) + rest;
                if (gun.position.y <= ground && velocity.y < 0f)
                {
                    gun.position = new Vector3(gun.position.x, ground, gun.position.z);
                    WeaponLanded?.Invoke(-velocity.y);
                    if (bounced)
                    {
                        break;
                    }

                    bounced = true;
                    velocity = new Vector3(velocity.x * 0.4f, -velocity.y * 0.25f, velocity.z * 0.4f);
                    spin *= 0.35f;
                }

                yield return null;
            }

            // L'arme se couche sur le flanc.
            Quaternion from = gun.rotation;
            Quaternion to = Quaternion.FromToRotation(gun.forward, Vector3.up) * gun.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
            {
                gun.rotation = Quaternion.Slerp(from, to, t * t * (3f - 2f * t));
                yield return null;
            }

            gun.rotation = to;
        }

        private Joint Find(string jointName)
        {
            Transform t = FindDeep(transform, jointName);
            return new Joint
            {
                Transform = t,
                RestRotation = t != null ? t.localRotation : Quaternion.identity,
                RestPosition = t != null ? t.localPosition : Vector3.zero,
            };
        }

        private static Transform FindDeep(Transform root, string childName)
        {
            foreach (Transform child in root)
            {
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindDeep(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}

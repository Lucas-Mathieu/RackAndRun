using RackAndRun.Combat;
using RackAndRun.Enemies;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Anime les ennemis en cubes (infanterie, lourd, cafard, frelon) par rotation de leurs os : marche, préparation
    /// et attaque, repos. À la mort, laisse un <see cref="EnemyDeathDebris"/> : le corps tombe d'un bloc, clignote et disparaît.
    /// Purement visuel : lit l'état de l'IA, la vitesse du corps et le gonflement du modèle sans jamais les modifier.
    /// </summary>
    /// <remarks>
    /// N'anime que les os sous « Model » : EnemyBase tourne et gonfle « Model » lui-même.
    /// Passe avant <see cref="PixelArtStyle"/> pour que le calage sur la grille de pixels se fasse sur la pose finale.
    /// </remarks>
    [DefaultExecutionOrder(-50)]
    public class EnemyAnimator : MonoBehaviour
    {
        [Tooltip("Partie visuelle retournée et gonflée par EnemyBase. Vide = enfant « Model ».")]
        [SerializeField] private Transform _model;
        [Tooltip("Gonflement du modèle qui correspond à une préparation d'attaque complète (réglage _telegraphScale d'EnemyBase).")]
        [SerializeField, Min(0.01f)] private float _telegraphReference = 0.15f;
        [Tooltip("Vitesse de passage d'une pose à l'autre.")]
        [SerializeField, Min(1f)] private float _blendSpeed = 12f;

        [Header("Marche (infanterie, lourd)")]
        [Tooltip("Distance parcourue pendant un cycle complet de foulée (deux pas).")]
        [SerializeField, Min(0.1f)] private float _strideLength = 1.2f;
        [Tooltip("Vitesse à laquelle la foulée atteint son amplitude maximale.")]
        [SerializeField, Min(0.1f)] private float _fullStrideSpeed = 3f;
        [SerializeField] private float _legSwing = 30f;
        [SerializeField] private float _kneeBend = 45f;
        [SerializeField] private float _walkLean = 5f;
        [Tooltip("Rebond du bassin à chaque pas.")]
        [SerializeField] private float _bounce = 0.04f;
        [Tooltip("Respiration au repos : inclinaison du buste (degrés).")]
        [SerializeField] private float _idleBreath = 1.5f;
        [SerializeField, Min(0f)] private float _idleSpeed = 1.5f;

        [Header("Attaque (infanterie, lourd)")]
        [Tooltip("Buste redressé, arme épaulée, en état d'attaque (degrés).")]
        [SerializeField] private float _aimRaise = 6f;
        [Tooltip("Flexion des genoux pendant la préparation d'une attaque (degrés de cuisse).")]
        [SerializeField] private float _braceAngle = 20f;

        [Header("Cafard")]
        [SerializeField] private float _legTick = 25f;
        [Tooltip("Netteté du pas : 1 = balancement doux, plus = pattes qui claquent d'une position à l'autre.")]
        [SerializeField, Min(1f)] private float _legSnap = 3f;
        [SerializeField, Min(0.1f)] private float _cafardStride = 0.5f;
        [SerializeField] private float _cafardBob = 0.03f;
        [Tooltip("Cabrage pendant la préparation du bond (degrés).")]
        [SerializeField] private float _rearAngle = 25f;
        [SerializeField] private float _rearLift = 0.12f;
        [Tooltip("Plongée du corps pendant le bond (degrés).")]
        [SerializeField] private float _lungePitch = 12f;
        [Tooltip("Vitesse horizontale au-delà de laquelle un cafard en attaque est en plein bond (m/s).")]
        [SerializeField, Min(0f)] private float _lungeSpeedThreshold = 4.5f;

        [Header("Frelon")]
        [SerializeField] private float _wingFlapAngle = 35f;
        [Tooltip("Battements par seconde.")]
        [SerializeField, Min(0f)] private float _wingFlapRate = 11f;
        [SerializeField] private float _hoverBob = 0.03f;
        [Tooltip("Corps penché vers l'avant par m/s de vitesse (degrés).")]
        [SerializeField] private float _flyTilt = 4f;
        [Tooltip("Retard du pot sur le déplacement, par m/s (degrés).")]
        [SerializeField] private float _payloadLag = 8f;
        [SerializeField] private float _payloadSway = 5f;
        [Tooltip("Balancement du pot pendant la préparation d'un lancer (degrés).")]
        [SerializeField] private float _payloadWindupSwing = 30f;
        [SerializeField, Min(0f)] private float _payloadWindupRate = 3f;

        [Header("Mort")]
        [Tooltip("Durée totale avant que le corps disparaisse (s).")]
        [SerializeField, Min(0.1f)] private float _debrisDuration = 1.3f;
        [Tooltip("Durée de la bascule au sol (s).")]
        [SerializeField, Min(0.05f)] private float _deathFallTime = 0.3f;
        [SerializeField, Min(0f)] private float _debrisGravity = 25f;
        [Tooltip("Part de la vitesse de l'ennemi gardée par le corps (frelon, cafard).")]
        [SerializeField, Range(0f, 1f)] private float _debrisInherit = 0.5f;
        [Tooltip("Clignotement du corps avant sa disparition (s).")]
        [SerializeField, Min(0f)] private float _debrisBlinkTime = 0.5f;

        private Enemy _enemy;
        private Rigidbody2D _body;
        private Health _health;
        private Vector3 _modelBaseScale = Vector3.one;

        private Joint _hips, _torso, _head;
        private Joint _thighR, _thighL, _shinR, _shinL;
        private Joint _shell, _wingR, _wingL, _payload;
        private Joint[] _legs;
        private float _hipsHeight;

        private float _phase;
        private float _walk;
        private float _attack;
        private float _lunge;
        private float _payloadAngle;
        private float _timeOffset;

        // Articulation et sa pose de repos, pour poser les angles par-dessus sans dériver.
        private class Joint
        {
            public Transform Transform;
            public Quaternion RestRotation;
            public Vector3 RestPosition;

            public bool Exists => Transform != null;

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
            _enemy = GetComponent<Enemy>();
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            if (_health != null)
            {
                _health.Died += OnDied;
            }

            if (_model == null)
            {
                _model = transform.Find("Model");
            }

            if (_model != null)
            {
                _modelBaseScale = _model.localScale;
            }

            _hips = Find("Hips");
            _torso = Find("Torso");
            _head = Find("Head");
            _thighR = Find("Thigh_R");
            _thighL = Find("Thigh_L");
            _shinR = Find("Shin_R");
            _shinL = Find("Shin_L");
            _shell = Find("Body");
            _wingR = Find("Wing_R");
            _wingL = Find("Wing_L");
            _payload = Find("Payload");

            // Trépied : 0_R, 1_L, 2_R d'un côté, les trois autres en opposition.
            _legs = new Joint[6];
            for (int i = 0; i < 3; i++)
            {
                _legs[i * 2] = Find($"Leg{i}_R");
                _legs[i * 2 + 1] = Find($"Leg{i}_L");
            }

            _hipsHeight = _hips.Exists ? _hips.RestPosition.y : 0f;
            // Les ennemis d'un groupe ne respirent ni ne battent des ailes en cadence.
            _timeOffset = Random.Range(0f, 10f);
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.Died -= OnDied;
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_model == null || dt <= 0f)
            {
                return;
            }

            Vector2 velocity = _body != null ? _body.linearVelocity : Vector2.zero;
            // Le modèle regarde vers +x ; retourné d'un demi-tour, il regarde vers -x.
            float facing = _model.right.x < 0f ? -1f : 1f;
            float forwardSpeed = velocity.x * facing;
            float speed = Mathf.Abs(velocity.x);
            float telegraph = Telegraph();
            bool attacking = telegraph > 0f || (_enemy != null && _enemy.State == EnemyState.Attack);

            float blend = 1f - Mathf.Exp(-_blendSpeed * dt);
            _walk = Mathf.Lerp(_walk, Mathf.Clamp01(speed / _fullStrideSpeed), blend);
            _attack = Mathf.Lerp(_attack, attacking ? 1f : 0f, blend);
            float time = Time.time + _timeOffset;

            if (_hips.Exists)
            {
                AnimateBiped(dt, forwardSpeed, telegraph, time);
            }
            else if (_wingR.Exists || _wingL.Exists)
            {
                AnimateHornet(blend, forwardSpeed, telegraph, time);
            }
            else if (_shell.Exists)
            {
                bool lunging = attacking && speed > _lungeSpeedThreshold;
                _lunge = Mathf.Lerp(_lunge, lunging ? 1f : 0f, blend);
                AnimateCafard(dt, forwardSpeed, telegraph);
            }
        }

        private void AnimateBiped(float dt, float forwardSpeed, float telegraph, float time)
        {
            // Recule (retraite) : la foulée tourne à l'envers.
            _phase = Mathf.Repeat(_phase + forwardSpeed * dt / _strideLength * Mathf.PI * 2f, Mathf.PI * 2f);
            float s = Mathf.Sin(_phase);
            float c = Mathf.Cos(_phase);
            float walk = _walk;

            // Préparation : genoux fléchis, cuisse +a et tibia -2a gardent le pied sous le bassin.
            float brace = _braceAngle * telegraph;
            _thighR.Pose(walk * _legSwing * s + brace);
            _thighL.Pose(-walk * _legSwing * s + brace);
            _shinR.Pose(-walk * _kneeBend * Mathf.Max(0f, -c) - 2f * brace);
            _shinL.Pose(-walk * _kneeBend * Mathf.Max(0f, c) - 2f * brace);
            _hips.Pose(0f, walk * _bounce * Mathf.Abs(c) - BraceDrop(_hipsHeight, brace));

            // Les bras tiennent l'arme : c'est le buste entier qui s'incline, mains et arme comprises.
            float breath = (1f - walk) * _idleBreath * Mathf.Sin(time * _idleSpeed * Mathf.PI * 2f);
            float torso = -walk * _walkLean + _attack * _aimRaise + breath;
            _torso.Pose(torso);
            _head.Pose(-torso * 0.5f);
        }

        private void AnimateCafard(float dt, float forwardSpeed, float telegraph)
        {
            _phase = Mathf.Repeat(_phase + forwardSpeed * dt / _cafardStride * Mathf.PI * 2f, Mathf.PI * 2f);
            float tick = Mathf.Clamp(Mathf.Sin(_phase) * _legSnap, -1f, 1f) * _walk * _legTick;

            for (int i = 0; i < _legs.Length; i++)
            {
                // Trépied alterné : 0_R, 1_L, 2_R contre 0_L, 1_R, 2_L.
                int pair = i / 2;
                bool groupA = (pair + i) % 2 == 0;
                float angle = groupA ? tick : -tick;
                // Bond : pattes rejetées en arrière. Cabrage : pattes avant levées.
                angle -= _lunge * _legTick;
                if (pair == 2)
                {
                    angle += telegraph * _rearAngle;
                }

                _legs[i].Pose(angle);
            }

            float bob = _walk * _cafardBob * Mathf.Abs(Mathf.Cos(_phase));
            _shell.Pose(telegraph * _rearAngle - _lunge * _lungePitch, bob + telegraph * _rearLift);
            _head.Pose(telegraph * _rearAngle * 0.4f);
        }

        private void AnimateHornet(float blend, float forwardSpeed, float telegraph, float time)
        {
            float flap = Mathf.Sin(time * _wingFlapRate * Mathf.PI * 2f);
            _wingR.Pose(_wingFlapAngle * flap);
            // Aile du fond légèrement décalée : on distingue les deux.
            _wingL.Pose(_wingFlapAngle * Mathf.Sin(time * _wingFlapRate * Mathf.PI * 2f + 0.8f));

            // Flottement lent : calé sur les battements, il tremblerait d'un pixel à chaque frame.
            float bob = _hoverBob * Mathf.Sin(time * _idleSpeed * Mathf.PI * 2f);
            _shell.Pose(-Mathf.Clamp(forwardSpeed * _flyTilt, -20f, 20f), bob);

            // Le pot traîne derrière le déplacement (lissé) et se balance de plus en plus fort avant le lancer.
            _payloadAngle = Mathf.Lerp(_payloadAngle, -forwardSpeed * _payloadLag, blend);
            float swing = _payloadSway * Mathf.Sin(time * 1.3f)
                          + telegraph * _payloadWindupSwing * Mathf.Sin(time * _payloadWindupRate * Mathf.PI * 2f);
            _payload.Pose(_payloadAngle + swing);
        }

        /// <summary>Préparation d'attaque en cours, de 0 à 1, lue sur le gonflement du modèle par EnemyBase.</summary>
        private float Telegraph()
        {
            float baseScale = Mathf.Abs(_modelBaseScale.x);
            if (baseScale <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01((Mathf.Abs(_model.localScale.x) / baseScale - 1f) / _telegraphReference);
        }

        /// <summary>
        /// Descente du bassin quand la cuisse avance de <paramref name="thighAngle"/> et le tibia recule d'autant
        /// par rapport à la verticale : chaque segment perd (1 - cos a) de sa longueur, la jambe entière aussi.
        /// </summary>
        public static float BraceDrop(float legLength, float thighAngle)
        {
            return legLength * (1f - Mathf.Cos(thighAngle * Mathf.Deg2Rad));
        }

        private void OnDied()
        {
            if (_model == null)
            {
                return;
            }

            Vector2 velocity = _body != null ? _body.linearVelocity * _debrisInherit : Vector2.zero;
            EnemyDeathDebris.Spawn(transform, _model, velocity, _debrisDuration, _deathFallTime, _debrisGravity, _debrisBlinkTime);
        }

        private Joint Find(string name)
        {
            Transform bone = FindDeep(_model, name);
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

            foreach (Transform child in root)
            {
                if (child.name == name)
                {
                    return child;
                }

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

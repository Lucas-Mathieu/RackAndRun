using System;
using RackAndRun.Combat;
using UnityEngine;

namespace RackAndRun.Enemies
{
    /// <summary>
    /// Embusqué de tunnel : caché sous terre à la sortie d'un tunnel, il surgit quand le joueur approche,
    /// tire quelques coups espacés, reste un instant à découvert puis replonge. Il ressort plus tard si le joueur
    /// est toujours à portée.
    ///
    /// Le pivot reste à l'ouverture du tunnel (au ras du sol) ; seul le modèle monte et descend.
    /// Sous terre il est intouchable (collider coupé) : il faut le viser pendant qu'il est dehors.
    /// Corps cinématique et collider trigger : il ne bloque pas le joueur qui passe sur le trou.
    ///
    /// Placé dans une trappe de la map (EnemyHideout, « trou camouflé »), c'est la trappe qui l'accueille : elle
    /// tremble pour prévenir le joueur (phase d'alerte), s'ouvre quand il sort et se referme quand il replonge
    /// (voir <see cref="BindToHideout"/> et les événements). Sa propre ouverture provisoire est alors masquée.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class TunnelAmbusher : EnemyBase
    {
        private enum Phase
        {
            Hidden,     // sous terre, attend que le joueur approche
            Warning,    // va sortir : la trappe tremble pour prévenir le joueur
            Emerging,   // sort du tunnel
            Shooting,   // vise et tire sa série
            Lingering,  // reste dehors un moment après la série
            Retreating, // replonge
        }

        [Header("Déclenchement")]
        [Tooltip("Distance horizontale au joueur sous laquelle il sort du tunnel (m).")]
        [SerializeField, Min(0f)] private float _triggerDistance = 7f;
        [Tooltip("Écart de hauteur maximal avec le joueur pour sortir (m) : il ignore un joueur loin au-dessus ou en dessous.")]
        [SerializeField, Min(0f)] private float _triggerHeight = 4f;
        [Tooltip("Délai sous terre avant de pouvoir ressortir (s).")]
        [SerializeField, Min(0f)] private float _hiddenCooldown = 3f;
        [Tooltip("Délai sous terre avant de ressortir pendant que le joueur manipule son arme (s). " +
                 "Plus court : il profite de la fenêtre.")]
        [SerializeField, Min(0f)] private float _busyHiddenCooldown = 1.5f;
        [Tooltip("Temps d'alerte avant chaque sortie (s) : la trappe tremble, le joueur est prévenu. 0 = sortie immédiate.")]
        [SerializeField, Min(0f)] private float _warningTime = 0.4f;

        [Header("Sortie et retour")]
        [Tooltip("Durée de la sortie du tunnel (s).")]
        [SerializeField, Min(0.05f)] private float _emergeTime = 0.45f;
        [Tooltip("Durée du retour sous terre (s).")]
        [SerializeField, Min(0.05f)] private float _retreatTime = 0.35f;
        [Tooltip("Part de la sortie à partir de laquelle il peut être touché (0..1).")]
        [SerializeField, Range(0f, 1f)] private float _hittableFrom = 0.5f;
        [Tooltip("Temps passé dehors après la dernière balle, avant de replonger (s).")]
        [SerializeField, Min(0f)] private float _lingerTime = 1.2f;

        [Header("Tir")]
        [SerializeField] private Projectile _projectilePrefab;
        [SerializeField] private float _damage = 1f;
        [Tooltip("Nombre de coups par sortie.")]
        [SerializeField, Min(1)] private int _shotCount = 3;
        [Tooltip("Temps de visée avant le premier coup, une fois sorti (s).")]
        [SerializeField, Min(0f)] private float _aimTime = 0.5f;
        [Tooltip("Intervalle entre deux coups (s). Assez long pour que le joueur puisse esquiver ou riposter.")]
        [SerializeField, Min(0.05f)] private float _shotInterval = 0.75f;
        [Tooltip("Dispersion aléatoire de chaque tir (degrés).")]
        [SerializeField, Range(0f, 30f)] private float _aimSpread = 4f;
        [Tooltip("Anticipation du déplacement du joueur : 0 = vise sur lui, 1 = vise là où il sera.")]
        [SerializeField, Range(0f, 1f)] private float _leadFactor = 0.2f;
        [Tooltip("Position du canon par rapport au pivot, modèle sorti et tourné vers la droite.")]
        [SerializeField] private Vector2 _muzzleOffset = new Vector2(0.6f, 1.1f);

        private Rigidbody2D _body;
        private Collider2D _collider;
        private Health _health;
        private Transform _model;
        private Vector3 _modelBaseScale = Vector3.one;

        private Phase _phase = Phase.Hidden;
        private float _phaseStart;
        private float _emerged;          // 0 = caché, 1 = complètement sorti
        private float _cooldownUntil;
        private int _shotsLeft;
        private float _nextShotTime;
        private float _facing = 1f;

        /// <summary>Va sortir : la trappe doit trembler pendant <see cref="WarningTime"/>.</summary>
        public event Action WarningStarted;
        /// <summary>Commence à sortir : la trappe s'ouvre.</summary>
        public event Action EmergeStarted;
        /// <summary>Complètement replongé : la trappe se referme.</summary>
        public event Action Hid;

        public float WarningTime => _warningTime;

        /// <summary>
        /// Installé dans une trappe de la map : il en reprend la zone de déclenchement et les temps, et masque son
        /// ouverture provisoire (la trappe a la sienne).
        /// </summary>
        public void BindToHideout(float triggerDistance, float triggerHeight, float warningTime, float hiddenTime)
        {
            _triggerDistance = Mathf.Max(0f, triggerDistance);
            _triggerHeight = Mathf.Max(0f, triggerHeight);
            _warningTime = Mathf.Max(0f, warningTime);
            _hiddenCooldown = Mathf.Max(0f, hiddenTime);
            _busyHiddenCooldown = Mathf.Min(_busyHiddenCooldown, _hiddenCooldown);

            Transform mouth = transform.Find("TunnelMouth");
            if (mouth != null)
            {
                mouth.gameObject.SetActive(false);
            }
        }

        protected override void Awake()
        {
            base.Awake();
            _body = GetComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            _collider = GetComponent<Collider2D>();
            _collider.isTrigger = true;
            _health = GetComponent<Health>();

            // Le modèle est celui que l'EnemyBase retourne vers le joueur (champ « Model »).
            Transform model = transform.Find("Model");
            _model = model != null ? model : transform;
            _modelBaseScale = _model.localScale;
            ApplyEmergence(0f);
        }

        private void FixedUpdate()
        {
            if (IsDead)
            {
                return;
            }

            UpdatePerception();

            switch (_phase)
            {
                case Phase.Hidden:
                    if (Time.time >= _cooldownUntil && ShouldEmerge())
                    {
                        SetPhase(Phase.Warning);
                        WarningStarted?.Invoke();
                    }
                    break;

                case Phase.Warning:
                    if (Time.time - _phaseStart >= _warningTime)
                    {
                        SetPhase(Phase.Emerging);
                        EmergeStarted?.Invoke();
                    }
                    break;

                case Phase.Emerging:
                    ApplyEmergence(Mathf.Clamp01((Time.time - _phaseStart) / _emergeTime));
                    FaceTarget();
                    if (_emerged >= 1f)
                    {
                        _shotsLeft = _shotCount;
                        _nextShotTime = Time.time + _aimTime;
                        SetPhase(Phase.Shooting);
                    }
                    break;

                case Phase.Shooting:
                    FaceTarget();
                    // Annonce : le modèle gonfle pendant la visée de chaque coup.
                    float untilShot = _nextShotTime - Time.time;
                    float aimWindow = _shotsLeft == _shotCount ? _aimTime : _shotInterval;
                    SetTelegraph(aimWindow > 0f ? 1f - Mathf.Clamp01(untilShot / Mathf.Min(aimWindow, 0.4f)) : 1f);

                    if (Time.time >= _nextShotTime)
                    {
                        if (HasTarget && IsOnScreen)
                        {
                            Fire();
                        }

                        _shotsLeft--;
                        _nextShotTime = Time.time + _shotInterval;
                        if (_shotsLeft <= 0)
                        {
                            SetTelegraph(0f);
                            SetPhase(Phase.Lingering);
                        }
                    }
                    break;

                case Phase.Lingering:
                    FaceTarget();
                    if (Time.time - _phaseStart >= _lingerTime)
                    {
                        SetPhase(Phase.Retreating);
                    }
                    break;

                case Phase.Retreating:
                    ApplyEmergence(1f - Mathf.Clamp01((Time.time - _phaseStart) / _retreatTime));
                    if (_emerged <= 0f)
                    {
                        _cooldownUntil = Time.time + (PlayerBusy ? _busyHiddenCooldown : _hiddenCooldown);
                        SetPhase(Phase.Hidden);
                        Hid?.Invoke();
                    }
                    break;
            }

            // Caché ou presque : les balles ne peuvent pas l'atteindre.
            bool hittable = _emerged >= _hittableFrom;
            if (_collider.enabled != hittable)
            {
                _collider.enabled = hittable;
            }

            if (!hittable && _health != null)
            {
                _health.SetInvulnerable(Time.fixedDeltaTime * 2f);
            }
        }

        /// <summary>Le joueur est assez proche, et l'ouverture du tunnel est visible à l'écran.</summary>
        private bool ShouldEmerge()
        {
            if (!HasTarget || !IsOnScreen)
            {
                return false;
            }

            Vector2 offset = (Vector2)Target.position - (Vector2)transform.position;
            return Mathf.Abs(offset.x) <= _triggerDistance && Mathf.Abs(offset.y) <= _triggerHeight;
        }

        private void SetPhase(Phase phase)
        {
            _phase = phase;
            _phaseStart = Time.time;
        }

        private void FaceTarget()
        {
            if (!HasTarget)
            {
                return;
            }

            float dx = Target.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
            {
                _facing = Mathf.Sign(dx);
                Face(_facing);
            }
        }

        /// <summary>
        /// Place le modèle entre « caché » (0) et « sorti » (1), avec une sortie qui ralentit en fin de course.
        /// Le modèle pousse depuis ses pieds, posés à l'ouverture du tunnel : rien n'apparaît sous le sol.
        /// </summary>
        private void ApplyEmergence(float amount)
        {
            _emerged = Mathf.Clamp01(amount);
            if (_model == transform)
            {
                return;
            }

            bool visible = _emerged > 0f;
            float eased = 1f - (1f - _emerged) * (1f - _emerged);
            Vector3 scale = _modelBaseScale;
            // Caché (modèle désactivé) : échelle de base, pour que PixelArtStyle, qui mesure les pièces à son
            // activation, ne calcule pas ses contours sur un modèle écrasé.
            scale.y *= visible ? Mathf.Max(0.001f, eased) : 1f;
            _model.localScale = scale;

            if (_model.gameObject.activeSelf != visible)

            {
                _model.gameObject.SetActive(visible);
            }
        }

        private void Fire()
        {
            if (_projectilePrefab == null)
            {
                return;
            }

            Vector2 muzzle = (Vector2)transform.position + new Vector2(_muzzleOffset.x * _facing, _muzzleOffset.y);
            Vector2 aimPoint = TargetCenter;
            float flightTime = Vector2.Distance(muzzle, aimPoint) / Mathf.Max(0.01f, _projectilePrefab.Speed);
            aimPoint += TargetVelocity * (flightTime * _leadFactor);

            Vector2 direction = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-_aimSpread, _aimSpread)) * (aimPoint - muzzle);
            Instantiate(_projectilePrefab, muzzle, Quaternion.identity).Launch(direction, _damage, gameObject);
        }

        protected override void OnDamaged(float amount)
        {
            base.OnDamaged(amount);
            // Touché après sa série : il replonge sans attendre.
            if (_phase == Phase.Lingering)
            {
                SetPhase(Phase.Retreating);
            }
        }
    }
}

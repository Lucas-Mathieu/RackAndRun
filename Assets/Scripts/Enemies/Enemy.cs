using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Combat;
using UnityEngine;
using UnityEngine.Serialization;

namespace RackAndRun.Enemies
{
    public enum EnemyState
    {
        Idle,
        Chase,
        Attack,
        Rush,
        Dead,
        /// <summary>Joueur perdu de vue : l'ennemi va voir à sa dernière position connue.</summary>
        Search,
        /// <summary>Joueur trop près pour un tireur : il recule pour garder sa distance.</summary>
        Retreat
    }

    /// <summary>Réaction quand le joueur recharge, manipule son arme ou subit un incident.</summary>
    public enum BusyReaction
    {
        None = 0,
        /// <summary>En profite : avance plus vite, plus près, et attaque plus souvent.</summary>
        Press = 1,
        /// <summary>Relâche la pression : avance moins vite et attaque moins souvent.</summary>
        Ease = 2
    }

    /// <summary>
    /// Ennemi au sol. Infanterie, assaillant et unité lourde partagent ce script : seuls les réglages changent
    /// (tir ou corps à corps, distance de combat, rafale, bond, lancer de grenade, réaction à l'arme du joueur).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Enemy : EnemyBase
    {
        private enum AttackPhase
        {
            None,
            Windup,
            Burst,
            Lunge,
            LobWindup
        }

        [Header("Déplacement")]
        [SerializeField] private float _moveSpeed = 3f;
        [Tooltip("Accélération horizontale (m/s²). Élevée = départs et arrêts secs.")]
        [SerializeField, Min(0.1f)] private float _acceleration = 40f;
        [Tooltip("Traverse le joueur et les autres ennemis au lieu de les pousser. Sinon, un groupe serré au bord "
                 + "d'une fosse y pousse celui de devant.")]
        [SerializeField] private bool _passThroughCharacters = true;
        [Tooltip("Distance devant le collider où l'on cherche un mur (m).")]
        [SerializeField, Min(0.01f)] private float _wallLookAhead = 0.25f;
        [Tooltip("Plus haute marche que l'ennemi enjambe d'un petit bond (m). Il ne franchit jamais un trou. "
                 + "0 = bloqué par toute marche.")]
        [SerializeField, Min(0f)] private float _maxStepUp = 1.1f;
        [Tooltip("Rayon des coins arrondis du collider (m), à taille extérieure égale. Des coins vifs accrochent l'arête "
                 + "entre deux sols posés bout à bout (pont, planches sur le terrain).")]
        [SerializeField, Min(0f)] private float _colliderCornerRadius = 0.06f;
        [Tooltip("Temps à pousser sans avancer, sans mur ni bord en vue, avant un petit bond pour se décoincer (s).")]
        [SerializeField, Min(0.02f)] private float _unstickDelay = 0.2f;
        [Tooltip("Hauteur de ce petit bond (m).")]
        [SerializeField, Min(0f)] private float _unstickHop = 0.3f;

        [Header("Patrouille (au repos)")]
        [Tooltip("Rayon de patrouille autour du point de départ (m). 0 = immobile.")]
        [SerializeField, Min(0f)] private float _patrolRadius = 2f;
        [SerializeField, Range(0f, 1f)] private float _patrolSpeedMultiplier = 0.4f;
        [Tooltip("Pause moyenne entre deux trajets de patrouille (s).")]
        [SerializeField, Min(0f)] private float _patrolPause = 1.5f;
        [Tooltip("Période du regard gauche/droite quand l'ennemi fouille la dernière position connue (s).")]
        [SerializeField, Min(0.1f)] private float _lookAroundPeriod = 0.8f;

        [Header("Distance de combat")]
        [Tooltip("Distance à laquelle l'ennemi s'arrête et attaque (m). Tireur : distance au joueur. "
                 + "Corps à corps : écart entre les deux hitbox.")]
        [SerializeField] private float _attackRange = 1f;
        [Tooltip("En dessous de cette distance, un tireur recule pour garder le joueur à distance. 0 = ne recule jamais.")]
        [SerializeField, Min(0f)] private float _preferredMinRange;
        [SerializeField, Range(0f, 2f)] private float _retreatSpeedMultiplier = 0.8f;

        [Header("Attaque")]
        [SerializeField] private float _attackCooldown = 1f;
        [Tooltip("Délai entre le moment où l'ennemi repère le joueur et sa première attaque (s).")]
        [SerializeField, Min(0f)] private float _firstAttackDelay = 0.2f;
        [SerializeField] private float _damage = 1f;
        [Tooltip("Animation de mort du joueur si un coup au corps à corps (bond ou frappe) le tue.")]
        [SerializeField] private DeathType _meleeDeathType = DeathType.Cafard;
        [Tooltip("Temps de préparation visible avant l'attaque (s) : laisse au joueur le temps de réagir.")]
        [SerializeField, Min(0f)] private float _windupTime = 0.35f;
        [Tooltip("Vide = attaque au corps à corps.")]
        [SerializeField] private Projectile _projectilePrefab;
        [Tooltip("Point de départ du tir, par rapport aux pieds, pour un ennemi tourné vers la droite.")]
        [SerializeField] private Vector2 _muzzleOffset = new Vector2(0.5f, 1f);
        [Tooltip("Nombre de projectiles par attaque.")]
        [SerializeField, Min(1)] private int _burstCount = 1;
        [SerializeField, Min(0.01f)] private float _burstInterval = 0.12f;
        [Tooltip("Dispersion du tir, de part et d'autre de la visée (degrés).")]
        [SerializeField, Range(0f, 30f)] private float _aimSpread = 3f;
        [Tooltip("Anticipation du déplacement du joueur : 0 = vise où il est, 1 = vise où il sera.")]
        [SerializeField, Range(0f, 1f)] private float _leadFactor = 0.5f;

        [Header("Corps à corps")]
        [Tooltip("Vitesse du bond sur le joueur à la fin de la préparation (m/s). 0 = frappe sur place.")]
        [SerializeField, Min(0f)] private float _lungeSpeed;
        [SerializeField, Min(0.05f)] private float _lungeDuration = 0.25f;
        [Tooltip("Écart entre les hitbox en dessous duquel le coup porte (m).")]
        [SerializeField, Min(0f)] private float _meleeReach = 0.15f;

        [Header("Attaque secondaire : projectile en cloche")]
        [Tooltip("Grenade lancée par-dessus les obstacles, même sans voir le joueur. Vide = pas d'attaque secondaire.")]
        [SerializeField] private LobbedProjectile _lobPrefab;
        [SerializeField] private float _lobDamage = 3f;
        [SerializeField, Min(0.1f)] private float _lobCooldown = 6f;
        [Tooltip("Délai avant le premier lancer une fois en alerte (s).")]
        [SerializeField, Min(0f)] private float _lobFirstDelay = 2f;
        [SerializeField, Min(0f)] private float _lobMinRange = 4f;
        [SerializeField, Min(0f)] private float _lobMaxRange = 12f;
        [Tooltip("Durée du vol (s). Plus long = cloche plus haute et plus de temps pour esquiver.")]
        [SerializeField, Min(0.2f)] private float _lobFlightTime = 1.1f;
        [SerializeField, Min(0f)] private float _lobWindupTime = 0.7f;

        [Header("Réaction à l'arme du joueur")]
        [FormerlySerializedAs("_rushWhenPlayerBusy")]
        [SerializeField] private BusyReaction _busyReaction;
        [Tooltip("Press : multiplicateur de vitesse pendant que le joueur manipule son arme.")]
        [SerializeField] private float _rushSpeedMultiplier = 1.8f;
        [Tooltip("Press (tireur) : part de la portée d'attaque jusqu'à laquelle il s'approche.")]
        [SerializeField, Range(0.1f, 1f)] private float _pressRangeFactor = 0.5f;
        [Tooltip("Press : multiplicateur du délai entre deux attaques (< 1 = attaque plus souvent).")]
        [SerializeField, Min(0.1f)] private float _pressCooldownMultiplier = 0.7f;
        [Tooltip("Ease : multiplicateur de vitesse pendant que le joueur manipule son arme.")]
        [SerializeField, Range(0f, 1f)] private float _easeSpeedMultiplier = 0.5f;
        [Tooltip("Ease : multiplicateur du délai entre deux attaques (> 1 = attaque moins souvent).")]
        [SerializeField, Min(1f)] private float _easeCooldownMultiplier = 1.8f;
        [Tooltip("Ease : multiplicateur de la dispersion du tir (> 1 = moins précis).")]
        [SerializeField, Min(1f)] private float _easeSpreadMultiplier = 2.5f;
        [Tooltip("Lance son projectile en cloche même pendant que le joueur manipule son arme.")]
        [SerializeField] private bool _lobWhilePlayerBusy = true;

        [Header("Réaction aux tirs")]
        [Tooltip("Durée pendant laquelle un tir encaissé fige l'ennemi et annule son attaque en préparation (s). "
                 + "0 = imperturbable.")]
        [SerializeField, Min(0f)] private float _flinchTime = 0.25f;
        [Tooltip("Une seule interruption par attaque : sous un tir nourri, l'ennemi finit quand même par riposter.")]
        [SerializeField] private bool _flinchOncePerAttack = true;

        [Header("Bords de plateforme")]
        [Tooltip("Layers du sol. Vide = layer « Ground ».")]
        [SerializeField] private LayerMask _groundLayer;
        [Tooltip("Distance devant le collider où l'on cherche le sol (m).")]
        [SerializeField, Min(0f)] private float _ledgeLookAhead = 0.3f;
        [Tooltip("Dénivelé toujours accepté, comme une marche (m). Au-delà, c'est un bord.")]
        [SerializeField, Min(0f)] private float _safeStepDown = 1.1f;
        [Tooltip("Plus grande descente acceptée, uniquement en poursuite et si le joueur est lui-même en contrebas (m). "
                 + "L'ennemi ne sait pas remonter : il ne descend donc jamais dans un trou où le joueur n'est pas.")]
        [SerializeField, Min(0f)] private float _maxStepDown = 1.2f;
        [Tooltip("Tolérance sur la hauteur du joueur pour le considérer en contrebas (m).")]
        [SerializeField, Min(0f)] private float _dropTargetTolerance = 0.3f;

        [Header("Sons de l'unité")]
        [Tooltip("Préparation de l'attaque principale (visée, ramassé avant le bond). Vide = aucun.")]
        [SerializeField] private string _windupSound = "";
        [Tooltip("Chaque tir de la rafale.")]
        [SerializeField] private string _shotSound = "enemy_rifle_shot";
        [Tooltip("Départ du bond (corps à corps).")]
        [SerializeField] private string _lungeSound = "";
        [Tooltip("Préparation du lancer en cloche (le lancer lui-même est joué par le projectile).")]
        [SerializeField] private string _lobWindupSound = "";
        [Tooltip("Pas, joués en marchant à l'écran. Vide = aucun (la boucle de déplacement les remplace).")]
        [SerializeField] private string _stepSound = "enemy_step";
        [Tooltip("Distance parcourue entre deux pas (m).")]
        [SerializeField, Min(0.1f)] private float _stepStride = 1.1f;

        private const float Skin = 0.05f;

        private static readonly List<RaycastHit2D> RayHits = new List<RaycastHit2D>(8);

        private Rigidbody2D _body;
        private Collider2D _collider;
        private float _stepDistance;
        private float _stuckTime;
        private ContactFilter2D _groundFilter;

        private AttackPhase _phase;
        private float _phaseStart;
        private float _phaseEnd;
        private float _attackDirection = 1f;
        private int _shotsLeft;
        private float _nextShotTime;
        private bool _lungeHit;
        private Vector2 _lobPoint;
        private float _nextAttackTime;
        private float _nextLobTime;
        private float _flinchUntil;
        private bool _wasAlerted;
        private bool _attackInterrupted;
        private Collider2D _ignoredTargetCollider;

        private float _homeX;
        private float _patrolTargetX;
        private float _patrolPauseUntil;

        public EnemyState State { get; private set; }

        private bool IsRanged => _projectilePrefab != null;

        /// <summary>
        /// Règle de décision, sans dépendance à Unity pour pouvoir la tester. pressing : l'ennemi profite de ce que
        /// le joueur manipule son arme ; il ne recule plus et s'approche jusqu'à pressRange au lieu de attackRange.
        /// </summary>
        public static EnemyState Evaluate(bool dead, bool alerted, bool canSeeTarget, float distance,
            float attackRange, float minRange, float pressRange, bool pressing)
        {
            if (dead)
            {
                return EnemyState.Dead;
            }

            if (!alerted)
            {
                return EnemyState.Idle;
            }

            if (!canSeeTarget)
            {
                return EnemyState.Search;
            }

            if (!pressing && distance < minRange)
            {
                return EnemyState.Retreat;
            }

            if (distance <= (pressing ? pressRange : attackRange))
            {
                return EnemyState.Attack;
            }

            return pressing ? EnemyState.Rush : EnemyState.Chase;
        }

        protected override void Awake()
        {
            base.Awake();
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            RoundColliderCorners();
            if (_groundLayer.value == 0)
            {
                _groundLayer = LayerMask.GetMask("Ground");
            }

            _groundFilter.useTriggers = false;
            _groundFilter.SetLayerMask(_groundLayer);
        }

        protected override void Start()
        {
            base.Start();

            // Les ennemis ne se bousculent pas entre eux (même layer) : seul le décor les arrête.
            // Dans Start et pas Awake : une cachette ne passe ses ennemis sur leur layer qu'après l'Instantiate.
            if (_passThroughCharacters && (_groundLayer.value & (1 << gameObject.layer)) == 0)
            {
                _body.excludeLayers |= 1 << gameObject.layer;
            }

            _homeX = transform.position.x;
            _patrolTargetX = _homeX;
        }

        private void FixedUpdate()
        {
            if (IsDead)
            {
                State = EnemyState.Dead;
                return;
            }

            UpdatePerception();

            float toTargetX = HasTarget ? Target.position.x - transform.position.x : 0f;
            float directionToTarget = toTargetX < 0f ? -1f : 1f;

            // Le joueur non plus ne pousse pas l'ennemi, et n'est pas bloqué par lui.
            if (_passThroughCharacters && _collider != null && TargetCollider != null && TargetCollider != _ignoredTargetCollider)
            {
                Physics2D.IgnoreCollision(_collider, TargetCollider, true);
                _ignoredTargetCollider = TargetCollider;
            }

            // Il vient de repérer le joueur : un temps de réaction avant la première attaque.
            if (IsAlerted && !_wasAlerted)
            {
                _nextAttackTime = Mathf.Max(_nextAttackTime, Time.time + _firstAttackDelay);
            }

            _wasAlerted = IsAlerted;

            // Une attaque engagée va jusqu'au bout, sauf si un tir encaissé l'interrompt.
            if (_phase != AttackPhase.None)
            {
                State = EnemyState.Attack;
                TickAttack(directionToTarget);
                return;
            }

            if (Time.time < _flinchUntil)
            {
                Move(0f);
                return;
            }

            bool pressing = _busyReaction == BusyReaction.Press && PlayerBusy;
            bool easing = _busyReaction == BusyReaction.Ease && PlayerBusy;
            float pressRange = IsRanged ? Mathf.Max(_preferredMinRange, _attackRange * _pressRangeFactor) : _attackRange;

            State = Evaluate(false, IsAlerted, CanSeeTarget, CombatDistance(), _attackRange, _preferredMinRange,
                pressRange, pressing);

            if (State == EnemyState.Idle)
            {
                _nextLobTime = Mathf.Max(_nextLobTime, Time.time + _lobFirstDelay);
                Patrol();
                return;
            }

            if (TryStartLob(directionToTarget))
            {
                return;
            }

            bool attackReady = Time.time >= _nextAttackTime;

            switch (State)
            {
                case EnemyState.Search:
                    Search();
                    break;

                case EnemyState.Chase:
                case EnemyState.Rush:
                {
                    float speed = _moveSpeed;
                    if (State == EnemyState.Rush)
                    {
                        speed *= _rushSpeedMultiplier;
                    }
                    else if (easing)
                    {
                        speed *= _easeSpeedMultiplier;
                    }

                    Face(directionToTarget);

                    // Joueur juste au-dessus ou en dessous : inutile de piétiner sous lui.
                    bool advancing = Mathf.Abs(toTargetX) > 0.3f && Move(directionToTarget * speed);

                    // Bloqué (bord, mur) mais le joueur est en vue : un tireur tire de là où il est.
                    if (!advancing)
                    {
                        Move(0f);
                        if (IsRanged && attackReady)
                        {
                            StartAttack(directionToTarget);
                        }
                    }
                    break;
                }

                case EnemyState.Retreat:
                    Face(directionToTarget);
                    if (attackReady)
                    {
                        StartAttack(directionToTarget);
                    }
                    else
                    {
                        Move(-directionToTarget * _moveSpeed * _retreatSpeedMultiplier);
                    }
                    break;

                case EnemyState.Attack:
                    Face(directionToTarget);
                    Move(0f);
                    if (attackReady)
                    {
                        StartAttack(directionToTarget);
                    }
                    break;
            }
        }

        // Hors combat

        private void Patrol()
        {
            if (_patrolRadius <= 0f || Time.time < _patrolPauseUntil)
            {
                Move(0f);
                return;
            }

            float delta = _patrolTargetX - transform.position.x;
            float direction = delta < 0f ? -1f : 1f;
            if (Mathf.Abs(delta) > 0.2f && Move(direction * _moveSpeed * _patrolSpeedMultiplier))
            {
                Face(direction);
                return;
            }

            // Arrivé, ou bloqué par un bord ou un mur : petite pause puis nouveau trajet.
            Move(0f);
            _patrolTargetX = _homeX + Random.Range(-_patrolRadius, _patrolRadius);
            _patrolPauseUntil = Time.time + _patrolPause * Random.Range(0.5f, 1.5f);
        }

        private void Search()
        {
            float delta = LastKnownTargetPosition.x - transform.position.x;
            float direction = delta < 0f ? -1f : 1f;
            if (Mathf.Abs(delta) > 0.5f && Move(direction * _moveSpeed))
            {
                Face(direction);
                return;
            }

            // Sur place (ou bloqué) : il regarde de chaque côté jusqu'à abandonner.
            Move(0f);
            Face(Mathf.FloorToInt(Time.time / _lookAroundPeriod) % 2 == 0 ? 1f : -1f);
        }

        // Attaques

        private void StartAttack(float direction)
        {
            PlaySound(_windupSound);
            _phase = AttackPhase.Windup;
            _phaseStart = Time.time;
            _phaseEnd = Time.time + _windupTime;
            _attackDirection = direction;
            Face(direction);
        }

        private bool TryStartLob(float directionToTarget)
        {
            if (_lobPrefab == null || Time.time < _nextLobTime || !HasTarget)
            {
                return false;
            }

            // Pas de grenade venue du hors-champ, ni pendant une manipulation si le réglage l'interdit.
            if (!IsOnScreen || (!_lobWhilePlayerBusy && PlayerBusy))
            {
                return false;
            }

            // En vue : là où le joueur sera à l'arrivée. Sinon : sa dernière position connue, pour le déloger.
            Vector2 aim = CanSeeTarget
                ? (Vector2)Target.position + Vector2.right * (TargetVelocity.x * _lobFlightTime * _leadFactor)
                : LastKnownTargetPosition;

            float horizontal = Mathf.Abs(aim.x - transform.position.x);
            if (horizontal < _lobMinRange || horizontal > _lobMaxRange)
            {
                return false;
            }

            // La grenade vise le sol sous le point choisi (joueur en plein saut).
            if (RaycastGround(aim + Vector2.up * 0.5f, Vector2.down, 8f, true, out RaycastHit2D ground))
            {
                aim = ground.point;
            }

            _lobPoint = aim;
            PlaySound(_lobWindupSound);
            _phase = AttackPhase.LobWindup;
            _phaseStart = Time.time;
            _phaseEnd = Time.time + _lobWindupTime;
            _attackDirection = aim.x < transform.position.x ? -1f : 1f;
            Face(_attackDirection);
            State = EnemyState.Attack;
            return true;
        }

        private void TickAttack(float directionToTarget)
        {
            switch (_phase)
            {
                case AttackPhase.Windup:
                    Move(0f);
                    // Un tireur qui perd le joueur de vue (caché, ou sorti de l'écran) range son arme : rien ne doit
                    // arriver du hors-champ.
                    if (IsRanged && !CanSeeTarget)
                    {
                        SetTelegraph(0f);
                        FinishAttack();
                        break;
                    }

                    // Un tireur suit sa cible pendant la visée ; un coup de corps à corps est engagé dans une direction.
                    if (IsRanged)
                    {
                        _attackDirection = directionToTarget;
                        Face(_attackDirection);
                    }

                    SetTelegraph(PhaseProgress());
                    if (Time.time < _phaseEnd)
                    {
                        break;
                    }

                    SetTelegraph(0f);
                    if (IsRanged)
                    {
                        _phase = AttackPhase.Burst;
                        _shotsLeft = _burstCount;
                        _nextShotTime = Time.time;
                    }
                    else if (_lungeSpeed > 0f)
                    {
                        _phase = AttackPhase.Lunge;
                        PlaySound(_lungeSound);
                        _phaseEnd = Time.time + _lungeDuration;
                        _lungeHit = false;
                    }
                    else
                    {
                        // Frappe sur place : le joueur qui s'est écarté pendant la préparation l'évite.
                        if (HasTarget && CombatDistance() <= _attackRange + _meleeReach)
                        {
                            TargetHealth?.TakeDamage(_damage, _meleeDeathType, true, transform.position);
                        }

                        FinishAttack();
                    }
                    break;

                case AttackPhase.Burst:
                    Move(0f);
                    if (!HasTarget || !CanSeeTarget)
                    {
                        FinishAttack();
                        break;
                    }

                    Face(directionToTarget);
                    if (Time.time >= _nextShotTime)
                    {
                        Fire(directionToTarget);
                        _shotsLeft--;
                        _nextShotTime = Time.time + _burstInterval;
                        if (_shotsLeft <= 0)
                        {
                            FinishAttack();
                        }
                    }
                    break;

                case AttackPhase.Lunge:
                    Move(_attackDirection * _lungeSpeed, true);
                    if (!_lungeHit && HasTarget && CombatDistance() <= _meleeReach)
                    {
                        _lungeHit = true;
                        TargetHealth?.TakeDamage(_damage, _meleeDeathType, true, transform.position);
                    }

                    if (Time.time >= _phaseEnd)
                    {
                        FinishAttack();
                    }
                    break;

                case AttackPhase.LobWindup:
                    Move(0f);
                    SetTelegraph(PhaseProgress());
                    if (Time.time < _phaseEnd)
                    {
                        break;
                    }

                    SetTelegraph(0f);
                    Vector2 muzzle = MuzzlePosition(_attackDirection);
                    Instantiate(_lobPrefab, muzzle, Quaternion.identity)
                        .Launch(_lobPoint, _lobFlightTime, _lobDamage, gameObject);
                    _nextLobTime = Time.time + _lobCooldown;
                    _phase = AttackPhase.None;
                    break;
            }
        }

        private float PhaseProgress()
        {
            float duration = _phaseEnd - _phaseStart;
            return duration <= 0f ? 1f : (Time.time - _phaseStart) / duration;
        }

        private void FinishAttack()
        {
            _phase = AttackPhase.None;
            _attackInterrupted = false;

            float cooldown = _attackCooldown;
            if (PlayerBusy)
            {
                if (_busyReaction == BusyReaction.Press)
                {
                    cooldown *= _pressCooldownMultiplier;
                }
                else if (_busyReaction == BusyReaction.Ease)
                {
                    cooldown *= _easeCooldownMultiplier;
                }
            }

            _nextAttackTime = Time.time + cooldown;
        }

        private void Fire(float facing)
        {
            Vector2 muzzle = MuzzlePosition(facing);
            Vector2 aimPoint = TargetCenter;

            float flightTime = Vector2.Distance(muzzle, aimPoint) / Mathf.Max(0.01f, _projectilePrefab.Speed);
            aimPoint += TargetVelocity * (flightTime * _leadFactor);

            float spread = _aimSpread;
            if (_busyReaction == BusyReaction.Ease && PlayerBusy)
            {
                spread *= _easeSpreadMultiplier;
            }

            Vector2 direction = Quaternion.Euler(0f, 0f, Random.Range(-spread, spread)) * (aimPoint - muzzle);
            Projectile projectile = Instantiate(_projectilePrefab, muzzle, Quaternion.identity);
            projectile.Launch(direction, _damage, gameObject);
            GameSfx.Play(_shotSound, muzzle);
        }

        private Vector2 MuzzlePosition(float facing)
        {
            return (Vector2)transform.position + new Vector2(_muzzleOffset.x * facing, _muzzleOffset.y);
        }

        // Tireur : distance au joueur. Corps à corps : écart entre les deux hitbox.
        private float CombatDistance()
        {
            if (!HasTarget)
            {
                return float.PositiveInfinity;
            }

            if (IsRanged || _collider == null || TargetCollider == null)
            {
                return DistanceToTarget;
            }

            return _collider.Distance(TargetCollider).distance;
        }

        protected override void OnDamaged(float amount)
        {
            base.OnDamaged(amount);
            if (_flinchTime <= 0f || (_flinchOncePerAttack && _attackInterrupted))
            {
                return;
            }

            _flinchUntil = Time.time + _flinchTime;

            // Le bond est déjà parti : lui seul ne s'interrompt pas.
            if (_phase != AttackPhase.None && _phase != AttackPhase.Lunge)
            {
                _phase = AttackPhase.None;
                _attackInterrupted = true;
                SetTelegraph(0f);
                _nextAttackTime = Mathf.Max(_nextAttackTime, _flinchUntil);
            }
        }

        protected override void OnDied()
        {
            State = EnemyState.Dead;
            base.OnDied();
        }

        /// <summary>Pas et boucle de déplacement, d'après la vitesse réelle (quelle que soit la raison du mouvement).</summary>
        private void Update()
        {
            if (_body == null || IsDead)
            {
                return;
            }

            float speed = Mathf.Abs(_body.linearVelocity.x);
            bool walking = speed > 0.5f && Mathf.Abs(_body.linearVelocity.y) < 2f;
            if (MoveLoop != null)
            {
                MoveLoop.On = walking && IsOnScreen;
            }

            if (!walking || string.IsNullOrEmpty(_stepSound))
            {
                _stepDistance = 0f;
                return;
            }

            _stepDistance += speed * Time.deltaTime;
            if (_stepDistance >= _stepStride)
            {
                _stepDistance = 0f;
                if (IsOnScreen)
                {
                    PlaySound(_stepSound);
                }
            }
        }

        // Déplacement

        // Sans tomber d'un bord ni pousser contre un mur. Faux si l'ennemi ne peut pas avancer : il freine alors net.
        private bool Move(float velocityX, bool instant = false)
        {
            bool canMove = true;

            if (velocityX != 0f && IsGrounded())
            {
                float direction = Mathf.Sign(velocityX);

                // Plus il va vite, plus il regarde loin : un bond ou une charge ne l'emporte pas dans le vide.
                float lookAhead = _ledgeLookAhead + Mathf.Abs(velocityX) * Time.fixedDeltaTime * 2f;
                canMove = !IsLedgeAhead(direction, lookAhead);
                if (canMove && IsWallAhead(direction, Skin * 4f))
                {
                    // Marche assez basse et sol libre au-dessus : petit bond pour la monter. Sinon c'est un mur.
                    canMove = TryStepUp(direction, Mathf.Abs(velocityX));
                    if (canMove)
                    {
                        _stuckTime = 0f;
                        return true;
                    }
                }

                if (canMove && TryUnstick(direction, Mathf.Abs(velocityX)))
                {
                    return true;
                }
            }
            else
            {
                _stuckTime = 0f;
            }

            float target = canMove ? velocityX : 0f;
            Vector2 velocity = _body.linearVelocity;
            velocity.x = instant || !canMove
                ? target
                : Mathf.MoveTowards(velocity.x, target, _acceleration * Time.fixedDeltaTime);
            _body.linearVelocity = velocity;
            return canMove;
        }

        // Marche d'au plus _maxStepUp, avec un sol juste derrière l'arête. Vitesse verticale juste suffisante :
        // il se pose sur la marche, pas au-delà.
        private bool TryStepUp(float direction, float speed)
        {
            if (_maxStepUp <= 0f || _collider == null || IsWallAhead(direction, _maxStepUp + Skin))
            {
                return false;
            }

            Bounds bounds = _collider.bounds;
            var probe = new Vector2(bounds.center.x + direction * (bounds.extents.x + _wallLookAhead), bounds.min.y + _maxStepUp + Skin);
            if (!RaycastGround(probe, Vector2.down, _maxStepUp, false, out RaycastHit2D top))
            {
                return false;
            }

            float height = top.point.y - bounds.min.y + 0.15f;
            float gravity = Mathf.Abs(Physics2D.gravity.y) * _body.gravityScale;
            _body.linearVelocity = new Vector2(direction * Mathf.Max(speed, 1.5f), Mathf.Sqrt(2f * gravity * height));
            return true;
        }

        // Ni mur ni bord devant mais l'ennemi n'avance plus : il est accroché à l'arête entre deux colliders (pont posé
        // sur le terrain…). Après un court instant, petit bond vers l'avant pour passer.
        private bool TryUnstick(float direction, float speed)
        {
            bool pushing = speed > 0.5f;
            bool stalled = Mathf.Abs(_body.linearVelocity.x) < speed * 0.15f;
            if (!pushing || !stalled || _unstickHop <= 0f)
            {
                _stuckTime = 0f;
                return false;
            }

            _stuckTime += Time.fixedDeltaTime;
            if (_stuckTime < _unstickDelay)
            {
                return false;
            }

            _stuckTime = 0f;
            float gravity = Mathf.Abs(Physics2D.gravity.y) * _body.gravityScale;
            _body.linearVelocity = new Vector2(direction * Mathf.Max(speed, 1.5f), Mathf.Sqrt(2f * gravity * _unstickHop));
            return true;
        }

        // Taille extérieure inchangée : il glisse sur les jointures du sol au lieu de s'y accrocher, et les sondes
        // de sol et de mur, qui lisent les bounds, ne changent pas.
        private void RoundColliderCorners()
        {
            if (!(_collider is BoxCollider2D box) || _colliderCornerRadius <= box.edgeRadius)
            {
                return;
            }

            Vector2 outer = box.size + Vector2.one * (2f * box.edgeRadius);
            float radius = Mathf.Min(_colliderCornerRadius, Mathf.Min(outer.x, outer.y) * 0.25f);
            box.size = outer - Vector2.one * (2f * radius);
            box.edgeRadius = radius;
        }

        // Au sol si le centre ou l'un des deux bords du collider repose sur quelque chose.
        private bool IsGrounded()
        {
            if (_collider == null)
            {
                return true;
            }

            Bounds bounds = _collider.bounds;
            float y = bounds.min.y + Skin;
            float inset = bounds.extents.x - Skin;
            return RaycastGround(new Vector2(bounds.center.x, y), Vector2.down, Skin * 3f, true, out _)
                   || RaycastGround(new Vector2(bounds.center.x - inset, y), Vector2.down, Skin * 3f, true, out _)
                   || RaycastGround(new Vector2(bounds.center.x + inset, y), Vector2.down, Skin * 3f, true, out _);
        }

        // Une marche (_safeStepDown) passe toujours ; une descente plus grande n'est acceptée qu'en poursuite,
        // vers un joueur lui-même en contrebas.
        private bool IsLedgeAhead(float direction, float lookAhead)
        {
            if (_collider == null)
            {
                return false;
            }

            Bounds bounds = _collider.bounds;
            Vector2 probe = new Vector2(bounds.center.x + direction * (bounds.extents.x + lookAhead), bounds.min.y + Skin);
            float reach = Mathf.Max(_safeStepDown, _maxStepDown) + Skin;
            if (!RaycastGround(probe, Vector2.down, reach, true, out RaycastHit2D hit))
            {
                return true;
            }

            if (hit.distance - Skin <= _safeStepDown)
            {
                return false;
            }

            bool pursuing = State == EnemyState.Chase || State == EnemyState.Rush;
            if (!pursuing || !HasTarget)
            {
                return true;
            }

            float targetFeetY = TargetCollider != null ? TargetCollider.bounds.min.y : Target.position.y;
            return targetFeetY > hit.point.y + _dropTargetTolerance;
        }

        // Hauteur comptée depuis les pieds. Les plateformes one-way ne comptent pas.
        private bool IsWallAhead(float direction, float height)
        {
            if (_collider == null)
            {
                return false;
            }

            Bounds bounds = _collider.bounds;
            Vector2 origin = new Vector2(bounds.center.x, bounds.min.y + height);
            return RaycastGround(origin, new Vector2(direction, 0f), bounds.extents.x + _wallLookAhead, false, out _);
        }

        private bool RaycastGround(Vector2 origin, Vector2 direction, float distance, bool includeOneWay, out RaycastHit2D closest)
        {
            closest = default;
            float closestDistance = float.MaxValue;

            int count = Physics2D.Raycast(origin, direction, _groundFilter, RayHits, distance);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = RayHits[i];
                if (!includeOneWay && hit.collider.usedByEffector)
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                    closest = hit;
                }
            }

            return closestDistance < float.MaxValue;
        }
    }
}

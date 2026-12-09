using System.Collections.Generic;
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
        private enum JumpPhase
        {
            None,
            Windup,
            Air
        }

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
        [Tooltip("Hauteur d'obstacle que l'ennemi franchit en sautant (m). 0 = ne saute jamais.")]
        [SerializeField, Min(0f)] private float _jumpHeight;
        [Tooltip("Largeur de trou maximale franchie d'un saut pendant une poursuite (m). 0 = ne saute pas les trous.")]
        [SerializeField, Min(0f)] private float _maxJumpDistance;
        [Tooltip("Temps d'élan avant un saut (s). Élevé = saut lourd, lent à partir.")]
        [SerializeField, Min(0f)] private float _jumpWindupTime = 0.1f;
        [Tooltip("Multiplicateur de gravité pendant le saut (< 1 = saut plus lent et plus flottant).")]
        [SerializeField, Range(0.2f, 1f)] private float _jumpGravityMultiplier = 1f;
        [Tooltip("Délai minimal entre deux sauts (s).")]
        [SerializeField, Min(0f)] private float _jumpCooldown = 0.5f;
        [Tooltip("Distance devant le collider où l'on cherche un mur (m).")]
        [SerializeField, Min(0.01f)] private float _wallLookAhead = 0.25f;

        [Header("Patrouille (au repos)")]
        [Tooltip("Rayon de patrouille autour du point de départ (m). 0 = immobile.")]
        [SerializeField, Min(0f)] private float _patrolRadius = 2f;
        [SerializeField, Range(0f, 1f)] private float _patrolSpeedMultiplier = 0.4f;
        [Tooltip("Pause moyenne entre deux trajets de patrouille (s).")]
        [SerializeField, Min(0f)] private float _patrolPause = 1.5f;
        [Tooltip("Période du regard gauche/droite quand l'ennemi fouille la dernière position connue (s).")]
        [SerializeField, Min(0.1f)] private float _lookAroundPeriod = 0.8f;

        [Header("Distance de combat")]
        [Tooltip("Distance à laquelle l'ennemi s'arrête et attaque. Tireur : distance au joueur. Corps à corps : écart entre les deux hitbox.")]
        [SerializeField] private float _attackRange = 1f;
        [Tooltip("En dessous de cette distance, un tireur recule pour garder le joueur à distance. 0 = ne recule jamais.")]
        [SerializeField, Min(0f)] private float _preferredMinRange;
        [SerializeField, Range(0f, 2f)] private float _retreatSpeedMultiplier = 0.8f;

        [Header("Attaque")]
        [SerializeField] private float _attackCooldown = 1f;
        [SerializeField] private float _damage = 1f;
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
        [Tooltip("Durée pendant laquelle un tir encaissé fige l'ennemi et annule son attaque en préparation (s). 0 = imperturbable.")]
        [SerializeField, Min(0f)] private float _flinchTime = 0.25f;

        [Header("Bords de plateforme")]
        [Tooltip("Layers du sol. Vide = layer « Ground ».")]
        [SerializeField] private LayerMask _groundLayer;
        [Tooltip("Distance devant le collider où l'on cherche le sol (m).")]
        [SerializeField, Min(0f)] private float _ledgeLookAhead = 0.3f;
        [Tooltip("Plus grande descente que l'ennemi accepte de faire en marchant (m). Au-delà, il s'arrête au bord.")]
        [SerializeField, Min(0f)] private float _maxStepDown = 1.2f;

        private const float Skin = 0.05f;

        private static readonly List<RaycastHit2D> RayHits = new List<RaycastHit2D>(8);

        private Rigidbody2D _body;
        private Collider2D _collider;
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

        private JumpPhase _jumpPhase;
        private float _jumpPhaseStart;
        private Vector2 _jumpVelocity;
        private float _nextJumpTime;
        private float _baseGravityScale;

        private float _homeX;
        private float _patrolTargetX;
        private float _patrolPauseUntil;

        public EnemyState State { get; private set; }

        private bool IsRanged => _projectilePrefab != null;

        /// <summary>
        /// Règle de décision, sans dépendance à Unity pour pouvoir la tester.
        /// <paramref name="pressing"/> : l'ennemi profite de ce que le joueur manipule son arme ;
        /// il ne recule plus et s'approche jusqu'à <paramref name="pressRange"/> au lieu de <paramref name="attackRange"/>.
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
            _baseGravityScale = _body.gravityScale;
            _collider = GetComponent<Collider2D>();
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

            // Un saut engagé va jusqu'à la réception : aucune décision en l'air.
            if (_jumpPhase != JumpPhase.None)
            {
                TickJump();
                return;
            }

            // Une attaque engagée va jusqu'au bout (sauf si un tir encaissé l'interrompt).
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

        // ------------------------------------------------------------------
        // Comportements hors combat
        // ------------------------------------------------------------------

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

        // ------------------------------------------------------------------
        // Attaques
        // ------------------------------------------------------------------

        private void StartAttack(float direction)
        {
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
                        _phaseEnd = Time.time + _lungeDuration;
                        _lungeHit = false;
                    }
                    else
                    {
                        // Frappe sur place : le joueur qui s'est écarté pendant la préparation l'évite.
                        if (HasTarget && CombatDistance() <= _attackRange + _meleeReach)
                        {
                            TargetHealth?.TakeDamage(_damage);
                        }

                        FinishAttack();
                    }
                    break;

                case AttackPhase.Burst:
                    Move(0f);
                    if (!HasTarget)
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
                        TargetHealth?.TakeDamage(_damage);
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

            // Anticipation : où sera le joueur quand le projectile arrivera.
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
        }

        private Vector2 MuzzlePosition(float facing)
        {
            return (Vector2)transform.position + new Vector2(_muzzleOffset.x * facing, _muzzleOffset.y);
        }

        /// <summary>Tireur : distance au joueur. Corps à corps : écart entre les deux hitbox.</summary>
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
            if (_flinchTime <= 0f)
            {
                return;
            }

            _flinchUntil = Time.time + _flinchTime;

            // Le bond est déjà parti : lui seul ne s'interrompt pas.
            if (_phase != AttackPhase.None && _phase != AttackPhase.Lunge)
            {
                _phase = AttackPhase.None;
                SetTelegraph(0f);
                _nextAttackTime = Mathf.Max(_nextAttackTime, _flinchUntil);
            }
        }

        protected override void OnDied()
        {
            State = EnemyState.Dead;
            base.OnDied();
        }

        // ------------------------------------------------------------------
        // Déplacement
        // ------------------------------------------------------------------

        /// <summary>
        /// Avance à la vitesse horizontale voulue, sans tomber d'un bord ni pousser contre un mur
        /// (un obstacle assez bas est sauté). Renvoie faux si l'ennemi ne peut pas avancer dans cette direction.
        /// </summary>
        private bool Move(float velocityX, bool instant = false)
        {
            bool canMove = true;

            if (velocityX != 0f && IsGrounded())
            {
                float direction = Mathf.Sign(velocityX);

                // On ne saute qu'en poursuite : en patrouille, un bord ou un mur fait simplement demi-tour.
                bool mayJump = _jumpHeight > 0f && _phase == AttackPhase.None && Time.time >= _nextJumpTime
                               && (State == EnemyState.Chase || State == EnemyState.Rush || State == EnemyState.Search);

                if (IsLedgeAhead(direction))
                {
                    canMove = false;
                    if (mayJump && TryFindLanding(direction, out Vector2 gapJump))
                    {
                        StartJump(gapJump);
                        return true;
                    }
                }
                else if (IsWallAhead(direction, Skin * 4f))
                {
                    canMove = false;
                    if (mayJump && !IsWallAhead(direction, _jumpHeight + Skin))
                    {
                        // Marge de 20 % pour passer l'arête sans accrocher.
                        StartJump(new Vector2(direction * _moveSpeed, JumpSpeed(_jumpHeight * 1.2f)));
                        return true;
                    }
                }
            }

            float target = canMove ? velocityX : 0f;
            Vector2 velocity = _body.linearVelocity;
            velocity.x = instant ? target : Mathf.MoveTowards(velocity.x, target, _acceleration * Time.fixedDeltaTime);
            _body.linearVelocity = velocity;
            return canMove;
        }

        // ------------------------------------------------------------------
        // Saut
        // ------------------------------------------------------------------

        private float JumpGravity => Mathf.Abs(Physics2D.gravity.y) * _baseGravityScale * _jumpGravityMultiplier;

        /// <summary>Vitesse verticale de départ pour monter à la hauteur donnée avec la gravité du saut.</summary>
        private float JumpSpeed(float height)
        {
            return Mathf.Sqrt(2f * JumpGravity * height);
        }

        /// <summary>
        /// Cherche où retomber de l'autre côté d'un trou, dans la limite de <see cref="_maxJumpDistance"/>,
        /// et calcule la vitesse de saut pour y arriver. Faux si le trou est trop large ou la rive d'en face trop haute.
        /// </summary>
        private bool TryFindLanding(float direction, out Vector2 jumpVelocity)
        {
            jumpVelocity = default;
            if (_maxJumpDistance <= 0f || _collider == null)
            {
                return false;
            }

            Bounds bounds = _collider.bounds;
            float feetY = bounds.min.y;
            float gravity = JumpGravity;
            float speedY = JumpSpeed(_jumpHeight);
            const float step = 0.25f;

            for (float offset = bounds.extents.x + _ledgeLookAhead; offset <= bounds.extents.x + _maxJumpDistance; offset += step)
            {
                var origin = new Vector2(bounds.center.x + direction * offset, feetY + _jumpHeight);
                if (!RaycastGround(origin, Vector2.down, _jumpHeight + _maxStepDown, true, out RaycastHit2D hit))
                {
                    continue;
                }

                // Sol au ras du sommet du saut : la rive d'en face est trop haute (ou c'est un mur).
                if (hit.distance < 0.3f)
                {
                    return false;
                }

                // Temps de vol jusqu'à la hauteur de réception, puis vitesse horizontale pour y poser tout le corps.
                float deltaY = hit.point.y - feetY;
                float discriminant = speedY * speedY - 2f * gravity * deltaY;
                if (discriminant < 0f)
                {
                    return false;
                }

                float flightTime = (speedY + Mathf.Sqrt(discriminant)) / gravity;
                float distance = offset + bounds.extents.x + 0.1f;
                jumpVelocity = new Vector2(direction * distance / flightTime, speedY);
                return true;
            }

            return false;
        }

        private void StartJump(Vector2 velocity)
        {
            _jumpVelocity = velocity;
            _jumpPhase = JumpPhase.Windup;
            _jumpPhaseStart = Time.time;
            Face(velocity.x);
        }

        private void TickJump()
        {
            Vector2 velocity = _body.linearVelocity;

            if (_jumpPhase == JumpPhase.Windup)
            {
                // Élan : immobile, le modèle gonfle, puis il décolle.
                velocity.x = 0f;
                _body.linearVelocity = velocity;

                float progress = _jumpWindupTime <= 0f ? 1f : (Time.time - _jumpPhaseStart) / _jumpWindupTime;
                SetTelegraph(progress);
                if (progress < 1f)
                {
                    return;
                }

                SetTelegraph(0f);
                _jumpPhase = JumpPhase.Air;
                _jumpPhaseStart = Time.time;
                _body.gravityScale = _baseGravityScale * _jumpGravityMultiplier;
                _body.linearVelocity = _jumpVelocity;
                return;
            }

            // En l'air : la vitesse horizontale calculée au départ est tenue jusqu'à la réception.
            velocity.x = _jumpVelocity.x;
            _body.linearVelocity = velocity;

            float airTime = Time.time - _jumpPhaseStart;
            const float liftOffTime = 0.15f; // le temps de quitter le sol avant de guetter la réception
            const float maxAirTime = 4f;     // sécurité : coincé contre un obstacle
            if ((airTime > liftOffTime && velocity.y <= 0.01f && IsGrounded()) || airTime > maxAirTime)
            {
                _jumpPhase = JumpPhase.None;
                _body.gravityScale = _baseGravityScale;
                _nextJumpTime = Time.time + _jumpCooldown;
            }
        }

        private bool IsGrounded()
        {
            if (_collider == null)
            {
                return true;
            }

            Bounds bounds = _collider.bounds;
            Vector2 feet = new Vector2(bounds.center.x, bounds.min.y + Skin);
            return RaycastGround(feet, Vector2.down, Skin * 3f, true, out _);
        }

        /// <summary>Vrai si avancer dans cette direction ferait tomber l'ennemi de plus de <see cref="_maxStepDown"/>.</summary>
        private bool IsLedgeAhead(float direction)
        {
            if (_collider == null)
            {
                return false;
            }

            Bounds bounds = _collider.bounds;
            Vector2 probe = new Vector2(bounds.center.x + direction * (bounds.extents.x + _ledgeLookAhead), bounds.min.y + Skin);
            return !RaycastGround(probe, Vector2.down, _maxStepDown + Skin, true, out _);
        }

        /// <summary>Mur devant l'ennemi, à la hauteur donnée au-dessus de ses pieds. Les plateformes one-way ne comptent pas.</summary>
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

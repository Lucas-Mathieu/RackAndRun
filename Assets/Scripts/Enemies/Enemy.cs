using RackAndRun.Combat;
using RackAndRun.Weapon;
using UnityEngine;

namespace RackAndRun.Enemies
{
    public enum EnemyState
    {
        Idle,
        Chase,
        Attack,
        Rush,
        Dead
    }

    /// <summary>
    /// Ennemi générique. Infanterie et assaillant partagent ce script : seuls les réglages changent
    /// (portée d'attaque, projectile ou corps à corps, ruée quand le joueur manipule son arme).
    /// La cible est l'objet portant le tag « Player ».
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public class Enemy : MonoBehaviour
    {
        [SerializeField] private float _detectionRange = 12f;
        [Tooltip("Distance à laquelle l'ennemi s'arrête et attaque.")]
        [SerializeField] private float _attackRange = 1f;
        [SerializeField] private float _moveSpeed = 3f;
        [SerializeField] private float _attackCooldown = 1f;
        [SerializeField] private float _damage = 1f;
        [Tooltip("Vide = attaque au corps à corps.")]
        [SerializeField] private Projectile _projectilePrefab;
        [Tooltip("Point de départ du tir, par rapport aux pieds, pour un ennemi tourné vers la droite.")]
        [SerializeField] private Vector2 _muzzleOffset = new Vector2(0.5f, 1f);
        [Tooltip("Fonce sur le joueur pendant qu'il manipule son arme.")]
        [SerializeField] private bool _rushWhenPlayerBusy;
        [SerializeField] private float _rushSpeedMultiplier = 1.8f;
        [Tooltip("Partie visuelle, retournée pour faire face au joueur.")]
        [SerializeField] private Transform _model;

        private Rigidbody2D _body;
        private Transform _target;
        private Collider2D _targetCollider;
        private Health _targetHealth;
        private WeaponStatus _targetWeapon;
        private float _nextAttackTime;

        public EnemyState State { get; private set; }

        /// <summary>Règle de décision, sans dépendance à Unity pour pouvoir la tester.</summary>
        public static EnemyState Evaluate(bool dead, float distance, float detectionRange, float attackRange,
            bool rushWhenPlayerBusy, bool playerBusy)
        {
            if (dead)
            {
                return EnemyState.Dead;
            }

            if (distance > detectionRange)
            {
                return EnemyState.Idle;
            }

            if (distance <= attackRange)
            {
                return EnemyState.Attack;
            }

            return rushWhenPlayerBusy && playerBusy ? EnemyState.Rush : EnemyState.Chase;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            GetComponent<Health>().Died += OnDied;
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                return;
            }

            _target = player.transform;
            _targetCollider = player.GetComponent<Collider2D>();
            _targetHealth = player.GetComponent<Health>();
            _targetWeapon = player.GetComponent<WeaponStatus>();
        }

        private void FixedUpdate()
        {
            if (State == EnemyState.Dead)
            {
                return;
            }

            bool hasTarget = _target != null && (_targetHealth == null || !_targetHealth.IsDead);
            Vector2 toTarget = hasTarget ? (Vector2)(_target.position - transform.position) : Vector2.zero;
            float distance = hasTarget ? toTarget.magnitude : float.PositiveInfinity;
            bool playerBusy = _targetWeapon != null && _targetWeapon.IsBusy;

            State = Evaluate(false, distance, _detectionRange, _attackRange, _rushWhenPlayerBusy, playerBusy);

            float speed = 0f;
            if (State == EnemyState.Chase)
            {
                speed = _moveSpeed;
            }
            else if (State == EnemyState.Rush)
            {
                speed = _moveSpeed * _rushSpeedMultiplier;
            }

            float facing = toTarget.x < 0f ? -1f : 1f;
            _body.linearVelocity = new Vector2(facing * speed, _body.linearVelocity.y);

            if (State != EnemyState.Idle && _model != null)
            {
                _model.localRotation = Quaternion.Euler(0f, facing < 0f ? 180f : 0f, 0f);
            }

            if (State == EnemyState.Attack && Time.time >= _nextAttackTime)
            {
                _nextAttackTime = Time.time + _attackCooldown;
                Attack(facing);
            }
        }

        private void Attack(float facing)
        {
            if (_projectilePrefab == null)
            {
                if (_targetHealth != null)
                {
                    _targetHealth.TakeDamage(_damage);
                }

                return;
            }

            Vector2 muzzle = (Vector2)transform.position + new Vector2(_muzzleOffset.x * facing, _muzzleOffset.y);
            Vector2 aimPoint = _targetCollider != null ? (Vector2)_targetCollider.bounds.center : (Vector2)_target.position;
            Projectile projectile = Instantiate(_projectilePrefab, muzzle, Quaternion.identity);
            projectile.Launch(aimPoint - muzzle, _damage, gameObject);
        }

        private void OnDied()
        {
            State = EnemyState.Dead;
            Destroy(gameObject);
        }
    }
}

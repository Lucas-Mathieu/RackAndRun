using System;
using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Weapon;
using UnityEngine;

namespace RackAndRun.Enemies
{
    /// <summary>
    /// Socle commun des ennemis : cible (objet tagué « Player »), perception (vue, ouïe, mémoire),
    /// alerte transmise aux alliés proches, lecture de l'état de l'arme du joueur et mort.
    /// Les déplacements et les attaques sont décidés par les classes dérivées.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public abstract class EnemyBase : MonoBehaviour
    {
        [Header("Perception")]
        [Tooltip("Distance maximale à laquelle l'ennemi voit le joueur (ligne de vue dégagée requise). "
                 + "Doit couvrir la diagonale de la vue de jeu (~20 m) : un ennemi visible à l'écran doit pouvoir réagir.")]
        [SerializeField] private float _detectionRange = 20f;
        [Tooltip("Entend les tirs du joueur : à l'écran, il se met en alerte sur sa position même sans le voir, "
                 + "et vient se placer pour tirer (bord de sa plateforme…).")]
        [SerializeField] private bool _hearsGunshots = true;
        [Tooltip("Distance à laquelle le joueur est repéré même sans ligne de vue (bruit).")]
        [SerializeField, Min(0f)] private float _hearingRange = 2.5f;
        [Tooltip("Hauteur des yeux au-dessus du pivot (m).")]
        [SerializeField] private float _eyeHeight = 1f;
        [Tooltip("Layers qui bouchent la vue. Vide = layer « Ground ».")]
        [SerializeField] private LayerMask _sightBlockers;
        [Tooltip("Temps pendant lequel l'ennemi reste en alerte après avoir perdu le joueur de vue (s).")]
        [SerializeField, Min(0f)] private float _memoryTime = 4f;
        [Tooltip("Rayon dans lequel les alliés sont prévenus quand cet ennemi repère le joueur ou se fait toucher (m). "
                 + "0 = ne prévient personne.")]
        [SerializeField, Min(0f)] private float _allyAlertRadius = 8f;

        [Header("Contact")]
        [Tooltip("Dégâts infligés au joueur qui le touche (2 = un cœur). 0 = aucun. L'invulnérabilité qui suit un "
                 + "coup espace les dégâts tant que le contact dure.")]
        [SerializeField, Min(0f)] private float _contactDamage = 1f;
        [Tooltip("Animation de mort du joueur si ce contact le tue.")]
        [SerializeField] private DeathType _contactDeathType = DeathType.Bullet;

        [Header("Écran")]
        [Tooltip("L'ennemi ne repère le joueur et n'attaque que s'il est lui-même visible dans la zone de jeu : " +
                 "rien ne vient frapper le joueur depuis le hors-champ.")]
        [SerializeField] private bool _requireOnScreen = true;
        [Tooltip("Distance hors du bord de l'écran encore tolérée (m). Négatif = l'ennemi doit être entré d'autant "
                 + "dans l'écran.")]
        [SerializeField] private float _screenMargin = -0.3f;

        [Header("Visuel")]
        [Tooltip("Partie visuelle, retournée pour faire face au joueur et gonflée pour annoncer une attaque.")]
        [SerializeField] private Transform _model;
        [Tooltip("Grossissement maximal du modèle pendant la préparation d'une attaque (0,15 = +15 %).")]
        [SerializeField, Range(0f, 0.5f)] private float _telegraphScale = 0.15f;

        [Header("Sons")]
        [Tooltip("Cri quand il repère le joueur (seul celui qui l'a vu crie, pas les alliés prévenus).")]
        [SerializeField] private string _alertSound = "enemy_alert";
        [Tooltip("Touché sans mourir.")]
        [SerializeField] private string _hurtSound = "enemy_hurt";
        [Tooltip("Mort.")]
        [SerializeField] private string _deathSound = "enemy_death";
        [Tooltip("Corps qui touche le sol après la mort. Vide = aucun.")]
        [SerializeField] private string _bodyFallSound = "enemy_body_fall";
        [Tooltip("Délai entre la mort et la chute du corps (s).")]
        [SerializeField, Min(0f)] private float _bodyFallDelay = 0.55f;
        [Tooltip("Impact d'une balle du joueur sur lui (chair, carapace d'insecte…).")]
        [SerializeField] private string _bulletHitSound = "bullet_hit_flesh";
        [Tooltip("Boucle qui suit l'ennemi (bourdonnement, cavalcade). Vide = aucune.")]
        [SerializeField] private string _moveLoopSound = "";

        private static readonly List<EnemyBase> ActiveEnemies = new List<EnemyBase>();

        private Health _health;
        private WeaponStatus _targetWeapon;
        private Vector3 _modelBaseScale = Vector3.one;
        private float _lastSeenTime = float.NegativeInfinity;
        private Camera _gameCamera;

        /// <summary>Son d'une balle du joueur qui le touche.</summary>
        public string BulletHitSound => _bulletHitSound;

        /// <summary>Boucle de <see cref="_moveLoopSound"/>, null s'il n'y en a pas. Les classes filles l'allument.</summary>
        protected GameSfxLoop MoveLoop { get; private set; }

        protected Transform Target { get; private set; }
        protected Collider2D TargetCollider { get; private set; }
        protected Rigidbody2D TargetBody { get; private set; }
        protected Health TargetHealth { get; private set; }
        protected float DetectionRange => _detectionRange;
        protected LayerMask SightBlockers => _sightBlockers;

        /// <summary>Vrai tant que l'ennemi sait (ou croit savoir) où est le joueur.</summary>
        public bool IsAlerted { get; private set; }

        /// <summary>Joueur vu en ce moment, à l'écran et en ligne de vue. L'entendre ne suffit pas.</summary>
        public bool CanSeeTarget { get; private set; }

        public bool IsDead => _health != null && _health.IsDead;

        // Toujours vrai si la contrainte d'écran est désactivée.
        protected bool IsOnScreen { get; private set; } = true;

        // Là où l'ennemi va chercher le joueur, ou vise à l'aveugle.
        protected Vector2 LastKnownTargetPosition { get; private set; }

        // Des yeux au centre du joueur, infinie sans cible valide.
        protected float DistanceToTarget { get; private set; } = float.PositiveInfinity;

        /// <summary>
        /// Identifiant stable d'un chargement du niveau à l'autre (nom et position d'origine, ou cachette d'origine).
        /// Sert à ne pas faire revenir, après une mort, les ennemis tués avant le dernier checkpoint.
        /// </summary>
        public string SpawnId { get; set; }

        /// <summary>Juste avant la destruction de l'ennemi.</summary>
        public static event Action<EnemyBase> AnyDied;

        protected bool HasTarget => Target != null && (TargetHealth == null || !TargetHealth.IsDead);

        // Le joueur recharge, manipule son arme ou subit un incident.
        protected bool PlayerBusy => _targetWeapon != null && _targetWeapon.IsBusy;

        protected Vector2 EyePosition => (Vector2)transform.position + Vector2.up * _eyeHeight;

        protected Vector2 TargetCenter => TargetCollider != null ? (Vector2)TargetCollider.bounds.center : (Vector2)Target.position;

        protected Vector2 TargetVelocity => TargetBody != null ? TargetBody.linearVelocity : Vector2.zero;

        protected virtual void Awake()
        {
            _health = GetComponent<Health>();
            _health.Died += OnDied;
            _health.Damaged += OnDamaged;

            if (_sightBlockers.value == 0)
            {
                _sightBlockers = LayerMask.GetMask("Ground");
            }

            if (_model != null)
            {
                _modelBaseScale = _model.localScale;
            }

            MoveLoop = GameSfxLoop.Attach(gameObject, _moveLoopSound, 1f, false);
        }

        /// <summary>Joue un son à la position de l'ennemi.</summary>
        protected void PlaySound(string sound, float volume = 1f)
        {
            GameSfx.Play(sound, transform.position, volume);
        }

        protected virtual void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                return;
            }

            Target = player.transform;
            TargetCollider = player.GetComponent<Collider2D>();
            TargetBody = player.GetComponent<Rigidbody2D>();
            TargetHealth = player.GetComponent<Health>();
            _targetWeapon = player.GetComponent<WeaponStatus>();
        }

        protected virtual void OnEnable()
        {
            ActiveEnemies.Add(this);
        }

        protected virtual void OnDisable()
        {
            ActiveEnemies.Remove(this);
        }

        // À appeler une fois par FixedUpdate, avant toute décision.
        protected void UpdatePerception()
        {
            IsOnScreen = !_requireOnScreen || IsInGameView(EyePosition);

            if (!HasTarget)
            {
                CanSeeTarget = false;
                IsAlerted = false;
                DistanceToTarget = float.PositiveInfinity;
                return;
            }

            Vector2 eye = EyePosition;
            Vector2 center = TargetCenter;
            DistanceToTarget = Vector2.Distance(eye, center);

            // Entendre le joueur tout près met en alerte, mais ne suffit pas pour l'attaquer : à travers un
            // plancher, l'ennemi tirerait dans le décor.
            CanSeeTarget = IsOnScreen && DistanceToTarget <= _detectionRange && HasLineOfSight(eye, center);
            bool heard = IsOnScreen && DistanceToTarget <= _hearingRange;

            if (CanSeeTarget || heard)
            {
                bool wasAlerted = IsAlerted;
                Alert(Target.position, !wasAlerted);
            }
            else if (IsAlerted && Time.time - _lastSeenTime > _memoryTime)
            {
                IsAlerted = false;
            }
        }

        private bool IsInGameView(Vector2 point)
        {
            if (_gameCamera == null)
            {
                _gameCamera = Camera.main;
            }

            if (_gameCamera == null || !_gameCamera.orthographic)
            {
                return true;
            }

            float halfHeight = _gameCamera.orthographicSize + _screenMargin;
            float halfWidth = _gameCamera.orthographicSize * _gameCamera.aspect + _screenMargin;
            Vector2 offset = point - (Vector2)_gameCamera.transform.position;
            return Mathf.Abs(offset.x) <= halfWidth && Mathf.Abs(offset.y) <= halfHeight;
        }

        protected bool HasLineOfSight(Vector2 from, Vector2 to)
        {
            return Physics2D.Linecast(from, to, _sightBlockers).collider == null;
        }

        public void Alert(Vector2 targetPosition, bool warnAllies)
        {
            if (IsDead)
            {
                return;
            }

            if (!IsAlerted && warnAllies && IsOnScreen)
            {
                PlaySound(_alertSound);
            }

            IsAlerted = true;
            _lastSeenTime = Time.time;
            LastKnownTargetPosition = targetPosition;

            if (!warnAllies || _allyAlertRadius <= 0f)
            {
                return;
            }

            float sqrRadius = _allyAlertRadius * _allyAlertRadius;
            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                EnemyBase ally = ActiveEnemies[i];
                if (ally != this && !ally.IsAlerted
                    && ((Vector2)(ally.transform.position - transform.position)).sqrMagnitude <= sqrRadius)
                {
                    // Pas de propagation en chaîne : seul celui qui a vu prévient.
                    ally.Alert(targetPosition, false);
                }
            }
        }

        /// <summary>Les ennemis à l'écran qui entendent le tir se mettent en alerte sur cette position.</summary>
        public static void ReportGunshot(Vector2 position)
        {
            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                EnemyBase enemy = ActiveEnemies[i];
                if (enemy._hearsGunshots && enemy.IsOnScreen && !enemy.CanSeeTarget)
                {
                    enemy.Alert(position, false);
                }
            }
        }

        // -1 = gauche, +1 = droite.
        protected void Face(float direction)
        {
            if (_model != null && direction != 0f)
            {
                _model.localRotation = Quaternion.Euler(0f, direction < 0f ? 180f : 0f, 0f);
            }
        }

        // Annonce visuelle d'une attaque : 0 = au repos, 1 = sur le point de partir.
        protected void SetTelegraph(float amount)
        {
            if (_model != null)
            {
                _model.localScale = _modelBaseScale * (1f + _telegraphScale * Mathf.Clamp01(amount));
            }
        }

        // Un tir encaissé révèle le joueur, même hors de portée de vue.
        protected virtual void OnDamaged(float amount)
        {
            if (!IsDead)
            {
                PlaySound(_hurtSound);
            }

            if (HasTarget)
            {
                Alert(Target.position, true);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HitOnContact(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            HitOnContact(collision.collider);
        }

        // Frelon et embusqué sont des triggers cinématiques : le joueur les traverse mais se blesse quand même.
        private void OnTriggerStay2D(Collider2D other)
        {
            HitOnContact(other);
        }

        private void HitOnContact(Collider2D other)
        {
            if (_contactDamage <= 0f || IsDead || TargetHealth == null || other != TargetCollider)
            {
                return;
            }

            // Sans effet pendant l'invulnérabilité : Health ignore le coup.
            TargetHealth.TakeDamage(_contactDamage, _contactDeathType, true, transform.position);
        }

        protected virtual void OnDied()
        {
            PlaySound(_deathSound);
            GameSfx.PlayDelayed(_bodyFallSound, transform.position, _bodyFallDelay);
            AnyDied?.Invoke(this);
            Destroy(gameObject);
        }
    }
}

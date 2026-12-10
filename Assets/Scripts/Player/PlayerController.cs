using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.Player
{
    /// <summary>
    /// Contrôleur de déplacement du personnage joueur (vue latérale, physique 2D).
    ///
    /// Responsabilités : déplacement horizontal, saut (coyote time, jump buffer, hauteur variable),
    /// accroupissement, détection du sol et descente à travers les plateformes one-way.
    ///
    /// Ce script ne gère QUE le mouvement. L'arme, le tir et la visée sont des systèmes
    /// indépendants (pilier de design n°1) : ils peuvent lire <see cref="FacingDirection"/>,
    /// <see cref="IsGrounded"/>, <see cref="IsCrouching"/> ou <see cref="Velocity"/>,
    /// mais ne doivent jamais piloter ce script.
    ///
    /// Les entrées sont lues dans Update, la physique est appliquée dans FixedUpdate.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        // ------------------------------------------------------------------
        // Réglages exposés dans l'Inspector
        // ------------------------------------------------------------------

        [Header("Entrées (Input System)")]
        [Tooltip("Action Vector2 de déplacement. Si vide, utilise 'Player/Move' des actions du projet.")]
        [SerializeField] private InputActionReference _moveAction;
        [Tooltip("Action bouton de saut. Si vide, utilise 'Player/Jump' des actions du projet.")]
        [SerializeField] private InputActionReference _jumpAction;
        [Tooltip("Action bouton d'accroupissement (Maj). Si vide, utilise 'Player/Crouch' des actions du projet.")]
        [SerializeField] private InputActionReference _crouchAction;
        [Tooltip("Seuil de l'axe vertical (vers le bas) au-delà duquel on considère que S est enfoncé.")]
        [SerializeField, Range(0.1f, 1f)] private float _downInputThreshold = 0.5f;

        [Header("Déplacement horizontal")]
        [Tooltip("Vitesse horizontale maximale (unités/s).")]
        [SerializeField] private float _moveSpeed = 8f;
        [Tooltip("Accélération au sol quand on appuie dans le sens du mouvement (unités/s²).")]
        [SerializeField] private float _groundAcceleration = 200f;
        [Tooltip("Décélération au sol quand on relâche ou qu'on fait demi-tour (unités/s²). Élevée = arrêt net.")]
        [SerializeField] private float _groundDeceleration = 260f;
        [Tooltip("Accélération en l'air (unités/s²) : contrôle aérien.")]
        [SerializeField] private float _airAcceleration = 140f;
        [Tooltip("Décélération en l'air quand on relâche ou qu'on fait demi-tour (unités/s²).")]
        [SerializeField] private float _airDeceleration = 120f;

        [Header("Saut")]
        [Tooltip("Hauteur atteinte avec un saut complet (unités).")]
        [SerializeField] private float _jumpHeight = 3.8f;
        [Tooltip("Temps pour atteindre le sommet d'un saut complet (s). Plus court = saut plus sec et plus lourd. " +
                 "La gravité et la vitesse de saut en sont déduites.")]
        [SerializeField] private float _timeToApex = 0.34f;
        [Tooltip("Durée de maintien d'Espace nécessaire pour obtenir le saut complet (s). " +
                 "Relâcher avant coupe la montée : plus le relâchement est tôt, plus le saut est court.")]
        [SerializeField, Range(0.02f, 0.4f)] private float _fullJumpHoldTime = 0.3f;
        [Tooltip("Multiplicateur de gravité en montée dès qu'Espace est relâché avant le saut complet. " +
                 "Plus élevé = le saut s'arrête plus vite après le relâchement.")]
        [SerializeField, Min(1f)] private float _shortJumpGravityMultiplier = 2.5f;
        [Tooltip("Part de la vitesse de montée gardée au relâchement d'Espace avant le saut complet. "
                 + "Bas = saut court plus net, et saut long réservé à un vrai maintien.")]
        [SerializeField, Range(0.1f, 1f)] private float _releaseVelocityFactor = 0.6f;
        [Tooltip("Multiplicateur de gravité à la retombée d'un saut court (le saut complet garde celui de la chute). "
                 + "Plus bas = petit saut moins sec, qui reste un peu en l'air.")]
        [SerializeField, Min(1f)] private float _shortJumpFallGravityMultiplier = 1.2f;
        [Tooltip("Durée pendant laquelle on peut encore sauter après avoir quitté le sol (s).")]
        [SerializeField, Range(0f, 0.3f)] private float _coyoteTime = 0.12f;
        [Tooltip("Jump buffer : un appui sur Saut fait juste avant d'atterrir est mémorisé pendant cette durée (s), " +
                 "le saut part dès que le joueur touche le sol. 0 = désactivé.")]
        [SerializeField, Range(0f, 0.3f)] private float _jumpBufferTime = 0.12f;

        [Header("Chute")]
        [Tooltip("Multiplicateur de gravité pendant la chute. Plus élevé = chute plus lourde.")]
        [SerializeField] private float _fallGravityMultiplier = 1.8f;
        [Tooltip("Vitesse de chute maximale (unités/s).")]
        [SerializeField] private float _maxFallSpeed = 26f;

        [Header("Accroupissement (Maj)")]
        [Tooltip("Hauteur de la hitbox accroupie, en proportion de la hauteur debout.")]
        [SerializeField, Range(0.2f, 1f)] private float _crouchHeightRatio = 0.55f;
        [Tooltip("Multiplicateur de vitesse horizontale quand on est accroupi. 1 = même vitesse.")]
        [SerializeField, Range(0f, 1f)] private float _crouchSpeedMultiplier = 0.5f;

        [Header("Détection du sol")]
        [Tooltip("Layers considérés comme du sol (sol principal ET plateformes one-way).")]
        [SerializeField] private LayerMask _groundLayer;
        [Tooltip("Largeur de la zone de détection, en proportion de la largeur du collider.")]
        [SerializeField, Range(0.1f, 1f)] private float _groundCheckWidthRatio = 0.9f;
        [Tooltip("Hauteur de la zone de détection sous les pieds (unités).")]
        [SerializeField] private float _groundCheckDepth = 0.08f;
        [Tooltip("Tolérance verticale pour considérer qu'on est AU-DESSUS d'une plateforme one-way (unités).")]
        [SerializeField] private float _oneWayTopTolerance = 0.06f;

        [Header("Descente des plateformes (touche S)")]
        [Tooltip("Durée minimale pendant laquelle la collision avec la plateforme quittée est ignorée (s).")]
        [SerializeField] private float _dropThroughDuration = 0.3f;

        [Header("Visuel")]
        [Tooltip("Transform retourné selon la direction et écrasé à l'accroupissement (enfant qui porte le sprite).")]
        [SerializeField] private Transform _visual;
        [Tooltip("Le personnage regarde toujours vers le viseur (souris), quel que soit le sens de la marche. " +
                 "Sinon, il regarde dans le sens du déplacement.")]
        [SerializeField] private bool _faceCrosshair = true;
        [Tooltip("Caméra qui affiche le personnage, pour placer la souris dans le monde. Vide = Camera.main.")]
        [SerializeField] private Camera _aimCamera;
        [Tooltip("Écart horizontal minimal entre le viseur et le personnage pour qu'il se retourne (unités).")]
        [SerializeField, Min(0f)] private float _facingDeadZone = 0.15f;

        // ------------------------------------------------------------------
        // API publique (lecture seule) pour les autres systèmes
        // ------------------------------------------------------------------

        /// <summary>Vrai si le joueur est posé sur un sol ou une plateforme.</summary>
        public bool IsGrounded => _isGrounded;

        /// <summary>Vrai si le joueur est accroupi (hitbox réduite).</summary>
        public bool IsCrouching => _isCrouching;

        /// <summary>Direction du regard : 1 = droite, -1 = gauche.</summary>
        public int FacingDirection => _facingDirection;

        /// <summary>Vitesse actuelle du Rigidbody2D.</summary>
        public Vector2 Velocity => _rigidbody.linearVelocity;

        /// <summary>Vrai pendant une descente à travers une plateforme.</summary>
        public bool IsDroppingThrough => _ignoredPlatforms.Count > 0;

        /// <summary>Milieu imposé par le niveau (eau…), null à l'air libre.</summary>
        public MovementMedium Medium => _medium;

        // ------------------------------------------------------------------
        // État interne
        // ------------------------------------------------------------------

        private Rigidbody2D _rigidbody;
        private BoxCollider2D _collider;
        private InputAction _move;
        private InputAction _jump;
        private InputAction _crouch;

        // Valeurs dérivées de _jumpHeight et _timeToApex (voir RecomputeJumpPhysics).
        private float _baseGravityScale;
        private float _jumpVelocity;

        // Entrées lues dans Update, consommées dans FixedUpdate.
        private float _horizontalInput;
        private bool _downHeldLastFrame;
        private bool _dropRequested;
        private bool _crouchHeld;
        private float _jumpBufferCounter;
        private bool _jumpHeld;
        private float _jumpPressTime;
        private float _jumpHoldDuration;

        // État du saut en cours.
        private bool _isJumping;
        private bool _jumpHeightDecided;
        private float _riseGravityMultiplier = 1f;
        private bool _shortHop;

        // État physique.
        private bool _isGrounded;
        private Collider2D _groundCollider;
        private float _coyoteCounter;
        private int _facingDirection = 1;
        private bool _isCrouching;

        // Dimensions de référence (debout) du collider et du visuel.
        private Vector2 _standingSize;
        private Vector2 _standingOffset;
        private Vector3 _visualBaseScale = Vector3.one;
        private Vector3 _visualBasePosition;

        // Plateformes dont la collision est actuellement ignorée (descente en cours).
        private readonly HashSet<Collider2D> _ignoredPlatforms = new HashSet<Collider2D>();

        // Buffers réutilisés pour éviter les allocations à chaque frame physique.
        private readonly List<Collider2D> _overlapHits = new List<Collider2D>(8);
        private ContactFilter2D _groundFilter;

        // Ralentissements imposés par le niveau ou les ennemis (zones de glu…), par source.
        private readonly Dictionary<object, float> _speedModifiers = new Dictionary<object, float>();
        private float _externalSpeedMultiplier = 1f;

        // Milieu imposé par le niveau (eau…) : null = réglages de l'Inspector tels quels.
        private MovementMedium _medium;

        // ------------------------------------------------------------------
        // Cycle de vie Unity
        // ------------------------------------------------------------------

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();

            // Réglages du Rigidbody2D adaptés à un personnage de plateforme.
            _rigidbody.freezeRotation = true;
            _rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            RecomputeJumpPhysics();
            _rigidbody.gravityScale = _baseGravityScale;

            _standingSize = _collider.size;
            _standingOffset = _collider.offset;
            if (_visual != null)
            {
                _visualBaseScale = _visual.localScale;
                _visualBasePosition = _visual.localPosition;
            }

            _move = ResolveAction(_moveAction, "Player/Move");
            _jump = ResolveAction(_jumpAction, "Player/Jump");
            _crouch = ResolveAction(_crouchAction, "Player/Crouch");

            if (_move == null || _jump == null || _crouch == null)
            {
                Debug.LogError($"{nameof(PlayerController)} : actions d'entrée introuvables (Move/Jump/Crouch).", this);
            }
        }

        private void OnEnable()
        {
            _move?.Enable();
            _jump?.Enable();
            _crouch?.Enable();

            // Désactivé en pleine descente (menu pause) : la plateforme reste ignorée et on reprend l'attente
            // ici. La réactiver tout de suite remonterait le joueur, encore dedans, sur la plateforme.
            _ignoredPlatforms.RemoveWhere(platform => platform == null);
            foreach (Collider2D platform in new List<Collider2D>(_ignoredPlatforms))
            {
                StartCoroutine(DropThroughRoutine(platform));
            }
        }

        private void OnDisable()
        {
            // Pas de Disable() sur les actions : ce sont celles du projet, partagées avec l'arme et l'UI.
            StopAllCoroutines();
        }

        private void OnValidate()
        {
            // Évite des valeurs absurdes saisies dans l'Inspector.
            _moveSpeed = Mathf.Max(0f, _moveSpeed);
            _groundAcceleration = Mathf.Max(0f, _groundAcceleration);
            _groundDeceleration = Mathf.Max(0f, _groundDeceleration);
            _airAcceleration = Mathf.Max(0f, _airAcceleration);
            _airDeceleration = Mathf.Max(0f, _airDeceleration);
            _jumpHeight = Mathf.Max(0.1f, _jumpHeight);
            _timeToApex = Mathf.Max(0.05f, _timeToApex);
            _shortJumpGravityMultiplier = Mathf.Max(1f, _shortJumpGravityMultiplier);
            _fallGravityMultiplier = Mathf.Max(1f, _fallGravityMultiplier);
            _maxFallSpeed = Mathf.Max(0.1f, _maxFallSpeed);
            _groundCheckDepth = Mathf.Max(0.01f, _groundCheckDepth);
            _dropThroughDuration = Mathf.Max(0f, _dropThroughDuration);

            // Permet d'ajuster le saut en Play mode depuis l'Inspector.
            if (Application.isPlaying && _rigidbody != null)
            {
                RecomputeJumpPhysics();
            }
        }

        private void Update()
        {
            ReadInput();
            UpdateVisual();
        }

        private void FixedUpdate()
        {
            CheckGround();
            UpdateCoyoteTime();

            HandleCrouch();
            HandleDropThrough();
            HandleJump();
            HandleHorizontalMovement();
            ApplyGravity();
        }

        // ------------------------------------------------------------------
        // Entrées (Update)
        // ------------------------------------------------------------------

        /// <summary>
        /// Lit les entrées une fois par frame et mémorise les appuis ponctuels
        /// pour qu'ils ne soient pas perdus si aucune frame physique ne tombe sur cette frame.
        /// </summary>
        private void ReadInput()
        {
            Vector2 move = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            _horizontalInput = move.x;

            _crouchHeld = _crouch != null && _crouch.IsPressed();

            // Saut : on mémorise l'appui (jump buffer) et l'instant de l'appui,
            // pour mesurer la durée de maintien même si le saut part plus tard (buffer).
            if (_jump != null && _jump.WasPressedThisFrame())
            {
                _jumpBufferCounter = _jumpBufferTime;
                _jumpPressTime = Time.time;
                _jumpHeld = true;
            }
            else
            {
                _jumpBufferCounter -= Time.deltaTime;
            }

            if (_jump != null && _jumpHeld && !_jump.IsPressed())
            {
                _jumpHeld = false;
                _jumpHoldDuration = Time.time - _jumpPressTime;
            }

            // Descente : on détecte le front montant de l'appui sur S (bas).
            bool downHeld = move.y <= -_downInputThreshold;
            if (downHeld && !_downHeldLastFrame)
            {
                _dropRequested = true;
            }
            _downHeldLastFrame = downHeld;
        }

        /// <summary>Retourne le visuel selon la direction et l'écrase quand on est accroupi.</summary>
        private void UpdateVisual()
        {
            if (_faceCrosshair)
            {
                // Souris hors de la vue du jeu (zone de l'arme) : on garde la dernière orientation.
                if (TryGetCrosshairWorldX(out float aimX) && Mathf.Abs(aimX - transform.position.x) > _facingDeadZone)
                {
                    _facingDirection = aimX > transform.position.x ? 1 : -1;
                }
            }
            else if (Mathf.Abs(_horizontalInput) > 0.01f)
            {
                _facingDirection = _horizontalInput > 0f ? 1 : -1;
            }

            if (_visual == null)
            {
                return;
            }

            float heightRatio = _isCrouching ? _crouchHeightRatio : 1f;

            Vector3 scale = _visualBaseScale;
            scale.x = Mathf.Abs(scale.x) * _facingDirection;
            scale.y *= heightRatio;
            _visual.localScale = scale;

            // On garde les pieds du visuel au même endroit en le descendant d'autant qu'il rétrécit.
            Vector3 position = _visualBasePosition;
            position.y -= _standingSize.y * (1f - heightRatio) * 0.5f;
            _visual.localPosition = position;
        }

        // ------------------------------------------------------------------
        // Physique (FixedUpdate)
        // ------------------------------------------------------------------

        /// <summary>
        /// Propulsion verticale par le décor (champignon) : le joueur monte d'environ <paramref name="height"/> mètres,
        /// avec la gravité normale du saut. Le contrôle aérien reste entier.
        /// </summary>
        public void Bounce(float height)
        {
            float gravity = Mathf.Abs(Physics2D.gravity.y) * _baseGravityScale;
            Vector2 velocity = _rigidbody.linearVelocity;
            velocity.y = Mathf.Sqrt(2f * gravity * Mathf.Max(0f, height));
            _rigidbody.linearVelocity = velocity;

            // Ni saut en cours (sa gravité de saut court ne doit pas freiner le rebond), ni saut mémorisé à rejouer.
            _isGrounded = false;
            _groundCollider = null;
            _coyoteCounter = 0f;
            _jumpBufferCounter = 0f;
            _isJumping = false;
            _shortHop = false;
            _rigidbody.gravityScale = _baseGravityScale;
        }

        /// <summary>
        /// Modifie la vitesse horizontale maximale tant que la source ne retire pas son effet (zone de glu, boue…).
        /// Réservé au niveau et aux ennemis : l'arme ne ralentit jamais le joueur (pilier de design n°1).
        /// Plusieurs sources se multiplient.
        /// </summary>
        public void SetSpeedModifier(object source, float multiplier)
        {
            _speedModifiers[source] = Mathf.Max(0f, multiplier);
            RecomputeSpeedMultiplier();
        }

        /// <summary>Retire l'effet posé par <see cref="SetSpeedModifier"/>.</summary>
        public void ClearSpeedModifier(object source)
        {
            if (_speedModifiers.Remove(source))
            {
                RecomputeSpeedMultiplier();
            }
        }

        /// <summary>
        /// Place le joueur dans un milieu (eau…) ou l'en sort (null). Réservé au niveau, comme
        /// <see cref="SetSpeedModifier"/>. Changer de milieu en plein saut garde la hauteur qu'il restait à monter.
        /// Rappeler avec le même milieu applique ses réglages modifiés (Inspector en Play mode).
        /// </summary>
        public void SetMedium(MovementMedium medium)
        {
            float previousGravity = Mathf.Abs(Physics2D.gravity.y) * _baseGravityScale;
            _medium = medium;
            RecomputeJumpPhysics();
            if (_rigidbody == null)
            {
                return;
            }

            // Hauteur restante h = v² / 2g : on la garde en adaptant la vitesse de montée à la nouvelle gravité.
            float gravity = Mathf.Abs(Physics2D.gravity.y) * _baseGravityScale;
            Vector2 velocity = _rigidbody.linearVelocity;
            if (velocity.y > 0f && previousGravity > 0.0001f)
            {
                velocity.y *= Mathf.Sqrt(gravity / previousGravity);
                _rigidbody.linearVelocity = velocity;
            }

            _rigidbody.gravityScale = _baseGravityScale;
        }

        private void RecomputeSpeedMultiplier()
        {
            _externalSpeedMultiplier = 1f;
            foreach (float multiplier in _speedModifiers.Values)
            {
                _externalSpeedMultiplier *= multiplier;
            }
        }

        /// <summary>
        /// Déduit la gravité et la vitesse de saut de la hauteur et du temps jusqu'au sommet :
        /// g = 2h / t², v = 2h / t. Bien plus simple à régler qu'une « force » et une « gravité ».
        /// Un milieu (eau) allonge t sans toucher h : le saut est plus lent, pas plus bas.
        /// </summary>
        private void RecomputeJumpPhysics()
        {
            float timeToApex = _timeToApex * (_medium != null ? _medium.TimeToApexMultiplier : 1f);
            float gravity = 2f * _jumpHeight / (timeToApex * timeToApex);
            _jumpVelocity = 2f * _jumpHeight / timeToApex;

            float worldGravity = Mathf.Abs(Physics2D.gravity.y);
            _baseGravityScale = worldGravity > 0.0001f ? gravity / worldGravity : 1f;
        }

        /// <summary>
        /// Détecte le sol avec un OverlapBox placé juste sous les pieds.
        /// Une plateforme one-way ne compte comme sol que si les pieds sont au-dessus d'elle
        /// (sinon on serait « au sol » en la traversant par le dessous).
        /// </summary>
        private void CheckGround()
        {
            _isGrounded = false;
            _groundCollider = null;

            Bounds bounds = _collider.bounds;
            float feetY = bounds.min.y;
            Vector2 boxCenter = new Vector2(bounds.center.x, feetY - _groundCheckDepth * 0.5f);
            Vector2 boxSize = new Vector2(bounds.size.x * _groundCheckWidthRatio, _groundCheckDepth);

            int count = OverlapGround(boxCenter, boxSize);
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = _overlapHits[i];

                // On ignore notre propre collider et les plateformes qu'on est en train de traverser.
                if (hit == _collider || _ignoredPlatforms.Contains(hit))
                {
                    continue;
                }

                // En montée par rapport à ce sol, on n'y est pas posé (évite d'accrocher une plateforme traversée en
                // sautant). Relatif : sur une plateforme qui monte, le joueur porté monte avec elle et reste au sol.
                Rigidbody2D groundBody = hit.attachedRigidbody;
                float groundSpeedY = groundBody != null ? groundBody.linearVelocity.y : 0f;
                if (_rigidbody.linearVelocity.y - groundSpeedY > 0.1f)
                {
                    continue;
                }

                if (IsOneWayPlatform(hit) && hit.bounds.max.y > feetY + _oneWayTopTolerance)
                {
                    continue;
                }

                _isGrounded = true;
                _groundCollider = hit;

                // On privilégie le sol solide si plusieurs colliders sont touchés.
                if (!IsOneWayPlatform(hit))
                {
                    break;
                }
            }

            // Atterrissage : le saut en cours est terminé.
            if (_isGrounded)
            {
                _isJumping = false;
                _shortHop = false;
            }
        }

        /// <summary>Recharge le coyote time au sol, le décompte en l'air.</summary>
        private void UpdateCoyoteTime()
        {
            if (_isGrounded)
            {
                _coyoteCounter = _coyoteTime;
            }
            else
            {
                _coyoteCounter -= Time.fixedDeltaTime;
            }
        }

        /// <summary>
        /// Accroupissement : uniquement au sol et tant que Maj est maintenu.
        /// On ne se relève que s'il y a la place au-dessus de la tête.
        /// </summary>
        private void HandleCrouch()
        {
            bool wantsToCrouch = _crouchHeld && _isGrounded;

            if (wantsToCrouch && !_isCrouching)
            {
                SetCrouching(true);
            }
            else if (!wantsToCrouch && _isCrouching && HasHeadroomToStand())
            {
                SetCrouching(false);
            }
        }

        /// <summary>Réduit ou restaure la hitbox en gardant les pieds au même endroit.</summary>
        private void SetCrouching(bool crouching)
        {
            _isCrouching = crouching;

            if (crouching)
            {
                float crouchHeight = _standingSize.y * _crouchHeightRatio;
                _collider.size = new Vector2(_standingSize.x, crouchHeight);
                _collider.offset = new Vector2(_standingOffset.x, _standingOffset.y - (_standingSize.y - crouchHeight) * 0.5f);
            }
            else
            {
                _collider.size = _standingSize;
                _collider.offset = _standingOffset;
            }
        }

        /// <summary>
        /// Vérifie qu'un sol solide ne bloque pas la tête si on se relève.
        /// Les plateformes one-way sont ignorées : on peut se relever à travers elles.
        /// </summary>
        private bool HasHeadroomToStand()
        {
            float feetY = _collider.bounds.min.y;
            const float skin = 0.02f;
            Vector2 center = new Vector2(_collider.bounds.center.x, feetY + _standingSize.y * 0.5f + skin);
            Vector2 size = new Vector2(_standingSize.x * 0.95f, _standingSize.y - skin * 2f);

            int count = OverlapGround(center, size);
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = _overlapHits[i];
                if (hit != _collider && !_ignoredPlatforms.Contains(hit) && !IsOneWayPlatform(hit))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Descente à travers une plateforme one-way : uniquement si on est posé dessus
        /// et que S vient d'être pressé. Le sol principal n'est pas concerné.
        /// </summary>
        private void HandleDropThrough()
        {
            if (!_dropRequested)
            {
                return;
            }
            _dropRequested = false;

            if (!_isGrounded || _groundCollider == null || !IsOneWayPlatform(_groundCollider))
            {
                return;
            }

            StartCoroutine(DropThroughRoutine(_groundCollider));

            // Pas de coyote time ni de saut mémorisé juste après une descente :
            // on ne doit pas pouvoir resauter sur la plateforme qu'on vient de quitter.
            _isGrounded = false;
            _groundCollider = null;
            _coyoteCounter = 0f;
            _jumpBufferCounter = 0f;
        }

        /// <summary>
        /// Ignore la collision avec la plateforme le temps de passer à travers,
        /// puis la réactive une fois le délai écoulé ET le joueur sorti de la plateforme.
        /// </summary>
        private IEnumerator DropThroughRoutine(Collider2D platform)
        {
            _ignoredPlatforms.Add(platform);
            Physics2D.IgnoreCollision(_collider, platform, true);

            yield return new WaitForSeconds(_dropThroughDuration);

            // Si le joueur chevauche encore la plateforme (chute lente), on attend qu'il en sorte
            // pour éviter qu'il ne soit repoussé vers le haut au moment de la réactivation.
            var waitPhysics = new WaitForFixedUpdate();
            while (platform != null && platform.enabled && _collider.Distance(platform).isOverlapped)
            {
                yield return waitPhysics;
            }

            if (platform != null)
            {
                Physics2D.IgnoreCollision(_collider, platform, false);
            }
            _ignoredPlatforms.Remove(platform);
        }

        /// <summary>
        /// Saut si un appui est mémorisé et qu'on est au sol ou dans le coyote time,
        /// puis décide de la hauteur du saut selon la durée de maintien d'Espace.
        /// </summary>
        private void HandleJump()
        {
            bool canJump = _isGrounded || _coyoteCounter > 0f;

            if (_jumpBufferCounter > 0f && canJump && !HeadBlocked())
            {
                Vector2 velocity = _rigidbody.linearVelocity;
                velocity.y = _jumpVelocity;
                _rigidbody.linearVelocity = velocity;

                // On consomme le saut : ni double saut via le coyote time, ni rejeu du buffer.
                _jumpBufferCounter = 0f;
                _coyoteCounter = 0f;
                _isGrounded = false;

                _isJumping = true;
                _jumpHeightDecided = false;
                _riseGravityMultiplier = 1f;
                _shortHop = false;
            }

            DecideJumpHeight();
        }

        /// <summary>
        /// Hauteur variable sans « cassure » de la courbe : au lieu de couper brutalement la vitesse,
        /// la gravité en montée est renforcée dès qu'Espace est relâché. La hauteur dépend donc de l'instant
        /// du relâchement (la montée déjà faite compte) ; appui ≥ _fullJumpHoldTime = saut complet.
        /// La décision est prise une seule fois par saut.
        /// </summary>
        private void DecideJumpHeight()
        {
            if (!_isJumping || _jumpHeightDecided)
            {
                return;
            }

            if (_jumpHeld)
            {
                // Maintenu assez longtemps : saut complet garanti, relâcher ensuite ne change plus rien.
                if (Time.time - _jumpPressTime >= _fullJumpHoldTime)
                {
                    _riseGravityMultiplier = 1f;
                    _jumpHeightDecided = true;
                }
                return;
            }

            // Relâché avant la durée de saut complet : la montée est freinée tout de suite.
            // Avant, la gravité était aussi atténuée selon la durée d'appui, en plus de la montée déjà faite :
            // un appui rapide (~0,08 s) donnait encore les trois quarts du saut complet.
            _riseGravityMultiplier = _shortJumpGravityMultiplier;
            _shortHop = true;
            Vector2 velocity = _rigidbody.linearVelocity;
            if (velocity.y > 0f)
            {
                velocity.y *= _releaseVelocityFactor;
                _rigidbody.linearVelocity = velocity;
            }

            _jumpHeightDecided = true;
        }

        /// <summary>Plafond solide juste au-dessus de la tête (ex. accroupi sous un bloc) : pas de saut.</summary>
        private bool HeadBlocked()
        {
            return _isCrouching && !HasHeadroomToStand();
        }

        /// <summary>
        /// Accélère vers la vitesse cible (contrôle total au sol comme en l'air).
        /// On distingue accélération et décélération : relâcher la touche ou faire demi-tour
        /// freine fort, ce qui évite l'effet « glissade ».
        /// </summary>
        private void HandleHorizontalMovement()
        {
            float maxSpeed = _isCrouching ? _moveSpeed * _crouchSpeedMultiplier : _moveSpeed;
            maxSpeed *= _externalSpeedMultiplier;
            if (_medium != null)
            {
                maxSpeed *= _medium.SpeedMultiplier;
            }
            float targetSpeed = _horizontalInput * maxSpeed;
            Vector2 velocity = _rigidbody.linearVelocity;

            // On accélère si on pousse dans le sens du mouvement (ou depuis l'arrêt), sinon on freine.
            bool speedingUp = Mathf.Abs(targetSpeed) > 0.01f
                              && (Mathf.Abs(velocity.x) < 0.01f || Mathf.Sign(targetSpeed) == Mathf.Sign(velocity.x));

            float rate = _isGrounded
                ? (speedingUp ? _groundAcceleration : _groundDeceleration)
                : (speedingUp ? _airAcceleration : _airDeceleration);
            if (_medium != null)
            {
                rate *= speedingUp ? _medium.AccelerationMultiplier : _medium.DecelerationMultiplier;
            }

            velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, rate * Time.fixedDeltaTime);
            _rigidbody.linearVelocity = velocity;
        }

        /// <summary>
        /// Gravité selon la phase : montée d'un saut (normale ou renforcée si saut court),
        /// chute (renforcée, pour la sensation de poids), et vitesse de chute plafonnée.
        /// </summary>
        private void ApplyGravity()
        {
            Vector2 velocity = _rigidbody.linearVelocity;
            float multiplier = 1f;

            if (velocity.y > 0f && _isJumping)
            {
                multiplier = _riseGravityMultiplier;
            }
            else if (velocity.y <= 0f && !_isGrounded)
            {
                _isJumping = false;
                multiplier = _medium != null ? _medium.FallGravityMultiplier
                    : _shortHop ? _shortJumpFallGravityMultiplier : _fallGravityMultiplier;
            }

            _rigidbody.gravityScale = _baseGravityScale * multiplier;

            float maxFallSpeed = _medium != null ? _medium.MaxFallSpeed : _maxFallSpeed;
            if (velocity.y < -maxFallSpeed)
            {
                velocity.y = -maxFallSpeed;
                _rigidbody.linearVelocity = velocity;
            }
        }

        // ------------------------------------------------------------------
        // Utilitaires
        // ------------------------------------------------------------------

        /// <summary>Position horizontale du viseur dans le monde ; faux si la souris est hors de la vue de la caméra.</summary>
        private bool TryGetCrosshairWorldX(out float worldX)
        {
            worldX = 0f;
            Camera cam = _aimCamera != null ? _aimCamera : Camera.main;
            if (cam == null || Mouse.current == null)
            {
                return false;
            }

            Vector2 screen = Mouse.current.position.ReadValue();
            if (!cam.pixelRect.Contains(screen))
            {
                return false;
            }

            Vector3 point = new Vector3(screen.x, screen.y, Mathf.Abs(cam.transform.position.z - transform.position.z));
            worldX = cam.ScreenToWorldPoint(point).x;
            return true;
        }

        /// <summary>OverlapBox sur les layers de sol, résultats dans _overlapHits.</summary>
        private int OverlapGround(Vector2 center, Vector2 size)
        {
            _groundFilter.useTriggers = false;
            _groundFilter.SetLayerMask(_groundLayer);
            return Physics2D.OverlapBox(center, size, 0f, _groundFilter, _overlapHits);
        }

        /// <summary>Une plateforme est « traversable » si elle a un PlatformEffector2D one-way actif.</summary>
        private static bool IsOneWayPlatform(Collider2D collider)
        {
            if (!collider.usedByEffector)
            {
                return false;
            }

            return collider.TryGetComponent(out PlatformEffector2D effector)
                   && effector.enabled
                   && effector.useOneWay;
        }

        /// <summary>Utilise la référence de l'Inspector, sinon l'action des actions du projet.</summary>
        private static InputAction ResolveAction(InputActionReference reference, string fallbackPath)
        {
            if (reference != null && reference.action != null)
            {
                return reference.action;
            }

            return InputSystem.actions != null ? InputSystem.actions.FindAction(fallbackPath) : null;
        }

        private void OnDrawGizmosSelected()
        {
            // Affiche la zone de détection du sol dans la vue Scene.
            Collider2D col = _collider != null ? _collider : GetComponent<Collider2D>();
            if (col == null)
            {
                return;
            }

            Bounds bounds = col.bounds;
            Vector3 center = new Vector3(bounds.center.x, bounds.min.y - _groundCheckDepth * 0.5f, 0f);
            Vector3 size = new Vector3(bounds.size.x * _groundCheckWidthRatio, _groundCheckDepth, 0f);

            Gizmos.color = Application.isPlaying && _isGrounded ? Color.green : Color.red;
            Gizmos.DrawWireCube(center, size);
        }
    }
}

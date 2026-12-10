using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.CameraSystem
{
    /// <summary>Sens de progression du niveau, privilégié par le cadrage de la caméra.</summary>
    public enum ScrollPriority
    {
        /// <summary>Aucun sens privilégié : zone morte et anticipation symétriques.</summary>
        None,
        /// <summary>Niveau qui se parcourt de gauche à droite (cas habituel).</summary>
        Right,
        /// <summary>Niveau qui se parcourt de droite à gauche.</summary>
        Left,
    }

    /// <summary>Sens de progression vertical, pour les niveaux qui se parcourent en montant (puits sous l'eau).</summary>
    public enum VerticalPriority
    {
        /// <summary>Niveau horizontal : zone morte verticale haute, la caméra bouge peu en hauteur.</summary>
        None,
        /// <summary>Niveau qui se parcourt en montant : la vue dégage le haut, sauf pendant une vraie chute.</summary>
        Up,
    }

    /// <summary>
    /// Caméra de suivi 2D (vue latérale, scrolling bidirectionnel), calibrée sur les proportions de JungleMap :
    /// - Zone morte horizontale + verticale : la caméra ne bouge pas sur les petits déplacements et les petits sauts.
    /// - Sens prioritaire : la zone morte s'allonge vers l'arrière et le cadrage reste tourné vers l'avant, là où sont
    ///   les ennemis. Un recul ne fait donc pas basculer la vue ; le scrolling arrière reste possible au bord de la zone.
    /// - Anticipation vers l'avant (look-ahead) : le cadrage se décale en proportion de la distance réellement poussée
    ///   contre un bord de la zone morte. La caméra ne bouge donc jamais quand le joueur est immobile, et un simple
    ///   aller-retour ne déclenche plus de balayage complet.
    /// - Bande de confort au sol : se poser sur une autre plateforme ne recadre que si le joueur sort de la bande,
    ///   et seulement du strict nécessaire (le sol et les étages voisins restent à l'écran).
    /// - Anticipation sur la chute rapide (fall look-down) : abaisse la caméra pour voir l'atterrissage, uniquement
    ///   sur une vraie chute (pas en descendant d'une plateforme à la suivante).
    /// - Bornes de niveau : empêche la caméra de montrer le vide hors de la map, quel que soit le ratio d'écran.
    /// - Screen shake léger découplé : appliqué par-dessus la position logique sans jamais perturber le suivi ni les zones mortes.
    /// </summary>
    [DefaultExecutionOrder(-50)] // avant les couches de parallaxe (ex. JungleMap)
    [RequireComponent(typeof(Camera))]
    public class PlaceholderCameraFollow : MonoBehaviour
    {
        [Tooltip("Cible suivie (le joueur).")]
        [SerializeField] private Transform _target;

        [Header("Horizontal (zone morte et scroll)")]
        [Tooltip("Sens de progression du niveau. La zone morte s'allonge du côté opposé et le cadrage reste tourné " +
                 "vers ce sens. None = comportement symétrique.")]
        [SerializeField] private ScrollPriority _scrollPriority = ScrollPriority.Right;
        [Tooltip("Largeur de la zone morte horizontale (unités).")]
        [SerializeField, Min(0f)] private float _deadZoneWidth = 3f;
        [Tooltip("Décalage horizontal de la zone morte par rapport à l'ancre caméra (unités).")]
        [SerializeField] private float _deadZoneOffsetX;
        [Tooltip("Marge ajoutée à la zone morte du côté opposé au sens prioritaire (unités) : le joueur peut reculer " +
                 "d'autant sans faire bouger la caméra. Ignoré sans sens prioritaire.")]
        [SerializeField, Min(0f)] private float _backwardDeadZoneExtra = 2f;
        [Tooltip("Temps d'amortissement du scrolling horizontal (s). 0 = suivi immédiat.")]
        [SerializeField, Min(0f)] private float _horizontalSmoothTime = 0.14f;
        [Tooltip("Adapte la zone morte et l'anticipation à la largeur réelle de la vue : les valeurs ci-dessus valent "
                 + "pour le ratio de référence, et rétrécissent sur une vue plus carrée (zone de jeu à côté de l'arme).")]
        [SerializeField] private bool _scaleWithAspect = true;
        [Tooltip("Ratio largeur / hauteur pour lequel les réglages horizontaux sont donnés.")]
        [SerializeField, Min(0.1f)] private float _referenceAspect = 16f / 9f;

        [Header("Anticipation vers l'avant (look-ahead)")]
        [Tooltip("Décalage de la caméra devant le joueur pour dégager le champ de vision (unités). 0 = désactivé.")]
        [SerializeField, Min(0f)] private float _lookAheadDistance = 2.2f;
        [Tooltip("Part de l'anticipation appliquée quand le joueur repart à contresens du sens prioritaire. " +
                 "0 = la vue se recentre seulement, 1 = elle bascule autant que vers l'avant. Ignoré sans sens prioritaire.")]
        [SerializeField, Range(0f, 1f)] private float _backwardLookAheadRatio;
        [Tooltip("Vitesse du recadrage, en fraction de la distance poussée contre le bord de la zone morte. " +
                 "0,5 = pendant le recadrage la caméra va 1,5 fois plus vite que le joueur. Plus bas = plus calme.")]
        [SerializeField, Range(0.05f, 2f)] private float _lookAheadCatchUp = 0.5f;

        [Header("Vertical (zone morte asymétrique et recentrage, calibré JungleMap)")]
        [Tooltip("Marge haute de la zone morte verticale au-dessus du niveau de référence (unités). " +
                 "À garder au moins égale à confort haut + hauteur de saut (2,6 + 3,2) pour qu'un saut ne fasse jamais " +
                 "bouger la caméra, et assez basse pour que le joueur reste sous le bord haut de l'écran.")]
        [SerializeField, Min(0f)] private float _verticalDeadZoneUp = 6f;
        [Tooltip("Marge basse de la zone morte verticale sous le joueur (unités). " +
                 "Plus courte que la marge haute pour suivre vite dès qu'on tombe d'une plateforme.")]
        [SerializeField, Min(0f)] private float _verticalDeadZoneDown = 1.6f;
        [Tooltip("Décalage vertical de la caméra au-dessus du centre de la zone morte (unités). " +
                 "1,6 garde les dangers sous les pieds (eau, épines) visibles tout en dégageant 2 étages au-dessus.")]
        [SerializeField] private float _verticalOffset = 1.6f;
        [Tooltip("Temps d'amortissement du suivi vertical (s). 0 = suivi immédiat.")]
        [SerializeField, Min(0f)] private float _verticalSmoothTime = 0.18f;
        [Tooltip("Recadre doucement la caméra en hauteur quand le joueur se pose hors de la bande de confort.")]
        [SerializeField] private bool _recenterOnGround = true;
        [Tooltip("Bande de confort au sol, vers le haut (unités) : se poser jusqu'à cette hauteur au-dessus du niveau " +
                 "de référence ne recadre pas. 0 = recentrage à chaque plateforme.")]
        [SerializeField, Min(0f)] private float _groundComfortUp = 2.6f;
        [Tooltip("Bande de confort au sol, vers le bas (unités). 0 = recentrage à chaque plateforme.")]
        [SerializeField, Min(0f)] private float _groundComfortDown = 1.6f;
        [Tooltip("Temps d'amortissement du recentrage vertical au sol (s).")]
        [SerializeField, Min(0f)] private float _groundRecenterSmoothTime = 0.30f;

        [Header("Niveau vertical (montée)")]
        [Tooltip("Up : niveau qui se parcourt en montant. La vue se cale sur le dernier sol touché, décalée vers le haut " +
                 "pour voir les plateformes au-dessus ; un saut ne la fait pas bouger (le sol reste à l'écran). Elle ne suit " +
                 "en l'air que si le joueur approche du bord, et ne regarde vers le bas que pendant une vraie chute. " +
                 "Remplace alors les réglages verticaux ci-dessus.")]
        [SerializeField] private VerticalPriority _verticalPriority = VerticalPriority.None;
        [Tooltip("Hauteur du centre de la vue au-dessus du sol où se tient le joueur (unités). Plus grand = plus de vue " +
                 "au-dessus mais moins sous ses pieds (la demi-hauteur de la vue vaut 6,75 en 1080p).")]
        [SerializeField] private float _upLookOffset = 2.2f;
        [Tooltip("En l'air, hauteur du joueur au-dessus du centre de la vue à partir de laquelle la caméra monte avec lui " +
                 "(unités). À garder au-dessus de hauteur de saut − décalage (3,2 − 2,2) : un saut sur place ne bouge rien.")]
        [SerializeField, Min(0f)] private float _upAirTopMargin = 2.8f;
        [Tooltip("Distance minimale entre le joueur et le bas de l'écran (unités) : la vue descend pour la respecter.")]
        [SerializeField, Min(0f)] private float _upBottomMargin = 2.5f;
        [Tooltip("Hauteur du centre de la vue par rapport au joueur pendant une chute (unités, négatif = vue sous le joueur).")]
        [SerializeField] private float _upFallLookOffset = -1.5f;
        [Tooltip("Vitesse de descente minimale (unités/s, valeur positive) pour parler de chute.")]
        [SerializeField, Min(0.1f)] private float _upFallSpeedThreshold = 5f;
        [Tooltip("Distance sous le dernier sol touché (unités) avant de parler de chute : retomber d'un saut " +
                 "ne fait donc jamais regarder vers le bas.")]
        [SerializeField, Min(0f)] private float _upFallMinDrop = 2f;
        [Tooltip("Temps du recadrage sur un nouveau sol (s).")]
        [SerializeField, Min(0.01f)] private float _upGroundRecenterSmoothTime = 0.35f;
        [Tooltip("Temps de bascule de la vue vers le bas en début de chute (s).")]
        [SerializeField, Min(0.01f)] private float _upFallEnterSmoothTime = 0.25f;
        [Tooltip("Temps de retour de la vue vers le haut après la chute (s).")]
        [SerializeField, Min(0.01f)] private float _upFallExitSmoothTime = 0.5f;

        [Header("Anticipation sur la chute rapide")]
        [Tooltip("Décalage maximal vers le bas pendant une vraie chute sous la zone morte (unités). 0 = désactivé.")]
        [SerializeField, Min(0f)] private float _fallLookDownDistance = 2.5f;
        [Tooltip("Vitesse verticale descendante minimale (unités/s, valeur positive) pour déclencher l'anticipation.")]
        [SerializeField, Min(0.1f)] private float _fallSpeedThreshold = 10f;
        [Tooltip("Distance de chute sous la zone morte (unités) avant que l'anticipation se déclenche. " +
                 "Évite le coup de caméra vers le bas quand on descend simplement d'une plateforme.")]
        [SerializeField, Min(0f)] private float _fallLookDownMinDrop = 3f;
        [Tooltip("Temps d'amortissement à l'entrée en chute rapide (s).")]
        [SerializeField, Min(0.01f)] private float _fallEnterSmoothTime = 0.18f;
        [Tooltip("Temps de retour au cadrage normal après l'atterrissage (s).")]
        [SerializeField, Min(0.01f)] private float _fallExitSmoothTime = 0.32f;

        [Header("Bornes de niveau")]
        [Tooltip("Empêche la caméra de dépasser les bords du niveau (calculé selon la taille réelle de la vue).")]
        [SerializeField] private bool _useBounds = true;
        [Tooltip("Collider optionnel définissant les bords du niveau (prioritaire sur Bounds Min/Max s'il est renseigné).")]
        [SerializeField] private Collider2D _boundsCollider;
        [Tooltip("Coin bas-gauche visible du niveau (unités monde). TestController : (-21, -6.5) ; JungleMap : (-16, -7.25).")]
        [SerializeField] private Vector2 _boundsMin = new Vector2(-21f, -6.5f);
        [Tooltip("Coin haut-droit visible du niveau (unités monde). TestController : (41, 11.5) ; JungleMap : (172, 18).")]
        [SerializeField] private Vector2 _boundsMax = new Vector2(41f, 11.5f);

        [Header("Screen shake sur dégât (découplé)")]
        [Tooltip("Active ou coupe le tremblement lorsqu'on encaisse un coup.")]
        [SerializeField] private bool _shakeEnabled = true;
        [Tooltip("Amplitude maximale du tremblement à trauma = 1 (unités).")]
        [SerializeField, Min(0f)] private float _hitShakeAmplitude = 0.45f;
        [Tooltip("Fréquence de vibration du bruit de Perlin (Hz).")]
        [SerializeField, Min(0.1f)] private float _shakeFrequency = 28f;
        [Tooltip("Vitesse de décroissance du trauma (unités/s). Plus élevé = secousse plus courte.")]
        [SerializeField, Min(0.1f)] private float _traumaDecay = 2.2f;
        [Tooltip("Vitesse de retour d'un éventuel recul directionnel.")]
        [SerializeField, Min(1f)] private float _kickReturnSpeed = 18f;
        [Tooltip("Trauma appliqué automatiquement quand le joueur (composant Health) se prend un coup.")]
        [SerializeField, Range(0f, 1f)] private float _hitShakeTrauma = 0.85f;

        private Camera _camera;
        private PlayerController _playerController;
        private Health _targetHealth;
        private Vector3 _basePosition;
        private float _anchorX;
        private float _anchorY;
        private float _currentLookAhead;
        private float _airDropDistance;
        private float _currentFallOffset;
        private float _fallOffsetVelocity;
        private float _horizontalVelocity;
        private float _verticalVelocity;
        private float _groundRecenterVelocity;
        private float _prevTargetY;
        private float _trauma;
        private float _shakeSeedX;
        private float _shakeSeedY;
        private Vector2 _kickOffset;
        private bool _initialized;
        private float _currentUpOffset;
        private float _upOffsetVelocity;
        private float _lastGroundY;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _shakeSeedX = Random.Range(0f, 100f);
            _shakeSeedY = _shakeSeedX + 37.3f;
        }

        private void Start()
        {
            InitializeFromTarget();
        }

        private void OnDestroy()
        {
            if (_targetHealth != null)
            {
                _targetHealth.Damaged -= OnTargetDamaged;
            }
        }

        /// <summary>Ajoute du trauma (0..1) pour déclencher un screen shake découplé (tir, explosion, impact).</summary>
        public void AddTrauma(float amount)
        {
            if (!_shakeEnabled || amount <= 0f)
            {
                return;
            }

            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        /// <summary>
        /// Ajoute un screen shake avec un léger recul directionnel (ex. direction opposée au tir).
        /// </summary>
        public void AddImpulse(Vector2 kickDirection, float trauma, float kickDistance = 0f)
        {
            if (!_shakeEnabled)
            {
                return;
            }

            if (trauma > 0f)
            {
                _trauma = Mathf.Clamp01(_trauma + trauma);
            }

            if (kickDistance > 0f && kickDirection.sqrMagnitude > 0.0001f)
            {
                _kickOffset += kickDirection.normalized * kickDistance;
                float maxKick = Mathf.Max(_hitShakeAmplitude, kickDistance * 1.5f);
                if (_kickOffset.magnitude > maxKick)
                {
                    _kickOffset = _kickOffset.normalized * maxKick;
                }
            }
        }

        private void OnTargetDamaged(float _)
        {
            if (_hitShakeTrauma > 0f)
            {
                AddTrauma(_hitShakeTrauma);
            }
        }

        private void InitializeFromTarget()
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            if (_target == null)
            {
                _basePosition = transform.position;
                _anchorX = _basePosition.x;
                _anchorY = _basePosition.y;
                return;
            }

            _target.TryGetComponent(out _playerController);
            if (_targetHealth != null)
            {
                _targetHealth.Damaged -= OnTargetDamaged;
            }
            if (_target.TryGetComponent(out _targetHealth))
            {
                _targetHealth.Damaged += OnTargetDamaged;
            }

            _anchorX = _target.position.x - _deadZoneOffsetX * HorizontalScale;
            _currentUpOffset = _upLookOffset;
            _upOffsetVelocity = 0f;
            _lastGroundY = _target.position.y;
            _anchorY = _target.position.y + (_verticalPriority == VerticalPriority.Up ? _upLookOffset : _verticalOffset);
            _prevTargetY = _target.position.y;
            _currentLookAhead = GetInitialLookAhead();
            _airDropDistance = 0f;
            _currentFallOffset = 0f;

            Vector3 pos = transform.position;
            pos.x = _anchorX + _currentLookAhead;
            pos.y = _anchorY;
            _basePosition = ClampToBounds(pos);
            transform.position = _basePosition;
            _initialized = true;
        }

        private void LateUpdate()
        {
            if (_target == null)
            {
                return;
            }

            if (!_initialized)
            {
                InitializeFromTarget();
            }

            // On repart toujours de _basePosition (sans shake) pour que le tremblement ne perturbe jamais le suivi.
            Vector3 position = _basePosition;
            Vector3 target = _target.position;
            float dt = Time.deltaTime;

            // --- Horizontal : la zone morte ne se déplace que lorsque le joueur pousse un de ses bords ---
            GetDeadZoneEdges(out float zoneLeft, out float zoneRight);
            float relativeX = target.x - _anchorX;
            float pushX = 0f;
            if (relativeX > zoneRight)
            {
                pushX = relativeX - zoneRight;
            }
            else if (relativeX < zoneLeft)
            {
                pushX = relativeX - zoneLeft;
            }
            _anchorX += pushX;

            // Le cadrage se décale en proportion de la distance poussée, jamais avec le temps : la caméra reste
            // immobile quand le joueur l'est, et un aller-retour court ne déclenche pas de balayage complet.
            GetLookAheadRange(out float lookMin, out float lookMax);
            _currentLookAhead = Mathf.Clamp(_currentLookAhead + pushX * _lookAheadCatchUp, lookMin, lookMax);

            float desiredX = _anchorX + _currentLookAhead;

            // --- Vertical : bande de confort au sol + zone morte en l'air ---
            bool isGrounded = _playerController != null && _playerController.IsGrounded;
            float desiredY;
            if (_verticalPriority == VerticalPriority.Up)
            {
                desiredY = FollowUpward(target.y, isGrounded, dt);
            }
            else
            {
                float groundCorrection = 0f;
                if (_recenterOnGround && isGrounded)
                {
                    // Au sol, on ne recadre que si le joueur est sorti de la bande, et seulement jusqu'à son bord :
                    // passer d'une plateforme à sa voisine ne fait plus monter et descendre la caméra.
                    float groundDeltaY = target.y - (_anchorY - _verticalOffset);
                    if (groundDeltaY > _groundComfortUp)
                    {
                        groundCorrection = groundDeltaY - _groundComfortUp;
                    }
                    else if (groundDeltaY < -_groundComfortDown)
                    {
                        groundCorrection = groundDeltaY + _groundComfortDown;
                    }
                }

                if (groundCorrection != 0f)
                {
                    float groundTargetY = _anchorY + groundCorrection;
                    _anchorY = _groundRecenterSmoothTime > 0f
                        ? Mathf.SmoothDamp(_anchorY, groundTargetY, ref _groundRecenterVelocity, _groundRecenterSmoothTime)
                        : groundTargetY;
                }
                else
                {
                    _groundRecenterVelocity = 0f;
                }

                float velocityY = _playerController != null
                    ? _playerController.Velocity.y
                    : (dt > 0.0001f ? (target.y - _prevTargetY) / dt : 0f);
                _prevTargetY = target.y;

                // La distance de chute se compte sur une seule descente : elle repart de zéro au sol ou dès qu'on remonte.
                if (isGrounded || velocityY > 0f)
                {
                    _airDropDistance = 0f;
                }

                float zoneRefY = _anchorY - _verticalOffset;
                float deltaY = target.y - zoneRefY;
                if (deltaY > _verticalDeadZoneUp)
                {
                    _anchorY += deltaY - _verticalDeadZoneUp;
                }
                else if (deltaY < -_verticalDeadZoneDown)
                {
                    float drop = deltaY + _verticalDeadZoneDown;
                    _anchorY += drop;
                    if (!isGrounded)
                    {
                        _airDropDistance -= drop;
                    }
                }

                // --- Anticipation sur la chute rapide (uniquement sur une vraie chute sous la zone morte) ---
                bool fallingFast = !isGrounded
                    && velocityY <= -_fallSpeedThreshold
                    && _airDropDistance >= _fallLookDownMinDrop
                    && _fallLookDownDistance > 0f;
                float targetFallOffset = fallingFast ? -_fallLookDownDistance : 0f;
                float fallSmooth = fallingFast ? _fallEnterSmoothTime : _fallExitSmoothTime;
                _currentFallOffset = Mathf.SmoothDamp(_currentFallOffset, targetFallOffset, ref _fallOffsetVelocity, fallSmooth);

                desiredY = _anchorY + _currentFallOffset;
            }

            // Clamp de la cible avant le lissage : évite d'accumuler de la vitesse contre un mur et amortit l'arrêt en bord de map.
            Vector3 clampedTarget = ClampToBounds(new Vector3(desiredX, desiredY, position.z));
            position.x = _horizontalSmoothTime > 0f
                ? Mathf.SmoothDamp(position.x, clampedTarget.x, ref _horizontalVelocity, _horizontalSmoothTime)
                : clampedTarget.x;
            position.y = _verticalSmoothTime > 0f
                ? Mathf.SmoothDamp(position.y, clampedTarget.y, ref _verticalVelocity, _verticalSmoothTime)
                : clampedTarget.y;

            _basePosition = ClampToBounds(position);

            // --- Screen shake découplé : additionné uniquement à l'écriture finale ---
            Vector2 shakeOffset = EvaluateShakeOffset(dt);
            transform.position = _basePosition + new Vector3(shakeOffset.x, shakeOffset.y, 0f);
        }

        /// <summary>
        /// Suivi vertical d'un niveau qui se parcourt en montant. La vue se cale, décalée vers le haut, sur le dernier sol
        /// touché : un saut sur place ne la bouge pas. Elle ne suit en l'air que pour garder le joueur dans le cadre, et ne
        /// bascule vers le bas que pendant une vraie chute (plus bas que le dernier sol touché, et vite).
        /// </summary>
        private float FollowUpward(float targetY, bool isGrounded, float dt)
        {
            float velocityY = _playerController != null
                ? _playerController.Velocity.y
                : (dt > 0.0001f ? (targetY - _prevTargetY) / dt : 0f);
            _prevTargetY = targetY;

            if (isGrounded)
            {
                _lastGroundY = targetY;
            }

            bool falling = !isGrounded && velocityY <= -_upFallSpeedThreshold && targetY < _lastGroundY - _upFallMinDrop;
            _currentUpOffset = Mathf.SmoothDamp(_currentUpOffset, falling ? _upFallLookOffset : _upLookOffset,
                ref _upOffsetVelocity, falling ? _upFallEnterSmoothTime : _upFallExitSmoothTime);

            // Cadrage sur le dernier sol touché (le saut ne compte pas), ou sur le joueur pendant une chute.
            float wanted = (falling ? targetY : _lastGroundY) + _currentUpOffset;
            _anchorY = Mathf.SmoothDamp(_anchorY, wanted, ref _groundRecenterVelocity, _upGroundRecenterSmoothTime);

            // Le joueur ne sort jamais du cadre : la vue monte s'il approche du haut (geyser, rebond), descend s'il
            // approche du bas.
            float halfHeight = _camera != null && _camera.orthographic ? _camera.orthographicSize : 6.75f;
            float bottomLimit = Mathf.Max(0f, halfHeight - _upBottomMargin);
            if (targetY > _anchorY + _upAirTopMargin)
            {
                _anchorY = targetY - _upAirTopMargin;
                _groundRecenterVelocity = Mathf.Max(0f, _groundRecenterVelocity);
            }
            else if (targetY < _anchorY - bottomLimit)
            {
                _anchorY = targetY + bottomLimit;
                _groundRecenterVelocity = Mathf.Min(0f, _groundRecenterVelocity);
            }

            // Ancre gardée dans les bornes : en haut du niveau, la redescente ne garde pas d'avance invisible.
            _anchorY = ClampToBounds(new Vector3(transform.position.x, _anchorY, 0f)).y;
            return _anchorY;
        }

        /// <summary>Facteur appliqué aux réglages horizontaux : largeur de la vue rapportée à celle du ratio de référence.</summary>
        private float HorizontalScale
        {
            get
            {
                if (!_scaleWithAspect || _camera == null || _camera.aspect <= 0f)
                {
                    return 1f;
                }

                return Mathf.Clamp(_camera.aspect / _referenceAspect, 0.3f, 2f);
            }
        }

        private float LookAheadDistance => _lookAheadDistance * HorizontalScale;

        /// <summary>
        /// Bords de la zone morte horizontale, relatifs à l'ancre. Avec un sens prioritaire, la zone s'allonge
        /// vers l'arrière : reculer face aux ennemis ne déplace pas la caméra.
        /// </summary>
        private void GetDeadZoneEdges(out float left, out float right)
        {
            float scale = HorizontalScale;
            float halfWidth = _deadZoneWidth * 0.5f * scale;
            left = _deadZoneOffsetX * scale - halfWidth;
            right = _deadZoneOffsetX * scale + halfWidth;

            if (_scrollPriority == ScrollPriority.Right)
            {
                left -= _backwardDeadZoneExtra * scale;
            }
            else if (_scrollPriority == ScrollPriority.Left)
            {
                right += _backwardDeadZoneExtra * scale;
            }
        }

        /// <summary>Plage du décalage d'anticipation (unités monde). Réduite du côté arrière avec un sens prioritaire.</summary>
        private void GetLookAheadRange(out float min, out float max)
        {
            min = -LookAheadDistance;
            max = LookAheadDistance;

            if (_scrollPriority == ScrollPriority.Right)
            {
                min *= _backwardLookAheadRatio;
            }
            else if (_scrollPriority == ScrollPriority.Left)
            {
                max *= _backwardLookAheadRatio;
            }
        }

        /// <summary>Cadrage de départ : tourné vers le sens prioritaire, sinon vers là où regarde le joueur.</summary>
        private float GetInitialLookAhead()
        {
            switch (_scrollPriority)
            {
                case ScrollPriority.Right:
                    return LookAheadDistance;
                case ScrollPriority.Left:
                    return -LookAheadDistance;
                default:
                    int facing = _playerController != null ? _playerController.FacingDirection : 1;
                    return facing < 0 ? -LookAheadDistance : LookAheadDistance;
            }
        }

        private Vector2 EvaluateShakeOffset(float dt)
        {
            if (!_shakeEnabled)
            {
                _trauma = 0f;
                _kickOffset = Vector2.zero;
                return Vector2.zero;
            }

            Vector2 offset = _kickOffset;
            if (_kickOffset.sqrMagnitude > 0.000001f)
            {
                _kickOffset = Vector2.Lerp(_kickOffset, Vector2.zero, 1f - Mathf.Exp(-_kickReturnSpeed * dt));
            }
            else
            {
                _kickOffset = Vector2.zero;
            }

            if (_trauma > 0f)
            {
                float strength = _trauma * _trauma * _hitShakeAmplitude;
                // Temps de jeu : en pause, la secousse se fige avec le reste au lieu de trembler derrière le menu.
                float t = Time.time * _shakeFrequency;
                float nx = Mathf.PerlinNoise(_shakeSeedX, t) * 2f - 1f;
                float ny = Mathf.PerlinNoise(_shakeSeedY, t) * 2f - 1f;
                offset.x += nx * strength;
                offset.y += ny * strength;
                _trauma = Mathf.Max(0f, _trauma - _traumaDecay * dt);
            }

            return offset;
        }

        private bool TryGetWorldBounds(out Vector2 min, out Vector2 max)
        {
            if (!_useBounds && _boundsCollider == null)
            {
                min = Vector2.zero;
                max = Vector2.zero;
                return false;
            }

            if (_boundsCollider != null)
            {
                Bounds b = _boundsCollider.bounds;
                min = b.min;
                max = b.max;
                return true;
            }

            min = new Vector2(Mathf.Min(_boundsMin.x, _boundsMax.x), Mathf.Min(_boundsMin.y, _boundsMax.y));
            max = new Vector2(Mathf.Max(_boundsMin.x, _boundsMax.x), Mathf.Max(_boundsMin.y, _boundsMax.y));
            return true;
        }

        private Vector3 ClampToBounds(Vector3 position)
        {
            if (!TryGetWorldBounds(out Vector2 min, out Vector2 max))
            {
                return position;
            }

            float halfH = _camera != null && _camera.orthographic ? _camera.orthographicSize : 0f;
            float halfW = _camera != null ? halfH * _camera.aspect : 0f;

            float minCamX = min.x + halfW;
            float maxCamX = max.x - halfW;
            position.x = minCamX <= maxCamX
                ? Mathf.Clamp(position.x, minCamX, maxCamX)
                : (min.x + max.x) * 0.5f;

            float minCamY = min.y + halfH;
            float maxCamY = max.y - halfH;
            position.y = minCamY <= maxCamY
                ? Mathf.Clamp(position.y, minCamY, maxCamY)
                : (min.y + max.y) * 0.5f;

            return position;
        }

        private void OnDrawGizmosSelected()
        {
            // Hors Play mode, la caméra est supposée cadrée comme au départ : l'ancre se déduit de sa position.
            bool live = Application.isPlaying && _initialized;
            float look = live ? _currentLookAhead : GetInitialLookAhead();
            float fall = live ? _currentFallOffset : 0f;
            float ax = live ? _anchorX : transform.position.x - look;
            float ay = live ? _anchorY : transform.position.y;

            // Zone morte réelle (horizontale asymétrique selon le sens prioritaire + verticale en l'air).
            GetDeadZoneEdges(out float zoneLeft, out float zoneRight);
            float zoneWidth = Mathf.Max(0.1f, zoneRight - zoneLeft);
            float zoneMidX = ax + (zoneLeft + zoneRight) * 0.5f;
            float refY = ay - _verticalOffset;

            float zoneHeight = Mathf.Max(0.1f, _verticalDeadZoneUp + _verticalDeadZoneDown);
            float zoneMidY = refY + (_verticalDeadZoneUp - _verticalDeadZoneDown) * 0.5f;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(new Vector3(zoneMidX, zoneMidY, 0f), new Vector3(zoneWidth, zoneHeight, 0f));

            // Bande de confort au sol : se poser à l'intérieur ne recadre pas la caméra.
            if (_recenterOnGround)
            {
                float comfortHeight = Mathf.Max(0.1f, _groundComfortUp + _groundComfortDown);
                float comfortMidY = refY + (_groundComfortUp - _groundComfortDown) * 0.5f;
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(new Vector3(zoneMidX, comfortMidY, 0f), new Vector3(zoneWidth, comfortHeight, 0f));
            }

            // Sens prioritaire : trait partant du bord avant de la zone morte.
            if (_scrollPriority != ScrollPriority.None)
            {
                bool toRight = _scrollPriority == ScrollPriority.Right;
                float frontX = ax + (toRight ? zoneRight : zoneLeft);
                float tipX = frontX + (toRight ? 1.5f : -1.5f);
                float backX = frontX + (toRight ? 1.1f : -1.1f);
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(new Vector3(frontX, refY, 0f), new Vector3(tipX, refY, 0f));
                Gizmos.DrawLine(new Vector3(tipX, refY, 0f), new Vector3(backX, refY + 0.3f, 0f));
                Gizmos.DrawLine(new Vector3(tipX, refY, 0f), new Vector3(backX, refY - 0.3f, 0f));
            }

            // Repère du point visé par la caméra (avec décalage vertical, look-ahead et chute rapide).
            Vector3 focus = new Vector3(ax + look, ay + fall, 0f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(focus, 0.25f);

            // Bornes visibles du niveau.
            if (TryGetWorldBounds(out Vector2 min, out Vector2 max))
            {
                Gizmos.color = new Color(1f, 0.85f, 0.15f, 0.85f);
                Vector3 boundsCenter = new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f);
                Vector3 boundsSize = new Vector3(max.x - min.x, max.y - min.y, 0f);
                Gizmos.DrawWireCube(boundsCenter, boundsSize);
            }
        }
    }
}

using RackAndRun.Combat;
using UnityEngine;

namespace RackAndRun.Enemies
{
    /// <summary>
    /// Unité de soutien volante, qui gêne plus qu'elle ne tue. Elle tient un poste au-dessus du combat, à portée de tir
    /// du joueur, et lance devant lui des charges qui laissent des zones au sol (feu, glu) pour lui couper la route.
    /// Corps cinématique et collider trigger : elle ne pousse pas le joueur et traverse le décor.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class FlyingSupport : EnemyBase
    {
        [Header("Poste de vol")]
        [Tooltip("Altitude du poste au-dessus du joueur (ou du point de départ au repos) (m).")]
        [SerializeField] private float _hoverHeight = 4f;
        [Tooltip("Distance horizontale au joueur quand elle prend un nouveau poste (m).")]
        [SerializeField, Min(0f)] private float _standoffDistance = 4f;
        [Tooltip("Elle ne change de poste que si le joueur s'éloigne de plus de cette distance horizontale (m).")]
        [SerializeField, Min(0f)] private float _repositionDistance = 7f;
        [Tooltip("Elle ne change d'altitude que si le joueur monte ou descend de plus de cette hauteur (m).")]
        [SerializeField, Min(0f)] private float _repositionHeight = 2.5f;
        [Tooltip("Vitesse de déplacement vers son poste (m/s). Lente : elle reste une cible facile à suivre.")]
        [SerializeField, Min(0f)] private float _cruiseSpeed = 3f;
        [SerializeField, Min(0.1f)] private float _acceleration = 12f;
        [Tooltip("Hauteur minimale gardée au-dessus du sol survolé (m).")]
        [SerializeField, Min(0f)] private float _groundClearance = 2.5f;
        [Tooltip("Layers du sol. Vide = layer « Ground ».")]
        [SerializeField] private LayerMask _groundLayer;
        [Tooltip("Amplitude du flottement vertical (m).")]
        [SerializeField, Min(0f)] private float _bobAmplitude = 0.2f;
        [SerializeField, Min(0f)] private float _bobFrequency = 2f;

        [Header("Lancer")]
        [Tooltip("Charges lancées, à tour de rôle. Chacune décide de ce qu'elle laisse au sol.")]
        [SerializeField] private LobbedProjectile[] _payloads;
        [SerializeField] private float _payloadDamage = 1f;
        [Tooltip("Délai entre deux lancers (s).")]
        [SerializeField, Min(0.1f)] private float _dropCooldown = 5f;
        [Tooltip("Délai avant le premier lancer une fois en alerte (s).")]
        [SerializeField, Min(0f)] private float _firstDropDelay = 1.5f;
        [Tooltip("Temps de préparation visible avant le lancer (s).")]
        [SerializeField, Min(0f)] private float _windupTime = 0.7f;
        [Tooltip("Durée du vol de la charge (s). Plus long = plus de temps pour sortir de la zone visée.")]
        [SerializeField, Min(0.2f)] private float _throwFlightTime = 0.9f;
        [Tooltip("Distance horizontale maximale du point visé (m).")]
        [SerializeField, Min(0f)] private float _throwRange = 9f;
        [Tooltip("Multiplicateur du délai pendant que le joueur manipule son arme (< 1 = harcèle davantage).")]
        [SerializeField, Min(0.1f)] private float _busyCooldownMultiplier = 0.75f;
        [Tooltip("Charge imposée pendant que le joueur manipule son arme (indice dans la liste), par exemple " +
                 "une charge qui gêne sans blesser. -1 = alternance normale.")]
        [SerializeField, Min(-1)] private int _busyPayloadIndex = -1;
        [Tooltip("Anticipation du déplacement du joueur : 0 = vise sur lui, 1 = vise là où il sera.")]
        [SerializeField, Range(0f, 1.5f)] private float _leadFactor = 1f;
        [Tooltip("Point de départ de la charge par rapport au pivot.")]
        [SerializeField] private Vector2 _dropOffset = new Vector2(0f, -0.4f);

        [Header("Sons de l'unité")]
        [Tooltip("Préparation du largage (le largage lui-même est joué par la charge).")]
        [SerializeField] private string _windupSound = "hornet_windup";

        private Rigidbody2D _body;
        private Vector2 _station;
        private bool _hasCombatStation;
        private float _bobPhase;
        private float _cooldownLeft;
        private int _nextPayload;
        private bool _windingUp;
        private float _windupStart;

        protected override void Awake()
        {
            base.Awake();
            _body = GetComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            GetComponent<Collider2D>().isTrigger = true;

            if (_groundLayer.value == 0)
            {
                _groundLayer = LayerMask.GetMask("Ground");
            }
        }

        protected override void Start()
        {
            base.Start();
            // Au repos, elle reste au-dessus de son point de départ.
            _station = (Vector2)transform.position + Vector2.up * _hoverHeight;
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
            _cooldownLeft = _firstDropDelay;
            if (MoveLoop != null)
            {
                MoveLoop.On = true;
            }
        }

        private void FixedUpdate()
        {
            if (IsDead)
            {
                return;
            }

            UpdatePerception();
            Vector2 position = transform.position;

            if (!IsAlerted)
            {
                CancelWindup();
                _cooldownLeft = Mathf.Max(_cooldownLeft, _firstDropDelay);
            }
            else
            {
                Vector2 focus = CanSeeTarget ? (Vector2)Target.position : LastKnownTargetPosition;
                UpdateStation(position, focus);
                Face(focus.x - position.x);
                UpdateThrow(position);
            }

            // Pendant la préparation d'un lancer, elle s'immobilise : c'est le moment de la viser.
            Vector2 destination = _station;
            destination.y = Mathf.Max(destination.y, MinimumAltitude(position));
            destination.y += Mathf.Sin(Time.time * _bobFrequency + _bobPhase) * _bobAmplitude;

            Vector2 desiredVelocity = _windingUp
                ? Vector2.zero
                : Vector2.ClampMagnitude((destination - position) * 3f, _cruiseSpeed);
            _body.linearVelocity = Vector2.MoveTowards(_body.linearVelocity, desiredVelocity, _acceleration * Time.fixedDeltaTime);
        }

        // Le poste ne bouge que si le joueur est sorti de la zone qu'il couvre.
        private void UpdateStation(Vector2 position, Vector2 focus)
        {
            if (!_hasCombatStation || Mathf.Abs(_station.x - focus.x) > _repositionDistance)
            {
                // Du côté où elle se trouve déjà : elle ne passe pas au-dessus du joueur.
                float side = position.x < focus.x ? -1f : 1f;
                _station.x = focus.x + side * _standoffDistance;
                _station.y = focus.y + _hoverHeight;
                _hasCombatStation = true;
            }
            else if (Mathf.Abs(_station.y - (focus.y + _hoverHeight)) > _repositionHeight)
            {
                _station.y = focus.y + _hoverHeight;
            }
        }

        private void UpdateThrow(Vector2 position)
        {
            _cooldownLeft -= Time.fixedDeltaTime / (PlayerBusy ? _busyCooldownMultiplier : 1f);

            if (_windingUp)
            {
                float progress = _windupTime <= 0f ? 1f : (Time.time - _windupStart) / _windupTime;
                SetTelegraph(progress);
                if (progress >= 1f)
                {
                    // Sorti de l'écran pendant la préparation : il garde sa charge pour plus tard.
                    if (IsOnScreen)
                    {
                        Throw();
                    }

                    CancelWindup();
                    _cooldownLeft = _dropCooldown;
                }

                return;
            }

            bool inRange = HasTarget && Mathf.Abs(Target.position.x - position.x) <= _throwRange;
            if (_cooldownLeft <= 0f && CanSeeTarget && inRange && HasPayload())
            {
                _windingUp = true;
                _windupStart = Time.time;
                PlaySound(_windupSound);
            }
        }

        private void CancelWindup()
        {
            if (_windingUp)
            {
                _windingUp = false;
                SetTelegraph(0f);
            }
        }

        private void Throw()
        {
            LobbedProjectile prefab = CurrentPayload();
            if (!UsesBusyPayload())
            {
                _nextPayload++;
            }

            if (prefab == null || !HasTarget)
            {
                return;
            }

            // Là où le joueur sera à l'arrivée, ramené au sol s'il est en plein saut.
            Vector2 aim = (Vector2)Target.position + Vector2.right * (TargetVelocity.x * _throwFlightTime * _leadFactor);
            RaycastHit2D ground = Physics2D.Raycast(aim + Vector2.up * 0.5f, Vector2.down, 8f, _groundLayer);
            if (ground.collider != null)
            {
                aim = ground.point;
            }

            Vector2 origin = (Vector2)transform.position + _dropOffset;
            Instantiate(prefab, origin, Quaternion.identity).Launch(aim, _throwFlightTime, _payloadDamage, gameObject);
            Thrown?.Invoke();
        }

        private bool UsesBusyPayload()
        {
            return PlayerBusy && _busyPayloadIndex >= 0 && _busyPayloadIndex < _payloads.Length;
        }

        /// <summary>Charge que le frelon lancera au prochain lancer (null s'il n'en a pas). Lue par le visuel qu'il porte.</summary>
        public LobbedProjectile NextPayload => HasPayload() ? CurrentPayload() : null;

        /// <summary>Déclenché à chaque lancer de charge.</summary>
        public event System.Action Thrown;

        private LobbedProjectile CurrentPayload()
        {
            return _payloads[UsesBusyPayload() ? _busyPayloadIndex : _nextPayload % _payloads.Length];
        }

        private bool HasPayload()
        {
            return _payloads != null && _payloads.Length > 0;
        }

        private float MinimumAltitude(Vector2 position)
        {
            RaycastHit2D ground = Physics2D.Raycast(position, Vector2.down, _groundClearance, _groundLayer);
            return ground.collider != null ? ground.point.y + _groundClearance : float.NegativeInfinity;
        }
    }
}

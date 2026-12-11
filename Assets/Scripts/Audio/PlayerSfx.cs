using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Audio
{
    /// <summary>
    /// Sons du joueur, déduits de son état (pas, saut, atterrissage, accroupi, descente, eau, blessure, mort).
    /// Ajouté tout seul au joueur par <see cref="GameSfxDirector"/> ; on peut aussi le poser sur le prefab pour régler les sons.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerSfx : MonoBehaviour
    {
        /// <summary>
        /// Son de mort imposé par ce qui est en train d'infliger le coup (zone de lave…), lu au moment de la mort.
        /// Posé juste avant l'appel de dégâts et remis à null juste après.
        /// </summary>
        public static string DeathSoundOverride;

        [Header("Déplacement")]
        [SerializeField] private string _stepSound = "player_step";
        [Tooltip("Pas sur du bois : plateformes traversables, planches, ponts.")]
        [SerializeField] private string _stepWoodSound = "player_step_wood";
        [Tooltip("Distance parcourue entre deux pas (m).")]
        [SerializeField, Min(0.1f)] private float _stepStride = 1.35f;
        [SerializeField] private string _jumpSound = "player_jump";
        [SerializeField] private string _landSound = "player_land";
        [Tooltip("Vitesse de chute en dessous de laquelle l'atterrissage est silencieux (m/s).")]
        [SerializeField, Min(0f)] private float _landMinSpeed = 4f;
        [Tooltip("S'accroupir et se relever.")]
        [SerializeField] private string _crouchSound = "player_crouch";
        [SerializeField] private string _dropThroughSound = "player_drop_through";

        [Header("Eau")]
        [SerializeField] private string _waterEnterSound = "player_water_enter";
        [SerializeField] private string _waterExitSound = "player_water_exit";
        [Tooltip("Boucle de nage, quand le joueur bouge sous l'eau.")]
        [SerializeField] private string _swimLoopSound = "player_swim_loop";

        [Header("Vie")]
        [SerializeField] private string _hurtSound = "player_hurt";
        [Tooltip("Un cœur de la barre de vie qui se vide.")]
        [SerializeField] private string _heartLostSound = "player_heart_lost";
        [Tooltip("Fin du clignotement d'invincibilité.")]
        [SerializeField] private string _invincibleEndSound = "player_invincible_end";
        [Tooltip("Vie qui remonte (kit de soin).")]
        [SerializeField] private string _healSound = "player_heal";
        [Tooltip("Vie qui remonte jusqu'au maximum.")]
        [SerializeField] private string _healFullSound = "player_heal_full";
        [Tooltip("Retard du son de soin, pour qu'il suive le son du ramassage au lieu de le couvrir (s).")]
        [SerializeField, Min(0f)] private float _healDelay = 0.12f;

        [Header("Mort (selon l'animation)")]
        [SerializeField] private string _deathSpikesSound = "player_death_spikes";
        [SerializeField] private string _deathSpikesHeadSound = "player_death_spikes_head";
        [SerializeField] private string _deathExplosionSound = "player_death_explosion";
        [SerializeField] private string _deathBulletSound = "player_death_bullet";
        [SerializeField] private string _deathDrownSound = "player_death_drown";
        [SerializeField] private string _deathCafardSound = "player_death_cafard";

        private PlayerController _controller;
        private Health _health;
        private GameSfxLoop _swimLoop;

        private float _startTime;
        private bool _wasGrounded = true;
        private float _airTime;
        private float _lowestVelocityY;
        private float _stepDistance;
        private bool _wasCrouching;
        private bool _wasDropping;
        private bool _wasInWater;
        private bool _wasInvulnerable;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
        }

        private void Start()
        {
            _startTime = Time.time;
            _swimLoop = GameSfxLoop.Attach(gameObject, _swimLoopSound, 1f, false);
            if (_controller != null)
            {
                _wasInWater = _controller.Medium != null;
                _wasGrounded = _controller.IsGrounded;
            }
        }

        private void OnEnable()
        {
            if (_controller != null)
            {
                _controller.Jumped += OnJumped;
            }

            if (_health != null)
            {
                _health.Damaged += OnDamaged;
                _health.Healed += OnHealed;
                _health.Died += OnDied;
            }
        }

        private void OnDisable()
        {
            if (_controller != null)
            {
                _controller.Jumped -= OnJumped;
            }

            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Healed -= OnHealed;
                _health.Died -= OnDied;
            }

            if (_swimLoop != null)
            {
                _swimLoop.On = false;
            }
        }

        private void Update()
        {
            if (_controller == null || (_health != null && _health.IsDead))
            {
                if (_swimLoop != null)
                {
                    _swimLoop.On = false;
                }

                return;
            }

            Vector2 velocity = _controller.Velocity;
            bool grounded = _controller.IsGrounded;
            bool inWater = _controller.Medium != null;
            // Les premiers instants du niveau (joueur posé, niveau déjà sous l'eau) ne font pas de bruit.
            bool settled = Time.time - _startTime > 0.5f;

            // Atterrissage, plus fort si la chute est rapide.
            if (!grounded)
            {
                _airTime += Time.deltaTime;
                _lowestVelocityY = Mathf.Min(_lowestVelocityY, velocity.y);
            }
            else if (!_wasGrounded)
            {
                float fall = -_lowestVelocityY;
                if (settled && _airTime > 0.12f && fall >= _landMinSpeed)
                {
                    float volume = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(_landMinSpeed, 18f, fall));
                    GameSfx.Play(_landSound, transform.position, inWater ? volume * 0.6f : volume);
                }

                _airTime = 0f;
                _lowestVelocityY = 0f;
                _stepDistance = _stepStride * 0.5f;
            }

            _wasGrounded = grounded;

            // Pas : au sol, hors de l'eau, en avançant debout.
            float speed = Mathf.Abs(velocity.x);
            if (grounded && !inWater && speed > 1f && !_controller.IsCrouching)
            {
                _stepDistance += speed * Time.deltaTime;
                if (_stepDistance >= _stepStride)
                {
                    _stepDistance = 0f;
                    GameSfx.Play(IsOnWood() ? _stepWoodSound : _stepSound, transform.position);
                }
            }

            bool crouching = _controller.IsCrouching;
            if (crouching != _wasCrouching && settled)
            {
                GameSfx.Play(_crouchSound, transform.position);
            }

            _wasCrouching = crouching;

            bool dropping = _controller.IsDroppingThrough;
            if (dropping && !_wasDropping)
            {
                GameSfx.Play(_dropThroughSound, transform.position);
            }

            _wasDropping = dropping;

            if (inWater != _wasInWater)
            {
                _wasInWater = inWater;
                if (settled)
                {
                    GameSfx.Play(inWater ? _waterEnterSound : _waterExitSound, transform.position);
                }
            }

            if (_swimLoop != null)
            {
                _swimLoop.On = inWater && velocity.sqrMagnitude > 0.8f * 0.8f;
            }

            bool invulnerable = _health != null && _health.IsInvulnerable;
            if (_wasInvulnerable && !invulnerable)
            {
                GameSfx.Play(_invincibleEndSound, transform.position);
            }

            _wasInvulnerable = invulnerable;
        }

        private void OnJumped()
        {
            GameSfx.Play(_jumpSound, transform.position, _controller.Medium != null ? 0.6f : 1f);
        }

        private void OnHealed(float amount)
        {
            bool full = _health.Current >= _health.Max;
            GameSfx.PlayDelayed(full ? _healFullSound : _healSound, transform.position, _healDelay);
        }

        private void OnDamaged(float amount)
        {
            if (_health.IsDead)
            {
                return;
            }

            GameSfx.Play(_hurtSound, transform.position);
            GameSfx.PlayUi(_heartLostSound);
        }

        private void OnDied()
        {
            string sound = DeathSoundOverride;
            if (string.IsNullOrEmpty(sound))
            {
                sound = _health.LastDamagePlaysAnimation ? DeathSound(_health.LastDamageType) : _hurtSound;
            }

            GameSfx.Play(sound, transform.position, 1f, 0f);
        }

        private string DeathSound(DeathType type)
        {
            switch (type)
            {
                case DeathType.Spikes: return _deathSpikesSound;
                case DeathType.SpikesHead: return _deathSpikesHeadSound;
                case DeathType.Grenade: return _deathExplosionSound;
                case DeathType.Drowning: return _deathDrownSound;
                case DeathType.Cafard: return _deathCafardSound;
                default: return _deathBulletSound;
            }
        }

        /// <summary>Sol en bois : plateforme traversable (PlatformEffector2D) ou objet nommé comme du bois.</summary>
        private bool IsOnWood()
        {
            Collider2D ground = _controller.GroundCollider;
            if (ground == null)
            {
                return false;
            }

            if (ground.GetComponent<PlatformEffector2D>() != null)
            {
                return true;
            }

            string name = ground.name.ToLowerInvariant();
            return name.Contains("wood") || name.Contains("plank") || name.Contains("log") || name.Contains("bridge")
                   || name.Contains("crate") || name.Contains("bois") || name.Contains("planche") || name.Contains("pont")
                   || name.Contains("scaffold") || name.Contains("echafaud");
        }
    }
}

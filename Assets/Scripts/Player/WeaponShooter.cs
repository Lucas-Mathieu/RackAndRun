using RackAndRun.Combat;
using RackAndRun.Enemies;
using RackAndRun.UI;
using RackAndRun.Visuals;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.Player
{
    /// <summary>
    /// Tir du personnage avec l'arme de la zone d'arme. Dans la zone de jeu, la souris vise et le clic gauche
    /// presse la détente de l'arme ; un projectile ne part que si l'arme tire réellement (cartouche chambrée,
    /// pas d'incident, sûreté ôtée…). Un clic dans la zone de l'arme ne presse jamais la détente.
    /// Ne lit du PlayerController que l'accroupissement, pour baisser le point de tir.
    /// </summary>
    public class WeaponShooter : MonoBehaviour
    {
        [Header("Entrées")]
        [Tooltip("Action bouton de tir. Si vide, utilise 'Player/Attack' (clic gauche) des actions du projet.")]
        [SerializeField] private InputActionReference _attackAction;

        [Header("Références")]
        [SerializeField] private SplitScreenLayout _layout;
        [SerializeField] private WeaponZoneController _weaponZone;
        [Tooltip("Caméra de la zone de jeu. Si vide, celle du découpage d'écran, sinon Camera.main.")]
        [SerializeField] private Camera _camera;
        [Tooltip("Contrôleur du joueur (lu pour savoir s'il est accroupi). Si vide, cherché sur le même objet.")]
        [SerializeField] private PlayerController _playerController;

        [Header("Projectiles")]
        [Tooltip("Projectile instancié pour chaque balle ou plomb.")]
        [SerializeField] private PlaceholderProjectile _projectilePrefab;
        [Tooltip("Distance entre le point de tir et l'apparition du projectile, dans la direction visée (unités).")]
        [SerializeField] private float _muzzleDistance = 0.6f;
        [Tooltip("Portée des balles et des plombs (m). La vue de jeu fait ~15 m de large : il faut au moins de quoi "
                 + "toucher un ennemi au bord opposé de l'écran, et un peu au-delà.")]
        [SerializeField, Min(1f)] private float _maxRange = 60f;
        [Tooltip("Utilisés si l'arme active n'a pas de profil balistique.")]
        [SerializeField, Min(1)] private int _fallbackProjectilesPerShot = 1;
        [SerializeField, Range(0f, 90f)] private float _fallbackSpreadAngle;
        [SerializeField, Min(0f)] private float _fallbackDamage = 1f;

        [Header("Point de tir (local au joueur)")]
        [SerializeField] private Vector2 _standingMuzzleOffset = new Vector2(0f, 0.3f);
        [SerializeField] private Vector2 _crouchingMuzzleOffset = new Vector2(0f, -0.3f);

        /// <summary>Normalisée. Garde sa dernière valeur quand la souris est sur l'arme.</summary>
        public Vector2 AimDirection { get; private set; } = Vector2.right;

        private InputAction _attack;
        private bool _triggerHeld;
        private HeldWeaponVisual _heldWeapon;

        private void Awake()
        {
            _heldWeapon = GetComponent<HeldWeaponVisual>();
            if (_playerController == null)
            {
                _playerController = GetComponent<PlayerController>();
            }

            if (_attackAction != null && _attackAction.action != null)
            {
                _attack = _attackAction.action;
            }
            else if (InputSystem.actions != null)
            {
                _attack = InputSystem.actions.FindAction("Player/Attack");
            }

            if (_attack == null)
            {
                Debug.LogError($"{nameof(WeaponShooter)} : action de tir introuvable.", this);
            }
        }

        private void OnEnable()
        {
            _attack?.Enable();
            if (_weaponZone != null)
            {
                _weaponZone.ShotFired += OnShotFired;
            }
        }

        private void OnDisable()
        {
            if (_weaponZone != null)
            {
                _weaponZone.ShotFired -= OnShotFired;
                if (_triggerHeld)
                {
                    _weaponZone.SetTrigger(false);
                }
            }

            _triggerHeld = false;
        }

        private void Update()
        {
            if (_weaponZone == null)
            {
                return;
            }

            Vector2 mouse = GamepadCursor.Position;
            bool inGameZone = IsInGameZone(mouse);

            if (inGameZone)
            {
                UpdateAim(mouse);
            }

            // Le clic doit commencer dans la zone de jeu ; maintenu, la détente reste pressée jusqu'au relâchement.
            bool wasHeld = _triggerHeld;
            if (_attack != null)
            {
                if (_attack.WasPressedThisFrame() && inGameZone)
                {
                    _triggerHeld = true;
                }

                if (!_attack.IsPressed())
                {
                    _triggerHeld = false;
                }
            }

            if (_triggerHeld != wasHeld)
            {
                _weaponZone.SetTrigger(_triggerHeld);
            }
        }

        private bool IsInGameZone(Vector2 mouse)
        {
            if (GameZoneOverlay.Blocks(mouse))
            {
                return false;
            }

            if (_layout == null)
            {
                return true;
            }

            return _layout.IsOnScreen(mouse)
                   && _layout.GetZone(mouse) == ScreenZone.Game
                   && !_weaponZone.IsPointerOverUi(mouse);
        }

        private Camera AimCamera()
        {
            if (_camera != null)
            {
                return _camera;
            }

            return _layout != null && _layout.GameCamera != null ? _layout.GameCamera : Camera.main;
        }

        private Vector2 GetMuzzlePosition()
        {
            bool crouching = _playerController != null && _playerController.IsCrouching;
            return (Vector2)transform.position + (crouching ? _crouchingMuzzleOffset : _standingMuzzleOffset);
        }

        private void UpdateAim(Vector2 mouse)
        {
            Camera cam = AimCamera();
            if (cam == null)
            {
                return;
            }

            var screen = new Vector3(mouse.x, mouse.y, Mathf.Abs(cam.transform.position.z - transform.position.z));
            Vector2 direction = (Vector2)cam.ScreenToWorldPoint(screen) - GetMuzzlePosition();
            if (direction.sqrMagnitude > 0.0001f)
            {
                AimDirection = direction.normalized;
            }
        }

        // Appelé seulement quand un coup est vraiment parti de l'arme.
        private void OnShotFired()
        {
            EnemyBase.ReportGunshot(transform.position);

            if (_projectilePrefab == null)
            {
                return;
            }

            WeaponBallisticsProfile profile = _weaponZone.ActiveBallistics;
            int count = profile != null ? profile.ProjectilesPerShot : _fallbackProjectilesPerShot;
            float spread = profile != null ? profile.SpreadAngle : _fallbackSpreadAngle;
            float damage = profile != null ? profile.DamagePerProjectile : _fallbackDamage;
            float speedVariation = profile != null ? profile.SpeedVariation : 0f;

            Vector2 muzzle = GetMuzzlePosition();
            Vector2 spriteMuzzle = default;
            bool hasSpriteMuzzle = _heldWeapon != null && _heldWeapon.TryGetMuzzleWorldPosition(out spriteMuzzle);
            Vector2 spawnPos = hasSpriteMuzzle ? spriteMuzzle : muzzle + AimDirection * _muzzleDistance;

            float slice = spread / count;
            for (int i = 0; i < count; i++)
            {
                // Une part du cône par projectile, avec un écart aléatoire dedans : gerbe étalée mais jamais identique.
                float angle = -spread * 0.5f + slice * (i + Random.value);
                Vector2 direction = Quaternion.Euler(0f, 0f, angle) * AimDirection;
                float speedMultiplier = 1f + Random.Range(-speedVariation, speedVariation);

                Vector2 pos = hasSpriteMuzzle ? spawnPos : muzzle + direction * _muzzleDistance;
                PlaceholderProjectile projectile = Instantiate(_projectilePrefab, pos, Quaternion.identity);
                projectile.Launch(direction, damage, speedMultiplier);
                projectile.SweepFrom(muzzle);
                projectile.SetMaxRange(_maxRange);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector2 muzzle = Application.isPlaying ? GetMuzzlePosition() : (Vector2)transform.position + _standingMuzzleOffset;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(muzzle, 0.08f);
            Gizmos.DrawLine(muzzle, muzzle + AimDirection * (_muzzleDistance + 1f));
        }
    }
}

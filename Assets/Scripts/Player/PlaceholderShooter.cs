using RackAndRun.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.Player
{
    /// <summary>
    /// PLACEHOLDER : tir très simple pour tester déplacements et ennemis,
    /// en attendant le vrai système d'armes (développé sur une autre branche).
    ///
    /// Clic gauche maintenu = tir automatique vers la souris, à cadence fixe.
    /// Pas de munitions, de rechargement ni d'incident.
    ///
    /// Indépendant du <see cref="PlayerController"/> (pilier n°1) : il lit seulement
    /// <see cref="PlayerController.IsCrouching"/> pour baisser le point de tir, et ne modifie jamais le mouvement.
    /// La visée suit la souris, indépendamment du sens de déplacement.
    ///
    /// À SUPPRIMER quand le système d'armes sera fusionné.
    /// </summary>
    public class PlaceholderShooter : MonoBehaviour
    {
        [Header("Entrées")]
        [Tooltip("Action bouton de tir. Si vide, utilise 'Player/Attack' (clic gauche) des actions du projet.")]
        [SerializeField] private InputActionReference _attackAction;

        [Header("Tir")]
        [Tooltip("Balle instanciée à chaque tir.")]
        [SerializeField] private PlaceholderProjectile _projectilePrefab;
        [Tooltip("Nombre de tirs par seconde quand le clic est maintenu.")]
        [SerializeField, Min(0.1f)] private float _fireRate = 8f;
        [Tooltip("Distance entre le point de tir et l'apparition de la balle, dans la direction visée (unités).")]
        [SerializeField] private float _muzzleDistance = 0.6f;

        [Header("Point de tir (local au joueur)")]
        [Tooltip("Point de tir debout, par rapport au centre du joueur.")]
        [SerializeField] private Vector2 _standingMuzzleOffset = new Vector2(0f, 0.3f);
        [Tooltip("Point de tir accroupi, par rapport au centre du joueur.")]
        [SerializeField] private Vector2 _crouchingMuzzleOffset = new Vector2(0f, -0.3f);

        [Header("Références")]
        [Tooltip("Caméra utilisée pour convertir la position de la souris. Si vide, Camera.main.")]
        [SerializeField] private Camera _camera;
        [Tooltip("Contrôleur du joueur (lu pour savoir s'il est accroupi). Si vide, cherché sur le même objet.")]
        [SerializeField] private PlayerController _playerController;

        /// <summary>Direction de visée actuelle (normalisée), utile plus tard pour l'animation du bras.</summary>
        public Vector2 AimDirection { get; private set; } = Vector2.right;

        private InputAction _attack;
        private float _nextShotTime;

        private void Awake()
        {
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
                Debug.LogError($"{nameof(PlaceholderShooter)} : action de tir introuvable.", this);
            }

            if (_projectilePrefab == null)
            {
                Debug.LogError($"{nameof(PlaceholderShooter)} : aucun prefab de balle assigné.", this);
            }
        }

        private void OnEnable()
        {
            _attack?.Enable();
        }

        private void Update()
        {
            Vector2 muzzle = GetMuzzlePosition();
            UpdateAim(muzzle);

            if (_attack != null && _attack.IsPressed() && Time.time >= _nextShotTime)
            {
                Fire(muzzle);
                _nextShotTime = Time.time + 1f / _fireRate;
            }
        }

        /// <summary>Point d'où partent les balles, plus bas quand le joueur est accroupi.</summary>
        private Vector2 GetMuzzlePosition()
        {
            bool crouching = _playerController != null && _playerController.IsCrouching;
            Vector2 offset = crouching ? _crouchingMuzzleOffset : _standingMuzzleOffset;
            return (Vector2)transform.position + offset;
        }

        /// <summary>Vise la position de la souris dans le monde.</summary>
        private void UpdateAim(Vector2 muzzle)
        {
            Camera cam = _camera != null ? _camera : Camera.main;
            if (cam == null || Pointer.current == null)
            {
                return;
            }

            Vector3 screen = Pointer.current.position.ReadValue();
            screen.z = Mathf.Abs(cam.transform.position.z - transform.position.z);
            Vector2 target = cam.ScreenToWorldPoint(screen);

            Vector2 direction = target - muzzle;
            if (direction.sqrMagnitude > 0.0001f)
            {
                AimDirection = direction.normalized;
            }
        }

        private void Fire(Vector2 muzzle)
        {
            if (_projectilePrefab == null)
            {
                return;
            }

            Vector2 spawn = muzzle + AimDirection * _muzzleDistance;
            PlaceholderProjectile projectile = Instantiate(_projectilePrefab, spawn, Quaternion.identity);
            projectile.Launch(AimDirection);
        }

        private void OnDrawGizmosSelected()
        {
            // Point de tir et direction de visée dans la vue Scene.
            Vector2 muzzle = Application.isPlaying ? GetMuzzlePosition() : (Vector2)transform.position + _standingMuzzleOffset;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(muzzle, 0.08f);
            Gizmos.DrawLine(muzzle, muzzle + AimDirection * (_muzzleDistance + 1f));
        }
    }
}

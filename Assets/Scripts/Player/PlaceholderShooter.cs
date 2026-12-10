using RackAndRun.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.Player
{
    /// <summary>
    /// Tir provisoire pour tester déplacements et ennemis : clic maintenu = tir automatique vers la souris,
    /// sans munitions, rechargement ni incident. Lit seulement IsCrouching sur le contrôleur, sans toucher au mouvement.
    /// À supprimer une fois le système d'armes fusionné.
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

        // Normalisée, utile plus tard pour l'animation du bras.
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

        private Vector2 GetMuzzlePosition()
        {
            bool crouching = _playerController != null && _playerController.IsCrouching;
            Vector2 offset = crouching ? _crouchingMuzzleOffset : _standingMuzzleOffset;
            return (Vector2)transform.position + offset;
        }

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
            Vector2 muzzle = Application.isPlaying ? GetMuzzlePosition() : (Vector2)transform.position + _standingMuzzleOffset;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(muzzle, 0.08f);
            Gizmos.DrawLine(muzzle, muzzle + AimDirection * (_muzzleDistance + 1f));
        }
    }
}

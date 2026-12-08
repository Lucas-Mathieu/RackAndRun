using RackAndRun.UI;
using RackAndRun.Weapon;
using RackRun.Weapons;
using UnityEngine;

namespace RackAndRun.Player
{
    /// <summary>
    /// PLACEHOLDER de l'écran divisé (scène TestSplitScreen), en attendant que le vrai contrôleur du personnage tire avec l'arme : dans la zone de jeu la souris
    /// vise et le clic gauche tire avec l'arme de la zone d'arme. Dans la zone de l'arme elle ne fait rien ici
    /// (c'est WeaponZoneController qui prend le relais), donc aucun clic sur l'arme ne déclenche de tir.
    /// Ne gère aucun déplacement et ne dépend pas de l'état de l'arme : une fois le vrai joueur en place,
    /// il lui suffira d'appeler WeaponZoneController.SetTrigger de la même façon (action « Attack » de la map Player).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SplitScreenShooter : MonoBehaviour
    {
        [Header("Références")]
        [SerializeField] private SplitScreenLayout _layout;
        [SerializeField] private WeaponZoneController _weaponZone;
        [Tooltip("Bouche du canon du personnage : origine de la visée et des tirs.")]
        [SerializeField] private Transform _muzzle;
        [SerializeField] private LineRenderer _tracer;

        [Header("Réglages")]
        [SerializeField, Min(0.01f)] private float _tracerDuration = 0.06f;
        [SerializeField, Min(1f)] private float _tracerLength = 40f;

        bool _firing;
        float _tracerTimer;
        Vector2 _aimDirection = Vector2.right;

        void OnEnable()
        {
            if (_weaponZone) _weaponZone.ShotFired += OnShotFired;
            if (_tracer) _tracer.enabled = false;
        }

        void OnDisable()
        {
            if (_weaponZone)
            {
                _weaponZone.ShotFired -= OnShotFired;
                if (_firing) _weaponZone.SetTrigger(false);
            }
            _firing = false;
        }

        void Update()
        {
            if (!_layout || !_weaponZone) return;
            Camera cam = _layout.GameCamera;
            if (!cam) return;

            Vector2 mouse = WeaponMouse.Position;
            bool inGameZone = _layout.IsOnScreen(mouse)
                && _layout.GetZone(mouse) == ScreenZone.Game
                && !_weaponZone.IsPointerOverUi(mouse);

            Vector3 origin = _muzzle ? _muzzle.position : transform.position;

            // Visée : seulement quand la souris survole la zone de jeu. Pas de ligne de visée affichée,
            // seul le traceur du tir montre la direction.
            if (inGameZone)
            {
                Vector3 world = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, Mathf.Abs(cam.transform.position.z - origin.z)));
                Vector2 dir = (Vector2)(world - origin);
                if (dir.sqrMagnitude > 0.0001f) _aimDirection = dir.normalized;
            }

            // Tir : le clic doit commencer dans la zone de jeu ; maintenu, il reste actif jusqu'au relâchement
            bool wasFiring = _firing;
            if (WeaponMouse.GetButtonDown(0) && inGameZone) _firing = true;
            if (!WeaponMouse.GetButton(0)) _firing = false;
            if (_firing != wasFiring) _weaponZone.SetTrigger(_firing);

            if (_tracer && _tracer.enabled)
            {
                _tracerTimer -= Time.deltaTime;
                if (_tracerTimer <= 0f) _tracer.enabled = false;
            }
        }

        void OnShotFired()
        {
            if (!_tracer) return;
            Vector3 origin = _muzzle ? _muzzle.position : transform.position;
            _tracer.SetPosition(0, origin);
            _tracer.SetPosition(1, origin + (Vector3)(_aimDirection * _tracerLength));
            _tracer.enabled = true;
            _tracerTimer = _tracerDuration;
        }
    }
}

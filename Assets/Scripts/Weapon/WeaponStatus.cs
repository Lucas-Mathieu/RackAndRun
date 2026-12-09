using RackRun.Weapons;
using UnityEngine;
using UnityEngine.Serialization;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Ce que l'IA ennemie lit de l'arme du joueur. À poser sur le joueur.
    /// Relié à la zone de l'arme, il suit l'état de l'arme active : le joueur est « occupé » pendant
    /// Rechargement, Incident et Manipulation. Sans zone d'arme, la case se coche à la main pour tester.
    /// </summary>
    public class WeaponStatus : MonoBehaviour
    {
        [Tooltip("Zone de l'arme dont on suit l'état. Vide = seul le forçage manuel compte.")]
        [SerializeField] private WeaponZoneController _weaponZone;
        [Tooltip("Force l'état « occupé », pour tester les réactions des ennemis sans manipuler l'arme.")]
        [FormerlySerializedAs("_isBusy")]
        [SerializeField] private bool _forceBusy;
        [Tooltip("Temps pendant lequel le joueur reste « occupé » après la fin d'une manipulation (s) : " +
                 "évite que l'IA change d'avis entre deux gestes rapprochés (cartouches chargées une à une).")]
        [SerializeField, Min(0f)] private float _busyLinger = 0.6f;

        private float _busyUntil = float.NegativeInfinity;

        /// <summary>État de l'arme active (Prête sans zone d'arme).</summary>
        public WeaponState State { get; private set; } = WeaponState.Ready;

        public bool IsBusy
        {
            get => _forceBusy || Time.time < _busyUntil;
            set => _forceBusy = value;
        }

        private void Update()
        {
            if (_weaponZone == null)
            {
                return;
            }

            State = _weaponZone.ActiveWeaponState;
            if (State == WeaponState.Reloading || State == WeaponState.Malfunction || State == WeaponState.Manipulating)
            {
                _busyUntil = Time.time + _busyLinger;
            }
        }
    }
}

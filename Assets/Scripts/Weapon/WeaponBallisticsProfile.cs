using UnityEngine;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Ce qui sort du canon dans la zone de jeu à chaque coup parti : nombre de projectiles, dispersion, dégâts.
    /// Un profil par arme, pour que les trois armes partagent le même code de tir.
    /// </summary>
    [CreateAssetMenu(menuName = "RackAndRun/Weapon Ballistics", fileName = "Ballistics")]
    public sealed class WeaponBallisticsProfile : ScriptableObject
    {
        [Tooltip("Projectiles par coup : 1 pour une balle, plusieurs pour une gerbe de plombs.")]
        [SerializeField, Min(1)] private int _projectilesPerShot = 1;
        [Tooltip("Ouverture totale du cône de dispersion (degrés). Les projectiles s'y répartissent.")]
        [SerializeField, Range(0f, 90f)] private float _spreadAngle;
        [Tooltip("Dégâts de chaque projectile.")]
        [SerializeField, Min(0f)] private float _damagePerProjectile = 1f;
        [Tooltip("Variation de vitesse entre projectiles (0,1 = ±10 %) : étire la gerbe en profondeur.")]
        [SerializeField, Range(0f, 0.5f)] private float _speedVariation;

        public int ProjectilesPerShot => _projectilesPerShot;
        public float SpreadAngle => _spreadAngle;
        public float DamagePerProjectile => _damagePerProjectile;
        public float SpeedVariation => _speedVariation;
    }
}

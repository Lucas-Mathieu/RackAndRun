using UnityEngine;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Ce que l'IA ennemie lit de l'arme du joueur. À poser sur le joueur.
    /// Le système d'arme mettra IsBusy à vrai pendant Rechargement, Incident et Manipulation ;
    /// en attendant, la case se coche à la main dans l'Inspector pour tester.
    /// </summary>
    public class WeaponStatus : MonoBehaviour
    {
        [SerializeField] private bool _isBusy;

        public bool IsBusy
        {
            get => _isBusy;
            set => _isBusy = value;
        }
    }
}

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Arme imposée par la difficulté choisie au menu, gardée d'un niveau à l'autre de la partie. Vide (niveau lancé
    /// directement depuis l'éditeur) : chaque niveau garde l'arme de départ réglée dans sa scène.
    /// </summary>
    public static class WeaponSelection
    {
        /// <summary>Nom du prefab de l'arme (« Glock17 », « M16A2 », « M16A3 », « M590 »), ou null.</summary>
        public static string WeaponPrefab { get; set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            WeaponPrefab = null;
        }
    }
}

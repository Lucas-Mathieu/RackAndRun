namespace Lockwork.Sim
{
    // États d'une cartouche et d'un chargeur, communs à toutes les armes.
    public enum Chamber { Empty, Live, Spent }
    /// <summary>
    /// Défaut d'une cartouche, toujours placé volontairement (cartouches marquées, exercices d'incident), jamais tiré au hasard.
    /// Dud : amorce qui ne part pas. Weak : charge faible, pas assez de gaz pour actionner la culasse. Stuck : douille qui gonfle
    /// dans la chambre au tir, l'extracteur en arrache le bourrelet. Hang : amorce lente, le coup part en retard après la chute du chien.
    /// </summary>
    public enum RoundKind : byte { Good, Dud, Weak, Stuck, Hang }
    /// <summary>
    /// Défaut d'un chargeur, placé volontairement. BentLips : une lèvre écartée, la cartouche suivante monte avec celle du haut
    /// quand celle-ci est de ce côté. WeakSpring : passé la moitié, la pile ne remonte pas dans le temps que laisse la culasse au tir.
    /// </summary>
    public enum MagKind : byte { Good, BentLips, WeakSpring }
}

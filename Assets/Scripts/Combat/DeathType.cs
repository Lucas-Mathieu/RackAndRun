namespace RackAndRun.Combat
{
    /// <summary>
    /// Cause d'une mort, qui choisit l'animation jouée par PlayerHealth. L'Animator utilise le nom de la valeur comme
    /// nom de trigger : renommer une valeur oblige à renommer son trigger dans PlayerDeath.controller.
    /// </summary>
    public enum DeathType
    {
        /// <summary>Chute sur des pics pointés vers le haut.</summary>
        Spikes,
        /// <summary>Tête dans des pics pointés vers le bas (plafond).</summary>
        SpikesHead,
        Grenade,
        /// <summary>Balles, et cause par défaut des dégâts sans type précis.</summary>
        Bullet,
        Drowning,
        /// <summary>Bond d'un cafard : renversé sur le dos, le soldat se débat sous la bête puis lâche prise.</summary>
        Cafard
    }
}

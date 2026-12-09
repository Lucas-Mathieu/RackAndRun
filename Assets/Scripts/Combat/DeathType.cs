namespace RackAndRun.Combat
{
    /// <summary>
    /// Cause d'une mort : choisit l'animation jouée par <c>PlayerHealth</c>.
    /// Chaque source de dégâts (zone, projectile, explosion) indique la sienne à <see cref="Health"/>.
    /// </summary>
    /// <remarks>
    /// L'ordre n'a pas d'importance : l'Animator utilise le nom de la valeur comme nom de trigger.
    /// Ne pas renommer une valeur sans régénérer le contrôleur d'animation (menu Tools/Preview mort).
    /// </remarks>
    public enum DeathType
    {
        /// <summary>Chute sur des pics pointés vers le haut : le corps arrive par le dessus.</summary>
        Spikes,
        /// <summary>Tête dans des pics pointés vers le bas (plafond).</summary>
        SpikesHead,
        /// <summary>Explosion (grenade).</summary>
        Grenade,
        /// <summary>Balles, et cause par défaut des dégâts sans type précis.</summary>
        Bullet,
        /// <summary>Noyade.</summary>
        Drowning,
        /// <summary>Bond d'un cafard : renversé sur le dos, le soldat se débat sous la bête puis lâche prise.</summary>
        Cafard
    }
}

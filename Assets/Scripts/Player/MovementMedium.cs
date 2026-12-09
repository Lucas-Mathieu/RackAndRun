using System;
using UnityEngine;

namespace RackAndRun.Player
{
    /// <summary>
    /// Milieu dans lequel le joueur se déplace (eau…), appliqué par le niveau via <see cref="PlayerController.SetMedium"/>.
    /// Il change le rythme du mouvement, jamais sa portée : la hauteur des sauts, des rebonds et des geysers est
    /// conservée (seul le temps pour l'atteindre s'allonge), et la longueur d'un saut ne fait que grandir tant que
    /// vitesse × temps en l'air ne baisse pas. Tout saut faisable hors du milieu l'est donc aussi dedans.
    /// </summary>
    [Serializable]
    public class MovementMedium
    {
        [Tooltip("Multiplicateur de la vitesse horizontale maximale.")]
        [SerializeField, Range(0.3f, 1.5f)] private float _speedMultiplier = 0.8f;
        [Tooltip("Multiplicateur des accélérations (sol et air) : bas = le corps met plus de temps à prendre son élan.")]
        [SerializeField, Range(0.05f, 1f)] private float _accelerationMultiplier = 0.45f;
        [Tooltip("Multiplicateur des freinages (sol et air) : bas = le joueur glisse un peu en lâchant la touche.")]
        [SerializeField, Range(0.05f, 1f)] private float _decelerationMultiplier = 0.4f;
        [Tooltip("Multiplicateur du temps pour atteindre le sommet d'un saut. La hauteur ne change pas : " +
                 "plus haut = saut plus lent et flottant, gravité plus faible.")]
        [SerializeField, Range(1f, 3f)] private float _timeToApexMultiplier = 1.6f;
        [Tooltip("Multiplicateur de gravité à la retombée (remplace celui du contrôleur). 1 = on redescend " +
                 "aussi doucement qu'on est monté.")]
        [SerializeField, Min(1f)] private float _fallGravityMultiplier = 1f;
        [Tooltip("Vitesse de chute maximale dans le milieu (unités/s) : on coule, on ne tombe pas.")]
        [SerializeField, Min(0.5f)] private float _maxFallSpeed = 9f;

        public float SpeedMultiplier => _speedMultiplier;

        public float AccelerationMultiplier => _accelerationMultiplier;

        public float DecelerationMultiplier => _decelerationMultiplier;

        public float TimeToApexMultiplier => Mathf.Max(1f, _timeToApexMultiplier);

        public float FallGravityMultiplier => Mathf.Max(1f, _fallGravityMultiplier);

        public float MaxFallSpeed => Mathf.Max(0.5f, _maxFallSpeed);
    }
}

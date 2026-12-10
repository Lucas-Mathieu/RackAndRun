using System;
using UnityEngine;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// État général de l'arme, lu par le HUD et l'IA ennemie : Prête, Tir, Rechargement, Incident, Manipulation.
    /// </summary>
    public enum WeaponState
    {
        Ready = 0,
        Firing = 1,
        Reloading = 2,
        Malfunction = 3,
        Manipulating = 4
    }

    /// <summary>
    /// Incidents simulés physiquement sur les trois armes. En commentaire : armes concernées, cause, résolution.
    /// </summary>
    public enum MalfunctionType
    {
        None = 0,
        UnseatedMag = 1,     // M16, G17 : chargeur mal engagé (bloqué sur culasse fermée ou délogé par le recul). Tap-rack.
        OutOfBattery = 2,    // M16, G17 : culasse ou glissière pas tout à fait verrouillée. Assistance (M16), tape sur la glissière (G17).
        Dud = 3,             // Toutes : amorce morte. Réarmer ou pomper pour éjecter la cartouche.
        Stovepipe = 4,       // Toutes : douille coincée en cheminée dans la fenêtre d'éjection. Réarmer, pomper ou la retirer.
        DoubleFeed = 5,      // M16, G17 : double alimentation. Bloquer ouvert, retirer le chargeur, extraire la cartouche coincée.
        ShortStroke = 6,     // M590 : course de pompe incomplète, fermeture sur chambre vide. Pomper à fond.
        TubeDoubleFeed = 7   // M590 : deuxième cartouche passée sous l'élévateur. La sortir ou la repousser dans le tube.
    }

    public enum DynamicMalfunctionPreset
    {
        Off = 0,
        Normal = 1,
        JungleMud = 2
    }

    /// <summary>
    /// Réglages des incidents dynamiques : probabilités, montée du risque et baisse après un incident.
    /// </summary>
    [Serializable]
    public struct MalfunctionSettings
    {
        [Tooltip("Off = incidents manuels/scénarisés uniquement ; Normal = risque progressif ; JungleMud = encrassement sévère.")]
        public DynamicMalfunctionPreset DynamicMode;

        [Range(0f, 0.5f), Tooltip("Probabilité d'incident initiale quand l'arme est propre.")]
        public float BaseRisk;

        [Range(0f, 0.25f), Tooltip("Probabilité ajoutée à chaque tir (mode Normal).")]
        public float RiskPerShot;

        [Range(0.05f, 0.95f), Tooltip("Plafond maximal de probabilité dynamique d'incident.")]
        public float MaxRisk;

        [Range(0f, 1f), Tooltip("Part du risque conservée juste après un incident (0 = retour au risque de base, 1 = inchangé).")]
        public float RiskRetentionAfterMalfunction;

        [Range(0f, 0.15f), Tooltip("M16 uniquement : augmentation passive du risque par seconde tant que le cache-poussière est ouvert.")]
        public float OpenDustCoverRiskPerSec;

        [Range(1f, 5f), Tooltip("Multiplicateur d'encrassement en mode Jungle.")]
        public float JungleMudMultiplier;

        public static MalfunctionSettings Default => new MalfunctionSettings
        {
            DynamicMode = DynamicMalfunctionPreset.Normal,
            BaseRisk = 0.0f,
            RiskPerShot = 0.003f,
            MaxRisk = 0.15f,
            RiskRetentionAfterMalfunction = 0.30f,
            OpenDustCoverRiskPerSec = 0.006f,
            JungleMudMultiplier = 2.2f
        };

        /// <summary>
        /// Réglages de départ propres à une arme. Le risque monte à chaque tir : une arme qui tire peu de coups par
        /// rechargement (fusil à pompe) a besoin d'un risque par tir plus élevé pour s'enrayer aussi souvent qu'une autre.
        /// Repère, incident par chargeur plein : M16 (30 coups) environ 1 sur 2, Glock (17) environ 1 sur 3, M590 (8)
        /// environ 1 sur 3.
        /// </summary>
        public static MalfunctionSettings WithRisk(float riskPerShot, float maxRisk)
        {
            MalfunctionSettings settings = Default;
            settings.RiskPerShot = riskPerShot;
            settings.MaxRisk = maxRisk;
            return settings;
        }
    }
}

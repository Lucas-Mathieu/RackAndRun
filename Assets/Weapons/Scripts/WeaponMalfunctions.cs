using System;
using UnityEngine;

namespace RackRun.Weapons
{
    /// <summary>
    /// High-level weapon state exposed to HUD and enemy AI (matches AGENTS.md: Ready, Firing, Reloading, Malfunction, Manipulating).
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
    /// All physically simulated weapon malfunctions across the Rack &amp; Run arsenal.
    /// </summary>
    public enum MalfunctionType
    {
        None = 0,
        UnseatedMag = 1,     // M16 / G17: magazine stopped short on closed bolt or shaken loose by recoil -> Tap-Rack
        OutOfBattery = 2,    // M16 / G17: bolt/slide short of lockup -> Forward Assist (M16) or tap Slide (G17)
        Dud = 3,             // All: dead primer -> Rack / Pump to eject live dud
        Stovepipe = 4,       // All: spent brass/hull pinched in ejection port -> Rack / Pump or drag brass out
        DoubleFeed = 5,      // M16 / G17: two rounds wedged in breech -> Lock open, drop mag, drag jammed round out
        ShortStroke = 6,     // M590: incomplete pump stroke -> closed on empty chamber -> Full pump stroke
        TubeDoubleFeed = 7   // M590: second shell slipped under elevator -> Drag wedged shell out/back into tube
    }

    public enum DynamicMalfunctionPreset
    {
        Off = 0,
        Normal = 1,
        JungleMud = 2
    }

    /// <summary>
    /// All malfunction probabilities, buildup rates, and post-malfunction relief factors exposed via Inspector.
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

        [Range(0f, 1f), Tooltip("Facteur appliqué à la probabilité juste après un incident (réduit le risque une fois qu'il survient).")]
        public float RiskRetentionAfterMalfunction;

        [Range(0f, 0.15f), Tooltip("M16 uniquement : augmentation passive du risque par seconde tant que le cache-poussière est ouvert.")]
        public float OpenDustCoverRiskPerSec;

        [Range(1f, 5f), Tooltip("Multiplicateur d'encrassement en mode Jungle.")]
        public float JungleMudMultiplier;

        public static MalfunctionSettings Default => new MalfunctionSettings
        {
            DynamicMode = DynamicMalfunctionPreset.Normal,
            BaseRisk = 0.0f,
            RiskPerShot = 0.025f,
            MaxRisk = 0.65f,
            RiskRetentionAfterMalfunction = 0.30f,
            OpenDustCoverRiskPerSec = 0.012f,
            JungleMudMultiplier = 2.2f
        };
    }
}

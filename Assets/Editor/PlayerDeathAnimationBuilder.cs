using System.Collections.Generic;
using System.IO;
using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Génère les clips de mort du soldat et leur Animator Controller (un état et un trigger par <see cref="DeathType"/>),
    /// puis les branche sur le joueur des scènes démo.
    /// </summary>
    /// <remarks>
    /// Les clips sont écrits par code, comme le modèle (SoldierModelBuilder) : les poses clés sont lisibles et réglables
    /// ici. Régénérer garde les GUID des assets (clip et contrôleur sont vidés puis remplis, pas recréés).
    /// Les chemins des courbes partent de la racine du joueur, qui porte l'Animator : « Visual/Hips/... ».
    /// Rotation de repos de toutes les articulations : (0, 0, 0). Convention des angles (en z, personnage tourné vers +x) :
    /// buste négatif = penché en avant ; cuisse et bras positifs = vers l'avant ; tibia négatif = genou plié.
    /// </remarks>
    public static class PlayerDeathAnimationBuilder
    {
        public const string AnimationFolder = "Assets/Art/Characters/Player/Animations";
        public const string ControllerPath = AnimationFolder + "/PlayerDeath.controller";

        /// <summary>Nom de la méthode de <see cref="PlayerHealth"/> appelée par l'Animation Event de fin.</summary>
        private const string FinishedEventName = nameof(PlayerHealth.OnDeathAnimationFinished);
        /// <summary>Méthode de <see cref="PlayerHealth"/> qui fait jaillir une éclaboussure (paramètre : taille).</summary>
        public const string SplashEventName = nameof(PlayerHealth.OnDeathSplash);


        public const string SoldierPrefabPath = "Assets/Art/Characters/Player/Soldier.prefab";
        private const string Hips = "Visual/Hips";
        private const string Torso = Hips + "/Torso";
        private const string Head = Torso + "/Head";
        private const string WeaponPivot = Torso + "/WeaponPivot";
        private const string ArmR = Torso + "/UpperArm_R";
        private const string ForearmR = ArmR + "/Forearm_R";
        private const string ArmL = Torso + "/UpperArm_L";
        private const string ForearmL = ArmL + "/Forearm_L";
        private const string ThighR = Hips + "/Thigh_R";
        private const string ShinR = ThighR + "/Shin_R";
        private const string FootR = ShinR + "/Foot_R";
        private const string ThighL = Hips + "/Thigh_L";
        private const string ShinL = ThighL + "/Shin_L";
        private const string FootL = ShinL + "/Foot_L";

        /// <summary>Durée de transition vers l'état de mort : adoucit le passage depuis la pose de course.</summary>
        private const float TransitionDuration = 0.05f;

        /// <summary>Pose clé : angles en degrés (rotation z) et décalage du bassin par rapport au repos.</summary>
        private class Pose
        {
            public float Time;
            public float HipsX, HipsDrop;
            // Rotation du bassin : bascule tout le corps (positif = vers l'arrière).
            public float HipsRot;
            public float Torso, Head;
            public float ArmR, ForearmR, ArmL, ForearmL;
            public float ThighR, ShinR, FootR, ThighL, ShinL, FootL;
            // Rotation de l'arme tenue (pivot sur le buste). Animée seulement si un clip s'en sert :
            // sinon l'arme garde l'angle de visée qu'elle avait au moment de la mort.
            public float Weapon;

            public Pose At(float time)
            {
                var copy = (Pose)MemberwiseClone();
                copy.Time = time;
                return copy;
            }
        }

        /// <summary>
        /// Poses clés par cause de mort. Une cause absente n'a pas encore de clip : le joueur meurt sans animation
        /// (rechargement direct). Les morts sont ajoutées une par une, après validation.
        /// </summary>
        private static Dictionary<DeathType, Pose[]> Definitions => new Dictionary<DeathType, Pose[]>
        {
            { DeathType.Spikes, SpikesFall() },
            { DeathType.SpikesHead, SpikesHead() },
            { DeathType.Grenade, Grenade() },
            { DeathType.Bullet, Bullet() },
            { DeathType.Drowning, Drowning() },
            { DeathType.Cafard, Cafard() },
        };

        /// <summary>
        /// Événements en plus de celui de fin : (temps, méthode, paramètre). Noyade : grosse éclaboussure à l'entrée
        /// dans l'eau, petites quand les bras frappent l'eau et quand les mains disparaissent.
        /// </summary>
        private static Dictionary<DeathType, (float Time, string Function, float Parameter)[]> ExtraEvents =>
            new Dictionary<DeathType, (float, string, float)[]>
        {
            {
                DeathType.Drowning, new[]
                {
                    (0f, SplashEventName, 1f),
                    // Bras qui frappent l'eau pendant qu'il se débat.
                    (0.5f, SplashEventName, 0.4f),
                    (0.9f, SplashEventName, 0.4f),
                    // Les mains disparaissent.
                    (1.55f, SplashEventName, 0.5f),
                }
            },
        };

        /// <summary>
        /// Chute sur des pics : réception brutale (bras projetés en l'air, buste rejeté en arrière),
        /// le corps s'enfonce dans les pics, genoux pliés, puis s'effondre vers l'avant, deux soubresauts et reste empalé.
        /// </summary>
        private static Pose[] SpikesFall()
        {
            var rest = new Pose();
            var impact = new Pose
            {
                HipsDrop = 0.17f, Torso = 14f, Head = 20f,
                ArmR = 150f, ForearmR = 30f, ArmL = 125f, ForearmL = 40f,
                ThighR = 50f, ShinR = -95f, FootR = 45f, ThighL = 35f, ShinL = -80f, FootL = 45f,
            };
            var impaled = new Pose
            {
                HipsDrop = 0.31f, Torso = -18f, Head = -8f,
                ArmR = 100f, ForearmR = 60f, ArmL = 80f, ForearmL = 50f,
                ThighR = 75f, ShinR = -130f, FootR = 55f, ThighL = 60f, ShinL = -120f, FootL = 60f,
            };
            var slumped = new Pose
            {
                HipsX = 0.05f, HipsDrop = 0.39f, Torso = -76f, Head = -30f,
                ArmR = 30f, ForearmR = 20f, ArmL = 15f, ForearmL = 10f,
                ThighR = 85f, ShinR = -140f, FootR = 55f, ThighL = 70f, ShinL = -130f, FootL = 60f,
            };
            Pose twitchUp = slumped.At(0f);
            twitchUp.Torso = -66f;
            twitchUp.Head = -18f;
            twitchUp.ArmR = 48f;
            twitchUp.ForearmR = 38f;
            Pose twitchDown = slumped.At(0f);
            twitchDown.Torso = -80f;
            twitchDown.Head = -35f;
            twitchDown.ArmR = 24f;
            twitchDown.ForearmR = 14f;
            Pose final = slumped.At(0f);
            final.HipsDrop = 0.41f;

            return new[]
            {
                rest.At(0f),
                impact.At(0.08f),
                impaled.At(0.22f),
                slumped.At(0.5f),
                twitchUp.At(0.62f),
                twitchDown.At(0.76f),
                final.At(0.95f),
                // Tenue de la pose finale avant l'Animation Event de fin.
                final.At(1.3f),
            };
        }

        /// <summary>
        /// Tête dans les pics du plafond : l'élan du saut enfonce la tête dans les pics (le corps remonte), elle part en arrière,
        /// les bras se lèvent par réflexe et les jambes se recroquevillent ; puis tout se relâche et le corps reste
        /// pendu par la tête, en se balançant de moins en moins. Le corps est figé à l'endroit du contact : il ne
        /// retombe pas au sol.
        /// </summary>
        private static Pose[] SpikesHead()
        {
            var rest = new Pose();
            var impact = new Pose
            {
                HipsDrop = -0.24f, Torso = 8f, Head = 28f,
                ArmR = 165f, ForearmR = 20f, ArmL = 140f, ForearmL = 30f,
                ThighR = 25f, ShinR = -40f, FootR = 20f, ThighL = -10f, ShinL = -30f, FootL = 25f,
            };
            var jolt = new Pose
            {
                HipsDrop = -0.19f, Torso = -6f, Head = 24f,
                ArmR = 110f, ForearmR = 50f, ArmL = 95f, ForearmL = 45f,
                ThighR = 35f, ShinR = -60f, FootR = 25f, ThighL = 5f, ShinL = -45f, FootL = 25f,
            };
            var limp = new Pose
            {
                HipsDrop = -0.16f, Torso = 6f, Head = 24f,
                ArmR = 12f, ForearmR = 10f, ArmL = -8f, ForearmL = 6f,
                ThighR = 14f, ShinR = -28f, FootR = 22f, ThighL = -4f, ShinL = -18f, FootL = 24f,
            };
            // Balancement du corps pendu : bras et jambes en retard sur le buste, amplitude décroissante.
            Pose swayBack = limp.At(0f);
            swayBack.Torso = -4f;
            swayBack.Head = 21f;
            swayBack.ArmR = -10f;
            swayBack.ArmL = 12f;
            swayBack.ThighR = -4f;
            swayBack.ThighL = 8f;
            Pose swayFront = limp.At(0f);
            swayFront.Torso = 3f;
            swayFront.ArmR = 6f;
            swayFront.ArmL = -4f;
            swayFront.ThighR = 5f;
            swayFront.ThighL = -2f;
            var final = new Pose
            {
                HipsDrop = -0.16f, Head = 24f,
                ArmR = 2f, ForearmR = 8f, ArmL = -2f, ForearmL = 6f,
                ThighR = 10f, ShinR = -22f, FootR = 20f, ThighL = -2f, ShinL = -15f, FootL = 22f,
            };

            return new[]
            {
                rest.At(0f),
                impact.At(0.06f),
                jolt.At(0.2f),
                limp.At(0.45f),
                swayBack.At(0.65f),
                swayFront.At(0.85f),
                final.At(1.05f),
                // Tenue de la pose finale avant l'Animation Event de fin.
                final.At(1.4f),
            };
        }

        /// <summary>
        /// Explosion : le souffle soulève le soldat et le projette en arrière (PlayerHealth le tourne face à l'explosion),
        /// bras et jambes ballants ; il bascule en l'air, retombe sur le dos, rebondit une fois, un dernier sursaut
        /// de jambe, puis reste étendu. Le corps est projeté par le bassin : la racine physique ne bouge pas.
        /// </summary>
        private static Pose[] Grenade()
        {
            // Hauteur du bassin au-dessus du sol quand le soldat est allongé (épaisseur du corps).
            const float lyingDrop = 0.53f;

            var rest = new Pose();
            var blast = new Pose
            {
                HipsX = -0.15f, HipsDrop = -0.3f, HipsRot = 25f, Torso = 15f, Head = 25f,
                ArmR = 120f, ForearmR = 20f, ArmL = 140f, ForearmL = 25f,
                ThighR = 40f, ShinR = -50f, FootR = 10f, ThighL = 20f, ShinL = -30f, FootL = 10f,
            };
            var apex = new Pose
            {
                HipsX = -0.9f, HipsDrop = -0.9f, HipsRot = 70f, Torso = 10f, Head = 20f,
                ArmR = 160f, ForearmR = 30f, ArmL = 150f, ForearmL = 35f,
                ThighR = 60f, ShinR = -70f, FootR = 15f, ThighL = 35f, ShinL = -40f, FootL = 15f,
            };
            var falling = new Pose
            {
                HipsX = -1.5f, HipsDrop = -0.4f, HipsRot = 95f, Torso = 5f, Head = 10f,
                ArmR = 165f, ForearmR = 20f, ArmL = 130f, ForearmL = 30f,
                ThighR = 45f, ShinR = -55f, FootR = 10f, ThighL = 25f, ShinL = -30f, FootL = 10f,
            };
            var landed = new Pose
            {
                HipsX = -1.75f, HipsDrop = lyingDrop, HipsRot = 90f, Head = -10f,
                ArmR = 150f, ForearmR = 15f, ArmL = 100f, ForearmL = 20f,
                ThighR = 20f, ShinR = -30f, FootR = 5f, ThighL = 10f, ShinL = -15f, FootL = 5f,
            };
            Pose bounce = landed.At(0f);
            bounce.HipsX = -1.88f;
            bounce.HipsDrop = lyingDrop - 0.11f;
            bounce.HipsRot = 84f;
            bounce.Head = -16f;
            bounce.ArmR = 160f;
            bounce.ThighR = 28f;
            Pose settled = landed.At(0f);
            settled.HipsX = -1.95f;
            Pose kick = settled.At(0f);
            kick.ThighR = 32f;
            kick.ShinR = -48f;
            var final = new Pose
            {
                HipsX = -1.95f, HipsDrop = lyingDrop, HipsRot = 90f, Head = -8f,
                ArmR = 140f, ForearmR = 12f, ArmL = 95f, ForearmL = 18f,
                ThighR = 15f, ShinR = -20f, FootR = 5f, ThighL = 5f, ShinL = -10f, FootL = 5f,
            };

            return new[]
            {
                rest.At(0f),
                blast.At(0.05f),
                apex.At(0.25f),
                falling.At(0.45f),
                landed.At(0.55f),
                bounce.At(0.65f),
                settled.At(0.78f),
                kick.At(0.95f),
                final.At(1.1f),
                // Tenue de la pose finale avant l'Animation Event de fin.
                final.At(1.5f),
            };
        }

        /// <summary>Temps des impacts de balle dans le clip <see cref="Bullet"/> (repris par la preview).</summary>
        public static readonly float[] BulletHitTimes = { 0.04f, 0.2f, 0.32f };

        /// <summary>
        /// Balles : trois impacts rapprochés font sursauter le buste vers l'arrière (PlayerHealth tourne le soldat
        /// vers le tireur) et le font reculer en titubant ; les genoux lâchent, il reste un instant à genoux,
        /// puis bascule vers l'avant, face contre terre, et ne bouge plus après un dernier sursaut du bras.
        /// </summary>
        private static Pose[] Bullet()
        {
            const float lyingDrop = 0.53f;

            var rest = new Pose();
            var hit1 = new Pose
            {
                HipsX = -0.04f, Torso = 14f, Head = 12f,
                ArmR = 40f, ForearmR = 30f, ArmL = 25f, ForearmL = 20f,
            };
            var recoil = new Pose
            {
                HipsX = -0.05f, Torso = 4f, Head = 4f,
                ArmR = 30f, ForearmR = 25f, ArmL = 18f, ForearmL = 15f,
            };
            var hit2 = new Pose
            {
                HipsX = -0.1f, HipsRot = 6f, Torso = 20f, Head = 18f,
                ArmR = 70f, ForearmR = 40f, ArmL = 50f, ForearmL = 30f,
                ThighR = -8f, ShinR = -5f, ThighL = 10f, ShinL = -20f, FootL = 10f,
            };
            var hit3 = new Pose
            {
                HipsX = -0.18f, HipsRot = 10f, Torso = 26f, Head = 24f,
                ArmR = 95f, ForearmR = 50f, ArmL = 70f, ForearmL = 40f,
                ThighR = -15f, ShinR = -10f, FootR = 10f, ThighL = 25f, ShinL = -40f, FootL = 15f,
            };
            var kneel = new Pose
            {
                HipsX = -0.2f, HipsDrop = 0.27f, Torso = 5f, Head = 0f,
                ArmR = 20f, ForearmR = 20f, ArmL = 10f, ForearmL = 15f,
                ThighR = 70f, ShinR = -120f, FootR = 50f, ThighL = 60f, ShinL = -110f, FootL = 50f,
            };
            Pose kneelSway = kneel.At(0f);
            kneelSway.Torso = -10f;
            kneelSway.Head = -15f;
            kneelSway.ArmR = 8f;
            kneelSway.ArmL = 0f;
            var toppling = new Pose
            {
                HipsX = -0.15f, HipsDrop = 0.42f, HipsRot = -45f, Torso = -10f, Head = -5f, Weapon = 45f,
                ArmR = 60f, ForearmR = 30f, ArmL = 80f, ForearmL = 25f,
                ThighR = 50f, ShinR = -80f, FootR = 30f, ThighL = 40f, ShinL = -70f, FootL = 30f,
            };
            // Allongé sur le ventre : bassin tourné de -90°, buste vers l'avant au sol, mollets un peu relevés,
            // arme couchée le long du corps (sinon elle pointerait dans le sol).
            var prone = new Pose
            {
                HipsX = -0.1f, HipsDrop = lyingDrop, HipsRot = -90f, Head = 6f, Weapon = 90f,
                ArmR = 150f, ForearmR = 10f, ArmL = 170f, ForearmL = 15f,
                ThighR = 5f, ShinR = -30f, FootR = 20f, ThighL = 0f, ShinL = -15f, FootL = 15f,
            };
            Pose bounce = prone.At(0f);
            bounce.HipsDrop = lyingDrop - 0.06f;
            bounce.HipsRot = -86f;
            bounce.Head = 12f;
            bounce.ShinR = -40f;
            Pose twitch = prone.At(0f);
            twitch.ArmR = 135f;
            twitch.ForearmR = 30f;

            return new[]
            {
                rest.At(0f),
                hit1.At(BulletHitTimes[0]),
                recoil.At(0.12f),
                hit2.At(BulletHitTimes[1]),
                hit3.At(BulletHitTimes[2]),
                kneel.At(0.52f),
                kneelSway.At(0.66f),
                toppling.At(0.78f),
                prone.At(0.9f),
                bounce.At(0.98f),
                prone.At(1.08f),
                twitch.At(1.2f),
                prone.At(1.32f),
                // Tenue de la pose finale avant l'Animation Event de fin.
                prone.At(1.6f),
            };
        }

        /// <summary>
        /// Noyade : le soldat tombe dans l'eau (grosse éclaboussure), se débat à la surface en battant l'eau des bras
        /// (petites éclaboussures), tête renversée pour respirer, puis coule : seules les mains dépassent avant de
        /// disparaître (dernière éclaboussure). Il passe derrière l'eau à la mort (PlayerHealth) : tout ce qui
        /// s'enfonce sous la surface est caché.
        /// </summary>
        private static Pose[] Drowning()
        {
            var rest = new Pose();
            // Plongeon : le corps s'enfonce un peu sous le choc, bras projetés en l'air.
            var entry = new Pose
            {
                HipsDrop = 0.2f, Torso = 8f, Head = 15f,
                ArmR = 150f, ForearmR = 40f, ArmL = 120f, ForearmL = 30f,
                ThighR = 30f, ShinR = -60f, FootR = 20f, ThighL = -15f, ShinL = -30f, FootL = 15f,
            };
            // Il remonte et se débat : un bras levé, l'autre frappe l'eau, en alternance.
            var struggle1 = new Pose
            {
                HipsDrop = 0f, Torso = -5f, Head = 25f,
                ArmR = 170f, ForearmR = 25f, ArmL = 55f, ForearmL = 40f,
                ThighR = -10f, ShinR = -40f, FootR = 15f, ThighL = 35f, ShinL = -70f, FootL = 20f,
            };
            var struggle2 = new Pose
            {
                HipsDrop = 0.12f, Torso = 6f, Head = 30f,
                ArmR = 60f, ForearmR = 45f, ArmL = 170f, ForearmL = 20f,
                ThighR = 30f, ShinR = -65f, FootR = 20f, ThighL = -10f, ShinL = -35f, FootL = 15f,
            };
            Pose struggle3 = struggle1.At(0f);
            struggle3.HipsDrop = 0.08f;
            struggle3.Head = 32f;
            Pose struggle4 = struggle2.At(0f);
            struggle4.HipsDrop = 0.3f;
            struggle4.Head = 35f;
            // Bras tendus vers le haut : il coule, il ne reste bientôt que les mains au-dessus de l'eau.
            var reaching = new Pose
            {
                HipsDrop = 0.75f, Head = 35f,
                ArmR = 175f, ForearmR = 10f, ArmL = 165f, ForearmL = 15f,
                ThighR = 10f, ShinR = -30f, FootR = 15f, ThighL = 5f, ShinL = -25f, FootL = 15f,
            };
            Pose handsOnly = reaching.At(0f);
            handsOnly.HipsDrop = 1.75f;
            handsOnly.ArmR = 178f;
            handsOnly.ArmL = 172f;
            Pose under = reaching.At(0f);
            under.HipsDrop = 2.3f;
            under.ArmR = 160f;
            under.ArmL = 150f;
            under.ForearmR = 20f;
            under.ForearmL = 25f;

            return new[]
            {
                rest.At(0f),
                entry.At(0.08f),
                struggle1.At(0.3f),
                struggle2.At(0.5f),
                struggle3.At(0.7f),
                struggle4.At(0.9f),
                reaching.At(1.1f),
                handsOnly.At(1.4f),
                under.At(1.62f),
                // Un temps sous l'eau, l'éclaboussure retombe, avant l'Animation Event de fin.
                under.At(2.05f),
            };
        }

        /// <summary>
        /// Cafard : la bête bondit sur la poitrine (PlayerHealth tourne le soldat vers elle). Il recule sous le choc en
        /// se protégeant des bras, bascule et tombe sur le dos ; allongé, il repousse la bête à bout de bras en battant
        /// des jambes, faiblit, puis les bras retombent au sol.
        /// </summary>
        private static Pose[] Cafard()
        {
            const float lyingDrop = 0.53f;

            var rest = new Pose();
            // Choc du bond : buste rejeté en arrière, avant-bras levés devant le visage.
            var impact = new Pose
            {
                HipsX = -0.08f, Torso = 22f, Head = 18f,
                ArmR = 110f, ForearmR = 75f, ArmL = 95f, ForearmL = 85f,
                ThighL = 18f, ShinL = -30f, FootL = 10f,
            };
            var stagger = new Pose
            {
                HipsX = -0.3f, HipsDrop = 0.05f, HipsRot = 28f, Torso = 14f, Head = 12f,
                ArmR = 100f, ForearmR = 70f, ArmL = 90f, ForearmL = 80f,
                ThighR = 35f, ShinR = -25f, FootR = 10f, ThighL = -10f, ShinL = -20f, FootL = 10f,
            };
            var falling = new Pose
            {
                HipsX = -0.6f, HipsDrop = 0.3f, HipsRot = 68f, Torso = 8f, Head = 10f,
                ArmR = 105f, ForearmR = 60f, ArmL = 95f, ForearmL = 70f,
                ThighR = 55f, ShinR = -40f, FootR = 10f, ThighL = 30f, ShinL = -35f, FootL = 10f,
            };
            // Sur le dos (bassin tourné de 90°) : à 90° aux épaules, les bras pointent vers le ciel et repoussent la bête.
            var landed = new Pose
            {
                HipsX = -0.8f, HipsDrop = lyingDrop, HipsRot = 90f, Head = 12f,
                ArmR = 85f, ForearmR = 35f, ArmL = 75f, ForearmL = 45f,
                ThighR = 45f, ShinR = -70f, FootR = 15f, ThighL = 30f, ShinL = -50f, FootL = 15f,
            };
            // Lutte : bras qui poussent chacun leur tour, jambes qui battent.
            Pose pushA = landed.At(0f);
            pushA.Head = 20f;
            pushA.ArmR = 95f;
            pushA.ForearmR = 10f;
            pushA.ArmL = 70f;
            pushA.ForearmL = 55f;
            pushA.ThighR = 60f;
            pushA.ShinR = -95f;
            pushA.ThighL = 15f;
            pushA.ShinL = -20f;
            Pose pushB = landed.At(0f);
            pushB.Head = 4f;
            pushB.ArmR = 70f;
            pushB.ForearmR = 50f;
            pushB.ArmL = 92f;
            pushB.ForearmL = 12f;
            pushB.ThighR = 20f;
            pushB.ShinR = -25f;
            pushB.ThighL = 55f;
            pushB.ShinL = -90f;
            // Il faiblit : bras pliés, la bête l'emporte.
            var weak = new Pose
            {
                HipsX = -0.8f, HipsDrop = lyingDrop, HipsRot = 90f, Head = -4f,
                ArmR = 60f, ForearmR = 70f, ArmL = 50f, ForearmL = 80f,
                ThighR = 30f, ShinR = -45f, FootR = 10f, ThighL = 20f, ShinL = -30f, FootL = 10f,
            };
            // Bras retombés au sol au-dessus de la tête, tête tournée sur le côté.
            var limp = new Pose
            {
                HipsX = -0.8f, HipsDrop = lyingDrop, HipsRot = 90f, Head = -14f,
                ArmR = 150f, ForearmR = 15f, ArmL = 120f, ForearmL = 20f,
                ThighR = 15f, ShinR = -20f, FootR = 5f, ThighL = 8f, ShinL = -12f, FootL = 5f,
            };
            Pose twitch = limp.At(0f);
            twitch.ForearmR = 40f;
            twitch.ThighR = 24f;
            twitch.ShinR = -34f;

            return new[]
            {
                rest.At(0f),
                impact.At(0.06f),
                stagger.At(0.2f),
                falling.At(0.36f),
                landed.At(0.46f),
                pushA.At(0.6f),
                pushB.At(0.74f),
                pushA.At(0.88f),
                pushB.At(1.02f),
                pushA.At(1.16f),
                weak.At(1.36f),
                limp.At(1.56f),
                twitch.At(1.72f),
                limp.At(1.84f),
                // Tenue de la pose finale avant l'Animation Event de fin.
                limp.At(2.15f),
            };
        }

        /// <summary>Génère (ou met à jour) tous les clips de mort définis et le contrôleur. Renvoie le contrôleur.</summary>
        public static AnimatorController BuildAll()
        {
            EnsureFolder(AnimationFolder);

            var clips = new Dictionary<DeathType, AnimationClip>();
            foreach (KeyValuePair<DeathType, Pose[]> entry in Definitions)
            {
                clips[entry.Key] = BuildClip(entry.Key, entry.Value);
            }

            AnimatorController controller = BuildController(clips);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>Clip de mort d'une cause, ou null s'il n'est pas encore défini.</summary>
        public static AnimationClip LoadClip(DeathType type)
        {
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath(type));
        }

        public static bool HasDefinition(DeathType type)
        {
            return Definitions.ContainsKey(type);
        }

        /// <summary>
        /// Branche la mort sur un joueur assemblé (racine avec Health et un enfant « Visual ») : Animator désactivé
        /// portant le contrôleur, et <see cref="PlayerHealth"/>.
        /// </summary>
        public static void SetupPlayer(GameObject player)
        {
            AnimatorController controller = BuildAll();

            if (!player.TryGetComponent(out Animator animator))
            {
                animator = player.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            // Le joueur peut mourir en bord d'écran : l'animation doit tourner même si le modèle sort du cadre.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = false;

            if (!player.TryGetComponent(out PlayerHealth playerHealth))
            {
                playerHealth = player.AddComponent<PlayerHealth>();
            }

            var so = new SerializedObject(playerHealth);
            so.FindProperty("_animator").objectReferenceValue = animator;

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Position de repos du bassin sous « Visual ». Le générateur de scène place « Visual » au centre du collider
        /// et y déplace le modèle sans le bouger dans le monde : le bassin y est donc décalé de l'offset du collider.
        /// Les courbes de position sont absolues, elles doivent partir de ce repos-là.
        /// </summary>
        public static Vector3 HipsRestPosition()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefabPath);
            Transform hips = prefab != null ? prefab.transform.Find("Hips") : null;
            if (hips == null)
            {
                Debug.LogError($"[RackAndRun] Bassin du soldat introuvable dans {SoldierPrefabPath}.");
                return Vector3.zero;
            }

            Vector2 offset = prefab.TryGetComponent(out BoxCollider2D box) ? box.offset : Vector2.zero;
            return hips.localPosition - (Vector3)offset;
        }

        /// <summary>Offset du collider du soldat : position de « Visual » sous la racine du joueur.</summary>
        public static Vector2 VisualOffset()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefabPath);
            return prefab != null && prefab.TryGetComponent(out BoxCollider2D box) ? box.offset : Vector2.zero;
        }

        private static string ClipPath(DeathType type)
        {
            return $"{AnimationFolder}/{PlayerHealth.ClipPrefix}{type}.anim";
        }

        private static AnimationClip BuildClip(DeathType type, Pose[] poses)
        {
            string path = ClipPath(type);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.ClearCurves();
            clip.frameRate = 60f;
            Vector3 hipsRest = HipsRestPosition();

            SetRotation(clip, Hips, poses, p => p.HipsRot);
            SetRotation(clip, Torso, poses, p => p.Torso);
            SetRotation(clip, Head, poses, p => p.Head);
            if (System.Array.Exists(poses, p => !Mathf.Approximately(p.Weapon, 0f)))
            {
                SetRotation(clip, WeaponPivot, poses, p => p.Weapon);
            }
            SetRotation(clip, ArmR, poses, p => p.ArmR);
            SetRotation(clip, ForearmR, poses, p => p.ForearmR);
            SetRotation(clip, ArmL, poses, p => p.ArmL);
            SetRotation(clip, ForearmL, poses, p => p.ForearmL);
            SetRotation(clip, ThighR, poses, p => p.ThighR);
            SetRotation(clip, ShinR, poses, p => p.ShinR);
            SetRotation(clip, FootR, poses, p => p.FootR);
            SetRotation(clip, ThighL, poses, p => p.ThighL);
            SetRotation(clip, ShinL, poses, p => p.ShinL);
            SetRotation(clip, FootL, poses, p => p.FootL);
            SetCurve(clip, Hips, "m_LocalPosition.x", poses, p => hipsRest.x + p.HipsX);
            SetCurve(clip, Hips, "m_LocalPosition.y", poses, p => hipsRest.y - p.HipsDrop);
            SetCurve(clip, Hips, "m_LocalPosition.z", poses, p => hipsRest.z);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            // Événements propres au clip (éclaboussures), puis fin du clip : PlayerHealth recharge le niveau.
            var events = new List<AnimationEvent>();
            if (ExtraEvents.TryGetValue(type, out (float Time, string Function, float Parameter)[] extras))
            {
                foreach ((float time, string function, float parameter) in extras)
                {
                    events.Add(new AnimationEvent { time = time, functionName = function, floatParameter = parameter });
                }
            }

            float end = poses[poses.Length - 1].Time;
            events.Add(new AnimationEvent { time = end, functionName = FinishedEventName });
            AnimationUtility.SetAnimationEvents(clip, events.ToArray());

            EditorUtility.SetDirty(clip);
            return clip;
        }

        // Rotation en angles d'Euler (z seul, x et y à 0), interpolée sans saut de quaternion.
        private static void SetRotation(AnimationClip clip, string path, Pose[] poses, System.Func<Pose, float> angle)
        {
            SetCurve(clip, path, "localEulerAnglesRaw.x", poses, p => 0f);
            SetCurve(clip, path, "localEulerAnglesRaw.y", poses, p => 0f);
            SetCurve(clip, path, "localEulerAnglesRaw.z", poses, angle);
        }

        private static void SetCurve(AnimationClip clip, string path, string property, Pose[] poses, System.Func<Pose, float> value)
        {
            var curve = new AnimationCurve();
            foreach (Pose pose in poses)
            {
                curve.AddKey(pose.Time, value(pose));
            }

            // Tangentes automatiques bornées : mouvement fluide sans dépasser les poses clés.
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }

            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), curve);
        }

        /// <summary>
        /// État de repos vide (l'Animator est éteint tant que le joueur vit), puis depuis Any State un état par clip,
        /// déclenché par le trigger qui porte le nom de la cause (« Spikes », « Grenade »…).
        /// </summary>
        private static AnimatorController BuildController(Dictionary<DeathType, AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            foreach (AnimatorControllerParameter parameter in controller.parameters)
            {
                controller.RemoveParameter(parameter);
            }

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                machine.RemoveAnyStateTransition(transition);
            }

            foreach (ChildAnimatorState child in machine.states)
            {
                machine.RemoveState(child.state);
            }

            AnimatorState alive = machine.AddState("Alive", new Vector3(300f, 0f));
            alive.writeDefaultValues = false;
            machine.defaultState = alive;

            int row = 0;
            foreach (DeathType type in System.Enum.GetValues(typeof(DeathType)))
            {
                controller.AddParameter(type.ToString(), AnimatorControllerParameterType.Trigger);
                if (!clips.TryGetValue(type, out AnimationClip clip))
                {
                    continue;
                }

                AnimatorState state = machine.AddState(clip.name, new Vector3(600f, 80f * row++));
                state.motion = clip;
                state.writeDefaultValues = false;

                AnimatorStateTransition toDeath = machine.AddAnyStateTransition(state);
                toDeath.AddCondition(AnimatorConditionMode.If, 0f, type.ToString());
                toDeath.hasExitTime = false;
                toDeath.duration = TransitionDuration;
                toDeath.canTransitionToSelf = false;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Modèles en cubes des ennemis, séparés des réglages de gameplay (EnemyPrefabBuilder.cs).
    /// Cotes en pixels du jeu (16 par unité) pour que chaque arête tombe sur la grille de la caméra pixel perfect.
    /// Repère : x vers l'avant (l'ennemi regarde vers +x), y vers le haut depuis les pieds, z négatif = côté caméra.
    /// Couleurs prises dans la palette du niveau (JungleArtGenerator). Chaque membre est porté par un os
    /// placé sur son articulation, pour pouvoir l'animer ensuite par rotation.
    /// </summary>
    /// <remarks>
    /// Les modèles sont symétriques en z : pour regarder à gauche, EnemyBase fait pivoter le modèle d'un demi-tour,
    /// ce qui amène le côté opposé face à la caméra. Chaque détail (arme, œil, poche) existe donc des deux côtés.
    /// </remarks>
    public static partial class EnemyPrefabBuilder
    {
        private const float Px = 1f / 16f;

        // Position absolue (en pixels, repère du modèle) de chaque os, pour placer ses enfants en coordonnées absolues.
        private static readonly Dictionary<Transform, Vector3> BonePivots = new Dictionary<Transform, Vector3>();

        private static Transform Bone(Transform parent, string name, float x, float y, float z)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent, false);
            var pivot = new Vector3(x, y, z);
            bone.localPosition = (pivot - PivotOf(parent)) * Px;
            BonePivots[bone] = pivot;
            return bone;
        }

        private static Vector3 PivotOf(Transform bone) => BonePivots.TryGetValue(bone, out Vector3 pivot) ? pivot : Vector3.zero;

        // Pavé donné par ses bornes en pixels, en coordonnées absolues du modèle.
        private static void Block(Transform bone, string name, string material, string hex,
            float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            AddBox(bone, name, material, hex, (center - PivotOf(bone)) * Px,
                new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)) * Px);
        }

        // Même pavé des deux côtés du corps (z donné pour le côté caméra, négatif).
        private static void Pair(Transform bone, string name, string material, string hex,
            float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Block(bone, name + "_R", material, hex, x0, x1, y0, y1, z0, z1);
            Block(bone, name + "_L", material, hex, x0, x1, y0, y1, -z1, -z0);
        }

        // Infanterie : combattant en tenue noire et chapeau conique de paille, fusil d'assaut à la hanche.
        // Hauteur 31 px avec le chapeau. Bout du canon en (14, 17) px, aligné sur le _muzzleOffset (0,9 ; 1,1).
        private static void BuildInfantryModel(Transform model)
        {
            BonePivots[model] = Vector3.zero;
            const string Shirt = "4A3B33", ShirtDark = "2A211D", Skin = "E2A877", SkinDark = "B97E55";
            const string Straw = "C9A06A", StrawDark = "A27A48", Belt = "4A2E1A", Sandal = "3A2418";
            const string Wood = "6E4526", WoodDark = "3E2614", Metal = "4F4A44", MetalDark = "2A211D";

            Transform hips = Bone(model, "Hips", 0, 13, 0);
            Block(hips, "Belt", "Infantry_Belt", Belt, -3, 4, 12, 14, -4, 4);
            Pair(hips, "Pouch", "Infantry_Pouch", "8A6A44", 1, 4, 10, 13, -5, -4);

            foreach (float side in new[] { -1f, 1f })
            {
                float z = 2.5f * side;
                string suffix = side < 0 ? "_R" : "_L";
                Transform thigh = Bone(hips, "Thigh" + suffix, 0, 13, z);
                Block(thigh, "Thigh", "Infantry_Shirt", Shirt, -2, 2, 7, 13, z - 1.5f, z + 1.5f);
                Transform shin = Bone(thigh, "Shin" + suffix, 0, 7, z);
                Block(shin, "Shin", "Infantry_Shirt", Shirt, -2, 1, 2, 7, z - 1.5f, z + 1.5f);
                Block(shin, "Ankle", "Infantry_Skin", Skin, -1, 1, 1, 2, z - 1, z + 1);
                Block(shin, "Sandal", "Infantry_Sandal", Sandal, -2, 3, 0, 1, z - 1.5f, z + 1.5f);
            }

            Transform torso = Bone(hips, "Torso", 0, 14, 0);
            Block(torso, "Shirt", "Infantry_Shirt", Shirt, -3, 3, 14, 23, -4, 4);
            Block(torso, "ShirtBack", "Infantry_ShirtDark", ShirtDark, -3, -2, 14, 23, -4.1f, 4.1f);
            Block(torso, "Collar", "Infantry_ShirtDark", ShirtDark, -2, 3, 22, 23, -4.1f, 4.1f);
            Pair(torso, "Strap", "Infantry_Belt", Belt, 0, 1, 15, 23, -4.2f, -4.1f);

            Transform head = Bone(torso, "Head", 0, 23, 0);
            Block(head, "Neck", "Infantry_SkinDark", SkinDark, -1, 2, 23, 24, -2, 2);
            Block(head, "Face", "Infantry_Skin", Skin, -2, 3, 24, 28, -3, 3);
            Block(head, "Hair", "Infantry_Hair", "1A1410", -2, -1, 25, 28, -3.1f, 3.1f);
            Pair(head, "Eye", "Infantry_Eye", "1A1410", 2, 3, 26, 27, -3.2f, -2.5f);
            Block(head, "Nose", "Infantry_SkinDark", SkinDark, 3, 4, 25, 26, -1, 1);
            // Chapeau conique : quatre étages de plus en plus étroits.
            Block(head, "HatBrim", "Infantry_Straw", Straw, -6, 7, 27, 28, -6, 6);
            Block(head, "HatMid", "Infantry_StrawDark", StrawDark, -4, 5, 28, 29, -4, 4);
            Block(head, "HatTop", "Infantry_Straw", Straw, -2, 3, 29, 30, -2, 2);
            Block(head, "HatTip", "Infantry_StrawDark", StrawDark, 0, 1, 30, 31, -1, 1);

            foreach (float side in new[] { -1f, 1f })
            {
                string suffix = side < 0 ? "_R" : "_L";
                // Coude plié, mains sur le fusil.
                Transform arm = Bone(torso, "UpperArm" + suffix, 0, 22, 5 * side);
                Block(arm, "Sleeve", "Infantry_Shirt", Shirt, -1, 2, 17, 22, 4 * side, 6 * side);
                Transform forearm = Bone(arm, "Forearm" + suffix, 1, 17, 5 * side);
                Block(forearm, "Forearm", "Infantry_Skin", Skin, 0, 5, 16, 18, 4 * side, 6 * side);

                float zf = 7 * side;
                Transform rifle = Bone(torso, "Weapon" + suffix, 4, 17, zf);
                Block(rifle, "Stock", "Infantry_Wood", Wood, -3, 1, 15, 18, zf - 0.5f, zf + 0.5f);
                Block(rifle, "Receiver", "Infantry_Metal", Metal, 1, 8, 16, 18, zf - 0.5f, zf + 0.5f);
                Block(rifle, "Handguard", "Infantry_Wood", Wood, 8, 11, 16, 18, zf - 0.5f, zf + 0.5f);
                Block(rifle, "Barrel", "Infantry_MetalDark", MetalDark, 11, 14, 16.5f, 17.5f, zf - 0.4f, zf + 0.4f);
                Block(rifle, "Magazine", "Infantry_MetalDark", MetalDark, 5, 7, 13, 16, zf - 0.4f, zf + 0.4f);
                Block(rifle, "MagazineTip", "Infantry_MetalDark", MetalDark, 6, 8, 12, 13, zf - 0.4f, zf + 0.4f);
                Block(rifle, "Grip", "Infantry_WoodDark", WoodDark, 2, 3, 14, 16, zf - 0.4f, zf + 0.4f);
            }
        }

        // Cafard : blatte géante, carapace brune luisante et yeux rouges. Corps bas et long (11 px de haut, 26 de long).
        private static void BuildCafardModel(Transform model)
        {
            BonePivots[model] = Vector3.zero;
            const string Shell = "56372A", ShellLight = "74503A", ShellHi = "94694A", ShellDark = "3A2418";
            const string Leg = "2A1A0F", Eye = "C8443A", Antenna = "1E120C";

            Transform body = Bone(model, "Body", 0, 6, 0);
            Block(body, "Belly", "Cafard_ShellDark", ShellDark, -8, 6, 3, 6, -5, 5);
            Block(body, "Abdomen", "Cafard_Shell", Shell, -9, 3, 5, 9, -5, 5);
            Block(body, "AbdomenTop", "Cafard_ShellLight", ShellLight, -8, 2, 9, 10, -4, 4);
            Block(body, "Shine", "Cafard_ShellHi", ShellHi, -5, 0, 10, 11, -2, 2);
            Block(body, "WingSplit", "Cafard_ShellDark", ShellDark, -9, 2, 9, 11.1f, -0.5f, 0.5f);
            Block(body, "Tail", "Cafard_ShellDark", ShellDark, -11, -9, 5, 7, -2, 2);
            Block(body, "Shield", "Cafard_ShellLight", ShellLight, 2, 7, 5, 10, -4, 4);
            Block(body, "ShieldShine", "Cafard_ShellHi", ShellHi, 3, 6, 9, 10, -2, 2);

            Transform head = Bone(body, "Head", 7, 6, 0);
            Block(head, "Head", "Cafard_ShellDark", ShellDark, 7, 10, 3, 7, -2.5f, 2.5f);
            Pair(head, "Eye", "Cafard_Eye", Eye, 8, 10, 5, 7, -2.7f, -2);
            Block(head, "Mandibles", "Cafard_Leg", Leg, 10, 12, 3, 4, -1.5f, 1.5f);
            Pair(head, "Antenna", "Cafard_Antenna", Antenna, 9, 13, 7, 8, -2, -1);
            Pair(head, "AntennaTip", "Cafard_Antenna", Antenna, 13, 17, 8, 9, -2, -1);

            // Trois paires de pattes : une cuisse sous le corps, un tibia qui s'écarte vers l'avant ou l'arrière.
            float[] legX = { -6, -1, 4 };
            for (int i = 0; i < legX.Length; i++)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    float z = 6 * side;
                    float x = legX[i];
                    Transform leg = Bone(body, $"Leg{i}" + (side < 0 ? "_R" : "_L"), x, 5, z);
                    Block(leg, "Thigh", "Cafard_Leg", Leg, x - 1, x + 1, 3, 6, z - 0.5f, z + 0.5f);
                    float reach = i == 0 ? -2 : i == 2 ? 2 : 0;
                    Block(leg, "Shin", "Cafard_Leg", Leg, x - 1 + reach, x + 1 + reach, 0, 3, z - 0.5f, z + 0.5f);
                }
            }
        }

        // Unité lourde : brute bras nus, gilet pare-éclats et mitrailleuse à refroidissement.
        // Hauteur 37 px. Bout du canon en (22, 19) px, aligné sur le _muzzleOffset (1,4 ; 1,2).
        private static void BuildHeavyModel(Transform model)
        {
            BonePivots[model] = Vector3.zero;
            const string Uniform = "1B4A22", UniformDark = "0F2A14", Pants = "2F5E24";
            const string Vest = "5C3A22", VestLight = "74502F", Skin = "E2A877", SkinDark = "B97E55";
            const string Helmet = "2F5E24", HelmetLight = "4F8A2E", Boot = "3A2418", Brass = "F2C43A";
            const string Metal = "4F4A44", MetalDark = "2A211D", Pack = "5C3A22";

            Transform hips = Bone(model, "Hips", 0, 16, 0);
            Block(hips, "Belt", "Heavy_Belt", "4A2E1A", -6, 6, 15, 17, -6, 6);
            foreach (float side in new[] { -1f, 1f })
            {
                float z = 3.5f * side;
                string suffix = side < 0 ? "_R" : "_L";
                Transform thigh = Bone(hips, "Thigh" + suffix, 0, 16, z);
                Block(thigh, "Thigh", "Heavy_Pants", Pants, -3, 3, 8, 16, z - 2.5f, z + 2.5f);
                Transform shin = Bone(thigh, "Shin" + suffix, 0, 8, z);
                Block(shin, "Shin", "Heavy_Pants", Pants, -3, 2, 3, 8, z - 2.5f, z + 2.5f);
                Block(shin, "Boot", "Heavy_Boot", Boot, -3, 5, 0, 3, z - 2.5f, z + 2.5f);
            }

            Transform torso = Bone(hips, "Torso", 0, 17, 0);
            Block(torso, "Shirt", "Heavy_Uniform", Uniform, -6, 6, 17, 29, -6, 6);
            Block(torso, "Vest", "Heavy_Vest", Vest, -6.5f, 6.5f, 18, 28, -6.5f, 6.5f);
            Pair(torso, "VestPlate", "Heavy_VestLight", VestLight, 1, 6.5f, 20, 27, -6.6f, -6.5f);
            Block(torso, "Collar", "Heavy_UniformDark", UniformDark, -5, 5, 28, 29, -6.1f, 6.1f);
            // Bande de cartouches en écharpe, en marches d'escalier.
            for (int i = 0; i < 5; i++)
            {
                Pair(torso, "AmmoBelt" + i, "Heavy_Brass", Brass, -5 + i * 2, -3 + i * 2, 20 + i * 2, 22 + i * 2, -6.8f, -6.6f);
            }

            Block(torso, "Backpack", "Heavy_Pack", Pack, -10, -6, 17, 28, -5, 5);
            Block(torso, "BackpackFlap", "Heavy_VestLight", VestLight, -10.5f, -6, 25, 28, -5.1f, 5.1f);

            Transform head = Bone(torso, "Head", 0, 29, 0);
            Block(head, "Neck", "Heavy_SkinDark", SkinDark, -2, 2, 29, 30, -3, 3);
            Block(head, "Face", "Heavy_Skin", Skin, -3, 3, 30, 34, -3.5f, 3.5f);
            Block(head, "Jaw", "Heavy_SkinDark", SkinDark, 0, 3, 30, 31, -3.6f, 3.6f);
            Pair(head, "Eye", "Heavy_Eye", "1A1410", 1, 3, 32, 33, -3.7f, -3);
            Block(head, "Helmet", "Heavy_Helmet", Helmet, -4, 4, 33, 36, -4.5f, 4.5f);
            Block(head, "HelmetTop", "Heavy_HelmetLight", HelmetLight, -3, 3, 36, 37, -3.5f, 3.5f);
            Block(head, "HelmetRim", "Heavy_UniformDark", UniformDark, -4.5f, 4.5f, 33, 34, -5, 5);

            foreach (float side in new[] { -1f, 1f })
            {
                string suffix = side < 0 ? "_R" : "_L";
                // Bras nus et épais, mains sur la mitrailleuse.
                Transform arm = Bone(torso, "UpperArm" + suffix, 0, 27, 8 * side);
                Block(arm, "Shoulder", "Heavy_Uniform", Uniform, -2, 3, 24, 28, 6.5f * side, 10 * side);
                Block(arm, "Arm", "Heavy_Skin", Skin, -1, 3, 20, 24, 7 * side, 9.5f * side);
                Transform forearm = Bone(arm, "Forearm" + suffix, 2, 20, 8 * side);
                Block(forearm, "Forearm", "Heavy_Skin", Skin, 1, 8, 18, 21, 7 * side, 9.5f * side);

                float zg = 11 * side;
                Transform gun = Bone(torso, "Weapon" + suffix, 6, 19, zg);
                Block(gun, "Stock", "Heavy_Metal", Metal, -1, 3, 17, 21, zg - 0.5f, zg + 0.5f);
                Block(gun, "Receiver", "Heavy_Metal", Metal, 3, 13, 17, 21, zg - 1, zg + 1);
                Block(gun, "TopCover", "Heavy_MetalDark", MetalDark, 4, 12, 21, 22, zg - 0.8f, zg + 0.8f);
                Block(gun, "CarryHandle", "Heavy_MetalDark", MetalDark, 7, 10, 22, 23, zg - 0.3f, zg + 0.3f);
                Block(gun, "Jacket", "Heavy_MetalDark", MetalDark, 13, 20, 18, 21, zg - 0.6f, zg + 0.6f);
                for (int i = 0; i < 3; i++)
                {
                    // Trous de refroidissement, sur la face tournée vers l'extérieur.
                    float zOut = zg + 0.65f * side;
                    Block(gun, "JacketHole" + i, "Heavy_Metal", Metal, 14 + i * 2, 15 + i * 2, 19, 20, zOut - 0.05f, zOut + 0.05f);
                }

                Block(gun, "Barrel", "Heavy_MetalDark", MetalDark, 20, 22, 18.5f, 19.5f, zg - 0.3f, zg + 0.3f);
                Block(gun, "AmmoBox", "Heavy_Pants", Pants, 4, 9, 12, 17, zg - 1, zg + 1);
                Block(gun, "AmmoFeed", "Heavy_Brass", Brass, 9, 11, 16, 17, zg - 0.4f, zg + 0.4f);
            }
        }

        // Unité de soutien : frelon géant qui porte un pot de feu ou de glu. Centré sur son point de vol.
        private static void BuildSupportModel(Transform model)
        {
            BonePivots[model] = Vector3.zero;
            const string Gold = "F2C43A", GoldLight = "FFE07A", Stripe = "1E120C", Thorax = "3A2418", ThoraxLight = "56372A";
            const string Head = "F28A3A", Eye = "1A1410", Wing = "C4F2E6", Leg = "2A1A0F", Pot = "8A2A16", Rope = "C9B27A";

            Transform body = Bone(model, "Body", 0, 0, 0);
            Block(body, "Abdomen", "Support_Gold", Gold, -10, -2, -3, 3, -3, 3);
            Block(body, "AbdomenTop", "Support_GoldLight", GoldLight, -9, -3, 3, 4, -2, 2);
            Block(body, "Stripe0", "Support_Stripe", Stripe, -8, -7, -3.1f, 3.1f, -3.1f, 3.1f);
            Block(body, "Stripe1", "Support_Stripe", Stripe, -5, -4, -3.1f, 3.1f, -3.1f, 3.1f);
            Block(body, "AbdomenTip", "Support_Gold", Gold, -12, -10, -2, 2, -2, 2);
            Block(body, "Stinger", "Support_Stripe", Stripe, -14, -12, -1, 0, -0.5f, 0.5f);
            Block(body, "Thorax", "Support_Thorax", Thorax, -2, 3, -2, 3, -3, 3);
            Block(body, "ThoraxFuzz", "Support_ThoraxLight", ThoraxLight, -1, 2, 3, 4, -2, 2);

            Transform head = Bone(body, "Head", 3, 1, 0);
            Block(head, "Head", "Support_Head", Head, 3, 7, -1, 3, -2.5f, 2.5f);
            Pair(head, "Eye", "Support_Eye", Eye, 5, 7, 1, 3, -2.7f, -2);
            Block(head, "Mandibles", "Support_Leg", Leg, 7, 8, -1, 0, -1, 1);

            foreach (float side in new[] { -1f, 1f })
            {
                Transform wing = Bone(body, side < 0 ? "Wing_R" : "Wing_L", 0, 3, 3 * side);
                Block(wing, "Wing", "Support_Wing", Wing, -7, 2, 3, 4, 3 * side, 10 * side);
            }

            for (int i = 0; i < 3; i++)
            {
                Pair(body, "Leg" + i, "Support_Leg", Leg, -1 + i * 2, i * 2, -6, -2, -3.5f, -2.5f);
            }

            Transform payload = Bone(body, "Payload", 0, -5, 0);
            Block(payload, "Rope", "Support_Rope", Rope, -0.5f, 0.5f, -6, -3, -0.5f, 0.5f);
            Block(payload, "Pot", "Support_Pot", Pot, -2, 2, -10, -6, -2, 2);
            Block(payload, "PotRim", "Support_Stripe", Stripe, -2.5f, 2.5f, -7, -6, -2.5f, 2.5f);
        }

        // Embusqué de tunnel : combattant des galeries, même famille que l'infanterie (tenue noire, peau, bois et métal
        // identiques) mais couvert de terre, bandeau kaki noué à la place du chapeau conique (trop large pour un boyau)
        // et carabine courte épaulée. On ne le voit qu'à partir des cuisses : il se tient debout dans son trou.
        // Hauteur 23 px. Jambes fixes, sans os Thigh/Shin : EnemyAnimator n'anime que le buste (respiration, arme
        // relevée avant chaque tir). Tout est au-dessus du pivot : TunnelAmbusher étire le modèle depuis le sol.
        // Bout du canon en (10, 17) px, aligné sur le _muzzleOffset (0,65 ; 1,05).
        private static void BuildTunnelAmbusherModel(Transform model)
        {
            BonePivots[model] = Vector3.zero;
            const string Shirt = "463A32", ShirtDark = "2A211D", Mud = "7A604A", MudDark = "5E4838";
            const string Skin = "E2A877", SkinDark = "B97E55", Hair = "1A1410", Band = "6E7A40", BandDark = "4E5A2E";
            const string Belt = "4A2E1A", Rig = "4E5A2E", RigDark = "3A4422";
            const string Wood = "6E4526", WoodDark = "3E2614", Metal = "4F4A44", MetalDark = "2A211D";

            // Haut des cuisses qui dépasse du trou. Porté par le modèle et non par Hips : il ne bouge pas quand
            // l'animation fait descendre le bassin pendant la visée.
            Block(model, "Legs", "Tunnel_Shirt", Shirt, -2, 2, 0, 7, -3.5f, 3.5f);
            Block(model, "LegsMud", "Tunnel_MudDark", MudDark, -2, 2, 0, 2, -3.6f, 3.6f);
            Pair(model, "KneeMud", "Tunnel_Mud", Mud, 0, 2, 2, 4, -3.7f, -3.6f);

            Transform hips = Bone(model, "Hips", 0, 7, 0);
            Block(hips, "Belt", "Tunnel_Belt", Belt, -3, 4, 6, 8, -4, 4);

            Transform torso = Bone(hips, "Torso", 0, 8, 0);
            Block(torso, "Shirt", "Tunnel_Shirt", Shirt, -3, 3, 8, 17, -4, 4);
            Block(torso, "ShirtBack", "Tunnel_ShirtDark", ShirtDark, -3, -2, 8, 17, -4.1f, 4.1f);
            Block(torso, "Collar", "Tunnel_ShirtDark", ShirtDark, -2, 3, 16, 17, -4.1f, 4.1f);
            Pair(torso, "Stain", "Tunnel_Mud", Mud, -2, 0, 9, 11, -4.1f, -4);
            // Porte-chargeurs de toile sur la poitrine, à la place des poches de ceinture de l'infanterie.
            Pair(torso, "RigStrap", "Tunnel_RigDark", RigDark, 0, 1, 11, 17, -4.2f, -4.1f);
            Block(torso, "Rig", "Tunnel_Rig", Rig, 3, 4, 10, 14, -3, 3);
            Block(torso, "RigFlap", "Tunnel_RigDark", RigDark, 3, 4, 13, 14, -3.1f, 3.1f);

            Transform head = Bone(torso, "Head", 0, 17, 0);
            Block(head, "Neck", "Tunnel_SkinDark", SkinDark, -1, 2, 17, 18, -2, 2);
            Block(head, "Face", "Tunnel_Skin", Skin, -2, 3, 18, 22, -3, 3);
            Block(head, "Hair", "Tunnel_Hair", Hair, -2, 3, 22, 23, -3, 3);
            Block(head, "HairBack", "Tunnel_Hair", Hair, -2, -1, 19, 22, -3.1f, 3.1f);
            Pair(head, "Eye", "Tunnel_Hair", Hair, 2, 3, 20, 21, -3.2f, -2.5f);
            Block(head, "Nose", "Tunnel_SkinDark", SkinDark, 3, 4, 19, 20, -1, 1);
            // Bandeau noué derrière la tête : ses pans en escalier donnent une silhouette qu'on ne confond pas
            // avec le chapeau conique de l'infanterie.
            Block(head, "Headband", "Tunnel_Band", Band, -2, 3, 21, 22, -3.2f, 3.2f);
            Block(head, "BandKnot", "Tunnel_BandDark", BandDark, -3, -2, 21, 22, -1, 1);
            Block(head, "BandTail", "Tunnel_Band", Band, -5, -3, 20, 21, -1, 1);
            Block(head, "BandTailEnd", "Tunnel_BandDark", BandDark, -6, -5, 19, 20, -1, 1);

            foreach (float side in new[] { -1f, 1f })
            {
                string suffix = side < 0 ? "_R" : "_L";
                // Carabine épaulée : coude bas, main avant sous le garde-main.
                Transform arm = Bone(torso, "UpperArm" + suffix, 0, 16, 5 * side);
                Block(arm, "Sleeve", "Tunnel_Shirt", Shirt, -1, 2, 12, 16, 4 * side, 6 * side);
                Block(arm, "ElbowMud", "Tunnel_Mud", Mud, -1, 2, 12, 13, 3.9f * side, 6.1f * side);
                Transform forearm = Bone(arm, "Forearm" + suffix, 1, 13, 5 * side);
                Block(forearm, "Forearm", "Tunnel_Skin", Skin, 1, 6, 13, 15, 4 * side, 6 * side);
                Block(forearm, "Hand", "Tunnel_Skin", Skin, 6, 8, 15, 16, 4 * side, 6 * side);

                // Carabine courte (11 px contre 17 pour le fusil de l'infanterie) : maniable dans un boyau.
                float zf = 7 * side;
                Transform carbine = Bone(torso, "Weapon" + suffix, 2, 17, zf);
                Block(carbine, "Stock", "Tunnel_Wood", Wood, -1, 2, 15, 17, zf - 0.5f, zf + 0.5f);
                Block(carbine, "Butt", "Tunnel_WoodDark", WoodDark, -1, 0, 14, 15, zf - 0.5f, zf + 0.5f);
                Block(carbine, "Receiver", "Tunnel_Metal", Metal, 2, 6, 16, 18, zf - 0.5f, zf + 0.5f);
                Block(carbine, "Handguard", "Tunnel_Wood", Wood, 6, 8, 16, 18, zf - 0.5f, zf + 0.5f);
                Block(carbine, "Barrel", "Tunnel_MetalDark", MetalDark, 8, 10, 16.5f, 17.5f, zf - 0.4f, zf + 0.4f);
                Block(carbine, "Magazine", "Tunnel_MetalDark", MetalDark, 4, 6, 13, 16, zf - 0.4f, zf + 0.4f);
                Block(carbine, "MagazineTip", "Tunnel_MetalDark", MetalDark, 5, 7, 12, 13, zf - 0.4f, zf + 0.4f);
                Block(carbine, "Grip", "Tunnel_WoodDark", WoodDark, 2, 3, 14, 16, zf - 0.4f, zf + 0.4f);
            }
        }

        // Ouverture du trou de l'embusqué hors cachette : fente noire et terre rejetée de part et d'autre, deux feuilles
        // de camouflage (couleurs des trappes du souterrain, JungleArtGenerator.Hideouts). Tout est au-dessus du sol :
        // elle s'affiche devant le terrain. Chaque pièce traverse z = 0, sinon PixelArtStyle lui retire son contour.
        private static void BuildTunnelMouth(Transform mouth)
        {
            BonePivots[mouth] = Vector3.zero;
            const string Hole = "050304", Dirt = "3E2E22", DirtDark = "2A1F18", DirtLight = "5A4432";
            const string Leaf = "4A5626", LeafLight = "6E7C38";

            Block(mouth, "Hole", "Tunnel_Hole", Hole, -8, 8, 0, 1, -6, 6);
            foreach (float side in new[] { -1f, 1f })
            {
                string rim = side < 0 ? "RimLeft" : "RimRight";
                Block(mouth, rim, "Tunnel_Dirt", Dirt, 8 * side, 13 * side, 0, 2, -6, 6);
                Block(mouth, rim + "Lip", "Tunnel_DirtDark", DirtDark, 8 * side, 9 * side, 1, 2, -6.1f, 6.1f);
                Block(mouth, rim + "Top", "Tunnel_DirtLight", DirtLight, 9 * side, 12 * side, 2, 3, -5, 5);
                Block(mouth, rim + "Clod", "Tunnel_DirtDark", DirtDark, 13 * side, 15 * side, 0, 1, -4, 4);
            }

            Block(mouth, "Leaf0", "Tunnel_Leaf", Leaf, -12, -10, 3, 4, -2, 2);
            Block(mouth, "Leaf1", "Tunnel_LeafLight", LeafLight, 10, 13, 3, 4, -2, 2);
        }
    }
}

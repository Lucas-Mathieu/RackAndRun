using System.Collections.Generic;
using System.IO;
using RackAndRun.Player;
using RackAndRun.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RackAndRun.Editor
{
    /// <summary>
    /// Outils d'éditeur pour convertir le prefab Soldier et le joueur de la scène ouverte en pixel art 2D
    /// (suppression des cubes 3D, conservation des os pour les animations de mort) et créer les profils visuels d'armes.
    /// </summary>
    public static class SoldierPixelSetup
    {
        private const string SoldierPrefabPath = "Assets/Art/Characters/Player/Soldier.prefab";
        private const string ProfilesFolder = "Assets/Settings/WeaponVisuals";

        private static readonly HashSet<string> KeptBones = new HashSet<string>
        {
            "Visual", "Hips", "Torso", "Head", "WeaponPivot",
            "UpperArm_R", "Forearm_R", "UpperArm_L", "Forearm_L",
            "Thigh_R", "Shin_R", "Foot_R", "Thigh_L", "Shin_L", "Foot_L"
        };

        [MenuItem("Tools/Rack & Run/Convertir le soldat en pixel art 2D")]
        public static void ConvertSoldierToPixelArt()
        {
            var profiles = EnsureWeaponVisualProfiles();
            int converted = 0;

            if (File.Exists(SoldierPrefabPath))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(SoldierPrefabPath);
                try
                {
                    ConvertRoot(root, profiles);
                    PrefabUtility.SaveAsPrefabAsset(root, SoldierPrefabPath);
                    converted++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            PlayerController scenePlayer = Object.FindFirstObjectByType<PlayerController>();
            if (scenePlayer != null)
            {
                Undo.RegisterFullObjectHierarchyUndo(scenePlayer.gameObject, "Convertir le soldat en pixel art 2D");
                ConvertRoot(scenePlayer.gameObject, profiles);
                EditorSceneManager.MarkSceneDirty(scenePlayer.gameObject.scene);
                converted++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[RackAndRun] Conversion pixel art 2D terminée ({converted} objet(s) mis à jour, profils créés dans {ProfilesFolder}).");
        }

        [MenuItem("Tools/Rack & Run/Créer les profils visuels d'armes")]
        public static void CreateProfilesMenu()
        {
            EnsureWeaponVisualProfiles();
            AssetDatabase.SaveAssets();
            Debug.Log($"[RackAndRun] Profils visuels d'armes prêts dans {ProfilesFolder}.");
        }

        private static (WeaponVisualProfile M16, WeaponVisualProfile Glock, WeaponVisualProfile M590) EnsureWeaponVisualProfiles()
        {
            EnsureFolder(ProfilesFolder);
            WeaponVisualProfile m16 = LoadOrCreateProfile("WeaponVisual_M16.asset", WeaponVisualKind.M16);
            WeaponVisualProfile g17 = LoadOrCreateProfile("WeaponVisual_Glock17.asset", WeaponVisualKind.Glock17);
            WeaponVisualProfile m590 = LoadOrCreateProfile("WeaponVisual_M590.asset", WeaponVisualKind.M590);
            return (m16, g17, m590);
        }

        private static WeaponVisualProfile LoadOrCreateProfile(string fileName, WeaponVisualKind kind)
        {
            string path = $"{ProfilesFolder}/{fileName}";
            WeaponVisualProfile existing = AssetDatabase.LoadAssetAtPath<WeaponVisualProfile>(path);
            if (existing != null)
            {
                return existing;
            }

            WeaponVisualProfile profile = ScriptableObject.CreateInstance<WeaponVisualProfile>();
            profile.ApplyDefaults(kind);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static void ConvertRoot(GameObject root, (WeaponVisualProfile M16, WeaponVisualProfile Glock, WeaponVisualProfile M590) profiles)
        {
            PixelArtStyle style = root.GetComponent<PixelArtStyle>();
            if (style != null)
            {
                Object.DestroyImmediate(style, true);
            }

            Transform visual = root.transform.Find("Visual");
            Transform rigRoot = visual != null ? visual : root.transform;
            Strip3DCubes(rigRoot);

            SoldierPixelVisual pixelVisual = root.GetComponent<SoldierPixelVisual>();
            if (pixelVisual == null)
            {
                pixelVisual = root.AddComponent<SoldierPixelVisual>();
            }

            if (visual != null)
            {
                var soVisual = new SerializedObject(pixelVisual);
                soVisual.FindProperty("_visual").objectReferenceValue = visual;
                soVisual.ApplyModifiedPropertiesWithoutUndo();
            }

            HeldWeaponVisual held = root.GetComponent<HeldWeaponVisual>();
            if (held == null)
            {
                held = root.AddComponent<HeldWeaponVisual>();
            }

            var soHeld = new SerializedObject(held);
            soHeld.FindProperty("_m16Profile").objectReferenceValue = profiles.M16;
            soHeld.FindProperty("_glockProfile").objectReferenceValue = profiles.Glock;
            soHeld.FindProperty("_m590Profile").objectReferenceValue = profiles.M590;
            soHeld.ApplyModifiedPropertiesWithoutUndo();

            if (root.GetComponent<WeaponDebrisPool>() == null)
            {
                root.AddComponent<WeaponDebrisPool>();
            }
        }

        // Supprime les maillages 3D et leurs conteneurs (Gun_*, cubes de corps) en gardant les 14 os d'animation.
        private static void Strip3DCubes(Transform node)
        {
            for (int i = node.childCount - 1; i >= 0; i--)
            {
                Transform child = node.GetChild(i);
                if (KeptBones.Contains(child.name))
                {
                    RemoveMeshComponents(child.gameObject);
                    Strip3DCubes(child);
                }
                else if (child.GetComponentInChildren<MeshRenderer>(true) != null || child.name.StartsWith("Gun_"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static void RemoveMeshComponents(GameObject go)
        {
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr, true);
            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf != null) Object.DestroyImmediate(mf, true);
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}

using RackAndRun.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RackAndRun.Editor
{
    /// <summary>
    /// Sérialise les références des prefabs d'armes 3D sur WeaponSelectShowcase dans MainMenu.unity
    /// pour que l'aperçu 3D fonctionne aussi dans les builds finaux (hors éditeur).
    /// </summary>
    public static class WeaponSelectSetup
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string WeaponPrefabsFolder = "Assets/Weapons/Prefabs";

        /// <summary>Mode batch : ouvre MainMenu, branche les prefabs et enregistre la scène.</summary>
        public static void WireAndSave()
        {
            EditorSceneManager.OpenScene(MainMenuScenePath);
            WireMainMenuWeaponPrefabs();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Tools/Rack & Run/Brancher les modèles 3D (MainMenu)")]
        public static void WireMainMenuWeaponPrefabs()
        {
            MainMenu menu = Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
            if (menu == null)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(MainMenuScenePath);
                menu = Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
                if (menu == null)
                {
                    Debug.LogError($"[RackAndRun] MainMenu introuvable dans {MainMenuScenePath}.");
                    return;
                }
            }

            var menuSo = new SerializedObject(menu);
            GameObject weaponPanel = menuSo.FindProperty("_weaponPanel").objectReferenceValue as GameObject;
            SerializedProperty choicesProp = menuSo.FindProperty("_weaponChoices");
            if (weaponPanel == null || choicesProp == null || choicesProp.arraySize == 0)
            {
                Debug.LogError("[RackAndRun] _weaponPanel ou _weaponChoices non renseignés sur MainMenu.");
                return;
            }

            Undo.RecordObject(weaponPanel, "Brancher les modèles 3D (MainMenu)");
            WeaponSelectShowcase showcase = weaponPanel.GetComponent<WeaponSelectShowcase>();
            if (showcase == null)
            {
                showcase = Undo.AddComponent<WeaponSelectShowcase>(weaponPanel);
            }

            var showcaseSo = new SerializedObject(showcase);
            SerializedProperty prefabsProp = showcaseSo.FindProperty("_prefabs");

            // Un seul modèle 3D par colonne (premier bouton de chaque colonne : Glock17, M16A2, M590).
            var seenColumns = new System.Collections.Generic.HashSet<Transform>();
            var keys = new System.Collections.Generic.List<string>();
            for (int i = 0; i < choicesProp.arraySize; i++)
            {
                SerializedProperty choice = choicesProp.GetArrayElementAtIndex(i);
                var btn = choice.FindPropertyRelative("_button").objectReferenceValue as UnityEngine.UI.Button;
                string key = choice.FindPropertyRelative("_weaponPrefab").stringValue;
                if (btn == null || string.IsNullOrEmpty(key)) continue;
                if (btn.transform.parent != null && !seenColumns.Add(btn.transform.parent)) continue;
                keys.Add(key);
            }

            prefabsProp.arraySize = keys.Count;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponPrefabsFolder}/{key}.prefab");
                float distScale = key == "Glock17" ? 1.02f : 0.96f;

                SerializedProperty elem = prefabsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("_weaponKey").stringValue = key;
                elem.FindPropertyRelative("_prefab").objectReferenceValue = prefab;
                elem.FindPropertyRelative("_distanceScale").floatValue = distScale;
            }

            showcaseSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(showcase);
            EditorSceneManager.MarkSceneDirty(weaponPanel.scene);
            Debug.Log("[RackAndRun] Modèles 3D branchés sur WeaponPanel. Sauvegarde MainMenu (Ctrl+S) pour les builds.");
        }
    }
}

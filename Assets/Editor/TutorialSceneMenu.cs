using RackAndRun.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Menus du parcours du tutoriel : le tester directement (la scène est construite si besoin) et oublier qu'il a
    /// été terminé, pour que « Jouer » au menu principal y repasse.
    /// </summary>
    public static class TutorialSceneMenu
    {
        private const string TutorialScene = "Assets/Scenes/Tutoriel_Jungle.unity";

        [MenuItem("Tools/Preview/4 - Parcours du tutoriel")]
        private static void PreviewTutorial()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TutorialScene) == null)
            {
                TutorialSceneBuilder.Build();
            }

            EditorSceneManager.OpenScene(TutorialScene);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Tools/Rack & Run/Réinitialiser le tutoriel (le rejouer à la prochaine partie)")]
        private static void ResetTutorial()
        {
            TutorialProgress.Reset();
            EditorUtility.DisplayDialog("Tutoriel", "Le tutoriel sera proposé à la prochaine partie lancée depuis le menu.", "OK");
        }
    }
}

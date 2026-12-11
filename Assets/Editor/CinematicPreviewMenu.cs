using UnityEditor;
using UnityEditor.SceneManagement;

namespace RackAndRun.EditorTools
{
    /// <summary>Prévisualisation de la cinématique : ouvre la scène Intro et lance le Play mode.</summary>
    public static class CinematicPreviewMenu
    {
        private const string IntroScene = "Assets/Scenes/Intro.unity";

        [MenuItem("Tools/Preview/2 - Cinématique phase A (avion)")]
        private static void PreviewPhaseA()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(IntroScene) == null)
            {
                if (!EditorUtility.DisplayDialog("Cinématique",
                        "La scène Intro n'existe pas encore. La construire maintenant ?", "Construire", "Annuler"))
                {
                    return;
                }

                IntroSceneBuilder.Build();
            }
            else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorSceneManager.OpenScene(IntroScene);
            EditorApplication.isPlaying = true;
        }
    }
}

using RackAndRun.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace RackAndRun.Level
{
    /// <summary>
    /// Point unique pour recharger ou changer de scène. Remet toujours le temps et le son en marche avant de charger :
    /// une scène chargée depuis le menu de pause (timeScale = 0) ne doit jamais démarrer figée.
    /// </summary>
    public static class SceneLoader
    {
        /// <summary>Recharge la scène en cours depuis son état d'origine.</summary>
        public static void Reload()
        {
            ResetTime();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }

#if UNITY_EDITOR
            // Scène absente des Build Settings (démos, scènes de test) : en Play mode dans l'éditeur, on la charge par son chemin.
            EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.name);
#endif
        }

        /// <summary>Vrai si une scène de ce nom est dans les Build Settings (donc chargeable par son nom).</summary>
        public static bool CanLoad(string sceneName)
        {
            return !string.IsNullOrWhiteSpace(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
        }

        /// <summary>Charge une scène déclarée dans les Build Settings. Faux si elle est introuvable.</summary>
        public static bool Load(string sceneName)
        {
            if (!CanLoad(sceneName))
            {
                Debug.LogWarning($"[SceneLoader] Scène « {sceneName} » introuvable dans les Build Settings.");
                GameSfx.PlayUi("ui_denied");
                return false;
            }

            GameSfx.PlayUiIfQuiet("ui_transition");
            ResetTime();
            SceneManager.LoadScene(sceneName);
            return true;
        }

        /// <summary>Quitte le jeu (dans l'éditeur : arrête le Play mode).</summary>
        public static void Quit()
        {
            ResetTime();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Temps normal et son actif (annule une pause en cours).</summary>
        public static void ResetTime()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        // Filet de sécurité : quel que soit le chemin qui a chargé la scène, elle démarre avec le temps qui s'écoule.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterSafetyNet()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                ResetTime();
            }
        }
    }
}

using RackAndRun.Audio;
using RackAndRun.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RackAndRun.Level
{
    /// <summary>
    /// Point unique pour recharger ou changer de scène. Remet toujours le temps et le son en marche avant de charger :
    /// une scène chargée depuis le menu de pause (timeScale = 0) ne doit jamais démarrer figée.
    /// </summary>
    public static class SceneLoader
    {
        public static bool IsLoading => SceneTransitionScreen.IsTransitioning;

        /// <summary>Recharge la scène en cours depuis son état d'origine.</summary>
        public static void Reload()
        {
            if (IsLoading)
            {
                return;
            }

            ResetTime();
            SceneTransitionScreen.BeginReload(ResetTime);
        }

        /// <summary>Vrai si une scène de ce nom est dans les Build Settings (donc chargeable par son nom).</summary>
        public static bool CanLoad(string sceneName)
        {
            return !string.IsNullOrWhiteSpace(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
        }

        /// <summary>
        /// Charge une scène déclarée dans les Build Settings. Faux si elle est introuvable.
        /// <paramref name="instant"/> saute l'écran de chargement (navigation entre menus, scènes légères).
        /// </summary>
        public static bool Load(string sceneName, bool instant = false)
        {
            if (IsLoading)
            {
                return false;
            }

            if (!CanLoad(sceneName))
            {
                Debug.LogWarning($"[SceneLoader] Scène « {sceneName} » introuvable dans les Build Settings.");
                GameSfx.PlayUi("ui_denied");
                return false;
            }

            ResetTime();
            if (instant)
            {
                SceneManager.LoadScene(sceneName);
                return true;
            }

            GameSfx.PlayUiIfQuiet("ui_transition");
            return SceneTransitionScreen.BeginLoad(sceneName, ResetTime);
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

using UnityEngine;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Se souvient, d'une session de jeu à l'autre, que le tutoriel a été terminé (PlayerPrefs).
    /// Le menu principal ne le propose plus ensuite : « Jouer » mène directement au premier niveau.
    /// </summary>
    public static class TutorialProgress
    {
        private const string CompletedKey = "RackAndRun.TutorialCompleted";

        /// <summary>Vrai si le joueur a déjà ramassé l'arme de fin du tutoriel.</summary>
        public static bool IsCompleted => PlayerPrefs.GetInt(CompletedKey, 0) == 1;

        public static void MarkCompleted()
        {
            PlayerPrefs.SetInt(CompletedKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Oublie le tutoriel terminé : la prochaine partie repasse par lui.</summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(CompletedKey);
            PlayerPrefs.Save();
        }
    }
}

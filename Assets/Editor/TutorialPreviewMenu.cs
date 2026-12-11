using RackAndRun.Tutorial;
using UnityEditor;
using UnityEngine;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Prévisualisations du tutoriel, dans la scène ouverte (le menu lance le Play mode s'il le faut).
    /// « 1 - Instructions de touches » fait défiler des instructions de test : on peut redéfinir une touche dans le menu
    /// pause, ou prendre une manette, et voir le bandeau se mettre à jour. Relancer le menu arrête la prévisualisation.
    /// </summary>
    public static class TutorialPreviewMenu
    {
        private const string PreviewName = "TutorialPromptPreview";
        private const string PendingKey = "RackAndRun.TutorialPreview.Pending";

        // Instructions de test : une par action concernée par le tutoriel.
        private static readonly string[] Samples =
        {
            "{MoveLeft} {MoveRight} : se déplacer",
            "{Jump} : sauter",
            "{Down} : descendre de la plateforme",
            "Maintiens {Crouch} pour t'accroupir",
            "Saute sur le champignon avec {Jump}",
            "{MoveRight} : avance jusqu'à l'arme pour la ramasser",
            "Maintenir {Skip} pour passer",
        };

        private const double SampleDuration = 3.0;

        private static double _nextSwitch;
        private static int _index;

        [MenuItem("Tools/Preview/1 - Instructions de touches")]
        private static void PreviewPrompts()
        {
            // Hors Play mode : on le lance dans la scène ouverte, la prévisualisation démarre dès qu'il est prêt.
            if (!EditorApplication.isPlaying)
            {
                SessionState.SetBool(PendingKey, true);
                EditorApplication.isPlaying = true;
                return;
            }

            Start();
        }

        // Après le lancement du Play mode par le menu (le domaine est rechargé : on repasse par ici).
        [InitializeOnLoadMethod]
        private static void ResumeAfterEnteringPlayMode()
        {
            EditorApplication.playModeStateChanged -= OnEnteredPlayMode;
            EditorApplication.playModeStateChanged += OnEnteredPlayMode;
        }

        private static void OnEnteredPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                Start();
            }
        }

        private static void Start()
        {
            GameObject existing = GameObject.Find(PreviewName);
            if (existing != null)
            {
                Stop();
                Object.Destroy(existing);
                return;
            }

            var go = new GameObject(PreviewName);
            go.AddComponent<TutorialPromptDisplay>();
            _index = -1;
            _nextSwitch = 0.0;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _nextSwitch)
            {
                return;
            }

            GameObject go = GameObject.Find(PreviewName);
            if (go == null || !go.TryGetComponent(out TutorialPromptDisplay display))
            {
                Stop();
                return;
            }

            _index = (_index + 1) % Samples.Length;
            display.Show(Samples[_index]);
            _nextSwitch = EditorApplication.timeSinceStartup + SampleDuration;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode)
            {
                Stop();
            }
        }

        private static void Stop()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        }
    }
}

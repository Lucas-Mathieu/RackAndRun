using System;
using System.Collections;
using RackAndRun.Level;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Joue la cinématique : les séquences de la liste, dans l'ordre, puis charge la scène suivante.
    /// Le joueur peut la passer en maintenant une touche (Échap ou Menu à la manette) : on charge alors directement la
    /// scène de reprise, sans jouer la suite. Le temps reste normal pendant toute la cinématique (Time.timeScale = 1)
    /// et l'est encore en sortie. Aucun contrôle du joueur ni menu de pause n'existe dans la scène de la cinématique.
    /// </summary>
    public class CinematicController : MonoBehaviour
    {
        [Tooltip("Séquences jouées dans l'ordre.")]
        [SerializeField] private CinematicSequence[] _sequences = Array.Empty<CinematicSequence>();
        [SerializeField] private CinematicOverlay _overlay;

        [Header("Scènes (noms des Build Settings)")]
        [Tooltip("Scène chargée à la fin de la cinématique. Vide = rester sur l'image finale (prévisualisation).")]
        [SerializeField] private string _nextScene = "";
        [Tooltip("Scène chargée quand le joueur passe la cinématique. Vide = la scène de fin.")]
        [SerializeField] private string _skipScene = "";

        [Header("Passer la cinématique")]
        [Tooltip("Touche à maintenir. Sans binding : Échap et Menu (Start) de la manette, comme la pause.")]
        [SerializeField] private InputAction _skipAction = new InputAction("Skip", InputActionType.Button);
        [Tooltip("Durée à maintenir (s).")]
        [SerializeField, Min(0.1f)] private float _skipHoldDuration = 1f;
        [Tooltip("Texte de l'invite ; {Skip} devient la touche.")]
        [SerializeField] private string _skipPrompt = "Maintenir {Skip} pour passer";

        [Header("Événements")]
        [Tooltip("Appelé à la fin de la cinématique, jouée en entier ou passée, juste avant le chargement de la scène.")]
        [SerializeField] private UnityEvent _onFinished = new UnityEvent();

        /// <summary>La cinématique en cours, s'il y en a une.</summary>
        public static CinematicController Current { get; private set; }

        /// <summary>Vrai si la dernière cinématique a été passée par le joueur (lu par la scène suivante).</summary>
        public static bool LastWasSkipped { get; private set; }

        /// <summary>Fin de la cinématique (true = passée par le joueur).</summary>
        public event Action<bool> Finished;

        public CinematicSequence CurrentSequence { get; private set; }

        public CinematicOverlay Overlay => _overlay;

        public bool IsFinished => _finished;

        private float _held;
        private bool _finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
            LastWasSkipped = false;
        }

        private void Awake()
        {
            Current = this;
            if (_skipAction.bindings.Count == 0)
            {
                _skipAction.AddBinding("<Keyboard>/escape");
                _skipAction.AddBinding("<Gamepad>/start");
            }
        }

        private void OnEnable()
        {
            _skipAction.Enable();
        }

        private void OnDisable()
        {
            _skipAction.Disable();
            if (Current == this)
            {
                Current = null;
            }
        }

        private void Start()
        {
            // Une cinématique ne se joue jamais au ralenti ni en pause.
            Time.timeScale = 1f;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            foreach (CinematicSequence sequence in _sequences)
            {
                if (sequence == null || !sequence.isActiveAndEnabled)
                {
                    continue;
                }

                CurrentSequence = sequence;
                yield return sequence.Play(this);
            }

            CurrentSequence = null;
            End(false);
        }

        private void Update()
        {
            if (_finished)
            {
                return;
            }

            // Maintenir pour passer : le compteur redescend vite si la touche est relâchée.
            if (_skipAction.IsPressed())
            {
                _held += Time.unscaledDeltaTime;
            }
            else
            {
                _held = Mathf.Max(0f, _held - Time.unscaledDeltaTime * 3f);
            }

            float progress = Mathf.Clamp01(_held / _skipHoldDuration);
            if (_overlay != null)
            {
                _overlay.SetSkipPrompt(_skipPrompt, progress);
            }

            if (progress >= 1f)
            {
                End(true);
            }
        }

        /// <summary>Termine la cinématique tout de suite (passée = true) et charge la scène suivante.</summary>
        public void End(bool skipped)
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            LastWasSkipped = skipped;
            StopAllCoroutines();
            Time.timeScale = 1f;
            if (_overlay != null)
            {
                _overlay.SetSkipPrompt(null, 0f);
            }

            Finished?.Invoke(skipped);
            _onFinished.Invoke();

            string scene = skipped && !string.IsNullOrEmpty(_skipScene) ? _skipScene : _nextScene;
            if (string.IsNullOrEmpty(scene))
            {
                return;
            }

            if (!SceneLoader.Load(scene))
            {
                Debug.LogWarning($"[Cinématique] Scène « {scene} » introuvable dans les Build Settings : la cinématique reste sur son image finale.");
            }
        }
    }
}

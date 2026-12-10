using System;
using RackAndRun.Audio;
using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Ligne « action | touche » du menu des options. Cliquer (ou Entrée) sur la touche attend la prochaine touche du
    /// clavier et la met à la place ; Échap annule. Le changement s'applique aux actions du projet, que lisent le joueur
    /// et la porte de fin de niveau, et il est enregistré.
    /// </summary>
    public class KeyBindingRow : MonoBehaviour
    {
        [Tooltip("Action des actions du projet, par exemple « Player/Jump ».")]
        [SerializeField] private string _action = "Player/Jump";
        [Tooltip("Partie d'un composite (« up », « down », « left », « right » pour Player/Move). Vide pour une action simple.")]
        [SerializeField] private string _compositePart = "";
        [Tooltip("Binding d'origine à redéfinir quand l'action en a plusieurs au clavier (ex. « <Keyboard>/shift »). " +
                 "Vide = le premier binding clavier.")]
        [SerializeField] private string _defaultPath = "";
        [SerializeField] private Button _button;
        [SerializeField] private Text _keyText;
        [SerializeField] private string _waitingText = "...";

        private InputActionRebindingExtensions.RebindingOperation _operation;

        /// <summary>Vrai pendant l'attente d'une touche : Échap annule alors la saisie au lieu de fermer le menu.</summary>
        public static bool IsRebinding => _waiting || Time.frameCount <= _releasedFrame;

        private static bool _waiting;
        // Image où la saisie s'est terminée : l'Échap qui vient d'annuler ne doit pas aussi fermer le menu.
        private static int _releasedFrame = -1;

        /// <summary>Appelé après chaque redéfinition (les autres lignes rafraîchissent leur touche).</summary>
        public static event Action Rebound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _waiting = false;
            _releasedFrame = -1;
        }

        private void Awake()
        {
            _button.onClick.AddListener(StartRebind);
        }

        private void OnEnable()
        {
            Rebound += Refresh;
            GameSettings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            Rebound -= Refresh;
            GameSettings.Changed -= Refresh;
            Cancel();
        }

        /// <summary>Affiche la touche actuelle (nom selon la disposition du clavier : Z sur un AZERTY).</summary>
        public void Refresh()
        {
            if (_operation != null)
            {
                return;
            }

            InputAction action = FindAction();
            int index = FindBinding(action);
            _keyText.text = index >= 0 ? action.GetBindingDisplayString(index).ToUpperInvariant() : "-";
        }

        private void StartRebind()
        {
            InputAction action = FindAction();
            int index = FindBinding(action);
            // Une seule saisie à la fois, toutes lignes confondues : la souris reste libre pendant l'attente.
            if (index < 0 || _operation != null || _waiting)
            {
                return;
            }

            // Une action doit être désactivée pendant sa redéfinition ; on la remet ensuite dans son état.
            bool wasEnabled = action.enabled;
            action.Disable();
            _waiting = true;
            _keyText.text = _waitingText;
            GameSfx.PlayUi("ui_rebind_wait");

            _operation = action.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithControlsExcluding("<Mouse>")
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(_ => Finish(action, wasEnabled, true))
                .OnCancel(_ => Finish(action, wasEnabled, false))
                .Start();
        }

        private void Cancel()
        {
            _operation?.Cancel();
        }

        private void Finish(InputAction action, bool wasEnabled, bool changed)
        {
            _operation?.Dispose();
            _operation = null;
            if (wasEnabled)
            {
                action.Enable();
            }

            _waiting = false;
            _releasedFrame = Time.frameCount;
            if (changed)
            {
                GameSettings.SaveBindings();
                GameSfx.PlayUi("ui_rebind_done");
                Rebound?.Invoke();
            }
            else
            {
                GameSfx.PlayUi("ui_back");
            }

            Refresh();
        }

        private InputAction FindAction()
        {
            return InputSystem.actions != null ? InputSystem.actions.FindAction(_action) : null;
        }

        private int FindBinding(InputAction action)
        {
            return FindKeyboardBinding(action, _compositePart, _defaultPath);
        }

        // Binding clavier visé : la partie de composite demandée et, s'il est donné, le binding d'origine `defaultPath`
        // (sinon le premier). Partagé avec le panneau Informations, qui doit montrer la même touche que cette ligne.
        public static int FindKeyboardBinding(InputAction action, string compositePart, string defaultPath)
        {
            if (action == null)
            {
                return -1;
            }

            int fallback = -1;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite || !binding.path.StartsWith("<Keyboard>"))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(compositePart)
                    && !(binding.isPartOfComposite && string.Equals(binding.name, compositePart, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(defaultPath) || binding.path == defaultPath)
                {
                    return i;
                }

                if (fallback < 0)
                {
                    fallback = i;
                }
            }

            return fallback;
        }
    }
}

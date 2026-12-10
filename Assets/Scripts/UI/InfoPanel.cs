using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Contenu du panneau Informations : la liste des contrôles (deux colonnes, action / touche) et la version du jeu.
    /// Les touches redéfinissables s'écrivent entre accolades et affichent la touche actuelle, redéfinitions comprises :
    /// <c>{Player/Jump}</c>, <c>{Player/Move:left}</c> (partie d'un composite), <c>{Player/Crouch|&lt;Keyboard&gt;/shift}</c>
    /// (binding d'origine précis), comme les lignes du menu des options.
    /// </summary>
    public class InfoPanel : MonoBehaviour
    {
        [Serializable]
        public struct ControlEntry
        {
            public string Action;
            public string Keys;

            public ControlEntry(string action, string keys)
            {
                Action = action;
                Keys = keys;
            }
        }

        [SerializeField] private Text _actionsColumn;
        [SerializeField] private Text _keysColumn;
        [SerializeField] private Text _versionText;

        [Tooltip("Contrôles affichés, dans l'ordre. {Action}, {Action:partie} ou {Action|binding d'origine} " +
                 "affichent la touche actuelle de cette action.")]
        [SerializeField] private ControlEntry[] _controls =
        {
            new ControlEntry("Se déplacer", "{Player/Move:left} / {Player/Move:right}  ou  ← / →"),
            new ControlEntry("Sauter", "{Player/Jump}"),
            new ControlEntry("Descendre d'une plateforme", "{Player/Move:down}"),
            new ControlEntry("S'accroupir", "C  ou  {Player/Crouch|<Keyboard>/shift}"),
            new ControlEntry("Viser", "Souris"),
            new ControlEntry("Tirer", "Clic gauche (zone de jeu)"),
            new ControlEntry("Manipuler l'arme", "Clic gauche (zone de l'arme)"),
            new ControlEntry("Pause", "Échap"),
        };

        [Tooltip("{0} est remplacé par la version du jeu (Player Settings > Version).")]
        [SerializeField] private string _versionFormat = "Version {0}";

        private static readonly Regex KeyToken = new Regex(@"\{([^{}:|]+)(?::([^{}|]+))?(?:\|([^{}]+))?\}");

        // Noms de touches de l'Input System (en anglais) tels qu'un joueur français les connaît.
        private static readonly Dictionary<string, string> FrenchKeyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Space", "Espace" },
            { "Shift", "Maj" }, { "Left Shift", "Maj gauche" }, { "Right Shift", "Maj droite" },
            { "Ctrl", "Ctrl" }, { "Left Ctrl", "Ctrl gauche" }, { "Right Ctrl", "Ctrl droite" },
            { "Alt", "Alt" }, { "Left Alt", "Alt" }, { "Right Alt", "Alt Gr" },
            { "Enter", "Entrée" }, { "Numpad Enter", "Entrée" }, { "Escape", "Échap" },
            { "Tab", "Tab" }, { "Backspace", "Retour arrière" }, { "Delete", "Suppr" },
            { "Up Arrow", "↑" }, { "Down Arrow", "↓" }, { "Left Arrow", "←" }, { "Right Arrow", "→" },
        };

        private void OnEnable()
        {
            KeyBindingRow.Rebound += Refresh;
            GameSettings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            KeyBindingRow.Rebound -= Refresh;
            GameSettings.Changed -= Refresh;
        }

        /// <summary>Remplit les deux colonnes et la version. Appelé aussi par le constructeur du menu (aperçu dans l'éditeur).</summary>
        public void Refresh()
        {
            var actions = new StringBuilder();
            var keys = new StringBuilder();
            for (int i = 0; i < _controls.Length; i++)
            {
                if (i > 0)
                {
                    actions.Append('\n');
                    keys.Append('\n');
                }

                actions.Append(_controls[i].Action);
                keys.Append(KeyToken.Replace(_controls[i].Keys ?? string.Empty, CurrentKeyName));
            }

            _actionsColumn.text = actions.ToString();
            _keysColumn.text = keys.ToString();
            _versionText.text = string.Format(_versionFormat, Application.version);
        }

        private static string CurrentKeyName(Match token)
        {
            InputAction action = InputSystem.actions != null ? InputSystem.actions.FindAction(token.Groups[1].Value) : null;
            int index = KeyBindingRow.FindKeyboardBinding(action, token.Groups[2].Value, token.Groups[3].Value);
            if (index < 0)
            {
                return "-";
            }

            string display = action.GetBindingDisplayString(index);
            if (string.IsNullOrEmpty(display))
            {
                return "-";
            }

            return FrenchKeyNames.TryGetValue(display, out string french) ? french : display.ToUpperInvariant();
        }
    }
}

using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Contenu du panneau Informations : la liste des contrôles (deux colonnes, action / touche) et la version du jeu.
    /// La liste se modifie dans l'Inspector, sans reconstruire le menu.
    /// </summary>
    public class InfoPanel : MonoBehaviour
    {
        /// <summary>Une ligne de la liste des contrôles.</summary>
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

        [Tooltip("Contrôles affichés, dans l'ordre. Touches en position AZERTY (ce que voit le joueur français).")]
        [SerializeField] private ControlEntry[] _controls =
        {
            new ControlEntry("Se déplacer", "Q / D  ou  ← / →"),
            new ControlEntry("Sauter", "Espace"),
            new ControlEntry("Descendre d'une plateforme", "S"),
            new ControlEntry("S'accroupir", "C  ou  Maj"),
            new ControlEntry("Viser", "Souris"),
            new ControlEntry("Tirer", "Clic gauche (zone de jeu)"),
            new ControlEntry("Manipuler l'arme", "Clic gauche (zone de l'arme)"),
            new ControlEntry("Pause", "Échap"),
        };

        [Tooltip("{0} est remplacé par la version du jeu (Player Settings > Version).")]
        [SerializeField] private string _versionFormat = "Version {0}";

        private void OnEnable()
        {
            Refresh();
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
                keys.Append(_controls[i].Keys);
            }

            _actionsColumn.text = actions.ToString();
            _keysColumn.text = keys.ToString();
            _versionText.text = string.Format(_versionFormat, Application.version);
        }
    }
}

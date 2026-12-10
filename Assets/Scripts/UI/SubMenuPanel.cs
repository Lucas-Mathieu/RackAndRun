using System;
using RackAndRun.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Sous-panneau du menu de pause (Options, Informations…) : il s'ouvre à la place du panneau principal et se ferme
    /// avec son bouton Retour ou Échap. Ne sait rien de son contenu.
    /// </summary>
    public class SubMenuPanel : MonoBehaviour
    {
        [Tooltip("Éléments du panneau dans l'ordre de navigation (haut / bas), bouton Retour compris. Le premier est sélectionné à l'ouverture.")]
        [SerializeField] private Selectable[] _selectables;
        [SerializeField] private Button _backButton;

        /// <summary>Le joueur a fermé le panneau (Retour ou Échap). Hide ne le déclenche pas.</summary>
        public event Action Closed;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            _backButton.onClick.AddListener(Close);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Selectable first = MenuNavigation.LinkVertical(_selectables);
            if (EventSystem.current != null && first != null)
            {
                EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }

        /// <summary>Ferme le panneau et déclenche Closed.</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            GameSfx.PlayUi("ui_back");
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        /// <summary>Masque le panneau sans prévenir personne (fermeture du menu entier).</summary>
        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}

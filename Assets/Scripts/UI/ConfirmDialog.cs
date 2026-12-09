using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Fenêtre de confirmation Oui / Non, modale : tant qu'elle est ouverte, son fond bloque les clics sur le reste du menu.
    /// « Non » est sélectionné à l'ouverture, pour qu'un Entrée réflexe n'entraîne jamais l'action.
    /// </summary>
    public class ConfirmDialog : MonoBehaviour
    {
        [SerializeField] private Text _message;
        [SerializeField] private Button _yesButton;
        [SerializeField] private Button _noButton;

        private Action _onYes;
        private GameObject _returnSelection;

        /// <summary>Vrai tant que la fenêtre attend une réponse.</summary>
        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            _yesButton.onClick.AddListener(Confirm);
            _noButton.onClick.AddListener(Cancel);

            // Navigation gauche / droite entre Oui et Non, et nulle part ailleurs (la fenêtre est modale).
            MenuNavigation.LinkHorizontal(_yesButton, _noButton);
        }

        /// <summary>
        /// Ouvre la fenêtre avec <paramref name="message"/>. <paramref name="onYes"/> est appelé si le joueur confirme ;
        /// sinon la sélection revient sur <paramref name="returnSelection"/> (le bouton qui a ouvert la fenêtre).
        /// </summary>
        public void Show(string message, Action onYes, GameObject returnSelection)
        {
            _message.text = message;
            _onYes = onYes;
            _returnSelection = returnSelection;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Select(_noButton.gameObject);
        }

        /// <summary>Ferme sans rien faire (bouton Non, ou Échap).</summary>
        public void Cancel()
        {
            Close();
            Select(_returnSelection);
        }

        /// <summary>Ferme sans réponse ni changement de sélection (fermeture du menu entier).</summary>
        public void Close()
        {
            _onYes = null;
            gameObject.SetActive(false);
        }

        private void Confirm()
        {
            Action onYes = _onYes;
            Close();
            onYes?.Invoke();
        }

        private static void Select(GameObject target)
        {
            if (EventSystem.current != null && target != null)
            {
                EventSystem.current.SetSelectedGameObject(target);
            }
        }
    }
}

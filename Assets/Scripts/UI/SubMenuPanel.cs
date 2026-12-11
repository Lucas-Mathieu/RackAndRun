using System;
using System.Collections.Generic;
using RackAndRun.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Sous-panneau du menu de pause (Options, Informations…) : il s'ouvre à la place du panneau principal et se ferme
    /// avec son bouton Retour ou Échap. Ne sait rien de son contenu. Haut / bas suivent l'ordre de la liste ;
    /// gauche / droite (ou LB / RB à la manette) passent d'une colonne à l'autre quand le panneau en a plusieurs.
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

        /// <summary>Ajoute un élément créé par code à la navigation, juste après after (avant Retour si absent).</summary>
        public void InsertSelectable(Selectable item, Selectable after)
        {
            var list = new List<Selectable>(_selectables ?? Array.Empty<Selectable>());
            int index = after != null ? list.IndexOf(after) : -1;
            if (index < 0)
            {
                index = Mathf.Max(0, list.IndexOf(_backButton) - 1);
            }

            list.Insert(Mathf.Min(index + 1, list.Count), item);
            _selectables = list.ToArray();
        }

        public void Open()
        {
            gameObject.SetActive(true);
            // Positions à jour avant de chercher les colonnes voisines.
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
            Selectable first = MenuNavigation.LinkColumns(_selectables);
            if (EventSystem.current != null && first != null)
            {
                EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }

        // LB / RB : colonne voisine depuis n'importe quel élément, curseurs et sélecteurs compris (leur gauche /
        // droite règle la valeur).
        private void Update()
        {
            Gamepad gamepad = Gamepad.current;
            EventSystem events = EventSystem.current;
            if (gamepad == null || events == null || KeyBindingRow.IsRebinding)
            {
                return;
            }

            int direction = gamepad.rightShoulder.wasPressedThisFrame ? 1 : gamepad.leftShoulder.wasPressedThisFrame ? -1 : 0;
            if (direction == 0)
            {
                return;
            }

            GameObject current = events.currentSelectedGameObject;
            Selectable from = current != null ? current.GetComponent<Selectable>() : null;
            Selectable target = MenuNavigation.FindBeside(from, _selectables, direction);
            if (target != null)
            {
                events.SetSelectedGameObject(target.gameObject);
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

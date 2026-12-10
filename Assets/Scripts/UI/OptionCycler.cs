using System;
using RackAndRun.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Choix parmi une liste de valeurs (résolution, anticrénelage…), affiché « ‹ valeur › ». Gauche / droite (clavier,
    /// manette) ou les flèches à la souris changent la valeur ; un clic ou Entrée passe à la suivante. Haut / bas restent
    /// à la navigation du menu, comme pour un curseur.
    /// </summary>
    public class OptionCycler : Selectable, IMoveHandler, ISubmitHandler, IPointerClickHandler
    {
        [SerializeField] private Text _valueText;
        [Tooltip("Flèches cliquables de part et d'autre de la valeur (facultatives).")]
        [SerializeField] private Button _previousButton;
        [SerializeField] private Button _nextButton;

        private string[] _options = Array.Empty<string>();
        private int _index;

        /// <summary>Appelé quand le joueur change la valeur, avec le nouvel indice.</summary>
        public event Action<int> ValueChanged;

        public int Index => _index;

        protected override void Awake()
        {
            base.Awake();
            if (_previousButton != null)
            {
                _previousButton.onClick.AddListener(() => Step(-1));
            }

            if (_nextButton != null)
            {
                _nextButton.onClick.AddListener(() => Step(1));
            }
        }

        /// <summary>Remplace la liste des valeurs, sans déclencher ValueChanged.</summary>
        public void SetOptions(string[] options, int index)
        {
            _options = options ?? Array.Empty<string>();
            SetIndexWithoutNotify(index);
        }

        public void SetIndexWithoutNotify(int index)
        {
            _index = _options.Length > 0 ? Mathf.Clamp(index, 0, _options.Length - 1) : 0;
            if (_valueText != null)
            {
                _valueText.text = _options.Length > 0 ? _options[_index] : "-";
            }
        }

        private void Step(int direction)
        {
            if (!IsInteractable() || _options.Length == 0)
            {
                return;
            }

            SetIndexWithoutNotify((_index + direction + _options.Length) % _options.Length);
            GameSfx.PlayUi("ui_option_cycle");
            ValueChanged?.Invoke(_index);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left)
            {
                Step(-1);
                eventData.Use();
                return;
            }

            if (eventData.moveDir == MoveDirection.Right)
            {
                Step(1);
                eventData.Use();
                return;
            }

            base.OnMove(eventData);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            Step(1);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Step(1);
            }
        }
    }
}

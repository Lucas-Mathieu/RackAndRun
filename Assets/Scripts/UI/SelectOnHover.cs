using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Survoler un bouton à la souris le sélectionne : souris et clavier partagent une seule sélection, sans deux boutons
    /// allumés à la fois (l'un survolé, l'autre sélectionné au clavier).
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class SelectOnHover : MonoBehaviour, IPointerEnterHandler
    {
        private Selectable _selectable;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_selectable.IsInteractable() && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(gameObject);
            }
        }
    }
}

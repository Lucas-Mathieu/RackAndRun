using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Effets pixel art d'un contrôle stylisé par <see cref="PixelUiSkin"/> : flèche ► quand il est sélectionné (survol =
    /// sélection, voir <see cref="SelectOnHover"/>), contenu décalé d'1 pixel d'art vers le bas pendant l'appui.
    /// Ajouté par code, pas besoin de le poser dans les scènes.
    /// </summary>
    public class PixelSelectableFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Image Arrow { get; set; }

        private RectTransform[] _content;
        private Vector2[] _contentBase;
        private bool _pressed;

        private void OnDisable()
        {
            SetPressed(false);
            if (Arrow != null)
            {
                Arrow.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (Arrow == null)
            {
                return;
            }

            bool selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            if (Arrow.gameObject.activeSelf != selected)
            {
                Arrow.gameObject.SetActive(selected);
            }

            if (selected)
            {
                // Petit va-et-vient d'1 pixel d'art, en temps réel (fonctionne aussi menu de pause ouvert).
                float bob = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f ? 0f : PixelUiSkin.ArtScale;
                Arrow.rectTransform.anchoredPosition = new Vector2(3f * PixelUiSkin.ArtScale + bob, 0f);
            }
        }

        public void OnPointerDown(PointerEventData eventData) => SetPressed(eventData.button == PointerEventData.InputButton.Left);
        public void OnPointerUp(PointerEventData eventData) => SetPressed(false);
        public void OnPointerExit(PointerEventData eventData) => SetPressed(false);

        private void SetPressed(bool pressed)
        {
            if (pressed == _pressed)
            {
                return;
            }

            if (pressed)
            {
                // Enfants directs, sauf la flèche (elle reste à sa place).
                int count = transform.childCount;
                _content = new RectTransform[count];
                _contentBase = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    var child = transform.GetChild(i) as RectTransform;
                    if (child == null || (Arrow != null && child == Arrow.rectTransform))
                    {
                        continue;
                    }

                    _content[i] = child;
                    _contentBase[i] = child.anchoredPosition;
                    child.anchoredPosition += new Vector2(0f, -PixelUiSkin.ArtScale);
                }
            }
            else if (_content != null)
            {
                for (int i = 0; i < _content.Length; i++)
                {
                    if (_content[i] != null)
                    {
                        _content[i].anchoredPosition = _contentBase[i];
                    }
                }
                _content = null;
            }

            _pressed = pressed;
        }
    }
}

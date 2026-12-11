using System;
using RackAndRun.Audio;
using RackAndRun.Level;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Écran des crédits (fin du jeu, ou bouton Crédits du menu). Le contenu se modifie directement sur les objets de
    /// la scène (composants Text et Image) : ce script ne réécrit aucun texte. Une image de boîte ou un logo sans
    /// sprite est masqué au lancement. Le bouton (ou Échap) ramène au menu principal.
    /// Au lancement, le contenu est remis en générique de film : fond noir, une personne par bloc (photo, nom en
    /// lettres pixel, rôle), le tout défile lentement de bas en haut ; le bouton reste fixe en bas à droite.
    /// </summary>
    public class CreditsScreen : MonoBehaviour
    {
        [Header("Navigation")]
        [Tooltip("Scène du menu principal (Build Settings).")]
        [SerializeField] private string _menuScene = "MainMenu";
        [SerializeField] private InputAction _backAction = new InputAction("Back", InputActionType.Button);

        [Header("Interface")]
        [SerializeField] private Image _logoImage;
        [SerializeField] private Text[] _boxTitles = Array.Empty<Text>();
        [SerializeField] private Text[] _boxTexts = Array.Empty<Text>();
        [SerializeField] private Image[] _boxImages = Array.Empty<Image>();
        [SerializeField] private Button _menuButton;

        [Header("Générique déroulant")]
        [Tooltip("Vitesse de défilement (pixels de référence 1920×1080 par seconde).")]
        [SerializeField, Min(1f)] private float _scrollSpeed = 115f;
        [Tooltip("Largeur de la colonne du générique (pixels de référence).")]
        [SerializeField, Min(100f)] private float _rollWidth = 720f;
        [Tooltip("Hauteur maximale d'une photo (pixels de référence).")]
        [SerializeField, Min(10f)] private float _photoHeight = 300f;
        [Tooltip("Espace entre deux personnes (pixels de référence).")]
        [SerializeField, Min(0f)] private float _blockSpacing = 60f;
        [SerializeField] private Color _backgroundColor = Color.black;
        [SerializeField] private Color _roleColor = new Color32(0xA9, 0xA8, 0x8A, 0xFF);

        private RectTransform _roll;

        private void Awake()
        {
            CanvasFit.Apply(this);
            Apply();
            BuildRoll();
            if (_backAction.bindings.Count == 0)
            {
                _backAction.AddBinding("<Keyboard>/escape");
                _backAction.AddBinding("<Gamepad>/buttonEast");
            }

            if (_menuButton != null)
            {
                _menuButton.onClick.AddListener(BackToMenu);
            }
        }

        private void OnEnable()
        {
            _backAction.Enable();
        }

        private void OnDisable()
        {
            _backAction.Disable();
        }

        private void Start()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            if (_menuButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_menuButton.gameObject);
            }
        }

        private void Update()
        {
            if (_backAction.WasPressedThisFrame())
            {
                BackToMenu();
            }

            // Le générique monte jusqu'à être entièrement sorti par le haut, puis s'arrête (le bouton reste).
            if (_roll != null && _roll.anchoredPosition.y < RollEndY())
            {
                _roll.anchoredPosition += new Vector2(0f, _scrollSpeed * Time.unscaledDeltaTime);
            }
        }

        private float RollEndY()
        {
            var parent = (RectTransform)_roll.parent;
            return parent.rect.height + _roll.rect.height;
        }

        // Remet le contenu de la scène en générique de film, sans toucher aux textes ni aux images.
        private void BuildRoll()
        {
            Transform background = transform.Find("Background");
            if (background != null && background.TryGetComponent(out Image backgroundImage))
            {
                backgroundImage.color = _backgroundColor;
            }

            _roll = transform.Find("Content") as RectTransform;
            if (_roll == null)
            {
                return;
            }

            // Bouton fixe en bas à droite, hors du défilement.
            if (_menuButton != null)
            {
                var row = (RectTransform)_menuButton.transform.parent;
                row.SetParent(transform, false);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(1f, 0f);
                row.anchoredPosition = new Vector2(-40f, 40f);
                row.sizeDelta = new Vector2(480f, 68f);
                PixelUiSkin.ApplyTo(row);
            }

            // Colonne centrée, haut du générique posé sur le bas de l'écran au départ.
            _roll.anchorMin = _roll.anchorMax = new Vector2(0.5f, 0f);
            _roll.pivot = new Vector2(0.5f, 1f);
            _roll.sizeDelta = new Vector2(_rollWidth, 0f);
            _roll.anchoredPosition = Vector2.zero;
            var column = _roll.GetComponent<VerticalLayoutGroup>();
            ConfigureColumn(column, _blockSpacing);
            if (column != null)
            {
                column.padding = new RectOffset(0, 0, column.padding.top, column.padding.bottom);
            }

            _roll.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Transform title = _roll.Find("Title");
            if (title != null && title.TryGetComponent(out Text titleText))
            {
                PixelUiSkin.StyleTitle(titleText);
                // Titre une fois et demie plus grand que les noms (échelle entière : lettres nettes).
                if (titleText.transform.childCount > 0 && titleText.transform.GetChild(titleText.transform.childCount - 1) is RectTransform letters)
                {
                    letters.sizeDelta *= 1.5f;
                }

                FitToPixelTitle(titleText);
            }

            // Les boîtes côte à côte deviennent des blocs l'un sous l'autre.
            Transform boxes = _roll.Find("Boxes");
            if (boxes != null)
            {
                if (boxes.TryGetComponent(out HorizontalLayoutGroup row))
                {
                    DestroyImmediate(row);
                }

                ConfigureColumn(boxes.gameObject.AddComponent<VerticalLayoutGroup>(), _blockSpacing);
            }

            for (int i = 0; i < _boxTitles.Length || i < _boxTexts.Length; i++)
            {
                Text person = i < _boxTitles.Length ? _boxTitles[i] : null;
                Text role = i < _boxTexts.Length ? _boxTexts[i] : null;
                Transform box = person != null ? person.transform.parent : role != null ? role.transform.parent : null;
                if (box == null)
                {
                    continue;
                }

                if (box.TryGetComponent(out Image frame))
                {
                    frame.enabled = false;
                }

                if (box.TryGetComponent(out Outline outline))
                {
                    outline.enabled = false;
                }

                ConfigureColumn(box.GetComponent<VerticalLayoutGroup>(), 18f);
                if (i < _boxImages.Length && _boxImages[i] != null)
                {
                    LayoutElement photo = GetOrAdd(_boxImages[i].gameObject);
                    photo.preferredHeight = _photoHeight;
                }

                if (person != null)
                {
                    PixelUiSkin.StyleTitle(person);
                    FitToPixelTitle(person);
                }

                if (role != null)
                {
                    role.color = _roleColor;
                    role.alignment = TextAnchor.MiddleCenter;
                }
            }
        }

        // Le texte remplacé par les lettres pixel est désactivé : sa hauteur dans la mise en page vient de l'image.
        private static void FitToPixelTitle(Text text)
        {
            Transform pixel = text.transform.childCount > 0 ? text.transform.GetChild(text.transform.childCount - 1) : null;
            if (pixel is RectTransform image)
            {
                GetOrAdd(text.gameObject).preferredHeight = image.sizeDelta.y;
            }
        }

        private static void ConfigureColumn(HorizontalOrVerticalLayoutGroup group, float spacing)
        {
            if (group == null)
            {
                return;
            }

            group.childAlignment = TextAnchor.UpperCenter;
            group.spacing = spacing;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
        }

        private static LayoutElement GetOrAdd(GameObject target)
        {
            return target.TryGetComponent(out LayoutElement element) ? element : target.AddComponent<LayoutElement>();
        }

        private void BackToMenu()
        {
            GameSfx.PlayUiIfQuiet("ui_back");
            if (!SceneLoader.Load(_menuScene, true))
            {
                Debug.LogWarning($"[Credits] Menu « {_menuScene} » absent des Build Settings.");
            }
        }

        private void Apply()
        {
            HideIfEmpty(_logoImage);
            for (int i = 0; i < _boxImages.Length; i++)
            {
                HideIfEmpty(_boxImages[i]);
            }

            EqualizeBoxWidths();
        }

        // Sans ça, la rangée élargit la boîte qui a le texte le plus long. Largeurs minimale et préférée à zéro :
        // tout l'espace est partagé à parts égales.
        private void EqualizeBoxWidths()
        {
            for (int i = 0; i < _boxTitles.Length || i < _boxTexts.Length; i++)
            {
                Component content = i < _boxTexts.Length && _boxTexts[i] != null ? _boxTexts[i]
                    : i < _boxTitles.Length ? _boxTitles[i] : null;
                if (content == null || content.transform.parent == null)
                {
                    continue;
                }

                GameObject box = content.transform.parent.gameObject;
                if (!box.TryGetComponent(out LayoutElement element))
                {
                    element = box.AddComponent<LayoutElement>();
                }

                element.minWidth = 0f;
                element.preferredWidth = 0f;
                element.flexibleWidth = 1f;
            }
        }

        private static void HideIfEmpty(Image image)
        {
            if (image == null)
            {
                return;
            }

            image.preserveAspect = true;
            image.gameObject.SetActive(image.sprite != null);
        }
    }
}

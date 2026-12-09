using System;
using RackAndRun.Level;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Écran des crédits (fin du jeu, ou bouton Crédits du menu). Tout se règle ici, dans l'Inspector : titre, logo,
    /// fond, et quatre boîtes (titre, texte, image). Une image laissée vide masque sa place ; les changements se voient
    /// tout de suite dans la vue Scene. Le bouton (ou Échap) ramène au menu principal.
    /// </summary>
    public class CreditsScreen : MonoBehaviour
    {
        [Serializable]
        private class CreditsBox
        {
            [SerializeField] private string _title = "TITRE";
            [SerializeField, TextArea(3, 14)] private string _text = "Texte";
            [Tooltip("Image au-dessus du texte (sprite). Vide = pas d'image.")]
            [SerializeField] private Sprite _image;

            public string Title => _title;
            public string Text => _text;
            public Sprite Image => _image;
        }

        [Header("Contenu")]
        [SerializeField] private string _title = "CRÉDITS";
        [Tooltip("Image au-dessus du titre (logo du jeu, de l'école…). Vide = pas d'image.")]
        [SerializeField] private Sprite _logo;
        [Tooltip("Image de fond, étirée sur tout l'écran. Vide = fond uni.")]
        [SerializeField] private Sprite _background;
        [SerializeField] private CreditsBox[] _boxes = { new CreditsBox(), new CreditsBox(), new CreditsBox(), new CreditsBox() };

        [Header("Navigation")]
        [Tooltip("Scène du menu principal (Build Settings).")]
        [SerializeField] private string _menuScene = "MainMenu";
        [SerializeField] private InputAction _backAction = new InputAction("Back", InputActionType.Button);

        [Header("Interface (branchée par le générateur)")]
        [SerializeField] private Text _titleText;
        [SerializeField] private Image _logoImage;
        [SerializeField] private Image _backgroundImage;
        [SerializeField] private Text[] _boxTitles = Array.Empty<Text>();
        [SerializeField] private Text[] _boxTexts = Array.Empty<Text>();
        [SerializeField] private Image[] _boxImages = Array.Empty<Image>();
        [SerializeField] private Button _menuButton;

        private void Awake()
        {
            CanvasFit.Apply(this);
            Apply();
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
        }

        private void BackToMenu()
        {
            if (!SceneLoader.Load(_menuScene))
            {
                Debug.LogWarning($"[Credits] Menu « {_menuScene} » absent des Build Settings.");
            }
        }

#if UNITY_EDITOR
        // Aperçu immédiat dans l'éditeur. Unity interdit d'activer ou masquer des objets pendant OnValidate : juste après.
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null)
                {
                    Apply();
                }
            };
        }
#endif

        /// <summary>Recopie le contenu réglé dans l'Inspector sur l'interface.</summary>
        private void Apply()
        {
            if (_titleText != null)
            {
                _titleText.text = _title;
            }

            SetImage(_logoImage, _logo);
            if (_backgroundImage != null)
            {
                _backgroundImage.sprite = _background;
                _backgroundImage.color = _background != null ? Color.white : new Color(0.05f, 0.07f, 0.09f, 1f);
            }

            for (int i = 0; i < _boxes.Length; i++)
            {
                CreditsBox box = _boxes[i];
                if (box == null)
                {
                    continue;
                }

                if (i < _boxTitles.Length && _boxTitles[i] != null)
                {
                    _boxTitles[i].text = box.Title;
                    _boxTitles[i].gameObject.SetActive(!string.IsNullOrEmpty(box.Title));
                }

                if (i < _boxTexts.Length && _boxTexts[i] != null)
                {
                    _boxTexts[i].text = box.Text;
                }

                if (i < _boxImages.Length)
                {
                    SetImage(_boxImages[i], box.Image);
                }
            }

            EqualizeBoxWidths();
        }

        /// <summary>
        /// Donne la même largeur à toutes les boîtes, quel que soit leur contenu : sans ça, la rangée élargit celle qui
        /// a le texte le plus long. Largeurs minimale et préférée à zéro, tout l'espace est partagé à parts égales.
        /// </summary>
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

        private static void SetImage(Image image, Sprite sprite)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = sprite;
            image.preserveAspect = true;
            image.gameObject.SetActive(sprite != null);
        }
    }
}

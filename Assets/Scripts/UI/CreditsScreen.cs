using System;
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

        /// <summary>Masque les images laissées vides et répartit la largeur entre les boîtes.</summary>
        private void Apply()
        {
            HideIfEmpty(_logoImage);
            for (int i = 0; i < _boxImages.Length; i++)
            {
                HideIfEmpty(_boxImages[i]);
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

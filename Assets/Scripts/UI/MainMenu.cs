using System;
using RackAndRun.Audio;
using RackAndRun.Level;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Menu principal : Jouer, Options, Crédits, Quitter. Jouer ouvre le choix de la difficulté, c'est-à-dire de l'arme
    /// (de gauche à droite : facile, moyen, difficile), puis lance la partie avec cette arme :
    /// cinématique d'ouverture, tutoriel et premier niveau.
    /// Échap ferme le panneau ouvert. Navigation à la souris, au clavier ou à la manette.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Serializable]
        private struct WeaponChoice
        {
            [SerializeField] private Button _button;
            [Tooltip("Nom du prefab de l'arme (Assets/Weapons/Prefabs) : Glock17, M16A2, M16A3, M590.")]
            [SerializeField] private string _weaponPrefab;

            public Button Button => _button;
            public string WeaponPrefab => _weaponPrefab;
        }

        [Header("Scènes (Build Settings)")]
        [SerializeField] private string _firstLevelScene = "Demo_JungleMap";
        [Tooltip("Cinématique d'ouverture jouée avant le tutoriel ; elle enchaîne seule sur le tutoriel. Vide = pas de cinématique.")]
        [SerializeField] private string _introScene = "Intro";
        [Tooltip("Tutoriel joué à chaque partie avant le premier niveau (il a un bouton pour le passer). Vide = pas de tutoriel.")]
        [SerializeField] private string _tutorialScene = "Tutoriel_Jungle";
        [SerializeField] private string _creditsScene = "Credits";

        [Header("Panneau principal")]
        [Tooltip("Titre du jeu, redessiné en lettres pixel art au démarrage.")]
        [SerializeField] private Text _title;
        [SerializeField] private GameObject _mainPanel;
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _optionsButton;
        [SerializeField] private Button _creditsButton;
        [SerializeField] private Button _quitButton;

        [Header("Sous-menus")]
        [SerializeField] private SubMenuPanel _optionsPanel;
        [Tooltip("Choix de la difficulté (de l'arme).")]
        [SerializeField] private GameObject _weaponPanel;
        [Tooltip("Dans l'ordre : facile, moyen (haut), moyen (bas), difficile.")]
        [SerializeField] private WeaponChoice[] _weaponChoices = Array.Empty<WeaponChoice>();
        [SerializeField] private Button _weaponBackButton;

        [Tooltip("Ferme le panneau ouvert. Sans binding, Échap et B (manette) sont ajoutés au démarrage.")]
        [SerializeField] private InputAction _backAction = new InputAction("Back", InputActionType.Button);

        private Button _lastMainButton;

        private void Awake()
        {
            CanvasFit.Apply(this);
            PixelUiSkin.ApplyTo(transform);
            PixelUiSkin.StyleTitle(_title);
            if (_backAction.bindings.Count == 0)
            {
                _backAction.AddBinding("<Keyboard>/escape");
                _backAction.AddBinding("<Gamepad>/buttonEast");
            }

            _playButton.onClick.AddListener(OpenWeaponPanel);
            _optionsButton.onClick.AddListener(OpenOptions);
            _creditsButton.onClick.AddListener(() => SceneLoader.Load(_creditsScene, true));
            _quitButton.onClick.AddListener(SceneLoader.Quit);
            _optionsPanel.Closed += () => ShowMainPanel(_optionsButton);
            _weaponBackButton.onClick.AddListener(() => ShowMainPanel(_playButton));

            foreach (WeaponChoice choice in _weaponChoices)
            {
                string prefab = choice.WeaponPrefab;
                if (choice.Button != null)
                {
                    choice.Button.onClick.AddListener(() => StartGame(prefab));
                }
            }

            LinkWeaponNavigation();
            AttachWeaponPreviews();
        }

        private void AttachWeaponPreviews()
        {
            if (_weaponPanel == null || _weaponChoices == null || _weaponChoices.Length == 0)
            {
                return;
            }

            WeaponSelectShowcase showcase = _weaponPanel.GetComponent<WeaponSelectShowcase>();
            if (showcase == null)
            {
                showcase = _weaponPanel.AddComponent<WeaponSelectShowcase>();
            }

            var pairs = new (Button button, string weaponKey)[_weaponChoices.Length];
            for (int i = 0; i < _weaponChoices.Length; i++)
            {
                pairs[i] = (_weaponChoices[i].Button, _weaponChoices[i].WeaponPrefab);
            }
            showcase.BindChoices(pairs);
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
            // Retour d'une partie : le viseur du jeu a pu masquer le curseur.
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            ShowMainPanel(null);
        }

        private void Update()
        {
            if (!_backAction.WasPressedThisFrame() || KeyBindingRow.IsRebinding)
            {
                return;
            }

            if (_optionsPanel.IsOpen)
            {
                _optionsPanel.Close();
            }
            else if (_weaponPanel.activeSelf)
            {
                GameSfx.PlayUi("ui_back");
                ShowMainPanel(_playButton);
            }
        }

        private void OpenOptions()
        {
            _mainPanel.SetActive(false);
            _weaponPanel.SetActive(false);
            _optionsPanel.Open();
        }

        private void OpenWeaponPanel()
        {
            _mainPanel.SetActive(false);
            _optionsPanel.Hide();
            _weaponPanel.SetActive(true);
            // Le niveau moyen est sélectionné d'entrée : gauche / droite mènent aux deux autres.
            Button first = _weaponChoices.Length > 1 ? _weaponChoices[1].Button : _weaponBackButton;
            Select(first != null ? first.gameObject : null);
        }

        private void ShowMainPanel(Button selection)
        {
            _optionsPanel.Hide();
            _weaponPanel.SetActive(false);
            _mainPanel.SetActive(true);
            Selectable first = MenuNavigation.LinkVertical(new Selectable[] { _playButton, _optionsButton, _creditsButton, _quitButton });
            GameObject target = selection != null ? selection.gameObject : first != null ? first.gameObject : null;
            Select(target);
        }

        private void StartGame(string weaponPrefab)
        {
            WeaponSelection.WeaponPrefab = weaponPrefab;
            // Nouvelle partie : vies, checkpoint et ennemis tués repartent de zéro.
            LevelSession.ResetProgress();
            // Ordre d'une partie : cinématique d'ouverture, tutoriel, puis premier niveau. La cinématique se passe en
            // maintenant Échap, le tutoriel depuis son bouton « Passer ».
            string scene = SceneLoader.CanLoad(_introScene) ? _introScene
                : SceneLoader.CanLoad(_tutorialScene) ? _tutorialScene
                : _firstLevelScene;
            if (SceneLoader.CanLoad(scene))
            {
                GameSfx.PlayUi("ui_start_game");
            }

            if (!SceneLoader.Load(scene))
            {
                Debug.LogWarning($"[MainMenu] Scène « {scene} » absente des Build Settings " +
                                 "(File > Build Profiles > Scene List).");
            }
        }

        // Grille : facile | moyen haut / moyen bas | difficile, avec Retour dessous.
        private void LinkWeaponNavigation()
        {
            if (_weaponChoices.Length < 4)
            {
                return;
            }

            Button easy = _weaponChoices[0].Button;
            Button mediumTop = _weaponChoices[1].Button;
            Button mediumBottom = _weaponChoices[2].Button;
            Button hard = _weaponChoices[3].Button;
            Button back = _weaponBackButton;

            Link(easy, up: back, down: back, left: hard, right: mediumTop);
            Link(mediumTop, up: back, down: mediumBottom, left: easy, right: hard);
            Link(mediumBottom, up: mediumTop, down: back, left: easy, right: hard);
            Link(hard, up: back, down: back, left: mediumTop, right: easy);
            Link(back, up: mediumBottom, down: mediumTop, left: null, right: null);
        }

        private static void Link(Button button, Selectable up, Selectable down, Selectable left, Selectable right)
        {
            if (button == null)
            {
                return;
            }

            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = left,
                selectOnRight = right,
            };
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

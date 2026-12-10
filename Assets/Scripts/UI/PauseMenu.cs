using System.Collections;
using System.Collections.Generic;
using RackAndRun.Level;
using RackAndRun.Player;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Menu de pause : Échap l'ouvre et le ferme. Ouvert, il arrête le temps (Time.timeScale = 0) et le son, et coupe
    /// tout ce qui lit les commandes du joueur (déplacement, saut, tir, manipulation de l'arme, viseur). Il ne s'ouvre
    /// pas pendant l'animation de mort. Ses animations utilisent le temps non scalé.
    /// </summary>
    /// <remarks>
    /// Ce n'est pas une manipulation de l'arme : le pilier « aucune manipulation ne met le jeu en pause » ne s'applique
    /// pas à la pause du jeu, demandée explicitement par le joueur.
    /// </remarks>
    public class PauseMenu : MonoBehaviour
    {
        [Header("Ouverture")]
        [Tooltip("Ouvre et ferme le menu. Sans binding, Échap (clavier) et Start (manette) sont ajoutés au démarrage.")]
        [SerializeField] private InputAction _pauseAction = new InputAction("Pause", InputActionType.Button);
        [Tooltip("Joueur : la pause ne s'ouvre pas pendant son animation de mort. Trouvé automatiquement si vide.")]
        [SerializeField] private PlayerHealth _player;
        [Tooltip("Composants coupés pendant la pause. Vide : commandes du joueur, tir, zone de l'arme et viseur de la scène.")]
        [SerializeField] private Behaviour[] _disableWhilePaused;

        [Header("Interface")]
        [Tooltip("Tout le menu (fond assombri compris), masqué quand le jeu tourne.")]
        [SerializeField] private CanvasGroup _content;
        [Tooltip("Panneau des boutons, légèrement agrandi à l'ouverture.")]
        [SerializeField] private RectTransform _panel;
        [SerializeField] private ConfirmDialog _confirmDialog;

        [Header("Boutons")]
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _optionsButton;
        [SerializeField] private Button _quitButton;
        [Tooltip("Deuxième bloc, séparé du premier.")]
        [SerializeField] private Button _infoButton;
        [SerializeField] private Button _mapButton;

        [Header("Sous-menus")]
        [SerializeField] private SubMenuPanel _optionsPanel;
        [SerializeField] private SubMenuPanel _infoPanel;

        [Header("Carte")]
        [Tooltip("Nom de la scène de carte (sélection de niveau), telle que déclarée dans les Build Settings. " +
                 "Tant qu'elle n'y est pas, le bouton est grisé.")]
        [SerializeField] private string _mapSceneName = "WorldMap";
        [Tooltip("Ajouté au libellé du bouton quand la scène de carte n'existe pas encore.")]
        [SerializeField] private string _mapUnavailableSuffix = " (bientôt)";
        [Tooltip("Opacité du libellé d'un bouton grisé.")]
        [SerializeField, Range(0f, 1f)] private float _disabledLabelAlpha = 0.45f;

        [Header("Quitter et sauvegarder (provisoire)")]
        [Tooltip("Appelé avant de quitter : le futur système de sauvegarde se branchera ici. Vide pour l'instant.")]
        [SerializeField] private UnityEvent _onSaveRequested = new UnityEvent();
        [Tooltip("Scène du menu principal (Build Settings). Vide ou absente : on quitte l'application " +
                 "(dans l'éditeur, le Play mode s'arrête).")]
        [SerializeField] private string _mainMenuSceneName = "";

        [Header("Textes")]
        [SerializeField, TextArea] private string _restartConfirmMessage =
            "Recommencer le niveau depuis le début ?\nLa progression du niveau en cours sera perdue.";
        [SerializeField, TextArea] private string _quitConfirmMessage =
            "Quitter la partie ?\nLa sauvegarde n'est pas encore disponible : la progression du niveau sera perdue.";
        [SerializeField, TextArea] private string _mapConfirmMessage =
            "Retourner à la carte ?\nLa progression du niveau en cours sera perdue.";

        [Header("Animation (temps non scalé)")]
        [SerializeField, Min(0f)] private float _fadeDuration = 0.15f;
        [SerializeField, Range(0.5f, 1f)] private float _openScale = 0.94f;

        /// <summary>Vrai tant que le jeu est en pause (lisible par d'autres systèmes, l'IA par exemple).</summary>
        public static bool IsPaused { get; private set; }

        private readonly List<Behaviour> _disabledByPause = new List<Behaviour>();
        private Coroutine _restoreRoutine;
        private float _openTime = -1f;
        private SubMenuPanel _openSubMenu;
        private Button _subMenuOpener;

        private void Awake()
        {
            CanvasFit.Apply(this);
            if (_pauseAction.bindings.Count == 0)
            {
                _pauseAction.AddBinding("<Keyboard>/escape");
                _pauseAction.AddBinding("<Gamepad>/start");
            }

            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerHealth>();
            }

            _resumeButton.onClick.AddListener(Resume);
            _restartButton.onClick.AddListener(AskRestart);
            _optionsButton.onClick.AddListener(() => OpenSubMenu(_optionsPanel, _optionsButton));
            _optionsPanel.Closed += OnSubMenuClosed;
            _quitButton.onClick.AddListener(AskSaveAndQuit);
            _infoButton.onClick.AddListener(() => OpenSubMenu(_infoPanel, _infoButton));
            _infoPanel.Closed += OnSubMenuClosed;
            _mapButton.onClick.AddListener(AskReturnToMap);
            UpdateMapButton();

            _optionsPanel.Hide();
            _infoPanel.Hide();
            _confirmDialog.Close();
            _content.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _pauseAction.Enable();
        }

        private void OnDisable()
        {
            _pauseAction.Disable();
        }

        // Le menu disparaît avec sa scène : on ne laisse jamais le jeu figé derrière lui.
        private void OnDestroy()
        {
            if (IsPaused)
            {
                IsPaused = false;
                SceneLoader.ResetTime();
            }
        }

        private void Update()
        {
            if (_pauseAction.WasPressedThisFrame())
            {
                OnPausePressed();
            }

            if (IsPaused)
            {
                Animate();
            }
        }

        // Échap ferme ce qui est au premier plan : la confirmation, puis le sous-menu, puis le menu.
        private void OnPausePressed()
        {
            // Échap pendant la saisie d'une touche (options) annule la saisie, rien d'autre.
            if (KeyBindingRow.IsRebinding)
            {
                return;
            }

            if (!IsPaused)
            {
                Pause();
            }
            else if (_confirmDialog.IsOpen)
            {
                _confirmDialog.Cancel();
            }
            else if (_openSubMenu != null)
            {
                _openSubMenu.Close();
            }
            else
            {
                Resume();
            }
        }

        /// <summary>Ouvre le menu et met le jeu en pause (sans effet pendant la mort du joueur).</summary>
        public void Pause()
        {
            if (IsPaused || (_player != null && _player.IsDead))
            {
                return;
            }

            IsPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (_restoreRoutine != null)
            {
                // Repause dans l'image qui suit une reprise : on rend d'abord ce qui attendait d'être rendu.
                StopCoroutine(_restoreRoutine);
                _restoreRoutine = null;
                RestoreControls();
            }

            DisableControls();

            _content.gameObject.SetActive(true);
            _confirmDialog.Close();
            CloseSubMenuSilently();
            _openTime = Time.unscaledTime;
            Animate();

            // Premier bouton sélectionné : le menu se pilote tout de suite au clavier ou à la manette.
            ShowMainPanel(null);
        }

        /// <summary>Ferme le menu et reprend la partie.</summary>
        public void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            _confirmDialog.Close();
            CloseSubMenuSilently();
            _content.gameObject.SetActive(false);
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            IsPaused = false;
            SceneLoader.ResetTime();
            // Une image plus tard : Entrée ou le bouton A qui valident « Reprendre » servent aussi à tirer et sauter.
            _restoreRoutine = StartCoroutine(RestoreControlsNextFrame());
        }

        private IEnumerator RestoreControlsNextFrame()
        {
            yield return null;
            _restoreRoutine = null;

            // Tué dans l'image de la reprise : PlayerHealth a déjà coupé ses contrôles, on ne les rallume pas.
            if (_player != null && _player.IsDead)
            {
                _disabledByPause.Clear();
                yield break;
            }

            RestoreControls();
        }

        // Le sous-menu prend la place du panneau principal.
        private void OpenSubMenu(SubMenuPanel subMenu, Button opener)
        {
            _openSubMenu = subMenu;
            _subMenuOpener = opener;
            _panel.gameObject.SetActive(false);
            subMenu.Open();
        }

        // Retour ou Échap dans un sous-menu : retour au panneau principal, sur le bouton qui l'avait ouvert.
        private void OnSubMenuClosed()
        {
            Button opener = _subMenuOpener;
            _openSubMenu = null;
            _subMenuOpener = null;
            ShowMainPanel(opener);
        }

        private void CloseSubMenuSilently()
        {
            if (_openSubMenu != null)
            {
                _openSubMenu.Hide();
            }

            _openSubMenu = null;
            _subMenuOpener = null;
            _panel.gameObject.SetActive(true);
        }

        // Affiche le panneau principal et sélectionne <paramref name="selection"/> (ou le premier bouton).
        private void ShowMainPanel(Button selection)
        {
            _panel.gameObject.SetActive(true);
            Selectable first = MenuNavigation.LinkVertical(new Selectable[]
            {
                _resumeButton, _restartButton, _optionsButton, _quitButton,
                _infoButton, _mapButton,
            });
            GameObject target = selection != null ? selection.gameObject : first != null ? first.gameObject : null;
            if (EventSystem.current != null && target != null)
            {
                EventSystem.current.SetSelectedGameObject(target);
            }
        }

        private void AskRestart()
        {
            _confirmDialog.Show(_restartConfirmMessage, Restart, _restartButton.gameObject);
        }

        private void AskSaveAndQuit()
        {
            _confirmDialog.Show(_quitConfirmMessage, SaveAndQuit, _quitButton.gameObject);
        }

        // Provisoire : la sauvegarde n'existe pas encore. Les abonnés de _onSaveRequested (aucun pour l'instant)
        // sauvegardent, puis on part vers le menu principal s'il existe, sinon on quitte le jeu.
        private void SaveAndQuit()
        {
            _onSaveRequested.Invoke();
            if (_onSaveRequested.GetPersistentEventCount() == 0)
            {
                Debug.LogWarning("[PauseMenu] Quitter et sauvegarder : aucun système de sauvegarde branché, rien n'a été sauvegardé.");
            }

            if (SceneLoader.CanLoad(_mainMenuSceneName))
            {
                IsPaused = false;
                SceneLoader.Load(_mainMenuSceneName);
                return;
            }

            SceneLoader.Quit();
        }

        // Grisé (et ignoré par la navigation) tant que la scène de carte n'est pas dans les Build Settings.
        private void UpdateMapButton()
        {
            bool available = SceneLoader.CanLoad(_mapSceneName);
            _mapButton.interactable = available;
            Text label = _mapButton.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                if (!available && !label.text.EndsWith(_mapUnavailableSuffix))
                {
                    label.text += _mapUnavailableSuffix;
                }

                Color color = label.color;
                color.a = available ? 1f : _disabledLabelAlpha;
                label.color = color;
            }
        }

        private void AskReturnToMap()
        {
            _confirmDialog.Show(_mapConfirmMessage, ReturnToMap, _mapButton.gameObject);
        }

        // Charge la carte ; SceneLoader remet le temps à 1 avant de charger.
        private void ReturnToMap()
        {
            if (SceneLoader.Load(_mapSceneName))
            {
                IsPaused = false;
            }
        }

        // Recharge le niveau depuis le début ; SceneLoader remet le temps à 1 avant de charger.
        private void Restart()
        {
            IsPaused = false;
            // Recommencer depuis le début : vies, checkpoint et ennemis tués sont oubliés.
            LevelSession.ResetProgress();
            SceneLoader.Reload();
        }

        // Fondu et léger zoom du panneau, en temps non scalé (le temps du jeu est arrêté).
        private void Animate()
        {
            float t = _fadeDuration > 0f ? Mathf.Clamp01((Time.unscaledTime - _openTime) / _fadeDuration) : 1f;
            float eased = 1f - (1f - t) * (1f - t);
            _content.alpha = eased;
            if (_panel != null)
            {
                _panel.localScale = Vector3.one * Mathf.Lerp(_openScale, 1f, eased);
            }
        }

        // On ne coupe que ce qui est actif, et on ne réactive que ce qu'on a coupé.
        private void DisableControls()
        {
            _disabledByPause.Clear();
            foreach (Behaviour behaviour in ControlsToDisable())
            {
                if (behaviour != null && behaviour.enabled)
                {
                    behaviour.enabled = false;
                    _disabledByPause.Add(behaviour);
                }
            }
        }

        private void RestoreControls()
        {
            foreach (Behaviour behaviour in _disabledByPause)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = true;
                }
            }

            _disabledByPause.Clear();
        }

        private IEnumerable<Behaviour> ControlsToDisable()
        {
            if (_disableWhilePaused != null && _disableWhilePaused.Length > 0)
            {
                return _disableWhilePaused;
            }

            // Tout ce qui lit la souris ou le clavier pendant le jeu. Le viseur coupé rend le curseur normal au menu.
            var found = new List<Behaviour>();
            found.AddRange(FindObjectsByType<PlayerController>(FindObjectsSortMode.None));
            found.AddRange(FindObjectsByType<WeaponShooter>(FindObjectsSortMode.None));
            found.AddRange(FindObjectsByType<PlaceholderShooter>(FindObjectsSortMode.None));
            found.AddRange(FindObjectsByType<SplitScreenShooter>(FindObjectsSortMode.None));
            found.AddRange(FindObjectsByType<WeaponZoneController>(FindObjectsSortMode.None));
            found.AddRange(FindObjectsByType<CrosshairCursor>(FindObjectsSortMode.None));
            return found;
        }
    }
}

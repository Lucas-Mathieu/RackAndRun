using System;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.UI;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.Level
{
    /// <summary>
    /// Porte de fin de niveau (portique de la jungle, temple de l'eau, arche des cavernes). Devant elle, une invite
    /// s'affiche au-dessus de la porte ; appuyer sur Haut (Z en AZERTY, ou la touche choisie dans les options) charge
    /// la scène suivante. Rien n'est automatique : le joueur peut passer devant sans entrer.
    /// </summary>
    public class LevelExit : MonoBehaviour
    {
        [Tooltip("Scène chargée en entrant (nom dans les Build Settings).")]
        [SerializeField] private string _nextScene;
        [Tooltip("Zone devant la porte où l'invite apparaît. Vide = le Collider2D de l'objet.")]
        [SerializeField] private Collider2D _zone;
        [Tooltip("Action lue pour entrer : sa direction Haut. Vide = « Player/Move » des actions du projet.")]
        [SerializeField] private InputActionReference _moveAction;
        [Tooltip("Seuil de l'axe vertical (vers le haut) pour entrer.")]
        [SerializeField, Range(0.1f, 1f)] private float _upThreshold = 0.5f;

        [Header("Invite")]
        [Tooltip("{0} = touche Haut du joueur.")]
        [SerializeField] private string _promptFormat = "{0} : CONTINUER";
        [Tooltip("Position de l'invite par rapport au pied de la porte (m).")]
        [SerializeField] private Vector2 _promptOffset = new Vector2(0f, 3.4f);
        [Tooltip("Taille du texte, pour une hauteur d'écran de 1080.")]
        [SerializeField, Min(8)] private int _fontSize = 22;
        [Tooltip("Amplitude du léger flottement de l'invite (m).")]
        [SerializeField, Min(0f)] private float _bob = 0.08f;

        [Header("Sons")]
        [Tooltip("Le joueur arrive devant la porte (l'invite apparaît).")]
        [SerializeField] private string _promptSound = "level_exit_prompt";
        [Tooltip("Le joueur passe la porte : niveau terminé.")]
        [SerializeField] private string _completeSound = "level_complete";

        /// <summary>Le joueur passe la porte et le chargement de la scène suivante a commencé.</summary>
        public event Action Entered;

        private InputAction _move;
        private Collider2D _player;
        private Health _playerHealth;
        private bool _inside;
        private bool _upHeld = true;
        private bool _leaving;
        private GUIStyle _style;

        private void Awake()
        {
            if (_zone == null)
            {
                _zone = GetComponent<Collider2D>();
            }

            _move = _moveAction != null && _moveAction.action != null
                ? _moveAction.action
                : InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Move") : null;
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _player = player.GetComponent<Collider2D>();
                _playerHealth = player.GetComponent<Health>();
            }
        }

        private void Update()
        {
            // Jeu en pause : Haut sert au menu, pas à la porte.
            if (_leaving || _zone == null || _player == null || PauseMenu.IsPaused)
            {
                return;
            }

            bool alive = _playerHealth == null || !_playerHealth.IsDead;
            bool wasInside = _inside;
            _inside = alive && _player.enabled && _zone.bounds.Intersects(_player.bounds);
            if (_inside && !wasInside)
            {
                GameSfx.Play(_promptSound, transform.position, 1f, 0f);
            }

            // Front montant : Haut déjà enfoncé en arrivant devant la porte (saut, échelle…) ne fait pas entrer.
            bool up = _move != null && _move.ReadValue<Vector2>().y >= _upThreshold;
            if (_inside && up && !_upHeld)
            {
                Enter();
            }

            _upHeld = up;
        }

        private void Enter()
        {
            if (string.IsNullOrWhiteSpace(_nextScene))
            {
                Debug.LogWarning($"[LevelExit] {name} : aucune scène suivante réglée.", this);
                return;
            }

            if (SceneLoader.CanLoad(_nextScene))
            {
                GameSfx.PlayUi(_completeSound);
            }

            _leaving = SceneLoader.Load(_nextScene);
            if (_leaving && _playerHealth != null)
            {
                LevelSession.CarryToNextLevel(_playerHealth.Current);
            }

            if (_leaving)
            {
                RackRunWeapon.CarryStateToNextLevel();
                Entered?.Invoke();
            }
        }

        private void OnGUI()
        {
            if (!_inside || _leaving || PauseMenu.IsPaused || SceneLoader.IsLoading || string.IsNullOrEmpty(_promptFormat))
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 world = transform.position + (Vector3)_promptOffset + Vector3.up * (Mathf.Sin(Time.time * 4f) * _bob);
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f)
            {
                return;
            }

            float scale = Screen.height / 1080f;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }

            _style.fontSize = Mathf.RoundToInt(_fontSize * scale);
            string text = string.Format(_promptFormat, UpKeyName());

            // Coordonnées GUI (origine en haut), découpées à la vue du jeu : jamais sur la zone de l'arme.
            Rect view = cam.pixelRect;
            GUI.BeginGroup(new Rect(view.x, Screen.height - view.yMax, view.width, view.height));
            float width = 500f * scale;
            float height = _style.fontSize * 1.8f;
            var rect = new Rect(screen.x - view.x - width * 0.5f, view.yMax - screen.y - height * 0.5f, width, height);
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, _style);
            GUI.color = new Color(1f, 0.95f, 0.8f, 1f);
            GUI.Label(rect, text, _style);
            GUI.color = previous;
            GUI.EndGroup();
        }

        // Nom de la touche Haut au clavier, selon la disposition réelle et les touches redéfinies.
        private string UpKeyName()
        {
            if (_move != null)
            {
                for (int i = 0; i < _move.bindings.Count; i++)
                {
                    InputBinding binding = _move.bindings[i];
                    if (binding.isPartOfComposite && binding.name == "up"
                        && binding.effectivePath.StartsWith("<Keyboard>"))
                    {
                        string display = _move.GetBindingDisplayString(i);
                        if (!string.IsNullOrEmpty(display))
                        {
                            return display.ToUpperInvariant();
                        }
                    }
                }
            }

            return "HAUT";
        }
    }
}

using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RackAndRun.UI
{
    /// <summary>
    /// Curseur virtuel de la manette : le joystick droit le déplace, le vrai curseur de la souris n'est jamais touché.
    /// Tout ce qui vise ou pointe lit <see cref="Position"/> : la souris tant qu'elle sert, ce curseur dès que le
    /// joystick bouge. Dessiné en viseur sur la zone de jeu et en flèche sur la zone de l'arme.
    /// LT fait passer le curseur dans l'autre zone, là où il l'avait quittée. Selon les options, le joystick seul
    /// peut aussi franchir la séparation, ou le curseur reste enfermé dans sa zone jusqu'au prochain LT.
    /// Créé tout seul au lancement s'il n'est posé dans aucune scène.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GamepadCursor : MonoBehaviour
    {
        [Header("Déplacement")]
        [Tooltip("Vitesse joystick à fond, en hauteurs d'écran par seconde, avant la sensibilité choisie dans les options.")]
        [SerializeField, Min(0.05f)] private float _speed = 1.1f;
        [Tooltip("Zone morte du joystick (0 à 1) : en dessous, le curseur ne bouge pas.")]
        [SerializeField, Range(0f, 0.6f)] private float _deadZone = 0.15f;
        [Tooltip("Courbe de réponse : 1 = linéaire, plus grand = plus précis près du centre, aussi rapide à fond.")]
        [SerializeField, Range(1f, 4f)] private float _responseExponent = 2f;
        [Tooltip("Déplacement de la souris (pixels) qui lui rend la main.")]
        [SerializeField, Min(0f)] private float _mouseTakeoverPixels = 3f;

        [Header("Flèche (zone de l'arme)")]
        [SerializeField] private Color _arrowFill = new Color(0.93f, 0.86f, 0.62f, 1f);
        [SerializeField] private Color _arrowShade = new Color(0.62f, 0.52f, 0.3f, 1f);
        [SerializeField] private Color _arrowOutline = new Color(0.08f, 0.06f, 0.04f, 1f);
        [Tooltip("Taille d'un pixel de la flèche, en pixels d'écran pour 1080 de haut.")]
        [SerializeField, Range(1, 6)] private int _arrowPixelSize = 3;

        private static GamepadCursor _instance;

        private Vector2 _position;
        private bool _active;
        private ScreenZone _zone;
        // Dernière position du curseur dans chaque zone, pour y revenir au prochain LT.
        private Vector2 _gamePosition;
        private Vector2 _weaponPosition;
        private bool _hasGamePosition;
        private bool _hasWeaponPosition;
        private Texture2D _arrow;
        private SplitScreenLayout _layout;
        private bool _layoutSearched;

        /// <summary>Vrai tant que la manette pilote le curseur (jusqu'à ce que la souris bouge).</summary>
        public static bool IsActive => _instance != null && _instance._active;

        /// <summary>Position du pointeur en pixels d'écran : curseur virtuel si la manette le pilote, sinon la souris.</summary>
        public static Vector2 Position
        {
            get
            {
                if (IsActive)
                {
                    return _instance._position;
                }

                return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null || FindAnyObjectByType<GamepadCursor>() != null)
            {
                return;
            }

            new GameObject(nameof(GamepadCursor)).AddComponent<GamepadCursor>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (_instance != this)
            {
                return;
            }

            _instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SetActive(false);
            if (_arrow != null)
            {
                Destroy(_arrow);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _layout = null;
            _layoutSearched = false;
            _hasGamePosition = false;
            _hasWeaponPosition = false;
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && _active && MouseWasUsed(mouse))
            {
                SetActive(false);
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad == null || !HasPlayArea())
            {
                SetActive(false);
                return;
            }

            if (gamepad.leftTrigger.wasPressedThisFrame)
            {
                SwitchZone(mouse);
            }

            Vector2 stick = gamepad.rightStick.ReadValue();
            float magnitude = stick.magnitude;
            if (magnitude <= _deadZone)
            {
                return;
            }

            if (!_active)
            {
                TakeOver(mouse);
            }

            float strength = Mathf.Pow(Mathf.InverseLerp(_deadZone, 1f, Mathf.Min(magnitude, 1f)), _responseExponent);
            float speed = _speed * GameSettings.StickSensitivity;
            _position += stick / magnitude * (strength * speed * Screen.height * Time.unscaledDeltaTime);

            if (GameSettings.ZoneSwitchOnlyWithLt)
            {
                _position = ClampToZone(_position, _zone);
            }
            else
            {
                _position = ClampToZone(_position, null);
                _zone = _layout.GetZone(_position);
            }

            Remember();
        }

        // La manette prend la main là où était la souris, pour ne pas faire sauter la visée.
        private void TakeOver(Mouse mouse)
        {
            _position = mouse != null ? mouse.position.ReadValue() : new Vector2(Screen.width, Screen.height) * 0.5f;
            _position = ClampToZone(_position, null);
            _zone = _layout.GetZone(_position);
            SetActive(true);
            Remember();
        }

        private void SwitchZone(Mouse mouse)
        {
            // Zone de l'arme encore cachée (début du tutoriel) : rien vers où basculer.
            if (_layout.WeaponZonePixelRect.width < 2f)
            {
                return;
            }

            if (!_active)
            {
                TakeOver(mouse);
            }

            Remember();
            _zone = _zone == ScreenZone.Game ? ScreenZone.Weapon : ScreenZone.Game;

            bool known = _zone == ScreenZone.Game ? _hasGamePosition : _hasWeaponPosition;
            Vector2 target = _zone == ScreenZone.Game ? _gamePosition : _weaponPosition;
            if (!known)
            {
                // Première visite : centre de la zone.
                target = ZoneRect(_zone).center;
            }

            // La séparation a pu bouger (résolution changée) : on reste bien dans la zone visée.
            _position = ClampToZone(target, _zone);
            Remember();
        }

        private void Remember()
        {
            if (_zone == ScreenZone.Game)
            {
                _gamePosition = _position;
                _hasGamePosition = true;
            }
            else
            {
                _weaponPosition = _position;
                _hasWeaponPosition = true;
            }
        }

        private Rect ZoneRect(ScreenZone zone)
        {
            return zone == ScreenZone.Game ? _layout.GameZonePixelRect : _layout.WeaponZonePixelRect;
        }

        // Sans zone : tout l'écran. Le bord droit d'une zone est exclu, sinon on serait déjà dans la voisine.
        private Vector2 ClampToZone(Vector2 position, ScreenZone? zone)
        {
            Rect rect = zone.HasValue ? ZoneRect(zone.Value) : new Rect(0f, 0f, Screen.width, Screen.height);
            position.x = Mathf.Clamp(position.x, rect.xMin, Mathf.Max(rect.xMin, rect.xMax - 1f));
            position.y = Mathf.Clamp(position.y, rect.yMin, Mathf.Max(rect.yMin, rect.yMax - 1f));
            return position;
        }

        private bool MouseWasUsed(Mouse mouse)
        {
            return mouse.delta.ReadValue().sqrMagnitude > _mouseTakeoverPixels * _mouseTakeoverPixels
                   || mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
        }

        // Pas de curseur virtuel dans les menus (ils se pilotent avec la croix et A/B) ni pendant la pause.
        private bool HasPlayArea()
        {
            if (Time.timeScale <= 0f)
            {
                return false;
            }

            if (!_layoutSearched)
            {
                _layout = FindAnyObjectByType<SplitScreenLayout>();
                _layoutSearched = true;
            }

            return _layout != null;
        }

        private void SetActive(bool active)
        {
            if (_active == active)
            {
                return;
            }

            _active = active;
            Cursor.visible = !active;
        }

        private void OnGUI()
        {
            if (!_active || Event.current.type != EventType.Repaint)
            {
                return;
            }

            // L'IMGUI compte les y depuis le haut de l'écran.
            Vector2 gui = new Vector2(_position.x, Screen.height - _position.y);
            bool inWeaponZone = _layout != null && _layout.GetZone(_position) == ScreenZone.Weapon;

            CrosshairCursor crosshair = CrosshairCursor.Current;
            if (!inWeaponZone && crosshair != null && crosshair.Texture != null)
            {
                Texture2D texture = crosshair.Texture;
                Vector2 hot = crosshair.Hotspot;
                GUI.DrawTexture(new Rect(gui.x - hot.x, gui.y - hot.y, texture.width, texture.height), texture);
                return;
            }

            if (_arrow == null)
            {
                _arrow = BuildArrow();
            }

            int scale = _arrowPixelSize * Mathf.Max(1, Mathf.RoundToInt(Screen.height / 1080f));
            GUI.DrawTexture(new Rect(gui.x, gui.y, _arrow.width * scale, _arrow.height * scale), _arrow);
        }

        // Flèche pixel art : contour sombre, remplissage clair, ombre sur le bord droit. Pointe en haut à gauche.
        private Texture2D BuildArrow()
        {
            string[] rows =
            {
                "X.........",
                "XX........",
                "XFX.......",
                "XFFX......",
                "XFFFX.....",
                "XFFFFX....",
                "XFFFFSX...",
                "XFFFFSSX..",
                "XFFFFSSSX.",
                "XFFFXXXXXX",
                "XFFXFX....",
                "XFX.XFX...",
                "XX..XFX...",
                "X....XFX..",
                ".....XFX..",
                "......XX..",
            };

            int height = rows.Length;
            int width = rows[0].Length;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "GamepadCursorArrow",
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[height - 1 - y];
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = row[x] switch
                    {
                        'X' => _arrowOutline,
                        'F' => _arrowFill,
                        'S' => _arrowShade,
                        _ => new Color32(0, 0, 0, 0),
                    };
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}

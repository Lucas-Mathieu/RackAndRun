using System.Collections.Generic;
using RackAndRun.Level;
using RackAndRun.Player;
using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RackAndRun.Audio
{
    /// <summary>
    /// Met les sons en place à chaque chargement de scène, sans rien à poser dans les scènes :
    /// <list type="bullet">
    /// <item>ambiance de fond du niveau (jungle, surface ou fond de l'eau, mine), et bruits isolés de la mine ;</item>
    /// <item>boucles portées par le décor, reconnu à son nom (cascade, lave, torche, lanterne, cristaux…) ;</item>
    /// <item><see cref="PlayerSfx"/> sur le joueur ;</item>
    /// <item>sons génériques de l'interface : clic, retour, déplacement de la sélection, curseurs, cases à cocher.</item>
    /// </list>
    /// </summary>
    public sealed class GameSfxDirector : MonoBehaviour
    {
        private enum Ambience
        {
            None,
            Jungle,
            Water,
            Underground
        }

        /// <summary>Boucle de décor : mot-clé cherché dans le nom de l'objet, son, volume.</summary>
        private readonly struct Emitter
        {
            public readonly string Keyword;
            public readonly string Sound;
            public readonly float Volume;
            public readonly bool SkipTilemaps;

            public Emitter(string keyword, string sound, float volume = 1f, bool skipTilemaps = false)
            {
                Keyword = keyword;
                Sound = sound;
                Volume = volume;
                SkipTilemaps = skipTilemaps;
            }
        }

        private static readonly Emitter[] JungleEmitters =
        {
            new Emitter("waterfall", "amb_waterfall"),
            new Emitter("cascade", "amb_waterfall"),
            new Emitter("river", "amb_river"),
            new Emitter("water", "amb_river"),   // la rivière de la jungle : tilemap « Water »
        };

        private static readonly Emitter[] WaterEmitters =
        {
            new Emitter("bubbles", "amb_bubbles"),
            new Emitter("waterfall", "amb_waterfall"),
        };

        private static readonly Emitter[] UndergroundEmitters =
        {
            new Emitter("lavasparks", "amb_embers"),
            new Emitter("embers", "amb_embers"),
            // Bassins : les lumières posées sur chacun ; le tilemap de lave, lui, a son origine loin des bassins.
            new Emitter("lava", "amb_lava", 1f, true),
            new Emitter("shaft", "amb_mine_shaft"),
            new Emitter("torch", "amb_torch"),
            new Emitter("lantern", "amb_lantern"),
            new Emitter("crystal", "amb_crystals", 0.6f),
        };

        private const float AmbienceFade = 0.6f;

        private static GameSfxDirector _instance;

        private readonly List<AudioSource> _beds = new List<AudioSource>();
        private readonly List<float> _bedTargets = new List<float>();
        private readonly List<string> _bedSounds = new List<string>();
        private Ambience _ambience;
        private float _nextOneShot;
        private float _nextPlayerScan;
        private PlayerController _player;
        private GameObject _lastSelected;
        private float _lastSliderTick;
        private int _handledScene = -1;

        // Play sans rechargement des scripts : l'instance de la partie précédente est détruite, on l'oublie.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            PlayerSfx.DeathSoundOverride = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("GameSfxDirector");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameSfxDirector>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // La scène ouverte au lancement (Play dans l'éditeur) peut être chargée avant l'abonnement à sceneLoaded.
        private void Start()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.handle != _handledScene)
            {
                OnSceneLoaded(active, LoadSceneMode.Single);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
            {
                WireUi();
                return;
            }

            _handledScene = scene.handle;
            _player = null;
            _lastSelected = null;
            _sliderSteps.Clear();
            _nextPlayerScan = 0f;
            WireUi();
            SetAmbience(scene.name);
            AttachEmitters(scene);
        }

        // ------------------------------------------------------------------
        // Ambiance
        // ------------------------------------------------------------------

        private static Ambience AmbienceFor(string sceneName)
        {
            string lower = sceneName.ToLowerInvariant();
            if (lower.Contains("underground") || lower.Contains("mine"))
            {
                return Ambience.Underground;
            }

            if (lower.Contains("water"))
            {
                return Ambience.Water;
            }

            if (lower.Contains("jungle"))
            {
                return Ambience.Jungle;
            }

            return Ambience.None;
        }

        private void SetAmbience(string sceneName)
        {
            Ambience next = AmbienceFor(sceneName);
            if (next == _ambience && _beds.Count > 0)
            {
                return;
            }

            _ambience = next;
            foreach (AudioSource bed in _beds)
            {
                Destroy(bed);
            }

            _beds.Clear();
            _bedTargets.Clear();
            _bedSounds.Clear();

            switch (next)
            {
                case Ambience.Jungle:
                    AddBed("amb_jungle");
                    break;
                case Ambience.Water:
                    AddBed("amb_surface");     // 0 : hors de l'eau
                    AddBed("amb_underwater");  // 1 : sous l'eau
                    AddBed("amb_bubbles");     // 2 : sous l'eau
                    break;
                case Ambience.Underground:
                    AddBed("amb_cave");
                    break;
            }

            _nextOneShot = Time.time + Random.Range(3f, 7f);
        }

        private void AddBed(string sound)
        {
            AudioClip clip = GameSfx.Pick(sound);
            if (clip == null)
            {
                return;
            }

            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.time = Random.Range(0f, clip.length * 0.9f);
            source.Play();
            _beds.Add(source);
            _bedTargets.Add(1f);
            _bedSounds.Add(sound);
        }

        private void UpdateAmbience()
        {
            if (_ambience == Ambience.Water && _beds.Count == 3)
            {
                bool underwater = _player != null && _player.Medium != null;
                _bedTargets[0] = underwater ? 0f : 1f;
                _bedTargets[1] = underwater ? 1f : 0f;
                _bedTargets[2] = underwater ? 1f : 0f;
            }

            float step = Time.unscaledDeltaTime / AmbienceFade;
            for (int i = 0; i < _beds.Count; i++)
            {
                AudioSource bed = _beds[i];
                float target = _bedTargets[i] * GameSfx.MixVolume(_bedSounds[i]) * GameSettings.SfxVolume;
                bed.volume = Mathf.MoveTowards(bed.volume, target, step);
            }

            // Mine : gouttes et étais qui craquent, de temps en temps, à gauche ou à droite.
            if (_ambience == Ambience.Underground && Time.time >= _nextOneShot)
            {
                _nextOneShot = Time.time + Random.Range(4f, 11f);
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector2 around = (Vector2)cam.transform.position
                                     + new Vector2(Random.Range(-8f, 8f), Random.Range(-2f, 4f));
                    GameSfx.Play(Random.value < 0.65f ? "drip" : "wood_creak", around, Random.Range(0.6f, 1f), 0.08f);
                }
            }
        }

        // ------------------------------------------------------------------
        // Décor et joueur
        // ------------------------------------------------------------------

        private void AttachEmitters(Scene scene)
        {
            Emitter[] emitters;
            switch (AmbienceFor(scene.name))
            {
                case Ambience.Jungle: emitters = JungleEmitters; break;
                case Ambience.Water: emitters = WaterEmitters; break;
                case Ambience.Underground: emitters = UndergroundEmitters; break;
                default: emitters = null; break;
            }

            if (emitters != null)
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    AttachEmitters(root.transform, emitters);
                }
            }

            foreach (FloatingPlatform platform in FindObjectsByType<FloatingPlatform>(FindObjectsSortMode.None))
            {
                GameSfxLoop.Attach(platform.gameObject, "floating_platform_loop");
            }
        }

        /// <summary>Une seule boucle par objet reconnu : ses enfants (morceaux de la même cascade) n'en reçoivent pas.</summary>
        private static void AttachEmitters(Transform node, Emitter[] emitters)
        {
            string lower = node.name.ToLowerInvariant();
            foreach (Emitter emitter in emitters)
            {
                if (lower.Contains(emitter.Keyword) && !lower.Contains("killzone") && !lower.Contains("damagezone"))
                {
                    if (emitter.SkipTilemaps && node.GetComponent<Tilemap>() != null)
                    {
                        return;
                    }

                    if (node.gameObject.activeInHierarchy)
                    {
                        GameSfxLoop.Attach(node.gameObject, emitter.Sound, emitter.Volume);
                    }

                    return;
                }
            }

            for (int i = 0; i < node.childCount; i++)
            {
                AttachEmitters(node.GetChild(i), emitters);
            }
        }

        private void FindPlayer()
        {
            if (_player != null || Time.time < _nextPlayerScan)
            {
                return;
            }

            _nextPlayerScan = Time.time + 0.5f;
            foreach (PlayerController player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            {
                if (player.GetComponent<PlayerSfx>() == null)
                {
                    player.gameObject.AddComponent<PlayerSfx>();
                }

                _player = player;
            }
        }

        // ------------------------------------------------------------------
        // Interface
        // ------------------------------------------------------------------

        /// <summary>Marque les éléments d'interface déjà équipés, pour ne pas leur ajouter deux fois les sons.</summary>
        private sealed class UiSfxTag : MonoBehaviour
        {
        }

        /// <summary>Clic sur un bouton grisé (« Carte (bientôt) ») : le bouton ne réagit pas, on joue « ui_denied ».</summary>
        private sealed class UiDeniedClick : MonoBehaviour, IPointerClickHandler
        {
            private Selectable _selectable;

            private void Awake()
            {
                _selectable = GetComponent<Selectable>();
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (_selectable != null && !_selectable.IsInteractable() && eventData.button == PointerEventData.InputButton.Left)
                {
                    GameSfx.PlayUi("ui_denied");
                }
            }
        }

        private readonly Dictionary<Slider, int> _sliderSteps = new Dictionary<Slider, int>();

        private void WireUi()
        {
            foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (Tag(button))
                {
                    string sound = IsBackButton(button.name) ? "ui_back" : "ui_confirm";
                    button.onClick.AddListener(() => GameSfx.PlayUiIfQuiet(sound));
                    button.gameObject.AddComponent<UiDeniedClick>();
                }
            }

            foreach (Slider slider in FindObjectsByType<Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (Tag(slider))
                {
                    Slider s = slider;
                    s.onValueChanged.AddListener(_ => OnSliderChanged(s));
                }
            }

            foreach (Toggle toggle in FindObjectsByType<Toggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (Tag(toggle))
                {
                    Toggle t = toggle;
                    t.onValueChanged.AddListener(_ =>
                    {
                        if (IsSelected(t.gameObject))
                        {
                            GameSfx.PlayUiIfQuiet("ui_toggle");
                        }
                    });
                }
            }
        }

        private static bool Tag(Component ui)
        {
            if (ui.GetComponent<UiSfxTag>() != null)
            {
                return false;
            }

            ui.gameObject.AddComponent<UiSfxTag>();
            return true;
        }

        private static bool IsBackButton(string name)
        {
            string lower = name.ToLowerInvariant();
            return lower == "back" || lower == "no" || lower.StartsWith("back") || lower.StartsWith("nobutton")
                   || lower.StartsWith("resume") || lower.StartsWith("menubutton") || lower.Contains("retour")
                   || lower.Contains("cancel") || lower.Contains("annuler") || lower.Contains("close")
                   || lower.Contains("fermer");
        }

        private static bool IsSelected(GameObject go)
        {
            return EventSystem.current != null && EventSystem.current.currentSelectedGameObject == go;
        }

        /// <summary>Un tic à chaque pas de 10 % franchi (les réglages chargés par le menu ne passent pas par ici).</summary>
        private void OnSliderChanged(Slider slider)
        {
            int step = Mathf.RoundToInt(slider.normalizedValue * 10f);
            if (!_sliderSteps.TryGetValue(slider, out int previous))
            {
                previous = -1;
            }

            _sliderSteps[slider] = step;
            if (step == previous || Time.unscaledTime - _lastSliderTick < 0.03f)
            {
                return;
            }

            _lastSliderTick = Time.unscaledTime;
            GameSfx.PlayUi("ui_slider_tick");
        }

        private void UpdateSelection()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == _lastSelected)
            {
                return;
            }

            // Un panneau qui s'ouvre (première sélection) ou un clic qui change la sélection ne font pas « ui_move ».
            bool move = _lastSelected != null && selected != null && selected.activeInHierarchy
                        && _lastSelected.activeInHierarchy && Time.unscaledTime - GameSfx.LastUiTime > 0.1f;
            _lastSelected = selected;
            if (move)
            {
                GameSfx.PlayUiIfQuiet("ui_move");
            }
        }

        private void Update()
        {
            FindPlayer();
            UpdateAmbience();
            UpdateSelection();
        }
    }
}

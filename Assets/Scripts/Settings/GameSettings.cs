using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.Settings
{
    /// <summary>
    /// Réglages du joueur (volumes, affichage, graphismes de l'arme, touches), enregistrés dans PlayerPrefs.
    /// Pas d'AudioMixer : chaque système de son applique lui-même son volume. MusicVolume est enregistré mais
    /// aucun lecteur de musique ne l'utilise encore.
    /// </summary>
    public static class GameSettings
    {
        private const string MusicKey = "RackAndRun.Settings.MusicVolume";
        private const string SfxKey = "RackAndRun.Settings.SfxVolume";
        private const string FullscreenKey = "RackAndRun.Settings.Fullscreen";
        private const string ResolutionKey = "RackAndRun.Settings.Resolution";
        private const string VSyncKey = "RackAndRun.Settings.VSync";
        private const string WeaponAntialiasingKey = "RackAndRun.Settings.WeaponAntialiasing";
        private const string WeaponShadowsKey = "RackAndRun.Settings.WeaponShadows";
        private const string WeaponPostProcessingKey = "RackAndRun.Settings.WeaponPostProcessing";
        private const string BindingsKey = "RackAndRun.Settings.Bindings";
        private const string StickSensitivityKey = "RackAndRun.Settings.StickSensitivity";
        private const string ZoneSwitchOnlyKey = "RackAndRun.Settings.ZoneSwitchOnlyWithLt";

        /// <summary>Bornes de la sensibilité du joystick droit (multiplicateur de la vitesse du curseur).</summary>
        public const float MinStickSensitivity = 0.2f;
        public const float MaxStickSensitivity = 2f;

        // Libellés des niveaux d'anticrénelage de l'arme, indicés par WeaponAntialiasing.
        public static readonly string[] AntialiasingNames = { "Désactivé", "FXAA", "SMAA", "SMAA + MSAA" };

        private const float DefaultMusicVolume = 0.8f;
        private const float DefaultSfxVolume = 1f;

        private static float _musicVolume = DefaultMusicVolume;
        private static float _sfxVolume = DefaultSfxVolume;
        private static bool _fullscreen = true;
        private static Vector2Int _resolution;
        private static bool _vSync = true;
        private static int _weaponAntialiasing = 3;
        private static bool _weaponShadows = true;
        private static bool _weaponPostProcessing = true;
        private static float _stickSensitivity = 1f;
        private static bool _zoneSwitchOnlyWithLt = true;

        public static event Action Changed;

        /// <summary>Volume de la musique, de 0 à 1.</summary>
        public static float MusicVolume
        {
            get => _musicVolume;
            set => Set(ref _musicVolume, Mathf.Clamp01(value), MusicKey);
        }

        /// <summary>Volume des effets sonores (armes, impacts…), de 0 à 1.</summary>
        public static float SfxVolume
        {
            get => _sfxVolume;
            set => Set(ref _sfxVolume, Mathf.Clamp01(value), SfxKey);
        }

        // Choix du joueur gardé à part : Screen.fullScreen ne change qu'à la fin de l'image, et jamais dans l'éditeur.
        public static bool Fullscreen
        {
            get => _fullscreen;
            set
            {
                if (_fullscreen == value)
                {
                    return;
                }

                _fullscreen = value;
                Screen.fullScreen = value;
                PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        /// <summary>Résolution d'affichage (largeur × hauteur, en pixels). Sans effet dans l'éditeur.</summary>
        public static Vector2Int Resolution
        {
            get => _resolution;
            set
            {
                if (_resolution == value || value.x <= 0 || value.y <= 0)
                {
                    return;
                }

                _resolution = value;
                ApplyResolution();
                PlayerPrefs.SetString(ResolutionKey, $"{value.x}x{value.y}");
                Changed?.Invoke();
            }
        }

        public static bool VSync
        {
            get => _vSync;
            set
            {
                if (_vSync == value)
                {
                    return;
                }

                _vSync = value;
                QualitySettings.vSyncCount = value ? 1 : 0;
                PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        /// <summary>Anticrénelage de la vue 3D de l'arme, indice dans AntialiasingNames.</summary>
        public static int WeaponAntialiasing
        {
            get => _weaponAntialiasing;
            set => SetInt(ref _weaponAntialiasing, Mathf.Clamp(value, 0, AntialiasingNames.Length - 1), WeaponAntialiasingKey);
        }

        public static bool WeaponShadows
        {
            get => _weaponShadows;
            set => SetBool(ref _weaponShadows, value, WeaponShadowsKey);
        }

        /// <summary>Effets de rendu de la vue 3D de l'arme (tonalité, éclat de la flamme de bouche).</summary>
        public static bool WeaponPostProcessing
        {
            get => _weaponPostProcessing;
            set => SetBool(ref _weaponPostProcessing, value, WeaponPostProcessingKey);
        }

        /// <summary>Sensibilité du joystick droit : multiplie la vitesse du curseur de la manette.</summary>
        public static float StickSensitivity
        {
            get => _stickSensitivity;
            set => Set(ref _stickSensitivity, Mathf.Clamp(value, MinStickSensitivity, MaxStickSensitivity), StickSensitivityKey);
        }

        /// <summary>
        /// Manette : le curseur reste dans sa zone (jeu ou arme) et ne passe dans l'autre qu'avec LT.
        /// Sinon il traverse librement la séparation, LT servant de raccourci.
        /// </summary>
        public static bool ZoneSwitchOnlyWithLt
        {
            get => _zoneSwitchOnlyWithLt;
            set => SetBool(ref _zoneSwitchOnlyWithLt, value, ZoneSwitchOnlyKey);
        }

        /// <summary>Résolutions proposées par l'écran (sans doublon de fréquence), de la plus petite à la plus grande.</summary>
        public static List<Vector2Int> AvailableResolutions()
        {
            var list = new List<Vector2Int>();
            foreach (UnityEngine.Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!list.Contains(size))
                {
                    list.Add(size);
                }
            }

            if (_resolution.x > 0 && !list.Contains(_resolution))
            {
                list.Add(_resolution);
            }

            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static void SaveBindings()
        {
            InputActionAsset actions = InputSystem.actions;
            if (actions == null)
            {
                return;
            }

            PlayerPrefs.SetString(BindingsKey, actions.SaveBindingOverridesAsJson());
            Changed?.Invoke();
        }

        public static void ResetBindings()
        {
            InputSystem.actions?.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(BindingsKey);
            Changed?.Invoke();
        }

        /// <summary>Écrit les réglages sur le disque (fermeture du menu des options).</summary>
        public static void Save()
        {
            PlayerPrefs.Save();
        }

        // Lecture des réglages enregistrés avant le chargement de la première scène.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusicVolume));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultSfxVolume));
            _fullscreen = Screen.fullScreen;
            if (PlayerPrefs.HasKey(FullscreenKey))
            {
                _fullscreen = PlayerPrefs.GetInt(FullscreenKey) != 0;
                Screen.fullScreen = _fullscreen;
            }

            _resolution = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            string saved = PlayerPrefs.GetString(ResolutionKey, "");
            string[] parts = saved.Split('x');
            if (parts.Length == 2 && int.TryParse(parts[0], out int width) && int.TryParse(parts[1], out int height)
                && width > 0 && height > 0)
            {
                _resolution = new Vector2Int(width, height);
                ApplyResolution();
            }

            _vSync = PlayerPrefs.GetInt(VSyncKey, QualitySettings.vSyncCount > 0 ? 1 : 0) != 0;
            QualitySettings.vSyncCount = _vSync ? 1 : 0;
            _weaponAntialiasing = Mathf.Clamp(PlayerPrefs.GetInt(WeaponAntialiasingKey, 3), 0, AntialiasingNames.Length - 1);
            _weaponShadows = PlayerPrefs.GetInt(WeaponShadowsKey, 1) != 0;
            _weaponPostProcessing = PlayerPrefs.GetInt(WeaponPostProcessingKey, 1) != 0;
            _stickSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(StickSensitivityKey, 1f), MinStickSensitivity, MaxStickSensitivity);
            _zoneSwitchOnlyWithLt = PlayerPrefs.GetInt(ZoneSwitchOnlyKey, 1) != 0;

            // Touches redéfinies : appliquées aux actions du projet, que lisent le joueur et les menus.
            string bindings = PlayerPrefs.GetString(BindingsKey, "");
            if (!string.IsNullOrEmpty(bindings) && InputSystem.actions != null)
            {
                try
                {
                    InputSystem.actions.LoadBindingOverridesFromJson(bindings);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[GameSettings] Touches enregistrées illisibles, touches par défaut utilisées : {ex.Message}");
                }
            }
        }

        private static void ApplyResolution()
        {
            Screen.SetResolution(_resolution.x, _resolution.y,
                _fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        private static void SetInt(ref int field, int value, string key)
        {
            if (field == value)
            {
                return;
            }

            field = value;
            PlayerPrefs.SetInt(key, value);
            Changed?.Invoke();
        }

        private static void SetBool(ref bool field, bool value, string key)
        {
            if (field == value)
            {
                return;
            }

            field = value;
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            Changed?.Invoke();
        }

        private static void Set(ref float field, float value, string key)
        {
            if (Mathf.Approximately(field, value))
            {
                return;
            }

            field = value;
            PlayerPrefs.SetFloat(key, value);
            Changed?.Invoke();
        }
    }
}

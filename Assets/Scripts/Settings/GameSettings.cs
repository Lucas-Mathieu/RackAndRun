using System;
using UnityEngine;

namespace RackAndRun.Settings
{
    /// <summary>
    /// Réglages du joueur (volumes, plein écran), enregistrés dans PlayerPrefs et chargés au lancement du jeu.
    /// </summary>
    /// <remarks>
    /// Pas d'AudioMixer dans le projet : chaque système de son multiplie lui-même ses volumes par le réglage qui le
    /// concerne. Les bruitages des armes (WeaponSfx) suivent <see cref="SfxVolume"/> ; <see cref="MusicVolume"/> est
    /// enregistré mais attend un lecteur de musique, qui n'existe pas encore.
    /// </remarks>
    public static class GameSettings
    {
        private const string MusicKey = "RackAndRun.Settings.MusicVolume";
        private const string SfxKey = "RackAndRun.Settings.SfxVolume";
        private const string FullscreenKey = "RackAndRun.Settings.Fullscreen";

        private const float DefaultMusicVolume = 0.8f;
        private const float DefaultSfxVolume = 1f;

        private static float _musicVolume = DefaultMusicVolume;
        private static float _sfxVolume = DefaultSfxVolume;
        private static bool _fullscreen = true;

        /// <summary>Appelé à chaque changement de réglage.</summary>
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

        /// <summary>
        /// Plein écran ou fenêtré. On garde le choix du joueur plutôt que de relire Screen.fullScreen, qui ne change qu'à
        /// la fin de l'image (et jamais dans l'éditeur, où le Game view n'est pas une fenêtre de jeu).
        /// </summary>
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

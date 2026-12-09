using System.Collections.Generic;
using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Contenu du sous-menu Options : relie volumes, affichage (plein écran, résolution, synchro verticale), graphismes
    /// de la vue 3D de l'arme et remise à zéro des touches à <see cref="GameSettings"/>. Les touches elles-mêmes sont
    /// gérées par leurs lignes (<see cref="KeyBindingRow"/>).
    /// Les changements s'appliquent tout de suite et sont écrits sur le disque à la fermeture du panneau.
    /// </summary>
    public class OptionsPanel : MonoBehaviour
    {
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Text _musicValue;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Text _sfxValue;
        [SerializeField] private Toggle _fullscreenToggle;

        [Header("Affichage et arme (facultatifs)")]
        [SerializeField] private OptionCycler _resolutionCycler;
        [SerializeField] private Toggle _vSyncToggle;
        [SerializeField] private OptionCycler _antialiasingCycler;
        [SerializeField] private Toggle _weaponShadowsToggle;
        [SerializeField] private Toggle _weaponPostProcessingToggle;
        [SerializeField] private Button _resetBindingsButton;

        private List<Vector2Int> _resolutions = new List<Vector2Int>();

        private void Awake()
        {
            _musicSlider.onValueChanged.AddListener(value => GameSettings.MusicVolume = ToVolume(_musicSlider));
            _sfxSlider.onValueChanged.AddListener(value => GameSettings.SfxVolume = ToVolume(_sfxSlider));
            _fullscreenToggle.onValueChanged.AddListener(value => GameSettings.Fullscreen = value);

            if (_resolutionCycler != null)
            {
                _resolutionCycler.ValueChanged += index =>
                {
                    if (index >= 0 && index < _resolutions.Count)
                    {
                        GameSettings.Resolution = _resolutions[index];
                    }
                };
            }

            if (_vSyncToggle != null)
            {
                _vSyncToggle.onValueChanged.AddListener(value => GameSettings.VSync = value);
            }

            if (_antialiasingCycler != null)
            {
                _antialiasingCycler.ValueChanged += index => GameSettings.WeaponAntialiasing = index;
            }

            if (_weaponShadowsToggle != null)
            {
                _weaponShadowsToggle.onValueChanged.AddListener(value => GameSettings.WeaponShadows = value);
            }

            if (_weaponPostProcessingToggle != null)
            {
                _weaponPostProcessingToggle.onValueChanged.AddListener(value => GameSettings.WeaponPostProcessing = value);
            }

            if (_resetBindingsButton != null)
            {
                _resetBindingsButton.onClick.AddListener(GameSettings.ResetBindings);
            }
        }

        // À chaque ouverture, les contrôles reprennent les réglages actuels.
        private void OnEnable()
        {
            GameSettings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Refresh;
            GameSettings.Save();
        }

        private void Refresh()
        {
            _musicSlider.SetValueWithoutNotify(FromVolume(_musicSlider, GameSettings.MusicVolume));
            _sfxSlider.SetValueWithoutNotify(FromVolume(_sfxSlider, GameSettings.SfxVolume));
            _fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            _musicValue.text = Percent(GameSettings.MusicVolume);
            _sfxValue.text = Percent(GameSettings.SfxVolume);

            if (_resolutionCycler != null)
            {
                _resolutions = GameSettings.AvailableResolutions();
                var names = new string[_resolutions.Count];
                for (int i = 0; i < names.Length; i++)
                {
                    names[i] = $"{_resolutions[i].x} × {_resolutions[i].y}";
                }

                _resolutionCycler.SetOptions(names, _resolutions.IndexOf(GameSettings.Resolution));
            }

            if (_vSyncToggle != null)
            {
                _vSyncToggle.SetIsOnWithoutNotify(GameSettings.VSync);
            }

            if (_antialiasingCycler != null)
            {
                _antialiasingCycler.SetOptions(GameSettings.AntialiasingNames, GameSettings.WeaponAntialiasing);
            }

            if (_weaponShadowsToggle != null)
            {
                _weaponShadowsToggle.SetIsOnWithoutNotify(GameSettings.WeaponShadows);
            }

            if (_weaponPostProcessingToggle != null)
            {
                _weaponPostProcessingToggle.SetIsOnWithoutNotify(GameSettings.WeaponPostProcessing);
            }
        }

        // Le curseur a des crans (0 à 10 par défaut) : un appui sur gauche / droite change le volume de 10 %.
        private static float ToVolume(Slider slider)
        {
            return Mathf.InverseLerp(slider.minValue, slider.maxValue, slider.value);
        }

        private static float FromVolume(Slider slider, float volume)
        {
            return Mathf.Lerp(slider.minValue, slider.maxValue, volume);
        }

        private static string Percent(float volume)
        {
            return Mathf.RoundToInt(volume * 100f) + " %";
        }
    }
}

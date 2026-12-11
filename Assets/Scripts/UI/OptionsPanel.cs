using System.Collections.Generic;
using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Contenu du sous-menu Options : relie les contrôles à GameSettings (les touches sont gérées par KeyBindingRow).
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

        [Header("Manette (lignes créées à l'ouverture d'après Effets et Synchro verticale)")]
        [SerializeField] private string _gamepadHeader = "MANETTE";
        [SerializeField] private string _stickSensitivityLabel = "Sensibilité joystick";
        [SerializeField] private string _zoneSwitchLabel = "Changer de zone : LT seul";

        private List<Vector2Int> _resolutions = new List<Vector2Int>();
        private Slider _stickSlider;
        private Text _stickValue;
        private Toggle _zoneSwitchToggle;

        private void Awake()
        {
            BuildGamepadRows();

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
            if (_stickSlider != null)
            {
                _stickSlider.SetValueWithoutNotify(GameSettings.StickSensitivity * 10f);
                if (_stickValue != null)
                {
                    _stickValue.text = Percent(GameSettings.StickSensitivity);
                }
            }

            if (_zoneSwitchToggle != null)
            {
                _zoneSwitchToggle.SetIsOnWithoutNotify(GameSettings.ZoneSwitchOnlyWithLt);
            }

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

        // Section Manette ajoutée sous la dernière colonne de réglages, en copiant une ligne à curseur (Effets) et une
        // ligne à case (Synchro verticale) : même style que le reste, sans retoucher les scènes.
        private void BuildGamepadRows()
        {
            if (_sfxSlider == null || _vSyncToggle == null)
            {
                return;
            }

            Transform sliderRow = _sfxSlider.transform.parent;
            Transform toggleRow = _vSyncToggle.transform.parent;
            Transform column = sliderRow.parent;

            Transform header = null;
            foreach (Transform child in column)
            {
                if (child.name == "Header")
                {
                    header = child;
                }
            }

            if (header != null)
            {
                Transform gamepadHeader = Instantiate(header, column);
                gamepadHeader.name = "GamepadHeader";
                SetText(gamepadHeader, _gamepadHeader);
            }

            Transform stickRow = Instantiate(sliderRow, column);
            stickRow.name = "StickSensitivityRow";
            SetText(stickRow.Find("Label"), _stickSensitivityLabel);
            _stickSlider = stickRow.GetComponentInChildren<Slider>(true);
            Transform value = stickRow.Find("Value");
            _stickValue = value != null ? value.GetComponent<Text>() : null;

            // Crans de 10 % : 20 % à 200 %.
            _stickSlider.wholeNumbers = true;
            _stickSlider.minValue = GameSettings.MinStickSensitivity * 10f;
            _stickSlider.maxValue = GameSettings.MaxStickSensitivity * 10f;
            _stickSlider.onValueChanged.AddListener(step => GameSettings.StickSensitivity = step / 10f);

            Transform zoneRow = Instantiate(toggleRow, column);
            zoneRow.name = "ZoneSwitchRow";
            SetText(zoneRow.Find("Label"), _zoneSwitchLabel);
            _zoneSwitchToggle = zoneRow.GetComponentInChildren<Toggle>(true);
            _zoneSwitchToggle.onValueChanged.AddListener(on => GameSettings.ZoneSwitchOnlyWithLt = on);

            SubMenuPanel subMenu = GetComponent<SubMenuPanel>();
            if (subMenu != null)
            {
                Selectable last = _weaponPostProcessingToggle != null ? _weaponPostProcessingToggle : (Selectable)_vSyncToggle;
                subMenu.InsertSelectable(_stickSlider, last);
                subMenu.InsertSelectable(_zoneSwitchToggle, _stickSlider);
            }
        }

        private static void SetText(Transform target, string text)
        {
            Text label = target != null ? target.GetComponent<Text>() : null;
            if (label != null)
            {
                label.text = text;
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

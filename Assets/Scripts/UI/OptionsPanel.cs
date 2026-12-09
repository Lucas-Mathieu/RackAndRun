using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Contenu du sous-menu Options : relie les curseurs de volume et la case plein écran à <see cref="GameSettings"/>.
    /// Les changements s'appliquent tout de suite et sont écrits sur le disque à la fermeture du panneau.
    /// </summary>
    public class OptionsPanel : MonoBehaviour
    {
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Text _musicValue;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Text _sfxValue;
        [SerializeField] private Toggle _fullscreenToggle;

        private void Awake()
        {
            _musicSlider.onValueChanged.AddListener(value => GameSettings.MusicVolume = ToVolume(_musicSlider));
            _sfxSlider.onValueChanged.AddListener(value => GameSettings.SfxVolume = ToVolume(_sfxSlider));
            _fullscreenToggle.onValueChanged.AddListener(value => GameSettings.Fullscreen = value);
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

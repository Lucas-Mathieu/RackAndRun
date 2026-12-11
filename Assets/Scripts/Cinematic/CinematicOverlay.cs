using System.Collections;
using RackAndRun.Tutorial;
using RackAndRun.UI;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Ce qui se dessine par-dessus l'image de la cinématique : fondu au noir (ou à une couleur), éclair, lumière
    /// d'alarme rouge clignotante, gros plan d'une image (la photo du portefeuille) et invite pour passer la cinématique.
    /// Dessiné en IMGUI, comme les autres messages du jeu.
    /// </summary>
    public class CinematicOverlay : MonoBehaviour
    {
        [Header("Alarme")]
        [Tooltip("Couleur de la lumière d'alarme (l'alpha est le maximum du clignotement).")]
        [SerializeField] private Color _alarmColor = new Color(0.82f, 0.18f, 0.12f, 0.38f);
        [Tooltip("Clignotements par seconde.")]
        [SerializeField, Min(0.1f)] private float _alarmFrequency = 1.4f;

        [Header("Gros plan")]
        [Tooltip("Hauteur du gros plan, en part de la hauteur d'écran (arrondie à un grossissement entier).")]
        [SerializeField, Range(0.2f, 1f)] private float _closeUpHeight = 0.62f;
        [Tooltip("Assombrissement de la scène derrière le gros plan.")]
        [SerializeField, Range(0f, 1f)] private float _closeUpDim = 0.65f;

        [Header("Légende du gros plan (pour une hauteur d'écran de 1080)")]
        [SerializeField, Min(8)] private int _captionFontSize = 34;
        [Tooltip("Écart entre le bas du gros plan et la légende.")]
        [SerializeField, Min(0f)] private float _captionGap = 28f;
        [Tooltip("Lettres affichées par seconde (effet machine à écrire). 0 = tout d'un coup.")]
        [SerializeField, Min(0f)] private float _captionLettersPerSecond = 14f;

        [Header("Invite pour passer (pour une hauteur d'écran de 1080)")]
        [SerializeField, Min(8)] private int _skipFontSize = 20;
        [Tooltip("Marge par rapport au coin bas droit.")]
        [SerializeField] private Vector2 _skipMargin = new Vector2(36f, 30f);

        private Color _fadeColor = Color.black;
        private float _fade;
        private Color _flashColor = Color.white;
        private float _flash;
        private float _flashDecay;
        private bool _alarm;
        private float _alarmTime;
        private Sprite _closeUp;
        private float _closeUpAlpha;
        private string _caption;
        private float _captionTime;
        private GUIStyle _captionStyle;
        private string _skipPrompt;
        private float _skipProgress;
        private GUIStyle _style;

        /// <summary>Opacité actuelle du fondu (0 = image visible).</summary>
        public float FadeAmount => _fade;

        /// <summary>Fondu immédiat.</summary>
        public void SetFade(float amount, Color? color = null)
        {
            _fade = Mathf.Clamp01(amount);
            if (color.HasValue)
            {
                _fadeColor = color.Value;
            }
        }

        /// <summary>Fondu progressif vers l'opacité donnée.</summary>
        public IEnumerator Fade(float to, float duration, Color? color = null)
        {
            if (color.HasValue)
            {
                _fadeColor = color.Value;
            }

            float from = _fade;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                _fade = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
                yield return null;
            }

            _fade = to;
        }

        /// <summary>Éclair plein écran qui s'efface en duration secondes.</summary>
        public void Flash(Color color, float duration)
        {
            _flashColor = color;
            _flash = color.a;
            _flashDecay = color.a / Mathf.Max(0.01f, duration);
        }

        public void SetAlarm(bool on)
        {
            _alarm = on;
        }

        /// <summary>
        /// Gros plan : apparaît (ou disparaît si sprite est null) en fondu. La légende, si elle est donnée, s'écrit
        /// lettre par lettre sous l'image (pensée du personnage).
        /// </summary>
        public IEnumerator ShowCloseUp(Sprite sprite, float fadeDuration, string caption = null)
        {
            bool showing = sprite != null;
            if (showing)
            {
                _closeUp = sprite;
                _caption = caption;
                _captionTime = 0f;
            }

            float from = _closeUpAlpha;
            float to = showing ? 1f : 0f;
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.deltaTime;
                _closeUpAlpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / fadeDuration));
                yield return null;
            }

            _closeUpAlpha = to;
            if (!showing)
            {
                _closeUp = null;
                _caption = null;
            }
        }

        /// <summary>Invite « maintenir pour passer » (texte à jetons) et sa progression ; null la cache.</summary>
        public void SetSkipPrompt(string template, float progress)
        {
            _skipPrompt = template;
            _skipProgress = progress;
        }

        private void Update()
        {
            _flash = Mathf.MoveTowards(_flash, 0f, _flashDecay * Time.deltaTime);
            _alarmTime = _alarm ? _alarmTime + Time.deltaTime : 0f;
            if (_caption != null && _closeUpAlpha >= 1f)
            {
                _captionTime += Time.deltaTime;
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            Color previous = GUI.color;
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);

            if (_alarm)
            {
                // Clignotement franc, comme un gyrophare : allumé une moitié du cycle, avec un léger fondu.
                float wave = Mathf.Clamp01(Mathf.Sin(_alarmTime * _alarmFrequency * Mathf.PI * 2f) * 1.6f);
                Fill(screen, new Color(_alarmColor.r, _alarmColor.g, _alarmColor.b, _alarmColor.a * wave));
            }

            if (_closeUp != null && _closeUpAlpha > 0f)
            {
                DrawCloseUp(screen);
            }

            if (_flash > 0f)
            {
                Fill(screen, new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flash));
            }

            if (_fade > 0f)
            {
                Fill(screen, new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, _fade));
            }

            if (!string.IsNullOrEmpty(_skipPrompt))
            {
                DrawSkipPrompt();
            }

            GUI.color = previous;
        }

        private void DrawCloseUp(Rect screen)
        {
            Fill(screen, new Color(0f, 0f, 0f, _closeUpDim * _closeUpAlpha));
            Rect source = _closeUp.textureRect;
            Texture2D texture = _closeUp.texture;
            // Grossissement entier : les pixels du dessin restent carrés et nets.
            int scale = Mathf.Max(1, Mathf.FloorToInt(Screen.height * _closeUpHeight / source.height));
            float w = source.width * scale;
            float h = source.height * scale;
            var rect = new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.5f), w, h);
            var uv = new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height);
            GUI.color = new Color(1f, 1f, 1f, _closeUpAlpha);
            GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
            if (!string.IsNullOrEmpty(_caption))
            {
                DrawCaption(rect);
            }
        }

        private void DrawCaption(Rect image)
        {
            float scale = Screen.height / 1080f;
            if (_captionStyle == null)
            {
                _captionStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Italic, alignment = TextAnchor.UpperCenter, wordWrap = true };
            }

            _captionStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(_captionFontSize * scale));
            int letters = _captionLettersPerSecond > 0f
                ? Mathf.Min(_caption.Length, Mathf.FloorToInt(_captionTime * _captionLettersPerSecond))
                : _caption.Length;
            // Le texte complet fixe la mise en page : les lettres apparaissent sans que la ligne ne se décale.
            string shown = _caption.Substring(0, letters) + "<color=#00000000>" + _caption.Substring(letters) + "</color>";
            _captionStyle.richText = true;
            var label = new Rect(0f, image.yMax + _captionGap * scale, Screen.width, _captionStyle.fontSize * 3f);
            float shadow = Mathf.Max(1f, Mathf.Round(2f * scale));
            Color ink = PixelUiSkin.Ink;
            GUI.color = new Color(ink.r, ink.g, ink.b, _closeUpAlpha);
            GUI.Label(new Rect(label.x + shadow, label.y + shadow, label.width, label.height), shown, _captionStyle);
            Color light = PixelUiSkin.TextLight;
            GUI.color = new Color(light.r, light.g, light.b, _closeUpAlpha);
            GUI.Label(label, shown, _captionStyle);
        }

        private void DrawSkipPrompt()
        {
            float scale = Screen.height / 1080f;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, wordWrap = false };
            }

            _style.fontSize = Mathf.Max(8, Mathf.RoundToInt(_skipFontSize * scale));
            string text = InputPromptResolver.Resolve(_skipPrompt);
            Vector2 size = _style.CalcSize(new GUIContent(text));
            float x = Screen.width - _skipMargin.x * scale - size.x;
            float y = Screen.height - _skipMargin.y * scale - size.y - 8f * scale;
            var label = new Rect(x, y, size.x, size.y);

            // Peu visible tant que le joueur ne maintient pas la touche.
            float alpha = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(_skipProgress * 4f));
            GUI.color = new Color(PixelUiSkin.Ink.r, PixelUiSkin.Ink.g, PixelUiSkin.Ink.b, alpha);
            GUI.Label(new Rect(label.x + 2f * scale, label.y + 2f * scale, label.width, label.height), text, _style);
            Color light = PixelUiSkin.TextLight;
            GUI.color = new Color(light.r, light.g, light.b, alpha);
            GUI.Label(label, text, _style);

            // Barre de progression sous le texte.
            if (_skipProgress > 0f)
            {
                float barH = Mathf.Max(2f, Mathf.Round(4f * scale));
                var bar = new Rect(x, y + size.y + 2f * scale, size.x, barH);
                Fill(bar, new Color(PixelUiSkin.Ink.r, PixelUiSkin.Ink.g, PixelUiSkin.Ink.b, 0.8f));
                Fill(new Rect(bar.x, bar.y, bar.width * _skipProgress, bar.height), PixelUiSkin.Highlight);
            }
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}

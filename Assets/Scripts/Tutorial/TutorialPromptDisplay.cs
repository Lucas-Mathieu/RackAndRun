using System.Collections.Generic;
using RackAndRun.UI;
using UnityEngine;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Bandeau d'instruction du tutoriel, en haut de la zone de jeu (jamais sur la zone de l'arme).
    /// Une seule instruction à la fois : <see cref="Show"/> la remplace, <see cref="Hide"/> l'efface en fondu.
    /// Le texte contient des jetons ({Jump}, {MoveRight}…) remplacés par les touches du joueur, chacune dans un
    /// petit encadré de touche, aux couleurs du kit d'interface pixel art. Les touches se mettent à jour en direct
    /// si le joueur les redéfinit ou passe du clavier à la manette.
    /// Dessiné en IMGUI, comme les autres messages en jeu (checkpoint, porte de sortie). Jamais de pause du jeu.
    /// </summary>
    public class TutorialPromptDisplay : MonoBehaviour
    {
        [Header("Mise en page (pour une hauteur d'écran de 1080)")]
        [Tooltip("Taille du texte.")]
        [SerializeField, Min(8)] private int _fontSize = 26;
        [Tooltip("Position verticale du bandeau, en part de la hauteur de la zone de jeu depuis le haut.")]
        [SerializeField, Range(0f, 1f)] private float _verticalPosition = 0.17f;
        [Tooltip("Taille d'un pixel d'art des cadres.")]
        [SerializeField, Range(1, 6)] private int _pixelScale = 3;
        [Tooltip("Marge intérieure du bandeau, autour du texte.")]
        [SerializeField] private Vector2 _panelPadding = new Vector2(26f, 14f);
        [Tooltip("Marge intérieure d'un encadré de touche, autour de son nom.")]
        [SerializeField] private Vector2 _keyPadding = new Vector2(12f, 4f);
        [Tooltip("Espace entre un encadré de touche et le texte voisin.")]
        [SerializeField, Min(0f)] private float _keySpacing = 8f;

        [Header("Apparition")]
        [Tooltip("Durée du fondu d'apparition et de disparition (s, temps réel).")]
        [SerializeField, Min(0f)] private float _fadeDuration = 0.2f;
        [Tooltip("Distance dont le bandeau descend en apparaissant.")]
        [SerializeField, Min(0f)] private float _slideDistance = 14f;

        /// <summary>Le dernier bandeau activé de la scène (un seul attendu).</summary>
        public static TutorialPromptDisplay Current { get; private set; }

        /// <summary>Texte affiché (ou en train de disparaître), jetons non remplacés. Vide s'il n'y a rien.</summary>
        public string CurrentTemplate => _template;

        public bool IsVisible => _visible;

        private readonly List<PromptSegment> _segments = new List<PromptSegment>(8);
        private string _template = "";
        private bool _visible;
        private float _alpha;
        private bool _dirty;
        private GUIStyle _style;
        private SplitScreenLayout _layout;
        private bool _layoutSearched;

        private void OnEnable()
        {
            Current = this;
            InputPromptResolver.Changed += MarkDirty;
        }

        private void OnDisable()
        {
            InputPromptResolver.Changed -= MarkDirty;
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Affiche une instruction (remplace la précédente). Jetons entre accolades : voir InputPromptResolver.</summary>
        public void Show(string template)
        {
            if (_visible && template == _template)
            {
                return;
            }

            // Changement de texte pendant l'affichage : on repart du fondu, pour que le nouveau texte se remarque.
            if (_visible && template != _template)
            {
                _alpha = 0f;
            }

            _template = template ?? "";
            _visible = !string.IsNullOrEmpty(_template);
            _dirty = true;
        }

        /// <summary>Efface l'instruction en fondu.</summary>
        public void Hide()
        {
            _visible = false;
        }

        /// <summary>Efface seulement si c'est encore ce texte qui est affiché (une zone quittée après une autre).</summary>
        public void Hide(string template)
        {
            if (template == _template)
            {
                Hide();
            }
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void Update()
        {
            float step = _fadeDuration > 0f ? Time.unscaledDeltaTime / _fadeDuration : 1f;
            _alpha = Mathf.MoveTowards(_alpha, _visible ? 1f : 0f, step);
        }

        private void OnGUI()
        {
            if (_alpha <= 0f || PauseMenu.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (_dirty)
            {
                _dirty = false;
                _segments.Clear();
                InputPromptResolver.Parse(_template, _segments);
            }

            float scale = Screen.height / 1080f;
            int px = Mathf.Max(1, Mathf.RoundToInt(_pixelScale * scale));
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = false,
                    clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                };
            }

            _style.fontSize = Mathf.Max(8, Mathf.RoundToInt(_fontSize * scale));

            // Largeur de chaque morceau : texte nu, ou nom de touche dans son encadré.
            float lineHeight = _style.fontSize * 1.3f;
            float keyHeight = lineHeight + 2f * _keyPadding.y * scale;
            float width = 0f;
            for (int i = 0; i < _segments.Count; i++)
            {
                width += SegmentWidth(_segments[i], i, scale);
            }

            float ease = 1f - (1f - _alpha) * (1f - _alpha);
            Rect view = GameZoneRect();
            float panelW = width + 2f * _panelPadding.x * scale;
            float panelH = Mathf.Max(lineHeight, keyHeight) + 2f * _panelPadding.y * scale;
            float centerY = (Screen.height - view.yMax) + view.height * _verticalPosition - (1f - ease) * _slideDistance * scale;
            var panel = new Rect(view.x + (view.width - panelW) * 0.5f, centerY - panelH * 0.5f, panelW, panelH);
            panel.x = Mathf.Round(panel.x);
            panel.y = Mathf.Round(panel.y);

            Color previous = GUI.color;
            Color panelFill = PixelUiSkin.PanelFill;
            panelFill.a = 0.94f;
            DrawFrame(panel, px, _alpha, PixelUiSkin.Ink, PixelUiSkin.Khaki, PixelUiSkin.Wood, panelFill);

            float x = panel.x + _panelPadding.x * scale;
            float midY = panel.y + panelH * 0.5f;
            for (int i = 0; i < _segments.Count; i++)
            {
                PromptSegment segment = _segments[i];
                float w = SegmentWidth(segment, i, scale);
                if (segment.IsKey)
                {
                    float gapBefore = i > 0 ? _keySpacing * scale : 0f;
                    float gapAfter = i < _segments.Count - 1 ? _keySpacing * scale : 0f;
                    var key = new Rect(Mathf.Round(x + gapBefore), Mathf.Round(midY - keyHeight * 0.5f), Mathf.Round(w - gapBefore - gapAfter), Mathf.Round(keyHeight));
                    DrawFrame(key, px, _alpha, PixelUiSkin.Ink, PixelUiSkin.HighlightLight, PixelUiSkin.HighlightDark, PixelUiSkin.Highlight);
                    // Le bord sombre du bas décale visuellement le centre : le nom remonte d'un pixel d'art.
                    var label = new Rect(key.x, key.y - px * 0.5f, key.width, key.height);
                    DrawLabel(label, segment.Text, PixelUiSkin.Ink, PixelUiSkin.HighlightLight, px);
                }
                else
                {
                    var label = new Rect(x, midY - lineHeight * 0.5f, w, lineHeight);
                    DrawLabel(label, segment.Text, PixelUiSkin.TextLight, PixelUiSkin.Ink, px);
                }

                x += w;
            }

            GUI.color = previous;
        }

        // Zone de jeu à l'écran, en pixels (origine en bas à gauche) : à gauche de la zone de l'arme.
        // La caméra du jeu rend dans une texture (SplitScreenLayout) : son pixelRect ne correspond pas à l'écran.
        private Rect GameZoneRect()
        {
            // Cherchée une seule fois : une scène sans écran partagé n'en aura pas plus tard.
            if (!_layoutSearched)
            {
                _layoutSearched = true;
                _layout = FindFirstObjectByType<SplitScreenLayout>();
            }

            if (_layout != null)
            {
                return _layout.GameZonePixelRect;
            }

            Camera cam = Camera.main;
            return cam != null && cam.targetTexture == null ? cam.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
        }

        private float SegmentWidth(PromptSegment segment, int index, float scale)
        {
            float text = _style.CalcSize(new GUIContent(segment.Text)).x;
            if (!segment.IsKey)
            {
                return text;
            }

            float gaps = (index > 0 ? _keySpacing : 0f) + (index < _segments.Count - 1 ? _keySpacing : 0f);
            return text + 2f * _keyPadding.x * scale + gaps * scale;
        }

        private void DrawLabel(Rect rect, string text, Color color, Color shadow, int px)
        {
            shadow.a *= _alpha;
            GUI.color = shadow;
            GUI.Label(new Rect(rect.x + px * 0.67f, rect.y + px * 0.67f, rect.width, rect.height), text, _style);
            color.a *= _alpha;
            GUI.color = color;
            GUI.Label(rect, text, _style);
        }

        // Même dessin que les cadres du kit d'interface (PixelUiSkin) : contour d'un pixel d'art aux coins coupés,
        // liseré clair en haut et à gauche, sombre en bas et à droite, puis le fond.
        internal static void DrawFrame(Rect r, int p, float alpha, Color outline, Color light, Color dark, Color fill)
        {
            Texture2D white = Texture2D.whiteTexture;
            void Fill(float x, float y, float w, float h, Color c)
            {
                c.a *= alpha;
                GUI.color = c;
                GUI.DrawTexture(new Rect(x, y, w, h), white);
            }

            float x0 = r.x, y0 = r.y, w0 = r.width, h0 = r.height;
            Fill(x0 + p, y0 + p, w0 - 2 * p, h0 - 2 * p, fill);
            Fill(x0 + p, y0 + p, w0 - 2 * p, p, light);
            Fill(x0 + p, y0 + 2 * p, p, h0 - 3 * p, light);
            Fill(x0 + p, y0 + h0 - 2 * p, w0 - 2 * p, p, dark);
            Fill(x0 + w0 - 2 * p, y0 + 2 * p, p, h0 - 4 * p, dark);
            Fill(x0 + p, y0, w0 - 2 * p, p, outline);
            Fill(x0 + p, y0 + h0 - p, w0 - 2 * p, p, outline);
            Fill(x0, y0 + p, p, h0 - 2 * p, outline);
            Fill(x0 + w0 - p, y0 + p, p, h0 - 2 * p, outline);
        }
    }
}

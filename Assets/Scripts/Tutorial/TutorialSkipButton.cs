using System;
using RackAndRun.Audio;
using RackAndRun.Level;
using RackAndRun.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Bouton « Passer le tutoriel », en haut à droite de la zone de jeu : il suit la séparation des deux zones,
    /// le cadre de l'arme ne le cache donc jamais. Passer demande deux confirmations, puis charge la scène suivante.
    /// Souris : clic. Manette : curseur virtuel + RT, ou le bouton Affichage ; dans les confirmations, A = oui, B = non.
    /// Dessiné en IMGUI, comme le bandeau des instructions. Le jeu n'est jamais mis en pause.
    /// </summary>
    public class TutorialSkipButton : MonoBehaviour
    {
        [Tooltip("Scène chargée en passant le tutoriel (nom dans les Build Settings).")]
        [SerializeField] private string _skipScene;

        [Header("Textes")]
        [SerializeField] private string _buttonLabel = "Passer le tutoriel";
        [SerializeField] private string _firstQuestion = "Passer le tutoriel ?";
        [SerializeField] private string _secondQuestion = "Vraiment ? Tu ne verras pas la prise en main de l'arme.";
        [SerializeField] private string _yesLabel = "Oui";
        [SerializeField] private string _noLabel = "Non";

        [Header("Mise en page (pour une hauteur d'écran de 1080)")]
        [SerializeField, Min(8)] private int _fontSize = 20;
        [Tooltip("Marge entre le bouton et les bords de la zone de jeu.")]
        [SerializeField] private Vector2 _margin = new Vector2(18f, 18f);
        [SerializeField] private Vector2 _buttonPadding = new Vector2(16f, 8f);
        [SerializeField, Range(1, 6)] private int _pixelScale = 3;

        // 0 : bouton seul ; 1 et 2 : première et seconde confirmation.
        private int _step;
        private bool _leaving;
        private SplitScreenLayout _layout;
        private GUIStyle _style;
        private Func<Vector2, bool> _blocker;

        // Rectangles de la dernière image, en coordonnées IMGUI (origine en haut à gauche).
        private Rect _buttonRect;
        private Rect _dialogRect;
        private Rect _yesRect;
        private Rect _noRect;

        private void Awake()
        {
            _layout = FindFirstObjectByType<SplitScreenLayout>();
            _blocker = Blocks;
        }

        private void OnEnable()
        {
            GameZoneOverlay.Add(_blocker);
        }

        private void OnDisable()
        {
            GameZoneOverlay.Remove(_blocker);
        }

        // Pas de tir sous le bouton, ni nulle part pendant une confirmation.
        private bool Blocks(Vector2 screenPos)
        {
            if (!Visible)
            {
                return false;
            }

            return _step > 0 || _buttonRect.Contains(ToGui(screenPos));
        }

        private bool Visible => !_leaving && !PauseMenu.IsPaused && !SceneLoader.IsLoading;

        private void Update()
        {
            if (!Visible)
            {
                return;
            }

            Gamepad gamepad = Gamepad.current;
            Mouse mouse = Mouse.current;
            bool click = (mouse != null && mouse.leftButton.wasPressedThisFrame)
                         || (gamepad != null && gamepad.rightTrigger.wasPressedThisFrame);
            Vector2 cursor = ToGui(GamepadCursor.Position);

            if (_step == 0)
            {
                if ((click && _buttonRect.Contains(cursor)) || (gamepad != null && gamepad.selectButton.wasPressedThisFrame))
                {
                    Advance();
                }

                return;
            }

            bool yes = (click && _yesRect.Contains(cursor)) || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
            bool no = (click && _noRect.Contains(cursor)) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame)
                      || (gamepad != null && gamepad.selectButton.wasPressedThisFrame);
            if (yes)
            {
                Advance();
            }
            else if (no)
            {
                _step = 0;
                GameSfx.PlayUi("ui_back");
            }
        }

        private void Advance()
        {
            if (_step < 2)
            {
                _step++;
                GameSfx.PlayUi(_step == 1 ? "ui_dialog_open" : "ui_confirm");
                return;
            }

            if (string.IsNullOrWhiteSpace(_skipScene) || !SceneLoader.Load(_skipScene))
            {
                Debug.LogWarning($"[Tutoriel] Scène « {_skipScene} » absente des Build Settings : impossible de passer le tutoriel.", this);
                _step = 0;
                return;
            }

            _leaving = true;
            GameSfx.PlayUi("ui_start_game");
        }

        private void OnGUI()
        {
            if (!Visible || Event.current.type != EventType.Repaint)
            {
                return;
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
                };
            }

            _style.fontSize = Mathf.Max(8, Mathf.RoundToInt(_fontSize * scale));
            Rect zone = GameZone();
            Vector2 cursor = ToGui(GamepadCursor.Position);
            Color previous = GUI.color;

            // Bouton, collé au coin haut droit de la zone de jeu.
            string label = _buttonLabel;
            if (InputPromptResolver.UsingGamepad)
            {
                label += $"  [{InputPromptResolver.KeyName("View")}]";
            }

            Vector2 size = ButtonSize(label, scale);
            _buttonRect = new Rect(Mathf.Round(zone.xMax - _margin.x * scale - size.x), Mathf.Round(_margin.y * scale), size.x, size.y);
            DrawButton(_buttonRect, label, _step == 0 && _buttonRect.Contains(cursor), px);

            if (_step > 0)
            {
                DrawDialog(zone, scale, px, cursor);
            }
            else
            {
                _dialogRect = _yesRect = _noRect = Rect.zero;
            }

            GUI.color = previous;
        }

        private void DrawDialog(Rect zone, float scale, int px, Vector2 cursor)
        {
            string question = _step == 1 ? _firstQuestion : _secondQuestion;
            string yes = InputPromptResolver.UsingGamepad ? $"{_yesLabel}  [{InputPromptResolver.KeyName("Confirm")}]" : _yesLabel;
            string no = InputPromptResolver.UsingGamepad ? $"{_noLabel}  [{InputPromptResolver.KeyName("Back")}]" : _noLabel;

            Vector2 yesSize = ButtonSize(yes, scale);
            Vector2 noSize = ButtonSize(no, scale);
            float gap = 24f * scale;
            float lineHeight = _style.fontSize * 1.4f;
            float width = Mathf.Max(_style.CalcSize(new GUIContent(question)).x, yesSize.x + noSize.x + gap) + 2f * 32f * scale;
            float height = lineHeight + yesSize.y + 3f * 22f * scale;
            _dialogRect = new Rect(Mathf.Round(zone.center.x - width * 0.5f), Mathf.Round(zone.height * 0.38f - height * 0.5f), Mathf.Round(width), Mathf.Round(height));

            Color fill = PixelUiSkin.PanelFill;
            fill.a = 0.96f;
            TutorialPromptDisplay.DrawFrame(_dialogRect, px, 1f, PixelUiSkin.Ink, PixelUiSkin.Khaki, PixelUiSkin.Wood, fill);

            var questionRect = new Rect(_dialogRect.x, _dialogRect.y + 22f * scale, _dialogRect.width, lineHeight);
            DrawLabel(questionRect, question, PixelUiSkin.TextLight, px);

            float rowY = questionRect.yMax + 22f * scale;
            float rowX = _dialogRect.center.x - (yesSize.x + noSize.x + gap) * 0.5f;
            _yesRect = new Rect(Mathf.Round(rowX), Mathf.Round(rowY), yesSize.x, yesSize.y);
            _noRect = new Rect(Mathf.Round(rowX + yesSize.x + gap), Mathf.Round(rowY), noSize.x, noSize.y);
            DrawButton(_yesRect, yes, _yesRect.Contains(cursor), px);
            DrawButton(_noRect, no, _noRect.Contains(cursor), px);
        }

        private Vector2 ButtonSize(string label, float scale)
        {
            Vector2 text = _style.CalcSize(new GUIContent(label));
            return new Vector2(Mathf.Round(text.x + 2f * _buttonPadding.x * scale), Mathf.Round(_style.fontSize * 1.3f + 2f * _buttonPadding.y * scale));
        }

        private void DrawButton(Rect rect, string label, bool hot, int px)
        {
            if (hot)
            {
                TutorialPromptDisplay.DrawFrame(rect, px, 1f, PixelUiSkin.Ink, PixelUiSkin.HighlightLight, PixelUiSkin.HighlightDark, PixelUiSkin.Highlight);
                DrawLabel(rect, label, PixelUiSkin.Ink, px);
            }
            else
            {
                TutorialPromptDisplay.DrawFrame(rect, px, 1f, PixelUiSkin.Ink, PixelUiSkin.KhakiLight, PixelUiSkin.KhakiDark, PixelUiSkin.Khaki);
                DrawLabel(rect, label, PixelUiSkin.TextLight, px);
            }
        }

        private void DrawLabel(Rect rect, string text, Color color, int px)
        {
            GUI.color = color == PixelUiSkin.Ink ? PixelUiSkin.HighlightLight : PixelUiSkin.Ink;
            GUI.Label(new Rect(rect.x + px * 0.67f, rect.y + px * 0.67f, rect.width, rect.height), text, _style);
            GUI.color = color;
            GUI.Label(rect, text, _style);
        }

        // Zone de jeu en coordonnées IMGUI : à gauche de la zone de l'arme, quelle que soit son entrée à l'écran.
        private Rect GameZone()
        {
            if (_layout != null)
            {
                Rect game = _layout.GameZonePixelRect;
                return new Rect(game.x, Screen.height - game.yMax, game.width, game.height);
            }

            return new Rect(0f, 0f, Screen.width, Screen.height);
        }

        private static Vector2 ToGui(Vector2 screenPos)
        {
            return new Vector2(screenPos.x, Screen.height - screenPos.y);
        }
    }
}

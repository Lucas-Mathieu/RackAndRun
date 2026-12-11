using RackAndRun.UI;
using RackAndRun.Weapon;
using UnityEngine;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Zone de l'arme vide (tutoriel, avant le ramassage de l'arme) : un panneau aux couleurs du kit d'interface
    /// recouvre la zone et explique qu'il n'y a pas encore d'arme. Il disparaît dès qu'une arme est en main.
    /// Dessiné en IMGUI, par-dessus le HUD de la zone de l'arme.
    /// </summary>
    public class EmptyWeaponZonePanel : MonoBehaviour
    {
        [Tooltip("Zone de l'arme surveillée. Vide = cherchée dans la scène.")]
        [SerializeField] private WeaponZoneController _weaponZone;
        [Tooltip("Découpage de l'écran. Vide = cherché dans la scène.")]
        [SerializeField] private SplitScreenLayout _layout;

        [Header("Textes")]
        [SerializeField] private string _title = "AUCUNE ARME";
        [SerializeField, TextArea(2, 4)] private string _message = "Tu as perdu ton arme pendant le saut.\nRetrouve-la plus loin dans la jungle.";

        [Header("Mise en page (pour une hauteur d'écran de 1080)")]
        [SerializeField, Min(8)] private int _titleFontSize = 30;
        [SerializeField, Min(8)] private int _messageFontSize = 20;
        [Tooltip("Taille d'un pixel d'art du cadre.")]
        [SerializeField, Range(1, 6)] private int _pixelScale = 3;
        [Tooltip("Marge entre le bord de la zone de l'arme et le cadre.")]
        [SerializeField, Min(0f)] private float _margin = 18f;

        private GUIStyle _titleStyle;
        private GUIStyle _messageStyle;

        private void Awake()
        {
            if (_weaponZone == null)
            {
                _weaponZone = FindFirstObjectByType<WeaponZoneController>();
            }

            if (_layout == null)
            {
                _layout = FindFirstObjectByType<SplitScreenLayout>();
            }
        }

        private void OnGUI()
        {
            if (_weaponZone == null || _layout == null || !_weaponZone.IsUnarmed || PauseMenu.IsPaused)
            {
                return;
            }

            float scale = Screen.height / 1080f;
            int px = Mathf.Max(1, Mathf.RoundToInt(_pixelScale * scale));
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                _messageStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true };
            }

            _titleStyle.fontSize = Mathf.RoundToInt(_titleFontSize * scale);
            _messageStyle.fontSize = Mathf.RoundToInt(_messageFontSize * scale);

            // Zone de l'arme, en coordonnées GUI (origine en haut à gauche) : toute la hauteur, à droite du partage.
            Rect zone = _layout.WeaponZonePixelRect;
            Rect gui = new Rect(zone.x, Screen.height - zone.yMax, zone.width, zone.height);
            Color previous = GUI.color;

            // Fond uni qui masque la scène de l'arme et son HUD.
            GUI.color = PixelUiSkin.Ink;
            GUI.DrawTexture(gui, Texture2D.whiteTexture);

            float margin = _margin * scale;
            Rect frame = new Rect(gui.x + margin, gui.y + margin, gui.width - 2f * margin, gui.height - 2f * margin);
            TutorialPromptDisplay.DrawFrame(frame, px, 1f, PixelUiSkin.Ink, PixelUiSkin.Khaki, PixelUiSkin.Wood, PixelUiSkin.PanelFill);

            float inner = 18f * scale;
            float titleHeight = _titleStyle.fontSize * 1.6f;
            float top = frame.center.y - titleHeight;
            Rect titleRect = new Rect(frame.x + inner, top, frame.width - 2f * inner, titleHeight);
            Rect messageRect = new Rect(frame.x + inner, top + titleHeight + 8f * scale, frame.width - 2f * inner, frame.height * 0.4f);

            DrawText(titleRect, _title, _titleStyle, PixelUiSkin.Highlight, px);
            DrawText(messageRect, _message, _messageStyle, PixelUiSkin.TextLight, px);
            GUI.color = previous;
        }

        private static void DrawText(Rect rect, string text, GUIStyle style, Color color, int px)
        {
            GUI.color = PixelUiSkin.Ink;
            GUI.Label(new Rect(rect.x + px * 0.67f, rect.y + px * 0.67f, rect.width, rect.height), text, style);
            GUI.color = color;
            GUI.Label(rect, text, style);
        }
    }
}

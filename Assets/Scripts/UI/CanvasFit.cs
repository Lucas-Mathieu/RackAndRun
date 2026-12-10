using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Réglage commun des canvas de menu, pour tous les formats d'écran (16:9, 16:10, 4:3, ultra-wide…).
    /// </summary>
    public static class CanvasFit
    {
        /// <summary>
        /// Mode « Expand » : le canvas garde au moins 1920×1080 dans les deux sens, donc un panneau prévu pour le 16:9
        /// tient entier sur tout format. Pixel Perfect, pour des textes nets à toute résolution.
        /// </summary>
        public static void Apply(Component anyChild)
        {
            if (anyChild == null)
            {
                return;
            }

            Canvas canvas = anyChild.GetComponentInParent<Canvas>(true);
            if (canvas == null)
            {
                return;
            }

            canvas = canvas.rootCanvas;
            canvas.pixelPerfect = true;
            if (canvas.TryGetComponent(out CanvasScaler scaler)
                && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
        }
    }
}

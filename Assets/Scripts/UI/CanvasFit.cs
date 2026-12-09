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
        /// Mode « Expand » : le canvas garde toujours au moins la taille de référence (1920×1080) dans les deux sens,
        /// donc un panneau prévu pour le 16:9 tient entier sur n'importe quel format ; l'espace en plus est simplement
        /// réparti autour. Pixel Perfect : les textes et les bords sont calés sur les pixels de l'écran, donc nets à
        /// toute résolution.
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

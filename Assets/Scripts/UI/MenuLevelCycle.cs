using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Fond du menu principal : montre tour à tour les décors des niveaux (jungle, eau, souterrain…), chacun dans son
    /// propre <see cref="MenuParallax"/>, avec un fondu enchaîné. Ajoute par-dessus un voile sombre en vignette généré en
    /// code, pour que les boutons restent lisibles.
    /// </summary>
    public class MenuLevelCycle : MonoBehaviour
    {
        [Tooltip("Décors des niveaux, dans l'ordre d'affichage. Chacun porte un CanvasGroup.")]
        [SerializeField] private CanvasGroup[] _levels;
        [Tooltip("Durée d'affichage d'un décor, fondu compris (s).")]
        [SerializeField, Min(0.1f)] private float _holdDuration = 8f;
        [Tooltip("Durée du fondu enchaîné (s).")]
        [SerializeField, Min(0f)] private float _fadeDuration = 1.5f;
        [Tooltip("Opacité des bords de la vignette (0 = pas de vignette).")]
        [SerializeField, Range(0f, 1f)] private float _vignetteStrength = 0.7f;

        private void Awake()
        {
            if (_vignetteStrength > 0f)
            {
                CreateVignette();
            }
        }

        private void Update()
        {
            int count = _levels != null ? _levels.Length : 0;
            if (count == 0)
            {
                return;
            }

            // Temps réel : le fond vit même si le jeu a été quitté en pause (timeScale à 0).
            float t = Time.unscaledTime;
            int current = Mathf.FloorToInt(t / _holdDuration) % count;
            float intoHold = t % _holdDuration;
            float fadeStart = _holdDuration - _fadeDuration;
            float blend = intoHold > fadeStart && _fadeDuration > 0f ? (intoHold - fadeStart) / _fadeDuration : 0f;
            int next = (current + 1) % count;

            for (int i = 0; i < count; i++)
            {
                CanvasGroup level = _levels[i];
                if (level == null)
                {
                    continue;
                }

                // Le décor suivant est opaque dessous, le courant s'efface dessus : pas de trou au milieu du fondu.
                float alpha = i == current ? 1f - blend : i == next ? 1f : 0f;
                level.alpha = alpha;
                bool visible = alpha > 0f || i == next;
                if (level.gameObject.activeSelf != visible)
                {
                    level.gameObject.SetActive(visible);
                }

                if (i == current)
                {
                    level.transform.SetAsLastSibling();
                }
            }

            // La vignette reste au-dessus de tous les décors.
            Transform vignette = transform.Find(VignetteName);
            if (vignette != null)
            {
                vignette.SetAsLastSibling();
            }
        }

        private const string VignetteName = "Vignette";

        private void CreateVignette()
        {
            const int w = 64, h = 36;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f;
                    float dy = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f);
                    float a = Mathf.SmoothStep(0.25f, 1f, d) * _vignetteStrength;
                    px[y * w + x] = new Color32(10, 12, 8, (byte)(a * 255f));
                }
            }

            // Dégradé doux : ici le filtrage bilinéaire est voulu (ce n'est pas du pixel art).
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);

            var go = new GameObject(VignetteName, typeof(RectTransform), typeof(RawImage));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            var image = go.GetComponent<RawImage>();
            image.texture = tex;
            image.raycastTarget = false;
        }

        private void OnDestroy()
        {
            Transform vignette = transform.Find(VignetteName);
            if (vignette != null && vignette.TryGetComponent(out RawImage image))
            {
                Destroy(image.texture);
            }
        }
    }
}

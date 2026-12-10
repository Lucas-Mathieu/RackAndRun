using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Bulles qui montent en ondulant, pour le décor sous-marin du menu. Les bulles sont créées au démarrage (Images
    /// enfants) et recyclées quand elles sortent par le haut.
    /// </summary>
    public class MenuBubbles : MonoBehaviour
    {
        [SerializeField] private Sprite _bubble;
        [SerializeField, Min(1)] private int _count = 24;
        [Tooltip("Taille d'une bulle à l'écran (pixels, référence 1920×1080), tirée entre min et max.")]
        [SerializeField] private Vector2 _sizeRange = new Vector2(16f, 40f);
        [Tooltip("Vitesse de montée (pixels/s), tirée entre min et max.")]
        [SerializeField] private Vector2 _speedRange = new Vector2(60f, 160f);
        [SerializeField, Min(0f)] private float _wobbleAmplitude = 12f;

        private RectTransform[] _bubbles;
        private float[] _speeds;
        private float[] _baseX;
        private float[] _phases;

        private void Start()
        {
            if (_bubble == null)
            {
                return;
            }

            _bubbles = new RectTransform[_count];
            _speeds = new float[_count];
            _baseX = new float[_count];
            _phases = new float[_count];
            Rect area = ((RectTransform)transform).rect;
            for (int i = 0; i < _count; i++)
            {
                var go = new GameObject("Bubble", typeof(RectTransform), typeof(Image));
                go.layer = gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
                var image = go.GetComponent<Image>();
                image.sprite = _bubble;
                image.raycastTarget = false;
                _bubbles[i] = rt;
                Respawn(i, area, Random.Range(0f, area.height));
            }
        }

        private void Update()
        {
            if (_bubbles == null)
            {
                return;
            }

            Rect area = ((RectTransform)transform).rect;
            float t = Time.unscaledTime;
            for (int i = 0; i < _bubbles.Length; i++)
            {
                RectTransform rt = _bubbles[i];
                float y = rt.anchoredPosition.y + _speeds[i] * Time.unscaledDeltaTime;
                if (y > area.height + rt.sizeDelta.y)
                {
                    Respawn(i, area, -rt.sizeDelta.y);
                    continue;
                }

                // Ondulation par pas entiers de 4 px : garde l'aspect pixel art.
                float x = _baseX[i] + Mathf.Round(Mathf.Sin(t * 2f + _phases[i]) * _wobbleAmplitude / 4f) * 4f;
                rt.anchoredPosition = new Vector2(x, y);
            }
        }

        private void Respawn(int i, Rect area, float y)
        {
            float size = Mathf.Round(Random.Range(_sizeRange.x, _sizeRange.y) / 8f) * 8f;
            _bubbles[i].sizeDelta = new Vector2(size, size);
            _speeds[i] = Random.Range(_speedRange.x, _speedRange.y);
            _baseX[i] = Random.Range(0f, area.width);
            _phases[i] = Random.Range(0f, Mathf.PI * 2f);
            _bubbles[i].anchoredPosition = new Vector2(_baseX[i], y);
        }
    }
}

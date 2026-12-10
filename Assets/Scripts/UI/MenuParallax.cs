using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Fond de menu en couches qui bougent légèrement avec la souris (profondeur) et dérivent lentement.
    /// Les couches sont recalées sur la taille réelle du canvas (tous formats d'écran) avec une marge supérieure au
    /// déplacement maximal : leurs bords ne se voient jamais, même en 16:10, 4:3 ou ultra-wide.
    /// </summary>
    /// <remarks>
    /// Deux sortes de couches, reconnues à leurs ancres : plein écran (étirées en hauteur) et bandeaux (collés en bas ou
    /// en haut, hauteur fixe). Une couche plein écran est agrandie de la marge de chaque côté et sa tuile étirée à sa
    /// hauteur ; un bandeau ne bouge verticalement que vers l'extérieur de l'écran, pour ne jamais décoller de son bord.
    /// </remarks>
    public class MenuParallax : MonoBehaviour
    {
        [Tooltip("Couches du fond, de la plus lointaine à la plus proche.")]
        [SerializeField] private RectTransform[] _layers;
        [Tooltip("Déplacement maximal de la couche la plus proche selon la souris (pixels, référence 1920×1080).")]
        [SerializeField, Min(0f)] private float _mouseAmplitude = 40f;
        [Tooltip("Amplitude de la lente dérive horizontale de la couche la plus proche (pixels).")]
        [SerializeField, Min(0f)] private float _driftAmplitude = 18f;
        [SerializeField, Min(0.01f)] private float _driftPeriod = 14f;
        [Tooltip("Défilement horizontal continu de la couche la plus proche (pixels/s, 0 = immobile). Les couches en mode Tiled bouclent sans couture.")]
        [SerializeField] private float _scrollSpeed;
        [Tooltip("Lissage du suivi de la souris (s).")]
        [SerializeField, Min(0.01f)] private float _smoothTime = 0.35f;

        // Le décalage souris est borné à 1,5 fois l'amplitude (diagonale comprise).
        private const float MaxMouseFactor = 1.5f;
        private const float SafetyMargin = 8f;

        private enum LayerKind
        {
            Full,
            Bottom,
            Top
        }

        private Vector2[] _basePositions;
        private float[] _tileWidths;
        private LayerKind[] _kinds;
        private Vector2 _offset;
        private Vector2 _velocity;
        private Vector2 _fittedSize = new Vector2(-1f, -1f);

        private float Margin => _mouseAmplitude * MaxMouseFactor + _driftAmplitude + SafetyMargin;

        private void Awake()
        {
            _basePositions = new Vector2[_layers.Length];
            _kinds = new LayerKind[_layers.Length];
            _tileWidths = new float[_layers.Length];
            for (int i = 0; i < _layers.Length; i++)
            {
                RectTransform layer = _layers[i];
                if (layer == null)
                {
                    continue;
                }

                _basePositions[i] = layer.anchoredPosition;
                bool stretched = layer.anchorMin.y < 0.01f && layer.anchorMax.y > 0.99f;
                _kinds[i] = stretched ? LayerKind.Full : layer.anchorMin.y > 0.5f ? LayerKind.Top : LayerKind.Bottom;
            }
        }

        private void Update()
        {
            FitToCanvas();

            Vector2 target = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();
                target = new Vector2(mouse.x / Screen.width - 0.5f, mouse.y / Screen.height - 0.5f) * -2f;
                target = Vector2.ClampMagnitude(target, MaxMouseFactor);
            }

            _offset = Vector2.SmoothDamp(_offset, target, ref _velocity, _smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            float drift = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / _driftPeriod) * _driftAmplitude;

            for (int i = 0; i < _layers.Length; i++)
            {
                if (_layers[i] == null)
                {
                    continue;
                }

                // Profondeur de 0 (fond) à 1 (premier plan).
                float depth = _layers.Length > 1 ? (float)i / (_layers.Length - 1) : 1f;
                Vector2 shift = _offset * (_mouseAmplitude * depth) + new Vector2(drift * depth, 0f);
                float tile = _tileWidths[i];
                if (tile > 0f)
                {
                    // La couche dépasse d'une demi-tuile de chaque côté : décalage dans [-tuile/2, tuile/2], bouclé.
                    shift.x += tile * 0.5f - Mathf.Repeat(Time.unscaledTime * _scrollSpeed * depth, tile);
                }

                // Un bandeau ne s'éloigne jamais de son bord d'écran.
                if (_kinds[i] == LayerKind.Bottom)
                {
                    shift.y = Mathf.Min(shift.y, 0f);
                }
                else if (_kinds[i] == LayerKind.Top)
                {
                    shift.y = Mathf.Max(shift.y, 0f);
                }

                _layers[i].anchoredPosition = _basePositions[i] + shift;
            }
        }

        /// <summary>Recale les couches quand la taille du canvas change (résolution, format, fenêtre redimensionnée).</summary>
        private void FitToCanvas()
        {
            var parent = transform as RectTransform;
            if (parent == null)
            {
                return;
            }

            Vector2 size = parent.rect.size;
            if (size.x <= 0f || size.y <= 0f || (size - _fittedSize).sqrMagnitude < 0.01f)
            {
                return;
            }

            _fittedSize = size;
            float margin = Margin;
            for (int i = 0; i < _layers.Length; i++)
            {
                RectTransform layer = _layers[i];
                if (layer == null)
                {
                    continue;
                }

                if (_kinds[i] == LayerKind.Full)
                {
                    // Plus grande que l'écran de la marge de chaque côté, une seule tuile de haut.
                    layer.sizeDelta = new Vector2(2f * margin, 2f * margin);
                    FitTileHeight(layer, size.y + 2f * margin);
                }
                else
                {
                    layer.sizeDelta = new Vector2(2f * margin, layer.sizeDelta.y);
                }

                _tileWidths[i] = _scrollSpeed != 0f ? TileWidth(layer) : 0f;
                layer.sizeDelta += new Vector2(_tileWidths[i], 0f);
            }
        }

        /// <summary>Largeur d'une tuile d'une couche en mode Tiled (unités du canvas), 0 sinon.</summary>
        private static float TileWidth(RectTransform layer)
        {
            if (!layer.TryGetComponent(out Image image) || image.sprite == null || image.type != Image.Type.Tiled)
            {
                return 0f;
            }

            return image.sprite.rect.width / (image.pixelsPerUnit * image.pixelsPerUnitMultiplier);
        }

        /// <summary>Étire la tuile de l'image (mode Tiled) pour qu'elle fasse exactement la hauteur donnée.</summary>
        private static void FitTileHeight(RectTransform layer, float height)
        {
            if (!layer.TryGetComponent(out Image image) || image.sprite == null || image.type != Image.Type.Tiled)
            {
                return;
            }

            Canvas canvas = image.canvas;
            float referencePpu = canvas != null ? canvas.referencePixelsPerUnit : 100f;
            Sprite sprite = image.sprite;
            image.pixelsPerUnitMultiplier = sprite.rect.height * referencePpu / (sprite.pixelsPerUnit * height);
        }
    }
}

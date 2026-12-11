using RackAndRun.Combat;
using RackAndRun.Level;
using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>
    /// Vie du joueur en cœurs pixel art. À poser sur le joueur ; la mort elle-même est gérée par PlayerHealth.
    /// </summary>
    // Dessiné en IMGUI, sans mise en page : à remplacer par un vrai HUD (uGUI ou UI Toolkit).
    [RequireComponent(typeof(Health))]
    public class PlayerHealthUI : MonoBehaviour
    {
        [Tooltip("Coin haut-gauche de la rangée de cœurs, en pixels d'écran.")]
        [SerializeField] private Vector2 _position = new Vector2(24f, 24f);
        [Tooltip("Taille d'un pixel d'art des cœurs à l'écran, pour une hauteur de 1080 (adaptée à la résolution).")]
        [SerializeField, Range(1, 8)] private int _pixelScale = 4;
        [Tooltip("Durée du clignotement d'un cœur perdu (s).")]
        [SerializeField, Min(0f)] private float _heartBlinkDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float _heartBlinkInterval = 0.05f;

        private Health _health;
        private HeartFill[] _hearts;
        private HeartFill[] _previousHearts;
        private int _previousCount;
        private float _blinkEnd = float.NegativeInfinity;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _health.Damaged += OnDamaged;
        }

        private void OnDestroy()
        {
            _health.Damaged -= OnDamaged;
        }

        // Garde les cœurs d'avant le coup : les cœurs perdus clignotent entre l'ancien et le nouvel état.
        private void OnDamaged(float amount)
        {
            _previousCount = PixelHud.ComputeHearts(
                Mathf.Min(_health.Max, _health.Current + amount), _health.Max, ref _previousHearts);
            _blinkEnd = Time.time + _heartBlinkDuration;
        }

        private void OnGUI()
        {
            // L'IMGUI passe par-dessus les canvas : sans ça, les cœurs se dessineraient sur le menu pause ou le chargement.
            if (PauseMenu.IsPaused || SceneLoader.IsLoading)
            {
                return;
            }

            DrawHearts(PixelHud.ScaleFor(_pixelScale));
        }

        private void DrawHearts(int scale)
        {
            int count = PixelHud.ComputeHearts(_health.Current, _health.Max, ref _hearts);
            bool showPrevious = Time.time < _blinkEnd
                && Mathf.FloorToInt(Time.time / _heartBlinkInterval) % 2 == 0;

            float step = (PixelHud.HeartWidth + 1) * scale;
            for (int i = 0; i < count; i++)
            {
                HeartFill fill = showPrevious && i < _previousCount ? _previousHearts[i] : _hearts[i];
                var rect = new Rect(Mathf.Round(_position.x + i * step), Mathf.Round(_position.y),
                    PixelHud.HeartWidth * scale, PixelHud.HeartHeight * scale);
                GUI.DrawTexture(rect, PixelHud.GetHeart(fill));
            }
        }
    }
}

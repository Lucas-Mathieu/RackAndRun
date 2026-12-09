using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.UI
{
    /// <summary>
    /// Remplace le curseur de la souris par un viseur holographique discret (anneau fin, point central
    /// et quatre petits repères) pour voir précisément où l'on tire.
    ///
    /// Le viseur est un curseur matériel (Cursor.SetCursor) : il est dessiné par le système,
    /// donc sans aucun retard par rapport à la souris, ce qui est important pour la visée.
    /// La texture est générée par code : pas d'asset à importer, et tout se règle dans l'Inspector.
    ///
    /// Plus tard, quand la zone de l'arme existera (pilier n°5), il suffira de désactiver ce composant
    /// (ou d'appeler <see cref="SetVisible"/>) quand la souris la survole pour retrouver un curseur normal.
    /// </summary>
    public class CrosshairCursor : MonoBehaviour
    {
        [Tooltip("Couleur du viseur. Un alpha un peu sous 1 donne l'aspect projeté d'un viseur holographique.")]
        [SerializeField] private Color _color = new Color(1f, 0.23f, 0.19f, 0.85f);
        [Tooltip("Couleur du contour, pour rester lisible sur un fond rouge ou clair. Alpha 0 = pas de contour.")]
        [SerializeField] private Color _outlineColor = new Color(0f, 0f, 0f, 0.45f);
        [Tooltip("Taille totale du viseur en pixels (impair conseillé pour un centre net).")]
        [SerializeField, Range(9, 64)] private int _size = 21;
        [Tooltip("Épaisseur de l'anneau en pixels.")]
        [SerializeField, Range(1, 4)] private int _ringThickness = 1;
        [Tooltip("Demi-taille du point central en pixels (0 = un seul pixel).")]
        [SerializeField, Range(0, 3)] private int _dotRadius = 0;
        [Tooltip("Longueur des repères vers l'intérieur de l'anneau en pixels (0 = pas de repères).")]
        [SerializeField, Range(0, 8)] private int _tickLength = 2;

        [Tooltip("Découpage de l'écran. Renseigné, le viseur ne s'affiche que dans la zone de jeu : " +
                 "sur la zone de l'arme, la souris retrouve le curseur normal pour manipuler.")]
        [SerializeField] private SplitScreenLayout _layout;

        private Texture2D _texture;
        private bool _visible;

        private void OnEnable()
        {
            SetVisible(true);
        }

        private void Update()
        {
            if (_layout == null || Mouse.current == null)
            {
                return;
            }

            bool inGameZone = _layout.GetZone(Mouse.current.position.ReadValue()) == ScreenZone.Game;
            if (inGameZone != _visible)
            {
                SetVisible(inGameZone);
            }
        }

        private void OnDisable()
        {
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                Destroy(_texture);
            }
        }

        private void OnValidate()
        {
            // Permet de régler le viseur en Play mode et de voir le résultat aussitôt.
            if (Application.isPlaying && isActiveAndEnabled)
            {
                RebuildTexture();
                SetVisible(true);
            }
        }

        /// <summary>Affiche le viseur, ou rétablit le curseur système.</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (!visible)
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                return;
            }

            if (_texture == null)
            {
                RebuildTexture();
            }

            // Le point chaud (pixel qui « vise ») est le point central.
            Vector2 hotspot = new Vector2(_texture.width / 2, _texture.height / 2);
            Cursor.SetCursor(_texture, hotspot, CursorMode.Auto);
        }

        /// <summary>Dessine le viseur avec un contour d'un pixel dans une texture transparente.</summary>
        private void RebuildTexture()
        {
            if (_texture != null)
            {
                Destroy(_texture);
            }

            int size = _size;
            _texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "CrosshairCursor"
            };

            var pixels = new Color32[size * size];
            int center = size / 2;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color32 pixel = new Color32(0, 0, 0, 0);
                    if (IsOnReticle(x, y, center, size))
                    {
                        pixel = _color;
                    }
                    else if (_outlineColor.a > 0f && IsNextToReticle(x, y, center, size))
                    {
                        pixel = _outlineColor;
                    }

                    pixels[y * size + x] = pixel;
                }
            }

            _texture.SetPixels32(pixels);
            _texture.Apply();
        }

        /// <summary>Vrai si le pixel appartient à l'anneau, au point central ou à un repère.</summary>
        private bool IsOnReticle(int x, int y, int center, int size)
        {
            const int margin = 1; // Laisse la place au contour sur les bords.
            if (x < margin || y < margin || x >= size - margin || y >= size - margin)
            {
                return false;
            }

            int dx = x - center;
            int dy = y - center;
            float radius = center - margin - _ringThickness * 0.5f;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);

            bool ring = Mathf.Abs(distance - radius) <= _ringThickness * 0.5f;
            bool dot = Mathf.Abs(dx) <= _dotRadius && Mathf.Abs(dy) <= _dotRadius;
            int axisDistance = Mathf.Abs(dx) + Mathf.Abs(dy);
            bool onAxis = dx == 0 || dy == 0;
            bool tick = _tickLength > 0 && onAxis && axisDistance <= radius && axisDistance > radius - _tickLength;
            return ring || dot || tick;
        }

        /// <summary>Vrai si un voisin direct du pixel appartient au viseur (sert au contour).</summary>
        private bool IsNextToReticle(int x, int y, int center, int size)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx != 0 || dy != 0) && IsOnReticle(x + dx, y + dy, center, size))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}

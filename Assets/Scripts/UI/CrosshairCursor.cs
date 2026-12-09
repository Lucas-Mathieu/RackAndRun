using UnityEngine;
using UnityEngine.InputSystem;

namespace RackAndRun.UI
{
    /// <summary>
    /// Remplace le curseur de la souris par un viseur en « + » pour voir précisément où l'on tire.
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
        [Tooltip("Couleur du viseur.")]
        [SerializeField] private Color _color = new Color(1f, 0.1f, 0.1f, 1f);
        [Tooltip("Couleur du contour, pour rester lisible sur un fond rouge ou clair. Alpha 0 = pas de contour.")]
        [SerializeField] private Color _outlineColor = new Color(0f, 0f, 0f, 0.8f);
        [Tooltip("Taille totale du viseur en pixels (impair conseillé pour un centre net).")]
        [SerializeField, Range(9, 64)] private int _size = 25;
        [Tooltip("Épaisseur des branches en pixels.")]
        [SerializeField, Range(1, 8)] private int _thickness = 3;
        [Tooltip("Espace vide au centre en pixels (0 = « + » plein).")]
        [SerializeField, Range(0, 16)] private int _centerGap = 3;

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

            // Le point chaud (pixel qui « vise ») est le centre du « + ».
            Vector2 hotspot = new Vector2(_texture.width / 2, _texture.height / 2);
            Cursor.SetCursor(_texture, hotspot, CursorMode.Auto);
        }

        /// <summary>Dessine le « + » avec un contour d'un pixel dans une texture transparente.</summary>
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
            int half = _thickness / 2;
            // Une branche « paire » est décalée d'un pixel : on garde le centre exact.
            int bandMin = center - half;
            int bandMax = bandMin + _thickness - 1;
            const int margin = 1; // Laisse la place au contour sur les bords.

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = IsOnCross(x, y, center, bandMin, bandMax, margin, size);
                    Color32 pixel = new Color32(0, 0, 0, 0);

                    if (inside)
                    {
                        pixel = _color;
                    }
                    else if (_outlineColor.a > 0f && IsNextToCross(x, y, center, bandMin, bandMax, margin, size))
                    {
                        pixel = _outlineColor;
                    }

                    pixels[y * size + x] = pixel;
                }
            }

            _texture.SetPixels32(pixels);
            _texture.Apply();
        }

        /// <summary>Vrai si le pixel appartient à une branche du « + » (hors trou central).</summary>
        private bool IsOnCross(int x, int y, int center, int bandMin, int bandMax, int margin, int size)
        {
            if (x < margin || y < margin || x >= size - margin || y >= size - margin)
            {
                return false;
            }

            bool inGap = Mathf.Abs(x - center) <= _centerGap && Mathf.Abs(y - center) <= _centerGap && _centerGap > 0;
            if (inGap)
            {
                return false;
            }

            bool vertical = x >= bandMin && x <= bandMax;
            bool horizontal = y >= bandMin && y <= bandMax;
            return vertical || horizontal;
        }

        /// <summary>Vrai si un voisin direct du pixel appartient au « + » (sert au contour).</summary>
        private bool IsNextToCross(int x, int y, int center, int bandMin, int bandMax, int margin, int size)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx != 0 || dy != 0) && IsOnCross(x + dx, y + dy, center, bandMin, bandMax, margin, size))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Couche de parallaxe de la phase B : une image qui boucle à l'horizontale (les nuages), répétée en plusieurs
    /// rangées qui défilent vers le haut pendant la chute. La vitesse vient de la chute du joueur (<see cref="SkyScene"/>)
    /// multipliée par la parallaxe, plus un vent horizontal. Les copies sont créées à l'exécution.
    /// </summary>
    public class ScrollingLayer : MonoBehaviour
    {
        [SerializeField] private Sprite _sprite;
        [SerializeField] private Material _material;
        [SerializeField] private int _sortingOrder;
        [Tooltip("Nombre de rangées, et écart vertical entre deux rangées (m).")]
        [SerializeField, Min(1)] private int _rows = 3;
        [SerializeField, Min(0.5f)] private float _rowSpacing = 6f;
        [Tooltip("Parallaxe : 1 = au plan du joueur ; plus petit = plus loin, défile moins vite.")]
        [SerializeField, Range(0f, 2f)] private float _parallax = 1f;
        [Tooltip("Vent : défilement horizontal (m/s).")]
        [SerializeField] private float _wind = 0.3f;
        [Tooltip("Couleur multipliée (l'alpha rend les nuages lointains plus légers).")]
        [SerializeField] private Color _color = Color.white;

        private const float PixelsPerUnit = 16f;

        private readonly List<Transform> _copies = new List<Transform>();
        private SkyScene _scene;
        private float _width;
        private Vector2 _offset;
        private float[] _rowShift;

        private void Awake()
        {
            _scene = GetComponentInParent<SkyScene>();
            if (_sprite == null)
            {
                return;
            }

            _width = _sprite.bounds.size.x;
            _rowShift = new float[_rows];
            for (int r = 0; r < _rows; r++)
            {
                // Chaque rangée est décalée : on ne voit jamais deux fois le même nuage l'un au-dessus de l'autre.
                _rowShift[r] = _width * ((r * 0.37f) % 1f);
                for (int c = 0; c < 3; c++)
                {
                    var go = new GameObject($"Rangee_{r}_{c}");
                    go.transform.SetParent(transform, false);
                    var renderer = go.AddComponent<SpriteRenderer>();
                    renderer.sprite = _sprite;
                    renderer.sortingOrder = _sortingOrder;
                    renderer.color = _color;
                    if (_material != null)
                    {
                        renderer.sharedMaterial = _material;
                    }

                    _copies.Add(go.transform);
                }
            }

            Place();
        }

        private void Update()
        {
            float viewer = _scene != null ? _scene.ViewerSpeed : 0f;
            _offset.x += _wind * Time.deltaTime;
            _offset.y += viewer * _parallax * Time.deltaTime;
            Place();
        }

        private void Place()
        {
            float span = _rows * _rowSpacing;
            for (int r = 0; r < _rows; r++)
            {
                // Les rangées montent et reviennent par le bas une fois sorties par le haut.
                float y = Mathf.Repeat(_offset.y + r * _rowSpacing, span) - span * 0.5f;
                float x = Mathf.Repeat(_offset.x + _rowShift[r], _width) - _width;
                for (int c = 0; c < 3; c++)
                {
                    var p = new Vector3(x + c * _width, y, 0f);
                    p.x = Mathf.Round(p.x * PixelsPerUnit) / PixelsPerUnit;
                    p.y = Mathf.Round(p.y * PixelsPerUnit) / PixelsPerUnit;
                    _copies[r * 3 + c].localPosition = p;
                }
            }
        }
    }
}

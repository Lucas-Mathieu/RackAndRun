using RackAndRun.Combat;
using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>
    /// Mini barre de vie pixel art au-dessus d'un ennemi (le lourd). Un SpriteRenderer enfant de la racine, créé en jeu :
    /// hors du modèle 3D, il ne tourne pas avec lui, ne reçoit pas de contour et n'est pas copié dans le cadavre.
    /// La texture fait un pixel d'art par texel ; seule la partie perdue (ambre) descend en retard.
    /// </summary>
    public class EnemyHealthBar : MonoBehaviour
    {
        [Tooltip("Vide : cherché sur l'objet ou ses parents.")]
        [SerializeField] private Health _health;

        [Header("Forme (pixels d'art)")]
        [SerializeField, Min(1f)] private float _pixelsPerUnit = 16f;
        [Tooltip("Largeur totale, cadre compris.")]
        [SerializeField, Min(3)] private int _widthPixels = 16;
        [Tooltip("Hauteur totale, cadre compris.")]
        [SerializeField, Min(3)] private int _heightPixels = 3;
        [Tooltip("Hauteur du bas de la barre au-dessus du pied de l'ennemi (unités).")]
        [SerializeField] private float _verticalOffset = 2.5f;
        [Tooltip("Au-dessus des ennemis (7) et des effets de balles.")]
        [SerializeField] private int _sortingOrder = 20;

        [Header("Dégâts récents")]
        [Tooltip("Temps avant que la partie perdue commence à descendre (s).")]
        [SerializeField, Min(0f)] private float _lagDelay = 0.4f;
        [Tooltip("Vitesse de descente de la partie perdue (fraction de la barre par seconde).")]
        [SerializeField, Min(0.01f)] private float _lagSpeed = 1.2f;

        [Header("Couleurs")]
        [SerializeField] private Color32 _frameColor = new Color32(0x1A, 0x14, 0x10, 0xFF);
        [SerializeField] private Color32 _emptyColor = new Color32(0x3A, 0x24, 0x18, 0xFF);
        [SerializeField] private Color32 _fillColor = new Color32(0xD0, 0x48, 0x3B, 0xFF);
        [Tooltip("Rangée du bas du remplissage, pour le volume.")]
        [SerializeField] private Color32 _fillShadeColor = new Color32(0x9E, 0x33, 0x29, 0xFF);
        [SerializeField] private Color32 _lagColor = new Color32(0xF2, 0xB3, 0x3D, 0xFF);

        private SpriteRenderer _renderer;
        private Texture2D _texture;
        private Color32[] _pixels;
        private float _lag = 1f;
        private float _lastHitTime = float.NegativeInfinity;
        private int _drawnFill = -1, _drawnLag = -1;

        /// <summary>Colonnes remplies sur inner. Un ennemi vivant garde au moins une colonne.</summary>
        public static int FilledPixels(float ratio, int inner, bool alive)
        {
            int filled = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(ratio) * inner + 0.5f), 0, inner);
            return alive && filled == 0 ? 1 : filled;
        }

        /// <summary>
        /// Nouvelle position de la partie perdue : rejoint tout de suite une hausse (soin), sinon attend delay après le
        /// dernier coup puis descend à speed par seconde, sans passer sous target.
        /// </summary>
        public static float StepLag(float lag, float target, float timeSinceHit, float delay, float speed, float dt)
        {
            if (target >= lag)
            {
                return target;
            }
            return timeSinceHit < delay ? lag : Mathf.MoveTowards(lag, target, speed * dt);
        }

        private void Awake()
        {
            if (_health == null)
            {
                _health = GetComponentInParent<Health>();
            }

            _texture = new Texture2D(_widthPixels, _heightPixels, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _pixels = new Color32[_widthPixels * _heightPixels];

            var bar = new GameObject("HealthBar");
            bar.transform.SetParent(transform, false);
            _renderer = bar.AddComponent<SpriteRenderer>();
            _renderer.sprite = Sprite.Create(_texture, new Rect(0, 0, _widthPixels, _heightPixels), Vector2.zero,
                _pixelsPerUnit, 0, SpriteMeshType.FullRect);
            _renderer.sortingOrder = _sortingOrder;
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
            }
        }

        private void OnDestroy()
        {
            if (_renderer != null)
            {
                Destroy(_renderer.sprite);
            }
            Destroy(_texture);
        }

        private void OnDamaged(float amount)
        {
            _lastHitTime = Time.time;
        }

        private void LateUpdate()
        {
            if (_health == null)
            {
                return;
            }

            // Cachée à la mort (et réaffichée si la vie est remise à neuf).
            _renderer.enabled = !_health.IsDead;
            if (_health.IsDead)
            {
                return;
            }

            float ratio = _health.Current / _health.Max;
            _lag = StepLag(_lag, ratio, Time.time - _lastHitTime, _lagDelay, _lagSpeed, Time.deltaTime);

            // Ni rotation (l'ennemi se retourne) ni demi-pixel : coin bas-gauche calé sur la grille.
            Transform bar = _renderer.transform;
            Vector3 root = transform.position;
            float x = Mathf.Round((root.x - _widthPixels * 0.5f / _pixelsPerUnit) * _pixelsPerUnit) / _pixelsPerUnit;
            float y = Mathf.Round((root.y + _verticalOffset) * _pixelsPerUnit) / _pixelsPerUnit;
            bar.SetPositionAndRotation(new Vector3(x, y, root.z), Quaternion.identity);
            bar.localScale = new Vector3(1f / Abs(transform.lossyScale.x), 1f / Abs(transform.lossyScale.y), 1f);

            int inner = _widthPixels - 2;
            int fill = FilledPixels(ratio, inner, true);
            int lag = Mathf.Max(fill, FilledPixels(_lag, inner, true));
            if (fill != _drawnFill || lag != _drawnLag)
            {
                Redraw(fill, lag);
            }
        }

        private void Redraw(int fill, int lag)
        {
            _drawnFill = fill;
            _drawnLag = lag;
            for (int y = 0; y < _heightPixels; y++)
            {
                for (int x = 0; x < _widthPixels; x++)
                {
                    Color32 c;
                    if (x == 0 || y == 0 || x == _widthPixels - 1 || y == _heightPixels - 1)
                    {
                        c = _frameColor;
                    }
                    else
                    {
                        int column = x - 1;
                        // Rangée y == 1 : la plus basse du remplissage (texture rangée de bas en haut).
                        c = column < fill ? (y == 1 && _heightPixels > 3 ? _fillShadeColor : _fillColor)
                            : column < lag ? _lagColor : _emptyColor;
                    }
                    _pixels[y * _widthPixels + x] = c;
                }
            }
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
        }

        private static float Abs(float v) => Mathf.Max(Mathf.Abs(v), 0.0001f);
    }
}

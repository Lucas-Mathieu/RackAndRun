using System;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Visuals;
using UnityEngine;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Cible d'entraînement du tutoriel : un disque en bois sur un piquet, détruit par une balle du joueur.
    /// Elle porte un <see cref="Health"/> (un point de vie) sur le calque des ennemis, pour que les balles la touchent.
    /// Le visuel est dessiné en pixel art au lancement, rien à brancher.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TutorialTarget : MonoBehaviour, IBulletHitSound
    {
        [Header("Visuel")]
        [Tooltip("Diamètre de la cible, en pixels d'art.")]
        [SerializeField, Range(6, 32)] private int _diameterPixels = 14;
        [Tooltip("Longueur du piquet sous la cible (m). 0 = cible suspendue.")]
        [SerializeField, Min(0f)] private float _postLength = 0.8f;
        [SerializeField] private Color _outer = new Color(0.86f, 0.82f, 0.68f);
        [SerializeField] private Color _ring = new Color(0.72f, 0.16f, 0.12f);
        [SerializeField] private Color _rim = new Color(0.28f, 0.18f, 0.1f);
        [SerializeField] private Color _post = new Color(0.45f, 0.3f, 0.16f);
        [Tooltip("Ordre de rendu (le joueur est à 7).")]
        [SerializeField] private int _sortingOrder = 5;

        [Header("Destruction")]
        [Tooltip("Durée de la disparition (s).")]
        [SerializeField, Min(0.01f)] private float _breakDuration = 0.18f;
        [SerializeField] private string _hitSound = ImpactSfx.Wood;
        [SerializeField] private string _breakSound = "ui_confirm";

        /// <summary>Déclenché une fois, quand la cible est détruite.</summary>
        public event Action Destroyed;

        public bool IsDestroyed { get; private set; }

        public string BulletHitSound => _hitSound;

        private const float Px = 1f / PixelSprites.PixelsPerUnit;

        private Health _health;
        private Transform _disc;
        private float _breakTime = -1f;
        private Texture2D _texture;
        private Sprite _discSprite;
        private Sprite _postSprite;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _health.Died += OnDied;
            BuildVisual();
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.Died -= OnDied;
            }

            if (_discSprite != null) Destroy(_discSprite);
            if (_postSprite != null) Destroy(_postSprite);
            if (_texture != null) Destroy(_texture);
        }

        private void OnDied()
        {
            IsDestroyed = true;
            _breakTime = 0f;
            foreach (Collider2D hitBox in GetComponents<Collider2D>())
            {
                hitBox.enabled = false;
            }

            GameSfx.Play(_breakSound, transform.position, 0.8f);
            Destroyed?.Invoke();
        }

        private void Update()
        {
            if (_breakTime < 0f || _disc == null)
            {
                return;
            }

            // La cible bascule en arrière et s'efface.
            _breakTime += Time.deltaTime;
            float t = Mathf.Clamp01(_breakTime / _breakDuration);
            _disc.localScale = new Vector3(1f - t, 1f, 1f);
            if (t >= 1f)
            {
                _disc.gameObject.SetActive(false);
                _breakTime = -1f;
            }
        }

        private void BuildVisual()
        {
            int d = _diameterPixels;
            _texture = new Texture2D(d, d, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            float r = d * 0.5f;
            var pixels = new Color[d * d];
            for (int y = 0; y < d; y++)
            {
                for (int x = 0; x < d; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    Color c = Color.clear;
                    if (dist <= 1f)
                    {
                        // Anneaux du bord vers le centre : bord sombre, clair, rouge, clair, mouche rouge.
                        c = dist > 0.86f ? _rim : dist > 0.68f ? _outer : dist > 0.48f ? _ring : dist > 0.26f ? _outer : _ring;
                    }

                    pixels[y * d + x] = c;
                }
            }

            _texture.SetPixels(pixels);
            _texture.Apply();
            _discSprite = Sprite.Create(_texture, new Rect(0, 0, d, d), new Vector2(0.5f, 0.5f), PixelSprites.PixelsPerUnit);

            var disc = new GameObject("Disque");
            _disc = disc.transform;
            _disc.SetParent(transform, false);
            var discRenderer = disc.AddComponent<SpriteRenderer>();
            discRenderer.sprite = _discSprite;
            discRenderer.sortingOrder = _sortingOrder;

            if (_postLength > 0f)
            {
                _postSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 1f), 4f);
                var post = new GameObject("Piquet");
                post.transform.SetParent(transform, false);
                post.transform.localPosition = new Vector3(0f, -r * Px * 0.5f, 0f);
                post.transform.localScale = new Vector3(2f * Px, _postLength, 1f);
                var postRenderer = post.AddComponent<SpriteRenderer>();
                postRenderer.sprite = _postSprite;
                postRenderer.color = _post;
                postRenderer.sortingOrder = _sortingOrder - 1;
            }
        }
    }
}

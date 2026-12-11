using RackAndRun.Settings;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    public enum ScreenZone
    {
        Game = 0,
        Weapon = 1
    }

    /// <summary>
    /// Découpe l'écran en deux zones fixes : la zone de jeu à gauche (caméra 2D du niveau) et la zone de l'arme
    /// à droite (caméra 3D qui ne suit jamais le scrolling). C'est la référence unique pour savoir dans quelle
    /// zone se trouve la souris : elle change de rôle selon la zone survolée, sans touche de bascule.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class SplitScreenLayout : MonoBehaviour
    {
        [Tooltip("Part de la largeur d'écran occupée par la zone de l'arme (0,36 = 64 % jeu / 36 % arme). " +
                 "L'arme est cadrée sur la largeur de sa zone : l'élargir grossit l'arme.")]
        [SerializeField, Range(0.1f, 0.5f)] private float _weaponZoneFraction = 0.36f;

        [Tooltip("Caméra du niveau (zone de jeu, à gauche).")]
        [SerializeField] private Camera _gameCamera;

        [Tooltip("Caméra de l'arme (zone de l'arme, à droite).")]
        [SerializeField] private Camera _weaponCamera;

        [Tooltip("Rend la zone de jeu dans une texture affichée à gauche de l'écran. Nécessaire avec un " +
                 "PixelPerfectCamera, qui impose un rendu plein écran que la zone de l'arme recouvrirait.")]
        [SerializeField] private bool _gameViewThroughTexture;

        [Tooltip("Format de référence. Sur un écran plus large, la zone de l'arme garde sa largeur dans ce format " +
                 "et le surplus va à la zone de jeu.")]
        [SerializeField, Min(1f)] private float _referenceAspect = 16f / 9f;

        [Tooltip("Hauteur de la vue du niveau, en pixels d'art. 0 = celle du PixelPerfectCamera. Le grossissement " +
                 "restant entier, la hauteur réelle s'en approche sans la dépasser de plus que la marge ci-dessous.")]
        [SerializeField, Min(0)] private int _viewHeightPixels;

        [Tooltip("Dépassement toléré de la hauteur de vue (0,08 = 8 %) avant de passer au grossissement supérieur.")]
        [SerializeField, Range(0f, 0.25f)] private float _viewHeightTolerance = 0.08f;

        public float WeaponZoneFraction => _weaponZoneFraction;

        private float _weaponZoneReveal = 1f;

        /// <summary>
        /// Part de la zone de l'arme entrée à l'écran, de 0 (cachée : le jeu prend toute la largeur) à 1. Entre les
        /// deux, le cadre de l'arme glisse depuis la droite à sa taille finale et rogne la zone de jeu (tutoriel).
        /// </summary>
        public float WeaponZoneReveal
        {
            get => _weaponZoneReveal;
            set => _weaponZoneReveal = Mathf.Clamp01(value);
        }

        /// <summary>Largeur (pixels) de la zone de l'arme une fois entièrement entrée.</summary>
        public float FullWeaponZoneWidth => Mathf.Round(Mathf.Min(Screen.width, Screen.height * _referenceAspect) * _weaponZoneFraction);

        /// <summary>
        /// Zone de l'arme à sa taille finale, à partir de la séparation : elle déborde à droite de l'écran tant qu'elle
        /// n'est pas entrée en entier. Sert au cadrage de l'arme et au cadre du HUD, qui glissent sans se déformer.
        /// </summary>
        public Rect WeaponZoneFullPixelRect => new Rect(SplitPixelX, 0f, FullWeaponZoneWidth, Screen.height);

        /// <summary>Part réelle de la largeur d'écran occupée par la zone de l'arme (réduite sur un écran très large).</summary>
        public float EffectiveWeaponZoneFraction => Screen.width > 0 ? 1f - SplitPixelX / Screen.width : _weaponZoneFraction;
        public Camera GameCamera => _gameCamera;
        public Camera WeaponCamera => _weaponCamera;

        /// <summary>Abscisse écran (en pixels) de la séparation entre les deux zones.</summary>
        public float SplitPixelX
        {
            get
            {
                // Au-delà du format de référence, la zone de l'arme ne s'élargit plus : le surplus va au jeu.
                return Mathf.Round(Screen.width - FullWeaponZoneWidth * _weaponZoneReveal);
            }
        }

        public Rect GameZonePixelRect => new Rect(0f, 0f, SplitPixelX, Screen.height);

        public Rect WeaponZonePixelRect
        {
            get
            {
                float split = SplitPixelX;
                return new Rect(split, 0f, Screen.width - split, Screen.height);
            }
        }

        public ScreenZone GetZone(Vector2 screenPos)
        {
            return screenPos.x >= SplitPixelX ? ScreenZone.Weapon : ScreenZone.Game;
        }

        public bool IsOnScreen(Vector2 screenPos)
        {
            return screenPos.x >= 0f && screenPos.y >= 0f && screenPos.x <= Screen.width && screenPos.y <= Screen.height;
        }

        RenderTexture _gameTexture;
        GameObject _gameViewCanvas;
        RawImage _gameViewImage;
        PixelPerfectCamera _pixelPerfect;
        int _authoredViewHeight;

        // Réglages graphiques de la vue de l'arme à (ré)appliquer à la prochaine image.
        bool _graphicsDirty;

        void OnEnable()
        {
            Apply();
            if (Application.isPlaying)
            {
                GameSettings.Changed += MarkGraphicsDirty;
                _graphicsDirty = true;
            }
        }

        void OnDisable()
        {
            GameSettings.Changed -= MarkGraphicsDirty;
            ReleaseGameTexture();
        }

        void Update()
        {
            Apply();
            // Appliqué dans Update, après les Start : passe après la mise en place de la caméra par l'arme.
            if (_graphicsDirty && Application.isPlaying)
            {
                _graphicsDirty = false;
                ApplyWeaponGraphics();
            }
        }

        void MarkGraphicsDirty()
        {
            _graphicsDirty = true;
        }

        void ApplyWeaponGraphics()
        {
            if (!_weaponCamera)
            {
                return;
            }

            var data = _weaponCamera.GetUniversalAdditionalCameraData();
            int aa = GameSettings.WeaponAntialiasing;
            _weaponCamera.allowMSAA = aa >= 3;
            data.antialiasing = aa == 0 ? AntialiasingMode.None
                : aa == 1 ? AntialiasingMode.FastApproximateAntialiasing
                : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = aa >= 3 ? AntialiasingQuality.High : AntialiasingQuality.Medium;
            data.renderShadows = GameSettings.WeaponShadows;
            data.renderPostProcessing = GameSettings.WeaponPostProcessing;
        }

        void OnValidate()
        {
            Apply();
        }

        void Apply()
        {
            if (Screen.width <= 0) return;
            float split = SplitPixelX / Screen.width;
            // Zone de l'arme entièrement sortie : sa caméra ne dessine plus rien.
            bool weaponVisible = split < 1f - 0.5f / Screen.width;
            if (_weaponCamera && Application.isPlaying && _weaponCamera.enabled != weaponVisible)
            {
                _weaponCamera.enabled = weaponVisible;
            }

            if (weaponVisible)
            {
                SetRect(_weaponCamera, new Rect(split, 0f, 1f - split, 1f));
            }

            if (_gameViewThroughTexture && Application.isPlaying && _gameCamera)
            {
                UpdateGameTexture();
            }
            else
            {
                SetRect(_gameCamera, new Rect(0f, 0f, split, 1f));
            }
        }

        // Texture affichée pixel pour pixel en bas à gauche : la position de la souris reste valable pour cette caméra.
        // Sa taille est arrondie au multiple supérieur du grossissement, sinon le PixelPerfectCamera laisse une bande
        // non dessinée au bord ; le surplus (moins d'un pixel d'art) est rogné en haut et à droite.
        void UpdateGameTexture()
        {
            int zoneWidth = Mathf.Max(1, Mathf.RoundToInt(SplitPixelX));
            int zoneHeight = Mathf.Max(1, Screen.height);

            if (_pixelPerfect == null && _gameCamera.TryGetComponent(out _pixelPerfect))
            {
                _authoredViewHeight = _pixelPerfect.refResolutionY;
            }

            int width = zoneWidth;
            int height = zoneHeight;
            if (_pixelPerfect != null)
            {
                int viewHeight = _viewHeightPixels > 0 ? _viewHeightPixels : Mathf.Max(2, _authoredViewHeight);
                // Plus petit grossissement entier qui ne montre pas (beaucoup) plus haut que prévu.
                float maxHeight = viewHeight * (1f + _viewHeightTolerance);
                int zoom = Mathf.Max(1, Mathf.CeilToInt(zoneHeight / maxHeight - 0.0001f));

                // Dimensions en pixels d'art, paires pour que la caméra reste centrée sur un pixel.
                int artWidth = Mathf.Max(2, (zoneWidth + 2 * zoom - 1) / (2 * zoom) * 2);
                int artHeight = Mathf.Max(2, (zoneHeight + 2 * zoom - 1) / (2 * zoom) * 2);
                width = artWidth * zoom;
                height = artHeight * zoom;

                if (_pixelPerfect.refResolutionX != artWidth) _pixelPerfect.refResolutionX = artWidth;
                if (_pixelPerfect.refResolutionY != artHeight) _pixelPerfect.refResolutionY = artHeight;
            }

            if (_gameTexture == null || _gameTexture.width != width || _gameTexture.height != height)
            {
                if (_gameTexture != null)
                {
                    _gameCamera.targetTexture = null;
                    _gameTexture.Release();
                    Destroy(_gameTexture);
                }

                _gameTexture = new RenderTexture(width, height, 24)
                {
                    name = "GameZone_View",
                    filterMode = FilterMode.Point
                };
            }

            if (_gameCamera.targetTexture != _gameTexture)
            {
                _gameCamera.targetTexture = _gameTexture;
            }

            if (_gameViewCanvas == null)
            {
                _gameViewCanvas = new GameObject("GameZone_ViewCanvas");
                _gameViewCanvas.transform.SetParent(transform, false);
                var canvas = _gameViewCanvas.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -100; // sous toute autre interface

                var imageObject = new GameObject("GameZone_View");
                imageObject.transform.SetParent(_gameViewCanvas.transform, false);
                _gameViewImage = imageObject.AddComponent<RawImage>();
                _gameViewImage.raycastTarget = false;
            }

            _gameViewImage.texture = _gameTexture;
            RectTransform rect = _gameViewImage.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(zoneWidth, zoneHeight);
            // Affichage pixel pour pixel : seul le surplus de la texture (en haut et à droite) est rogné.
            var uv = new Rect(0f, 0f, zoneWidth / (float)width, zoneHeight / (float)height);
            if (_gameViewImage.uvRect != uv) _gameViewImage.uvRect = uv;
        }

        void ReleaseGameTexture()
        {
            if (_gameCamera && _gameTexture != null && _gameCamera.targetTexture == _gameTexture)
            {
                _gameCamera.targetTexture = null;
            }

            if (_gameTexture != null)
            {
                _gameTexture.Release();
                DestroyUnityObject(_gameTexture);
                _gameTexture = null;
            }

            if (_gameViewCanvas != null)
            {
                DestroyUnityObject(_gameViewCanvas);
                _gameViewCanvas = null;
                _gameViewImage = null;
            }
        }

        static void DestroyUnityObject(Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        static void SetRect(Camera cam, Rect rect)
        {
            // En mode édition, réécrire à chaque frame marquerait la scène comme modifiée.
            if (cam && cam.rect != rect) cam.rect = rect;
        }
    }
}

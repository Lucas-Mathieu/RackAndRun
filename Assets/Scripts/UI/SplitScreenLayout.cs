using UnityEngine;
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

        [Tooltip("Rend la zone de jeu dans une texture à la taille de la zone, affichée à gauche de l'écran. " +
                 "Nécessaire quand la caméra du niveau porte un PixelPerfectCamera : il impose un rendu plein écran, " +
                 "que le cadre de l'arme viendrait recouvrir.")]
        [SerializeField] private bool _gameViewThroughTexture;

        // Version du générateur de scène qui a produit cette scène : il s'en sert pour proposer une régénération
        [SerializeField, HideInInspector] private int _sceneBuilderVersion;

        public float WeaponZoneFraction => _weaponZoneFraction;
        public int SceneBuilderVersion => _sceneBuilderVersion;
        public Camera GameCamera => _gameCamera;
        public Camera WeaponCamera => _weaponCamera;

        /// <summary>Abscisse écran (en pixels) de la séparation entre les deux zones.</summary>
        public float SplitPixelX => Mathf.Round(Screen.width * (1f - _weaponZoneFraction));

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

        void OnEnable()
        {
            Apply();
        }

        void OnDisable()
        {
            ReleaseGameTexture();
        }

        void Update()
        {
            Apply();
        }

        void OnValidate()
        {
            Apply();
        }

        void Apply()
        {
            if (Screen.width <= 0) return;
            float split = SplitPixelX / Screen.width;
            SetRect(_weaponCamera, new Rect(split, 0f, 1f - split, 1f));

            if (_gameViewThroughTexture && Application.isPlaying && _gameCamera)
            {
                UpdateGameTexture();
            }
            else
            {
                SetRect(_gameCamera, new Rect(0f, 0f, split, 1f));
            }
        }

        /// <summary>
        /// La caméra de jeu rend dans une texture de la taille exacte de la zone de jeu, affichée dans le coin bas gauche
        /// de l'écran : un pixel de la texture = un pixel de l'écran, donc la position de la souris reste directement
        /// utilisable avec cette caméra (visée, viseur).
        /// </summary>
        void UpdateGameTexture()
        {
            int width = Mathf.Max(1, Mathf.RoundToInt(SplitPixelX));
            int height = Mathf.Max(1, Screen.height);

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
            rect.sizeDelta = new Vector2(width, height);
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
            // Ne réécrit que si nécessaire : en mode édition, évite de marquer la scène comme modifiée à chaque frame
            if (cam && cam.rect != rect) cam.rect = rect;
        }
    }
}

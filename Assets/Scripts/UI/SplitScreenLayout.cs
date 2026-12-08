using UnityEngine;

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

        void OnEnable()
        {
            Apply();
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
            SetRect(_gameCamera, new Rect(0f, 0f, split, 1f));
            SetRect(_weaponCamera, new Rect(split, 0f, 1f - split, 1f));
        }

        static void SetRect(Camera cam, Rect rect)
        {
            // Ne réécrit que si nécessaire : en mode édition, évite de marquer la scène comme modifiée à chaque frame
            if (cam && cam.rect != rect) cam.rect = rect;
        }
    }
}

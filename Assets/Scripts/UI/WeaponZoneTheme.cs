using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>
    /// Palette, dimensions et polices de la station d'armurerie (cadre métallique riveté, tapis d'entretien
    /// pixel art, plaque d'en-tête, console munitions/action et bandeaux).
    /// </summary>
    [CreateAssetMenu(menuName = "Rack & Run/UI/Thème zone d'arme", fileName = "WeaponZoneTheme")]
    public sealed class WeaponZoneTheme : ScriptableObject
    {
        [Header("Cadre métallique (pixel art)")]
        [Tooltip("Taille souhaitée d'un pixel d'art en unités de référence 1080p (arrondie à un entier à l'écran).")]
        [SerializeField, Range(1f, 4f)] private float _artPixelSize = 2f;
        [SerializeField] private Color _frameOutline = new Color(0.102f, 0.078f, 0.063f, 1f);
        [SerializeField] private Color _frameMetalDark = new Color(0.157f, 0.180f, 0.133f, 1f);
        [SerializeField] private Color _frameMetalMid = new Color(0.216f, 0.251f, 0.184f, 1f);
        [SerializeField] private Color _frameMetalLight = new Color(0.353f, 0.400f, 0.306f, 1f);
        [SerializeField] private Color _frameSeam = new Color(0.118f, 0.137f, 0.102f, 1f);
        [SerializeField] private Color _frameRivet = new Color(0.580f, 0.635f, 0.510f, 1f);

        [Header("Tapis d'entretien pixel art (fond 3D)")]
        [SerializeField] private Color _matCenter = new Color(0.415f, 0.470f, 0.335f, 1f);
        [SerializeField] private Color _matMid = new Color(0.315f, 0.365f, 0.255f, 1f);
        [SerializeField] private Color _matEdge = new Color(0.205f, 0.240f, 0.165f, 1f);
        [SerializeField] private Color _matGridMinor = new Color(0.155f, 0.185f, 0.125f, 0.45f);
        [SerializeField] private Color _matGridMajor = new Color(0.120f, 0.145f, 0.095f, 0.72f);
        [SerializeField] private Color _matMarkings = new Color(0.660f, 0.710f, 0.560f, 0.55f);
        [SerializeField, Range(8, 32)] private int _matGridCellPx = 10;

        [Header("Plaque d'en-tête et console du bas (réf. 1080p)")]
        [SerializeField, Min(0f)] private float _headerHeight = 46f;
        [SerializeField, Min(0f)] private float _dashboardHeight = 106f;
        [SerializeField] private Color _panelBg = new Color(0.165f, 0.192f, 0.141f, 1f);
        [SerializeField] private Color _panelHighlight = new Color(0.365f, 0.412f, 0.318f, 1f);
        [SerializeField] private Color _panelSideBevel = new Color(0.220f, 0.255f, 0.188f, 1f);
        [SerializeField] private Color _panelShadow = new Color(0.106f, 0.122f, 0.090f, 1f);
        [SerializeField] private Color _panelRivet = new Color(0.520f, 0.576f, 0.460f, 1f);
        [SerializeField] private Color _recessBg = new Color(0.098f, 0.114f, 0.086f, 1f);
        [SerializeField] private Color _recessTopShadow = new Color(0.065f, 0.075f, 0.055f, 1f);
        [SerializeField] private Color _recessBottomLight = new Color(0.265f, 0.305f, 0.230f, 1f);
        [SerializeField, Min(0f)] private float _panelPaddingX = 10f;
        [SerializeField, Min(0f)] private float _panelPaddingY = 6f;

        [Header("Jauge de munitions et voyants")]
        [SerializeField] private Color _ammoBarTrack = new Color(0.065f, 0.075f, 0.055f, 1f);
        [SerializeField] private Color _ammoBarFill = new Color(0.910f, 0.753f, 0.365f, 1f);
        [SerializeField] private Color _ammoBarLow = new Color(0.890f, 0.333f, 0.255f, 1f);
        [SerializeField, Range(0f, 0.5f)] private float _ammoLowThreshold = 0.25f;
        [SerializeField] private Color _actionAccentIdle = new Color(0.415f, 0.470f, 0.355f, 1f);
        [SerializeField] private Color _actionAccentHover = new Color(0.930f, 0.775f, 0.400f, 1f);
        [SerializeField] private Color _actionAccentAlert = new Color(0.890f, 0.333f, 0.255f, 1f);

        [Header("Textes et états")]
        [SerializeField] private Color _textMain = new Color(0.961f, 0.922f, 0.847f, 1f);
        [SerializeField] private Color _textSecondary = new Color(0.745f, 0.780f, 0.695f, 1f);
        [SerializeField] private Color _textLabel = new Color(0.585f, 0.625f, 0.530f, 1f);
        [SerializeField] private Color _textAmmo = new Color(0.945f, 0.790f, 0.410f, 1f);
        [SerializeField] private Color _textShadow = new Color(0.102f, 0.078f, 0.063f, 0.95f);
        [SerializeField] private Vector2 _textShadowOffset = new Vector2(1.25f, -1.25f);
        [SerializeField] private Color _stateReady = new Color(0.620f, 0.840f, 0.455f, 1f);
        [SerializeField] private Color _stateFiring = new Color(0.945f, 0.790f, 0.410f, 1f);
        [SerializeField] private Color _stateBusy = new Color(0.865f, 0.810f, 0.540f, 1f);
        [SerializeField] private Color _stateIncident = new Color(0.925f, 0.345f, 0.265f, 1f);

        [Header("Bandeaux d'incident et de résolution")]
        [SerializeField, Min(0f)] private float _bannerMarginX = 10f;
        [SerializeField, Min(0f)] private float _bannerTopOffset = 8f;
        [Tooltip("Décalage sous la plaque d'en-tête quand le bouton DEBUG est présent.")]
        [SerializeField, Min(0f)] private float _bannerTopOffsetDebug = 40f;
        [SerializeField, Min(32f)] private float _incidentBannerHeight = 52f;
        [SerializeField, Min(24f)] private float _clearedBannerHeight = 34f;
        [SerializeField] private Color _incidentBg = new Color(0.260f, 0.085f, 0.072f, 0.98f);
        [SerializeField] private Color _incidentBorder = new Color(0.835f, 0.285f, 0.225f, 1f);
        [SerializeField] private Color _incidentTitle = new Color(0.950f, 0.795f, 0.415f, 1f);
        [SerializeField] private Color _clearedBg = new Color(0.145f, 0.230f, 0.135f, 0.98f);
        [SerializeField] private Color _clearedBorder = new Color(0.520f, 0.720f, 0.385f, 1f);
        [SerializeField] private Color _clearedText = new Color(0.865f, 0.955f, 0.725f, 1f);

        [Header("Typographie")]
        [Tooltip("Police personnalisée optionnelle. Vide = police système technique ci-dessous.")]
        [SerializeField] private Font _customFont;
        [SerializeField] private string[] _boldFontNames = { "Bahnschrift SemiBold", "Bahnschrift", "Consolas Bold", "Lucida Console", "Arial Bold" };
        [SerializeField] private string[] _regularFontNames = { "Bahnschrift", "Consolas", "Lucida Console", "Arial" };
        [SerializeField, Range(8, 28)] private int _weaponTitleMin = 13;
        [SerializeField, Range(8, 28)] private int _weaponTitleMax = 19;
        [SerializeField, Range(8, 24)] private int _badgeMin = 9;
        [SerializeField, Range(8, 24)] private int _badgeMax = 13;
        [SerializeField, Range(10, 30)] private int _ammoCountMin = 13;
        [SerializeField, Range(10, 30)] private int _ammoCountMax = 19;
        [SerializeField, Range(7, 18)] private int _microLabelMin = 8;
        [SerializeField, Range(7, 18)] private int _microLabelMax = 10;
        [SerializeField, Range(8, 22)] private int _actionMin = 10;
        [SerializeField, Range(8, 22)] private int _actionMax = 14;
        [SerializeField, Range(8, 22)] private int _bannerMin = 9;
        [SerializeField, Range(8, 22)] private int _bannerMax = 14;

        public float ArtPixelSize => _artPixelSize;
        public Color FrameOutline => _frameOutline;
        public Color FrameMetalDark => _frameMetalDark;
        public Color FrameMetalMid => _frameMetalMid;
        public Color FrameMetalLight => _frameMetalLight;
        public Color FrameSeam => _frameSeam;
        public Color FrameRivet => _frameRivet;

        public Color MatCenter => _matCenter;
        public Color MatMid => _matMid;
        public Color MatEdge => _matEdge;
        public Color MatGridMinor => _matGridMinor;
        public Color MatGridMajor => _matGridMajor;
        public Color MatMarkings => _matMarkings;
        public int MatGridCellPx => _matGridCellPx;

        public float HeaderHeight => _headerHeight;
        public float DashboardHeight => _dashboardHeight;
        public Color PanelBg => _panelBg;
        public Color PanelHighlight => _panelHighlight;
        public Color PanelSideBevel => _panelSideBevel;
        public Color PanelShadow => _panelShadow;
        public Color PanelRivet => _panelRivet;
        public Color RecessBg => _recessBg;
        public Color RecessTopShadow => _recessTopShadow;
        public Color RecessBottomLight => _recessBottomLight;
        public float PanelPaddingX => _panelPaddingX;
        public float PanelPaddingY => _panelPaddingY;

        public Color AmmoBarTrack => _ammoBarTrack;
        public Color AmmoBarFill => _ammoBarFill;
        public Color AmmoBarLow => _ammoBarLow;
        public float AmmoLowThreshold => _ammoLowThreshold;
        public Color ActionAccentIdle => _actionAccentIdle;
        public Color ActionAccentHover => _actionAccentHover;
        public Color ActionAccentAlert => _actionAccentAlert;

        public Color TextMain => _textMain;
        public Color TextSecondary => _textSecondary;
        public Color TextLabel => _textLabel;
        public Color TextAmmo => _textAmmo;
        public Color TextShadow => _textShadow;
        public Vector2 TextShadowOffset => _textShadowOffset;
        public Color StateReady => _stateReady;
        public Color StateFiring => _stateFiring;
        public Color StateBusy => _stateBusy;
        public Color StateIncident => _stateIncident;

        public float BannerMarginX => _bannerMarginX;
        public float BannerTopOffset => _bannerTopOffset;
        public float BannerTopOffsetDebug => _bannerTopOffsetDebug;
        public float IncidentBannerHeight => _incidentBannerHeight;
        public float ClearedBannerHeight => _clearedBannerHeight;
        public Color IncidentBg => _incidentBg;
        public Color IncidentBorder => _incidentBorder;
        public Color IncidentTitle => _incidentTitle;
        public Color ClearedBg => _clearedBg;
        public Color ClearedBorder => _clearedBorder;
        public Color ClearedText => _clearedText;

        public Font CustomFont => _customFont;
        public string[] BoldFontNames => _boldFontNames;
        public string[] RegularFontNames => _regularFontNames;
        public int WeaponTitleMin => _weaponTitleMin;
        public int WeaponTitleMax => Mathf.Max(_weaponTitleMin, _weaponTitleMax);
        public int BadgeMin => _badgeMin;
        public int BadgeMax => Mathf.Max(_badgeMin, _badgeMax);
        public int AmmoCountMin => _ammoCountMin;
        public int AmmoCountMax => Mathf.Max(_ammoCountMin, _ammoCountMax);
        public int MicroLabelMin => _microLabelMin;
        public int MicroLabelMax => Mathf.Max(_microLabelMin, _microLabelMax);
        public int ActionMin => _actionMin;
        public int ActionMax => Mathf.Max(_actionMin, _actionMax);
        public int BannerMin => _bannerMin;
        public int BannerMax => Mathf.Max(_bannerMin, _bannerMax);
    }
}

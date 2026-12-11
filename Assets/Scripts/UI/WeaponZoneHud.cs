using System;
using System.Collections.Generic;
using Lockwork.Sim;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.UI;
using static RackAndRun.Weapon.WeaponHudKit;

namespace RackAndRun.UI
{
    /// <summary>
    /// Interface de la zone de l'arme (écran divisé) : cadre métallique riveté en pixel art, plaque d'identification
    /// en haut, console tactique munitions/chambre/action en bas, bandeaux d'incident et tiroir DEBUG en dev.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponZoneHud : MonoBehaviour
    {
        [SerializeField] private SplitScreenLayout _layout;
        [Tooltip("Thème visuel de la zone d'arme. Vide = palette boîte à munitions olive par défaut.")]
        [SerializeField] private WeaponZoneTheme _theme;

        [Header("Taille")]
        [Tooltip("Grossissement de tout ce qui est affiché ici (textes, boutons, tiroir de debug, panneau d'incidents). " +
                 "1 = tailles d'origine, prévues pour du 1080p. Lu au lancement.")]
        [SerializeField, Range(0.75f, 3f)] private float _uiScale = 1.6f;

        [Tooltip("Masque la plaque d'en-tête et la console du bas (ne laisse que le cadre autour de l'arme).")]
        [SerializeField] private bool _hidePanels;

        [Header("Debug")]
        [Tooltip("Ouvre le tiroir de debug dès le lancement.")]
        [SerializeField] private bool _debugOpenAtStart;
        [SerializeField] private float _debugPanelWidth = 300f;

        const float DebugMargin = 10f;
        const float DebugInnerMargin = 6f;
        const float DebugWeaponPanelHeight = 112f;
        const float DebugButtonWidth = 80f;
        const float DebugButtonHeight = 28f;

        WeaponZoneTheme _activeTheme;
        bool _ownsRuntimeTheme;
        WeaponZoneSprites _sprites;
        WeaponHudKit _kit;
        Font _zoneFontBold;
        Font _zoneFontRegular;
        bool _zoneBoldIsNative;

        Canvas _canvas;
        CanvasScaler _scaler;
        RectTransform _zoneRoot;
        float _appliedFraction = -1f;
        float _appliedEnd = -1f;
        float _appliedArtPixel = -1f;

        readonly List<Image> _pixelScaledImages = new List<Image>();

        RectTransform _headerRect;
        Text _weaponNameTxt;
        Text _modeTxt;
        Image _stateLedImg;
        RectTransform _stateLedRect;
        Text _stateTxt;
        RectTransform _stateTxtRect;

        RectTransform _dashboardRect;
        Text _feedLabelTxt;
        Text _ammoCountTxt;
        RectTransform _ammoTrackRect;
        RectTransform _ammoFillBoundsRect;
        RectTransform _ammoFillRect;
        Image _ammoFillImg;
        Image _chamberLedImg;
        RectTransform _chamberLedRect;
        Text _chamberTxt;
        RectTransform _chamberTxtRect;
        Image _actionAccentImg;
        RectTransform _actionAccentRect;
        Text _actionTxt;
        RectTransform _actionTxtRect;

        RectTransform _incidentBannerRect;
        RectTransform _incidentTitleRow;
        RectTransform _incidentHintRow;
        GameObject _incidentBannerGo;
        Text _incidentTitleTxt;
        Text _incidentHintTxt;

        RectTransform _clearedBannerRect;
        GameObject _clearedBannerGo;
        Text _clearedTxt;

        ButtonSlot _btnDebug;
        RectTransform _btnDebugRect;
        RectTransform _debugPanel;
        readonly List<ButtonSlot> _weaponBtns = new List<ButtonSlot>();
        readonly List<string> _weaponNames = new List<string>();
        ButtonSlot _btnView;
        MalfunctionDebugPanel _malfPanel;
        bool _debugOpen;

        public bool IsBuilt => _canvas;
        public bool IsDebugOpen => _debugOpen;
        public WeaponZoneTheme ActiveTheme => EnsureTheme();

        /// <summary>
        /// Rectangle écran (pixels) de la fenêtre intérieure libre, entre la plaque du haut, la console du bas
        /// et les bords du cadre : c'est là que l'arme est cadrée.
        /// </summary>
        public Rect WeaponWindowPixelRect
        {
            get
            {
                Rect zone = _layout ? _layout.WeaponZoneFullPixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
                // Échelle demandée au canvas, et non canvas.scaleFactor, que le CanvasScaler applique avec une frame de retard.
                float sf = CanvasScale;
                WeaponZoneTheme theme = EnsureTheme();
                float headerH = _hidePanels ? 0f : theme.HeaderHeight;
                float dashH = _hidePanels ? 0f : theme.DashboardHeight;

                float left = LeftBorderWidth * sf;
                float right = EdgeBorderWidth * sf;
                float top = (EdgeBorderWidth + headerH) * sf;
                float bottom = (EdgeBorderWidth + dashH) * sf;
                float w = Mathf.Max(8f, zone.width - left - right);
                float h = Mathf.Max(8f, zone.height - bottom - top);
                return new Rect(zone.xMin + left, zone.yMin + bottom, w, h);
            }
        }

        // Hauteur d'écran rapportée au 1080p, fois le grossissement demandé.
        float CanvasScale => Mathf.Clamp(Screen.height / 1080f, 0.4f, 3f) * Mathf.Max(0.5f, _uiScale);

        // Un pixel d'art du cadre tombe toujours sur un nombre entier de pixels écran pour éviter le scintillement.
        float ArtPixelCanvasUnits
        {
            get
            {
                float scale = CanvasScale;
                float target = EnsureTheme().ArtPixelSize;
                int screenPx = Mathf.Max(1, Mathf.RoundToInt(target * scale));
                return screenPx / scale;
            }
        }

        float LeftBorderWidth => WeaponZoneSprites.FrameLeftArtPx * ArtPixelCanvasUnits;
        float EdgeBorderWidth => WeaponZoneSprites.FrameEdgeArtPx * ArtPixelCanvasUnits;

        public void Init(
            IReadOnlyList<string> weaponNames,
            Action<int> onSelectWeapon,
            Action onCycleView,
            Action<DynamicMalfunctionPreset> onSetDynamicMode,
            Action onResetRisk,
            Action<MalfunctionType> onTriggerMalfunction)
        {
            if (_canvas) return;

            WeaponZoneTheme theme = EnsureTheme();
            WeaponHudKit.EnsureEventSystem();
            _kit = new WeaponHudKit();
            _sprites = new WeaponZoneSprites(theme);
            _zoneFontBold = WeaponHudKit.LoadFont(theme.CustomFont, theme.BoldFontNames, 32, out _zoneBoldIsNative);
            _zoneFontRegular = WeaponHudKit.LoadFont(theme.CustomFont, theme.RegularFontNames, 30, out _);

            BuildCanvas();
            if (!_hidePanels)
            {
                BuildHeader(theme);
                BuildDashboard(theme);
            }
            BuildBanners(theme);
            BuildFrame();
            // Le tiroir de debug change d'arme et déclenche des incidents : réservé à l'éditeur et aux builds de dev.
            if (Application.isEditor || Debug.isDebugBuild)
            {
                BuildDebug(weaponNames, onSelectWeapon, onCycleView, onSetDynamicMode, onResetRisk, onTriggerMalfunction);
                SetDebugOpen(_debugOpenAtStart);
            }

            ApplyLayout();
        }

        void OnDestroy()
        {
            _pixelScaledImages.Clear();
            _sprites?.Dispose();
            _sprites = null;
            _kit?.Dispose();
            _kit = null;
            if (_ownsRuntimeTheme && _activeTheme)
            {
                Destroy(_activeTheme);
                _activeTheme = null;
                _ownsRuntimeTheme = false;
            }
        }

        public bool IsPointerOverUi(Vector2 screenPos)
        {
            return _kit != null && _kit.IsPointerOverUi(screenPos);
        }

        WeaponZoneTheme EnsureTheme()
        {
            if (_activeTheme) return _activeTheme;
            if (_theme)
            {
                _activeTheme = _theme;
                _ownsRuntimeTheme = false;
            }
            else
            {
                _activeTheme = ScriptableObject.CreateInstance<WeaponZoneTheme>();
                _ownsRuntimeTheme = true;
            }
            return _activeTheme;
        }

        void BuildCanvas()
        {
            var go = new GameObject("WeaponZone_HUD_Canvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            _canvas.pixelPerfect = false;

            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = CanvasScale;

            go.AddComponent<GraphicRaycaster>();

            _zoneRoot = MakeRect("WeaponZone", _canvas.transform, new Vector2(0.64f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
        }

        void BuildHeader(WeaponZoneTheme theme)
        {
            if (theme.HeaderHeight <= 0f) return;

            Image plate = MakeSlicedImage("WeaponHeaderPlate", _zoneRoot, _sprites.PlatePanel, fillCenter: true);
            _headerRect = plate.rectTransform;
            _headerRect.anchorMin = new Vector2(0f, 1f);
            _headerRect.anchorMax = Vector2.one;

            RectTransform content = MakeRect("Content", _headerRect, Vector2.zero, Vector2.one,
                new Vector2(theme.PanelPaddingX + 2f, theme.PanelPaddingY),
                new Vector2(-(theme.PanelPaddingX + 2f), -theme.PanelPaddingY));

            RectTransform nameBox = MakeRect("WeaponNameBox", content, new Vector2(0f, 0f), new Vector2(0.45f, 1f),
                Vector2.zero, new Vector2(-4f, 0f));
            _weaponNameTxt = CreateZoneText("WeaponNameTxt", nameBox, theme.WeaponTitleMin, theme.WeaponTitleMax, true, theme.TextMain, TextAnchor.MiddleLeft);

            // Cartouche encastrée pour le mode de tir (AUTO / SEMI / SÛRETÉ / FEU).
            Image modeBox = MakeSlicedImage("ModeBadge", content, _sprites.RecessedBox, fillCenter: true);
            SetAnchors(modeBox.rectTransform, new Vector2(0.46f, 0.08f), new Vector2(0.71f, 0.92f), Vector2.zero, Vector2.zero);
            RectTransform modePad = MakeRect("ModePad", modeBox.rectTransform, Vector2.zero, Vector2.one, new Vector2(5f, 2f), new Vector2(-5f, -2f));
            _modeTxt = CreateZoneText("ModeTxt", modePad, theme.BadgeMin, theme.BadgeMax, true, theme.TextAmmo, TextAnchor.MiddleCenter);

            // Cartouche encastrée pour l'état de l'arme, avec voyant lumineux pixel art.
            Image stateBox = MakeSlicedImage("StateBadge", content, _sprites.RecessedBox, fillCenter: true);
            SetAnchors(stateBox.rectTransform, new Vector2(0.73f, 0.08f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero);

            _stateLedImg = MakeSimpleImage("StateLed", stateBox.rectTransform, _sprites.IndicatorLed, theme.StateReady);
            _stateLedRect = _stateLedImg.rectTransform;
            _stateLedRect.anchorMin = new Vector2(0f, 0.5f);
            _stateLedRect.anchorMax = new Vector2(0f, 0.5f);
            _stateLedRect.pivot = new Vector2(0f, 0.5f);

            _stateTxtRect = MakeRect("StateTxtBox", stateBox.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 2f), new Vector2(-5f, -2f));
            _stateTxt = CreateZoneText("StateTxt", _stateTxtRect, theme.BadgeMin, theme.BadgeMax, true, theme.StateReady, TextAnchor.MiddleCenter);
        }

        void BuildDashboard(WeaponZoneTheme theme)
        {
            if (theme.DashboardHeight <= 0f) return;

            Image plate = MakeSlicedImage("WeaponDashboard", _zoneRoot, _sprites.PlatePanel, fillCenter: true);
            _dashboardRect = plate.rectTransform;
            _dashboardRect.anchorMin = Vector2.zero;
            _dashboardRect.anchorMax = new Vector2(1f, 0f);

            RectTransform content = MakeRect("Content", _dashboardRect, Vector2.zero, Vector2.one,
                new Vector2(theme.PanelPaddingX + 2f, theme.PanelPaddingY + 1f),
                new Vector2(-(theme.PanelPaddingX + 2f), -(theme.PanelPaddingY + 1f)));

            // Bloc munitions (haut gauche) : libellé, gros compteur laiton et jauge segmentée.
            Image ammoBox = MakeSlicedImage("AmmoModule", content, _sprites.RecessedBox, fillCenter: true);
            SetAnchors(ammoBox.rectTransform, new Vector2(0f, 0.39f), new Vector2(0.61f, 1f), Vector2.zero, new Vector2(-3f, 0f));

            RectTransform ammoInner = MakeRect("AmmoInner", ammoBox.rectTransform, Vector2.zero, Vector2.one,
                new Vector2(7f, 5f), new Vector2(-7f, -4f));

            RectTransform feedRow = MakeRect("FeedLabelRow", ammoInner, new Vector2(0f, 0.48f), new Vector2(0.44f, 1f), Vector2.zero, Vector2.zero);
            _feedLabelTxt = CreateZoneText("FeedLabelTxt", feedRow, theme.MicroLabelMin, theme.MicroLabelMax, true, theme.TextLabel, TextAnchor.MiddleLeft);

            RectTransform countRow = MakeRect("AmmoCountRow", ammoInner, new Vector2(0.42f, 0.44f), Vector2.one, Vector2.zero, Vector2.zero);
            _ammoCountTxt = CreateZoneText("AmmoCountTxt", countRow, theme.AmmoCountMin, theme.AmmoCountMax, true, theme.TextAmmo, TextAnchor.MiddleRight);

            Image trackImg = MakeSlicedImage("AmmoBarTrack", ammoInner, _sprites.AmmoTrack, fillCenter: true);
            _ammoTrackRect = trackImg.rectTransform;
            _ammoTrackRect.anchorMin = new Vector2(0f, 0f);
            _ammoTrackRect.anchorMax = new Vector2(1f, 0f);
            _ammoTrackRect.pivot = new Vector2(0.5f, 0f);
            _ammoTrackRect.anchoredPosition = Vector2.zero;

            _ammoFillBoundsRect = MakeRect("AmmoFillBounds", _ammoTrackRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _ammoFillImg = MakeTiledImage("AmmoBarFill", _ammoFillBoundsRect, _sprites.AmmoTick, theme.AmmoBarFill);
            _ammoFillRect = _ammoFillImg.rectTransform;
            _ammoFillRect.anchorMin = Vector2.zero;
            _ammoFillRect.anchorMax = Vector2.one;
            _ammoFillRect.offsetMin = Vector2.zero;
            _ammoFillRect.offsetMax = Vector2.zero;

            // Bloc chambre (haut droite) : état de la chambre bien séparé du compteur chargeur.
            Image chamberBox = MakeSlicedImage("ChamberModule", content, _sprites.RecessedBox, fillCenter: true);
            SetAnchors(chamberBox.rectTransform, new Vector2(0.61f, 0.39f), Vector2.one, new Vector2(3f, 0f), Vector2.zero);

            RectTransform chInner = MakeRect("ChamberInner", chamberBox.rectTransform, Vector2.zero, Vector2.one,
                new Vector2(6f, 4f), new Vector2(-6f, -4f));

            RectTransform chTitleRow = MakeRect("ChamberTitleRow", chInner, new Vector2(0f, 0.54f), Vector2.one, Vector2.zero, Vector2.zero);
            Text chTitle = CreateZoneText("ChamberTitleTxt", chTitleRow, theme.MicroLabelMin, theme.MicroLabelMax, true, theme.TextLabel, TextAnchor.MiddleCenter);
            chTitle.text = "CHAMBRE";

            RectTransform chValRow = MakeRect("ChamberValueRow", chInner, Vector2.zero, new Vector2(1f, 0.54f), Vector2.zero, Vector2.zero);
            _chamberLedImg = MakeSimpleImage("ChamberLed", chValRow, _sprites.IndicatorLed, theme.TextAmmo);
            _chamberLedRect = _chamberLedImg.rectTransform;
            _chamberLedRect.anchorMin = new Vector2(0f, 0.5f);
            _chamberLedRect.anchorMax = new Vector2(0f, 0.5f);
            _chamberLedRect.pivot = new Vector2(0f, 0.5f);

            _chamberTxtRect = MakeRect("ChamberTxtBox", chValRow, Vector2.zero, Vector2.one, new Vector2(14f, 0f), Vector2.zero);
            _chamberTxt = CreateZoneText("ChamberTxt", _chamberTxtRect, theme.BadgeMin, theme.BadgeMax, true, theme.TextAmmo, TextAnchor.MiddleCenter);

            // Bandeau action / survol (bas) : grande lisibilité pour l'aide à la manipulation.
            Image actionBox = MakeSlicedImage("ActionModule", content, _sprites.RecessedBox, fillCenter: true);
            SetAnchors(actionBox.rectTransform, Vector2.zero, new Vector2(1f, 0.34f), Vector2.zero, Vector2.zero);

            _actionAccentImg = MakeSolidImage("ActionAccent", actionBox.rectTransform, theme.ActionAccentIdle);
            _actionAccentRect = _actionAccentImg.rectTransform;
            _actionAccentRect.anchorMin = Vector2.zero;
            _actionAccentRect.anchorMax = new Vector2(0f, 1f);
            _actionAccentRect.pivot = new Vector2(0f, 0.5f);

            _actionTxtRect = MakeRect("ActionTxtBox", actionBox.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-7f, -2f));
            _actionTxt = CreateZoneText("ActionTxt", _actionTxtRect, theme.ActionMin, theme.ActionMax, true, theme.TextSecondary, TextAnchor.MiddleLeft);
        }

        void BuildBanners(WeaponZoneTheme theme)
        {
            Image incImg = MakeSlicedImage("IncidentBanner", _zoneRoot, _sprites.IncidentBanner, fillCenter: true);
            _incidentBannerRect = incImg.rectTransform;
            _incidentBannerRect.anchorMin = new Vector2(0f, 1f);
            _incidentBannerRect.anchorMax = new Vector2(1f, 1f);
            _incidentBannerRect.pivot = new Vector2(0.5f, 1f);
            _incidentBannerGo = _incidentBannerRect.gameObject;

            int titleMin = Mathf.Min(theme.BannerMin + 1, theme.BannerMax);
            int hintMax = Mathf.Max(theme.BannerMin, theme.BannerMax - 1);

            _incidentTitleRow = MakeRect("TitleRow", _incidentBannerRect, new Vector2(0f, 0.50f), new Vector2(1f, 0.94f), Vector2.zero, Vector2.zero);
            _incidentTitleTxt = CreateZoneText("TitleTxt", _incidentTitleRow, titleMin, theme.BannerMax, true, theme.IncidentTitle, TextAnchor.MiddleCenter);

            _incidentHintRow = MakeRect("HintRow", _incidentBannerRect, new Vector2(0f, 0.06f), new Vector2(1f, 0.50f), Vector2.zero, Vector2.zero);
            _incidentHintTxt = CreateZoneText("HintTxt", _incidentHintRow, theme.BannerMin, hintMax, true, theme.TextMain, TextAnchor.MiddleCenter);
            _incidentBannerGo.SetActive(false);

            Image clrImg = MakeSlicedImage("ClearedBanner", _zoneRoot, _sprites.ClearedBanner, fillCenter: true);
            _clearedBannerRect = clrImg.rectTransform;
            _clearedBannerRect.anchorMin = new Vector2(0f, 1f);
            _clearedBannerRect.anchorMax = new Vector2(1f, 1f);
            _clearedBannerRect.pivot = new Vector2(0.5f, 1f);
            _clearedBannerGo = _clearedBannerRect.gameObject;

            RectTransform clrRow = MakeRect("ClearedRow", _clearedBannerRect, Vector2.zero, Vector2.one,
                new Vector2(12f, 4f), new Vector2(-12f, -4f));
            _clearedTxt = CreateZoneText("ClearedTxt", clrRow, titleMin, theme.BannerMax, true, theme.ClearedText, TextAnchor.MiddleCenter);
            _clearedBannerGo.SetActive(false);
        }

        // Placé après l'en-tête et la console pour que le châssis métallique les encadre par l'extérieur.
        void BuildFrame()
        {
            Image frameImg = MakeSlicedImage("WeaponZoneFrame", _zoneRoot, _sprites.Frame, fillCenter: false);
            RectTransform rt = frameImg.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Text CreateZoneText(string name, Transform parent, int minSize, int maxSize, bool bold, Color color, TextAnchor align)
        {
            Font font = bold ? _zoneFontBold : _zoneFontRegular;
            bool forceBold = bold && !_zoneBoldIsNative;
            Text txt = WeaponHudKit.CreateText(name, parent, "", maxSize, font, forceBold, color, align, Vector2.zero, Vector2.zero);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = minSize;
            txt.resizeTextMaxSize = maxSize;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            // Empêche BestFit de passer sur deux lignes : il réduit légèrement la taille pour tenir sur une seule ligne.
            txt.lineSpacing = 3f;

            WeaponZoneTheme theme = EnsureTheme();
            if (theme.TextShadow.a > 0f && theme.TextShadowOffset != Vector2.zero)
            {
                var shadow = txt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = theme.TextShadow;
                shadow.effectDistance = theme.TextShadowOffset;
            }
            return txt;
        }

        void BuildDebug(
            IReadOnlyList<string> weaponNames,
            Action<int> onSelectWeapon,
            Action onCycleView,
            Action<DynamicMalfunctionPreset> onSetDynamicMode,
            Action onResetRisk,
            Action<MalfunctionType> onTriggerMalfunction)
        {
            _btnDebug = _kit.CreateButton("BtnDebug", _zoneRoot, "DEBUG", DebugButtonWidth, DebugButtonHeight, 13, () => SetDebugOpen(!_debugOpen));
            _btnDebugRect = (RectTransform)_btnDebug.Button.transform;
            _btnDebugRect.anchorMin = _btnDebugRect.anchorMax = _btnDebugRect.pivot = Vector2.one;
            _btnDebugRect.sizeDelta = new Vector2(DebugButtonWidth, DebugButtonHeight);
            _kit.RegisterBlockingRect(_btnDebugRect);

            // Le tiroir s'ouvre à gauche de la zone de l'arme pour ne pas masquer l'arme pendant les tests.
            var anchor = new Vector2(0.64f, 1f);
            _debugPanel = _kit.CreatePanel("DebugWeaponPanel", _canvas.transform, ColPanelBg, ColPanelBorder,
                anchor, anchor, Vector2.one, new Vector2(-DebugMargin, -DebugMargin), new Vector2(_debugPanelWidth, DebugWeaponPanelHeight), blocksPointer: true);

            var vlg = _debugPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 12);
            vlg.spacing = 7f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var hdr = MakeRow("Header", _debugPanel, 20f);
            _kit.CreateText("HdrTxt", hdr, "DEBUG : ARME ET VUE", 13, true, ColTextMain, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);

            var weaponRow = MakeRow("WeaponRow", _debugPanel, 28f);
            var wh = weaponRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            wh.spacing = 5f;
            wh.childControlWidth = true;
            wh.childControlHeight = true;
            wh.childForceExpandWidth = true;
            wh.childForceExpandHeight = true;

            _weaponBtns.Clear();
            _weaponNames.Clear();
            int count = weaponNames != null ? weaponNames.Count : 0;
            for (int i = 0; i < count; i++)
            {
                int idx = i;
                string label = string.IsNullOrEmpty(weaponNames[i]) ? $"Arme {i + 1}" : weaponNames[i];
                _weaponNames.Add(label);
                _weaponBtns.Add(_kit.CreateButton($"WeaponBtn_{i}", weaponRow, label, 60f, 28f, 12, () => onSelectWeapon?.Invoke(idx)));
            }

            var viewRow = MakeRow("ViewRow", _debugPanel, 28f);
            var vh = viewRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            vh.childControlWidth = true;
            vh.childControlHeight = true;
            vh.childForceExpandWidth = true;
            vh.childForceExpandHeight = true;
            _btnView = _kit.CreateButton("BtnView", viewRow, "Vue : Coupe", 120f, 28f, 12, () => onCycleView?.Invoke());

            _malfPanel = new MalfunctionDebugPanel(_kit, _canvas.transform,
                anchor, Vector2.one, new Vector2(-DebugMargin, -DebugMargin - DebugWeaponPanelHeight - 8f), _debugPanelWidth,
                onSetDynamicMode, onResetRisk, onTriggerMalfunction);
        }

        void SetDebugOpen(bool open)
        {
            _debugOpen = open;
            if (_debugPanel && _debugPanel.gameObject.activeSelf != open) _debugPanel.gameObject.SetActive(open);
            _malfPanel?.SetVisible(open);
            SetButtonVisual(_btnDebug, "DEBUG", open, false);
        }

        void ApplyLayout()
        {
            if (!_canvas) return;

            float scale = CanvasScale;
            if (Mathf.Abs(_scaler.scaleFactor - scale) > 0.0005f) _scaler.scaleFactor = scale;

            float artPx = ArtPixelCanvasUnits;
            if (Mathf.Abs(artPx - _appliedArtPixel) > 0.0005f)
            {
                _appliedArtPixel = artPx;
                ApplyPixelScale(artPx);
            }

            // Pendant que la zone de l'arme glisse (tutoriel), le cadre garde sa largeur et déborde à droite.
            float split = _layout && Screen.width > 0 ? _layout.SplitPixelX / Screen.width : 0.64f;
            float end = _layout && Screen.width > 0 ? split + _layout.FullWeaponZoneWidth / Screen.width : 1f;
            if (Mathf.Abs(split - _appliedFraction) < 0.0001f && Mathf.Abs(end - _appliedEnd) < 0.0001f) return;
            _appliedFraction = split;
            _appliedEnd = end;

            _zoneRoot.anchorMin = new Vector2(split, 0f);
            _zoneRoot.anchorMax = new Vector2(end, 1f);
            _zoneRoot.offsetMin = Vector2.zero;
            _zoneRoot.offsetMax = Vector2.zero;

            SetAnchorX(_debugPanel, split);
            if (_malfPanel != null) SetAnchorX(_malfPanel.Root, split);
        }

        void ApplyPixelScale(float artPx)
        {
            float ppuMultiplier = 1f / artPx;
            for (int i = 0; i < _pixelScaledImages.Count; i++)
            {
                if (_pixelScaledImages[i]) _pixelScaledImages[i].pixelsPerUnitMultiplier = ppuMultiplier;
            }

            WeaponZoneTheme theme = EnsureTheme();
            float left = WeaponZoneSprites.FrameLeftArtPx * artPx;
            float edge = WeaponZoneSprites.FrameEdgeArtPx * artPx;
            float headerH = _hidePanels ? 0f : theme.HeaderHeight;
            float dashH = _hidePanels ? 0f : theme.DashboardHeight;

            if (_headerRect)
            {
                // Chevauche le liseré intérieur du cadre sur 1 pixel d'art pour éviter une double bordure.
                _headerRect.offsetMin = new Vector2(left - artPx, -(edge + headerH));
                _headerRect.offsetMax = new Vector2(-(edge - artPx), -(edge - artPx));
            }

            if (_stateLedRect)
            {
                float led = 6f * artPx;
                _stateLedRect.sizeDelta = new Vector2(led, led);
                _stateLedRect.anchoredPosition = new Vector2(5f, 0f);
                if (_stateTxtRect)
                {
                    _stateTxtRect.offsetMin = new Vector2(5f + led + 3f, 2f);
                    _stateTxtRect.offsetMax = new Vector2(-4f, -2f);
                }
            }

            if (_dashboardRect)
            {
                _dashboardRect.offsetMin = new Vector2(left - artPx, edge - artPx);
                _dashboardRect.offsetMax = new Vector2(-(edge - artPx), edge + dashH);
            }

            if (_ammoTrackRect)
            {
                // Hauteur exacte : 2 px bordure haut + 6 px cartouche + 2 px bordure bas (pas de répétition verticale).
                _ammoTrackRect.sizeDelta = new Vector2(0f, 10f * artPx);
                if (_ammoFillBoundsRect)
                {
                    float inset = 2f * artPx;
                    _ammoFillBoundsRect.offsetMin = new Vector2(inset, inset);
                    _ammoFillBoundsRect.offsetMax = new Vector2(-inset, -inset);
                }
            }

            if (_chamberLedRect)
            {
                float led = 5f * artPx;
                _chamberLedRect.sizeDelta = new Vector2(led, led);
                _chamberLedRect.anchoredPosition = new Vector2(2f, 0f);
                if (_chamberTxtRect)
                {
                    _chamberTxtRect.offsetMin = new Vector2(2f + led + 3f, 0f);
                    _chamberTxtRect.offsetMax = Vector2.zero;
                }
            }

            if (_actionAccentRect)
            {
                float accentW = 3f * artPx;
                float inset = 2f * artPx;
                _actionAccentRect.offsetMin = new Vector2(inset, inset);
                _actionAccentRect.offsetMax = new Vector2(inset + accentW, -inset);
                if (_actionTxtRect)
                {
                    _actionTxtRect.offsetMin = new Vector2(inset + accentW + 6f, 2f);
                    _actionTxtRect.offsetMax = new Vector2(-7f, -2f);
                }
            }

            float topWindowEdge = edge + headerH;
            float bannerTop = topWindowEdge + (_btnDebugRect ? theme.BannerTopOffsetDebug : theme.BannerTopOffset);
            float bannerLeft = left + theme.BannerMarginX;
            float bannerRight = -(edge + theme.BannerMarginX);

            if (_incidentBannerRect)
            {
                _incidentBannerRect.offsetMin = new Vector2(bannerLeft, -bannerTop - theme.IncidentBannerHeight);
                _incidentBannerRect.offsetMax = new Vector2(bannerRight, -bannerTop);
                float stripePad = (WeaponZoneSprites.IncidentStripeArtPx + 3f) * artPx;
                if (_incidentTitleRow)
                {
                    _incidentTitleRow.offsetMin = new Vector2(stripePad, 0f);
                    _incidentTitleRow.offsetMax = new Vector2(-stripePad, 0f);
                }
                if (_incidentHintRow)
                {
                    _incidentHintRow.offsetMin = new Vector2(stripePad, 0f);
                    _incidentHintRow.offsetMax = new Vector2(-stripePad, 0f);
                }
            }

            if (_clearedBannerRect)
            {
                _clearedBannerRect.offsetMin = new Vector2(bannerLeft, -bannerTop - theme.ClearedBannerHeight);
                _clearedBannerRect.offsetMax = new Vector2(bannerRight, -bannerTop);
            }

            if (_btnDebugRect)
            {
                _btnDebugRect.anchoredPosition = new Vector2(-(edge + DebugInnerMargin), -(topWindowEdge + DebugInnerMargin));
            }
        }

        static void SetAnchorX(RectTransform rt, float x)
        {
            if (!rt) return;
            Vector2 pos = rt.anchoredPosition;
            rt.anchorMin = new Vector2(x, rt.anchorMin.y);
            rt.anchorMax = new Vector2(x, rt.anchorMax.y);
            rt.anchoredPosition = pos;
        }

        /// <summary>
        /// À appeler chaque frame par le contrôleur de la zone d'arme : met à jour la plaque d'en-tête,
        /// la console munitions/chambre/action, les bandeaux d'incident et le tiroir de debug.
        /// </summary>
        public void Sync(RackRunWeapon active, int activeIndex, CutawayMode cutMode, string hoverLabel)
        {
            if (!_canvas) return;
            ApplyLayout();
            if (!active)
            {
                if (_incidentBannerGo && _incidentBannerGo.activeSelf) _incidentBannerGo.SetActive(false);
                if (_clearedBannerGo && _clearedBannerGo.activeSelf) _clearedBannerGo.SetActive(false);
                return;
            }

            SyncHeader(active);
            SyncDashboard(active, hoverLabel);
            SyncBanners(active);

            if (!_debugOpen) return;

            for (int i = 0; i < _weaponBtns.Count; i++)
                SetButtonVisual(_weaponBtns[i], _weaponNames[i], i == activeIndex, false);

            string cutLabel = cutMode == CutawayMode.Solid ? "Vue : Pleine"
                : cutMode == CutawayMode.XRay ? "Vue : Rayons X"
                : "Vue : Coupe";
            SetButtonVisual(_btnView, cutLabel, cutMode != CutawayMode.Solid, false);

            _malfPanel.Sync(active);
        }

        void SyncHeader(RackRunWeapon active)
        {
            if (!_weaponNameTxt) return;
            WeaponZoneTheme theme = EnsureTheme();

            _weaponNameTxt.text = FormatWeaponName(active.WeaponDisplayName);

            string mode = active.ModeLabel;
            _modeTxt.text = mode;
            _modeTxt.color = mode == "SÛRETÉ" ? theme.StateIncident : theme.TextAmmo;

            WeaponState state = active.State;
            Color stateColor = state == WeaponState.Malfunction ? theme.StateIncident
                : state == WeaponState.Firing ? theme.StateFiring
                : (state == WeaponState.Reloading || state == WeaponState.Manipulating) ? theme.StateBusy
                : theme.StateReady;

            _stateTxt.text = GetShortStateLabel(state);
            _stateTxt.color = stateColor;
            if (_stateLedImg) _stateLedImg.color = stateColor;
        }

        void SyncDashboard(RackRunWeapon active, string hoverLabel)
        {
            if (!_ammoCountTxt) return;
            WeaponZoneTheme theme = EnsureTheme();
            IMechanism mech = active.Action;

            bool isTube = mech != null && mech.FeedKind == FeedKind.Tube;
            _feedLabelTxt.text = isTube ? "TUBE" : "CHARGEUR";

            string ammoLabel = active.AmmoLabel ?? "";
            bool magRemoved = ammoLabel.IndexOf("RETIRÉ", StringComparison.Ordinal) >= 0;
            bool magUnseated = ammoLabel.IndexOf("MAL ENGAGÉ", StringComparison.Ordinal) >= 0;
            int rounds = mech != null ? mech.MagRounds : 0;
            int capacity = mech != null ? mech.MagCapacity : 0;
            float ratio = (!magRemoved && capacity > 0) ? Mathf.Clamp01(rounds / (float)capacity) : 0f;
            bool isLow = magRemoved || magUnseated || capacity == 0 || ratio <= theme.AmmoLowThreshold;

            if (magRemoved)
            {
                _ammoCountTxt.text = "RETIRÉ";
                _ammoCountTxt.color = theme.StateIncident;
            }
            else if (magUnseated)
            {
                _ammoCountTxt.text = $"{rounds}/{capacity} !";
                _ammoCountTxt.color = theme.StateIncident;
            }
            else
            {
                _ammoCountTxt.text = $"{rounds} / {capacity}";
                _ammoCountTxt.color = isLow ? theme.AmmoBarLow : theme.TextAmmo;
            }

            if (_ammoFillRect && _ammoFillImg)
            {
                _ammoFillRect.anchorMax = new Vector2(ratio, 1f);
                _ammoFillImg.color = isLow ? theme.AmmoBarLow : theme.AmmoBarFill;
            }

            Chamber chamber = mech != null ? mech.Chamber : Chamber.Empty;
            if (chamber == Chamber.Live)
            {
                _chamberTxt.text = "CHAMBRÉE";
                _chamberTxt.color = theme.TextAmmo;
                if (_chamberLedImg) _chamberLedImg.color = theme.StateReady;
            }
            else if (chamber == Chamber.Spent)
            {
                _chamberTxt.text = "DOUILLE";
                _chamberTxt.color = theme.StateIncident;
                if (_chamberLedImg) _chamberLedImg.color = theme.StateIncident;
            }
            else
            {
                _chamberTxt.text = "VIDE";
                _chamberTxt.color = theme.TextLabel;
                if (_chamberLedImg) _chamberLedImg.color = theme.TextLabel;
            }

            if (!string.IsNullOrEmpty(hoverLabel))
            {
                _actionTxt.text = $"\u25B8 {FormatHoverLabel(hoverLabel)}";
                _actionTxt.color = theme.TextMain;
                if (_actionAccentImg) _actionAccentImg.color = theme.ActionAccentHover;
            }
            else if (active.ActiveMalfunction != MalfunctionType.None)
            {
                _actionTxt.text = $"\u25B8 {FormatIncidentTitle(active)}";
                _actionTxt.color = theme.IncidentTitle;
                if (_actionAccentImg) _actionAccentImg.color = theme.ActionAccentAlert;
            }
            else if (active.IsPassiveRiskActive && !string.IsNullOrEmpty(active.PassiveRiskReason))
            {
                _actionTxt.text = $"\u25B8 {StripParenthetical(active.PassiveRiskReason)}";
                _actionTxt.color = theme.StateFiring;
                if (_actionAccentImg) _actionAccentImg.color = theme.ActionAccentAlert;
            }
            else
            {
                _actionTxt.text = $"\u25B8 {StripParenthetical(active.ActionStateLabel)}";
                _actionTxt.color = theme.TextSecondary;
                if (_actionAccentImg) _actionAccentImg.color = theme.ActionAccentIdle;
            }
        }

        void SyncBanners(RackRunWeapon active)
        {
            bool hasIncident = active.ActiveMalfunction != MalfunctionType.None;
            if (_incidentBannerGo && _incidentBannerGo.activeSelf != hasIncident)
                _incidentBannerGo.SetActive(hasIncident);
            if (hasIncident && _incidentTitleTxt && _incidentHintTxt)
            {
                _incidentTitleTxt.text = FormatIncidentTitle(active);
                _incidentHintTxt.text = FormatIncidentHint(active);
            }

            bool showCleared = !hasIncident && active.LastClearedTimer > 0f && !string.IsNullOrEmpty(active.LastClearedNotice);
            if (_clearedBannerGo && _clearedBannerGo.activeSelf != showCleared)
                _clearedBannerGo.SetActive(showCleared);
            if (showCleared && _clearedTxt)
                _clearedTxt.text = StripParenthetical(active.LastClearedNotice);
        }

        static string FormatWeaponName(string raw)
        {
            return StripParenthetical(raw).ToUpperInvariant();
        }

        static string FormatIncidentTitle(RackRunWeapon active)
        {
            string shortName = RackRunWeapon.GetMalfunctionShortName(active.ActiveMalfunction);
            return shortName.Replace("(", "").Replace(")", "").ToUpperInvariant();
        }

        static string FormatIncidentHint(RackRunWeapon active)
        {
            bool isTube = active.Action != null && active.Action.FeedKind == FeedKind.Tube;
            string hint = active.IncidentHint ?? "";
            switch (active.ActiveMalfunction)
            {
                case MalfunctionType.Dud:
                    return isTube ? "Pomper pour éjecter" : "Réarmer pour éjecter";
                case MalfunctionType.OutOfBattery:
                    return active is M16InteractiveWeapon ? "Pousser l'assistance" : "Pousser la culasse";
                case MalfunctionType.UnseatedMag:
                    return hint.IndexOf("verrouillé", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "Chargeur OK · Réarmer"
                        : "Taper le chargeur puis réarmer";
                case MalfunctionType.Stovepipe:
                    return isTube ? "Pomper ou sortir la douille" : "Réarmer ou sortir la douille";
                case MalfunctionType.DoubleFeed:
                    if (hint.IndexOf("1/3", StringComparison.Ordinal) >= 0) return "1/3 · Bloquer culasse ouverte";
                    if (hint.IndexOf("2/3", StringComparison.Ordinal) >= 0) return "2/3 · Retirer le chargeur";
                    if (hint.IndexOf("3/3", StringComparison.Ordinal) >= 0) return "3/3 · Sortir la cartouche";
                    return "Sortir la cartouche coincée";
                case MalfunctionType.ShortStroke:
                    return "Pomper à fond";
                case MalfunctionType.TubeDoubleFeed:
                    return "Repousser ou sortir la cartouche";
                default:
                    return StripParenthetical(hint);
            }
        }

        static string FormatHoverLabel(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            bool hasHoldTip = raw.IndexOf("Clic D", StringComparison.OrdinalIgnoreCase) >= 0;
            string clean = raw;
            int bracket = clean.IndexOf("   [", StringComparison.Ordinal);
            if (bracket > 0) clean = clean.Substring(0, bracket);

            clean = StripParenthetical(clean);
            clean = clean.Replace(" — Cliquer pour ", " · ")
                         .Replace(" — Glisser pour ", " · ")
                         .Replace(" — ", " · ");

            if (hasHoldTip) clean += " · Clic D : bloquer";
            return clean;
        }

        static string StripParenthetical(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int idx = text.IndexOf('(');
            return (idx > 0 ? text.Substring(0, idx) : text).Trim();
        }

        static string GetShortStateLabel(WeaponState state)
        {
            switch (state)
            {
                case WeaponState.Firing: return "TIR";
                case WeaponState.Reloading: return "RECHARG.";
                case WeaponState.Malfunction: return "INCIDENT";
                case WeaponState.Manipulating: return "MANIP.";
                default: return "PRÊTE";
            }
        }

        static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        static void SetAnchors(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        Image MakeSlicedImage(string name, Transform parent, Sprite sprite, bool fillCenter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.fillCenter = fillCenter;
            img.color = Color.white;
            img.raycastTarget = false;
            _pixelScaledImages.Add(img);
            return img;
        }

        Image MakeTiledImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Tiled;
            img.color = color;
            img.raycastTarget = false;
            _pixelScaledImages.Add(img);
            return img;
        }

        static Image MakeSimpleImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Image MakeSolidImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}

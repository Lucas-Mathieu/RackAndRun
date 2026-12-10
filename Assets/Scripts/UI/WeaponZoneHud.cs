using System;
using System.Collections.Generic;
using RackRun.Weapons;
using UnityEngine;
using UnityEngine.UI;
using static RackRun.Weapons.WeaponHudKit;

namespace RackAndRun.UI
{
    /// <summary>
    /// Interface de la zone de l'arme (écran divisé) : barre d'état en bas de la zone (arme, mode, état,
    /// munitions, action / survol), bandeau d'alerte d'incident de tir en haut de la zone, trait de séparation
    /// et bouton DEBUG ouvrant le changement d'arme et le panneau d'incidents.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponZoneHud : MonoBehaviour
    {
        [SerializeField] private SplitScreenLayout _layout;

        [Header("Taille")]
        [Tooltip("Grossissement de tout ce qui est affiché ici (textes, boutons, tiroir de debug, panneau d'incidents). " +
                 "1 = tailles d'origine, prévues pour du 1080p. Lu au lancement.")]
        [SerializeField, Range(0.75f, 3f)] private float _uiScale = 1.6f;

        [Header("Barre d'infos de l'arme (pixels de référence à 1080p, avant grossissement)")]
        [Tooltip("Hauteur de la barre d'infos en bas de la zone de l'arme. 0 = masquée.")]
        [SerializeField, Min(0f)] private float _placeholderHeight = 60f;
        [SerializeField] private Color _statusBgColor = new Color(0.06f, 0.08f, 0.105f, 0.92f);

        [Header("Séparation des zones")]
        [SerializeField] private float _dividerWidth = 2f;
        [SerializeField] private Color _dividerColor = new Color(0.20f, 0.20f, 0.22f, 1f);

        [Header("Debug")]
        [Tooltip("Ouvre le tiroir de debug dès le lancement.")]
        [SerializeField] private bool _debugOpenAtStart;
        [SerializeField] private float _debugPanelWidth = 300f;

        const float DebugMargin = 10f;
        const float DebugWeaponPanelHeight = 112f;
        const float DebugButtonWidth = 80f;
        const float DebugButtonHeight = 28f;
        const float BannerTopOffset = 44f;
        const float IncidentBannerHeight = 56f;
        const float ClearedBannerHeight = 30f;

        static readonly Color ColStateReady = new Color(0.55f, 0.96f, 0.68f, 1f);
        static readonly Color ColStateIncident = new Color(1.0f, 0.45f, 0.28f, 1f);

        WeaponHudKit _kit;
        Canvas _canvas;
        CanvasScaler _scaler;
        RectTransform _zoneRoot;
        float _appliedFraction = -1f;

        // Barre d'état en bas de la zone d'arme
        Text _weaponModeTxt;
        Text _stateTxt;
        Text _ammoTxt;
        Text _detailTxt;

        // Bandeaux d'incident / résolution en haut de la zone d'arme
        GameObject _incidentBannerGo;
        Text _incidentTitleTxt;
        Text _incidentHintTxt;
        GameObject _clearedBannerGo;
        Text _clearedTxt;

        ButtonSlot _btnDebug;
        RectTransform _debugPanel;
        readonly List<ButtonSlot> _weaponBtns = new List<ButtonSlot>();
        readonly List<string> _weaponNames = new List<string>();
        ButtonSlot _btnView;
        MalfunctionDebugPanel _malfPanel;
        bool _debugOpen;

        public bool IsBuilt => _canvas;
        public bool IsDebugOpen => _debugOpen;

        /// <summary>
        /// Rectangle écran (pixels) de la partie libre de la zone, au-dessus de l'emplacement réservé :
        /// c'est là que l'arme doit être cadrée.
        /// </summary>
        public Rect WeaponWindowPixelRect
        {
            get
            {
                Rect zone = _layout ? _layout.WeaponZonePixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
                // Échelle imposée au canvas (et non canvas.scaleFactor, appliqué avec une frame de retard par le CanvasScaler)
                float sf = CanvasScale;
                float left = _dividerWidth * sf;
                float bottom = _placeholderHeight * sf;
                float w = Mathf.Max(8f, zone.width - left);
                float h = Mathf.Max(8f, zone.height - bottom);
                return new Rect(zone.xMin + left, zone.yMin + bottom, w, h);
            }
        }

        /// <summary>Échelle du canvas : la hauteur d'écran rapportée au 1080p, fois le grossissement demandé.</summary>
        float CanvasScale => Mathf.Clamp(Screen.height / 1080f, 0.4f, 3f) * Mathf.Max(0.5f, _uiScale);

        public void Init(
            IReadOnlyList<string> weaponNames,
            Action<int> onSelectWeapon,
            Action onCycleView,
            Action<DynamicMalfunctionPreset> onSetDynamicMode,
            Action onResetRisk,
            Action<MalfunctionType> onTriggerMalfunction)
        {
            if (_canvas) return;

            WeaponHudKit.EnsureEventSystem();
            _kit = new WeaponHudKit();

            BuildCanvas();
            BuildStatusBar();
            BuildBanners();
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
            _kit?.Dispose();
        }

        public bool IsPointerOverUi(Vector2 screenPos)
        {
            return _kit != null && _kit.IsPointerOverUi(screenPos);
        }

        // ------------------------------------------------------------------ Construction

        void BuildCanvas()
        {
            var go = new GameObject("WeaponZone_HUD_Canvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            _canvas.pixelPerfect = false;

            // Tout est exprimé en pixels de référence 1080p, puis mis à l'échelle avec la hauteur d'écran et le grossissement
            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = CanvasScale;

            go.AddComponent<GraphicRaycaster>();

            _zoneRoot = MakeRect("WeaponZone", _canvas.transform, new Vector2(0.64f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
        }

        void BuildStatusBar()
        {
            // Trait qui sépare la zone de jeu de la zone de l'arme
            MakeImage("Divider", _zoneRoot, _dividerColor, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(_dividerWidth, 0f));

            if (_placeholderHeight <= 0f) return;

            // Barre d'infos de l'arme en bas de la zone (ne bloque pas le pointeur si un objet passe devant)
            Image bar = MakeImage("WeaponStatusBar", _zoneRoot, _statusBgColor, Vector2.zero, new Vector2(1f, 0f),
                new Vector2(_dividerWidth, 0f), new Vector2(0f, _placeholderHeight));
            MakeImage("TopBorder", bar.rectTransform, ColPanelBorder, new Vector2(0f, 1f), Vector2.one,
                new Vector2(0f, -1f), Vector2.zero);

            RectTransform topLeft = MakeRect("WeaponModeRow", bar.rectTransform, new Vector2(0f, 0.64f), new Vector2(0.68f, 0.96f),
                new Vector2(8f, 0f), new Vector2(-4f, 0f));
            _weaponModeTxt = CreateFitText("WeaponModeTxt", topLeft, 8, 11, true, ColTextMain, TextAnchor.MiddleLeft);

            RectTransform topRight = MakeRect("StateRow", bar.rectTransform, new Vector2(0.68f, 0.64f), new Vector2(1f, 0.96f),
                new Vector2(4f, 0f), new Vector2(-8f, 0f));
            _stateTxt = CreateFitText("StateTxt", topRight, 8, 11, true, ColStateReady, TextAnchor.MiddleRight);

            RectTransform midRow = MakeRect("AmmoRow", bar.rectTransform, new Vector2(0f, 0.33f), new Vector2(1f, 0.65f),
                new Vector2(8f, 0f), new Vector2(-8f, 0f));
            _ammoTxt = CreateFitText("AmmoTxt", midRow, 8, 11, true, ColTextCyan, TextAnchor.MiddleLeft);

            RectTransform botRow = MakeRect("DetailRow", bar.rectTransform, new Vector2(0f, 0.03f), new Vector2(1f, 0.34f),
                new Vector2(8f, 0f), new Vector2(-8f, 0f));
            _detailTxt = CreateFitText("DetailTxt", botRow, 7, 10, false, ColTextSub, TextAnchor.MiddleLeft);
        }

        void BuildBanners()
        {
            // Bandeau d'incident de tir en haut de la zone de l'arme (sous le bouton DEBUG, ne bloque pas les clics)
            var inc = _kit.CreatePanel("IncidentBanner", _zoneRoot, ColIncidentBg, ColIncidentBdr,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, blocksPointer: false);
            inc.offsetMin = new Vector2(_dividerWidth + 8f, -BannerTopOffset - IncidentBannerHeight);
            inc.offsetMax = new Vector2(-8f, -BannerTopOffset);
            _incidentBannerGo = inc.gameObject;

            RectTransform titleRow = MakeRect("TitleRow", inc, new Vector2(0f, 0.50f), new Vector2(1f, 0.96f),
                new Vector2(8f, 0f), new Vector2(-8f, 0f));
            _incidentTitleTxt = CreateFitText("TitleTxt", titleRow, 8, 11, true, ColTextAmber, TextAnchor.MiddleCenter);

            RectTransform hintRow = MakeRect("HintRow", inc, new Vector2(0f, 0.04f), new Vector2(1f, 0.50f),
                new Vector2(8f, 0f), new Vector2(-8f, 0f));
            _incidentHintTxt = CreateFitText("HintTxt", hintRow, 7, 10, true, ColTextMain, TextAnchor.MiddleCenter);
            _incidentBannerGo.SetActive(false);

            // Bandeau de confirmation quand un incident vient d'être résolu
            var clr = _kit.CreatePanel("ClearedBanner", _zoneRoot, ColClearedBg, ColClearedBdr,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, blocksPointer: false);
            clr.offsetMin = new Vector2(_dividerWidth + 8f, -BannerTopOffset - ClearedBannerHeight);
            clr.offsetMax = new Vector2(-8f, -BannerTopOffset);
            _clearedBannerGo = clr.gameObject;
            _clearedTxt = CreateFitText("ClearedTxt", clr, 8, 11, true, ColStateReady, TextAnchor.MiddleCenter);
            _clearedTxt.rectTransform.offsetMin = new Vector2(8f, 2f);
            _clearedTxt.rectTransform.offsetMax = new Vector2(-8f, -2f);
            _clearedBannerGo.SetActive(false);
        }

        Text CreateFitText(string name, Transform parent, int minSize, int maxSize, bool bold, Color color, TextAnchor align)
        {
            Text txt = _kit.CreateText(name, parent, "", maxSize, bold, color, align, Vector2.zero, Vector2.zero);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = minSize;
            txt.resizeTextMaxSize = maxSize;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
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
            // Bouton DEBUG : coin haut droit de l'écran
            _btnDebug = _kit.CreateButton("BtnDebug", _zoneRoot, "DEBUG", DebugButtonWidth, DebugButtonHeight, 13, () => SetDebugOpen(!_debugOpen));
            var brt = (RectTransform)_btnDebug.Button.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = Vector2.one;
            brt.anchoredPosition = new Vector2(-DebugMargin, -DebugMargin);
            brt.sizeDelta = new Vector2(DebugButtonWidth, DebugButtonHeight);
            _kit.RegisterBlockingRect(brt);

            // Tiroir de debug : s'ouvre à gauche de la zone de l'arme pour ne pas masquer l'arme pendant les tests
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

            // Panneau d'incidents existant (mode dynamique, jauge de risque, déclenchement manuel), placé sous le tiroir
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

        // ------------------------------------------------------------------ Mise à jour

        void ApplyLayout()
        {
            if (!_canvas) return;

            float scale = CanvasScale;
            if (Mathf.Abs(_scaler.scaleFactor - scale) > 0.0005f) _scaler.scaleFactor = scale;

            float fraction = _layout ? _layout.EffectiveWeaponZoneFraction : 0.36f;
            if (Mathf.Abs(fraction - _appliedFraction) < 0.0001f) return;
            _appliedFraction = fraction;

            float split = 1f - fraction;
            _zoneRoot.anchorMin = new Vector2(split, 0f);
            _zoneRoot.anchorMax = Vector2.one;
            _zoneRoot.offsetMin = Vector2.zero;
            _zoneRoot.offsetMax = Vector2.zero;

            SetAnchorX(_debugPanel, split);
            if (_malfPanel != null) SetAnchorX(_malfPanel.Root, split);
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
        /// À appeler chaque frame par le contrôleur de la zone d'arme : met à jour la barre d'infos de l'arme,
        /// les bandeaux d'incident de tir et, s'il est ouvert, le tiroir de debug.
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

            SyncStatusBar(active, hoverLabel);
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

        void SyncStatusBar(RackRunWeapon active, string hoverLabel)
        {
            if (!_weaponModeTxt) return;

            _weaponModeTxt.text = $"{active.WeaponDisplayName}  |  {active.ModeLabel}";

            WeaponState state = active.State;
            _stateTxt.text = $"État : {RackRunWeapon.GetStateLabel(state)}";
            _stateTxt.color = state == WeaponState.Malfunction ? ColStateIncident
                : state == WeaponState.Firing ? ColTextAmber
                : (state == WeaponState.Reloading || state == WeaponState.Manipulating) ? ColTextCyan
                : ColStateReady;

            _ammoTxt.text = active.AmmoLabel;

            if (!string.IsNullOrEmpty(hoverLabel))
            {
                _detailTxt.text = hoverLabel;
                _detailTxt.color = ColTextMain;
            }
            else if (active.ActiveMalfunction != MalfunctionType.None)
            {
                _detailTxt.text = $"Incident : {RackRunWeapon.GetMalfunctionShortName(active.ActiveMalfunction)}";
                _detailTxt.color = ColTextAmber;
            }
            else if (active.IsPassiveRiskActive && !string.IsNullOrEmpty(active.PassiveRiskReason))
            {
                _detailTxt.text = $"{active.ActionStateLabel}  |  {active.PassiveRiskReason}";
                _detailTxt.color = ColTextAmber;
            }
            else
            {
                _detailTxt.text = active.ActionStateLabel;
                _detailTxt.color = ColTextSub;
            }
        }

        void SyncBanners(RackRunWeapon active)
        {
            bool hasIncident = active.ActiveMalfunction != MalfunctionType.None;
            if (_incidentBannerGo && _incidentBannerGo.activeSelf != hasIncident)
                _incidentBannerGo.SetActive(hasIncident);
            if (hasIncident && _incidentTitleTxt && _incidentHintTxt)
            {
                _incidentTitleTxt.text = "INCIDENT : " + active.IncidentTitle;
                _incidentHintTxt.text = active.IncidentHint;
            }

            bool showCleared = !hasIncident && active.LastClearedTimer > 0f && !string.IsNullOrEmpty(active.LastClearedNotice);
            if (_clearedBannerGo && _clearedBannerGo.activeSelf != showCleared)
                _clearedBannerGo.SetActive(showCleared);
            if (showCleared && _clearedTxt)
                _clearedTxt.text = active.LastClearedNotice;
        }

        // ------------------------------------------------------------------ Aides de construction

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

        /// <summary>Rectangle de couleur unie purement décoratif (ne bloque jamais le pointeur).</summary>
        static Image MakeImage(string name, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}

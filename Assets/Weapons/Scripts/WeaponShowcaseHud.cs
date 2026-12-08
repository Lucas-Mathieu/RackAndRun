using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static RackRun.Weapons.WeaponHudKit;

namespace RackRun.Weapons
{
    /// <summary>
    /// Crisp, native-resolution uGUI HUD (ScreenSpaceOverlay, post-AA, supersampled OS TrueType font,
    /// crisp 1px bordered 9-sliced panels) replacing blurry legacy OnGUI.
    /// 100% mouse-only and fully localized in French.
    /// </summary>
    public sealed class WeaponShowcaseHud : MonoBehaviour
    {
        Canvas _canvas;
        CanvasScaler _scaler;
        RectTransform _canvasRect;
        int _lastScreenW;
        int _lastScreenH;
        WeaponHudKit _kit;
        MalfunctionDebugPanel _malfPanel;

        // Callbacks into WeaponMouseInteractor
        Action<int> _onSelectWeapon;
        Action _onFlipSide;
        Action _onCycleView;
        Action _onCycleSpeed;
        Action _onResetView;
        Action _onCycleBg;
        Action _onToggleMalfunctions;
        Action<DynamicMalfunctionPreset> _onSetDynamicMode;
        Action _onResetRisk;
        Action<MalfunctionType> _onTriggerMalfunction;

        // Dynamic UI references
        readonly List<ButtonSlot> _weaponBtns = new List<ButtonSlot>();
        ButtonSlot _btnFlip, _btnView, _btnSpeed, _btnResetView, _btnBg, _btnMalfToggle;

        GameObject _incidentBannerGo;
        Text _incidentTitleTxt, _incidentHintTxt;
        GameObject _clearedBannerGo;
        Text _clearedTxt;

        Text _statusLine1, _statusLine2, _statusLine3;

        RectTransform _tooltipRect;
        GameObject _tooltipGo;
        Text _tooltipTxt;

        public void Init(
            Action<int> onSelectWeapon,
            Action onFlipSide,
            Action onCycleView,
            Action onCycleSpeed,
            Action onResetView,
            Action onCycleBg,
            Action onToggleMalfunctions,
            Action<DynamicMalfunctionPreset> onSetDynamicMode,
            Action onResetRisk,
            Action<MalfunctionType> onTriggerMalfunction)
        {
            _onSelectWeapon = onSelectWeapon;
            _onFlipSide = onFlipSide;
            _onCycleView = onCycleView;
            _onCycleSpeed = onCycleSpeed;
            _onResetView = onResetView;
            _onCycleBg = onCycleBg;
            _onToggleMalfunctions = onToggleMalfunctions;
            _onSetDynamicMode = onSetDynamicMode;
            _onResetRisk = onResetRisk;
            _onTriggerMalfunction = onTriggerMalfunction;

            WeaponHudKit.EnsureEventSystem();
            _kit = new WeaponHudKit();
            BuildCanvas();
        }

        void OnDestroy()
        {
            _kit?.Dispose();
        }

        void BuildCanvas()
        {
            var go = new GameObject("RackRun_HUD_Canvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            _canvas.pixelPerfect = false; // texte rastérisé à sa taille affichée (WeaponHudKit.CreateText) ; panneaux alignés au pixel

            // ConstantPixelSize ensures native 1:1 pixels at 1080p, scales cleanly on 1440p/4K or narrow Editor Game views
            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            UpdateCanvasScale();

            go.AddComponent<GraphicRaycaster>();
            _canvasRect = go.GetComponent<RectTransform>();

            BuildTopBar();
            BuildBanners();
            _malfPanel = new MalfunctionDebugPanel(_kit, _canvas.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -66f), 268f,
                _onSetDynamicMode, _onResetRisk, _onTriggerMalfunction);
            BuildStatusBar();
            BuildTooltip();
        }

        void UpdateCanvasScale()
        {
            if (!_scaler) return;
            if (Screen.width == _lastScreenW && Screen.height == _lastScreenH) return;
            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;

            float resScale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            float dpiScale = Screen.dpi > 135f ? Mathf.Round(Screen.dpi / 96f * 2f) * 0.5f : 1f;
            float scale = Mathf.Max(1f, resScale, dpiScale);
            // If Game View is narrower than our top bar (~1090px), scale down gently so zero buttons clip off-screen
            float fitW = (Screen.width - 24f) / 1110f;
            float fitH = (Screen.height - 24f) / 620f;
            scale = Mathf.Min(scale, Mathf.Min(fitW, fitH));
            _scaler.scaleFactor = Mathf.Clamp(scale, 0.65f, 2.0f);
        }

        void BuildTopBar()
        {
            var bar = _kit.CreatePanel("TopBar", _canvas.transform, ColPanelBg, ColPanelBorder,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -12f), new Vector2(100f, 44f), blocksPointer: true);

            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 7, 7);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var csf = bar.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            // Weapon buttons (rebuilt dynamically in SyncWeapons)
            _weaponBtns.Clear();
            string[] defaultNames = { "M16A3", "M16A2", "Glock 17", "M590A1" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var slot = _kit.CreateButton($"WeaponBtn_{i}", bar, defaultNames[i], 82f, 30f, 13, () => _onSelectWeapon?.Invoke(idx));
                slot.Bg.color = Color.white;
                _weaponBtns.Add(slot);
            }

            // Thin divider
            var div = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            div.transform.SetParent(bar, false);
            div.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.16f);
            var dle = div.GetComponent<LayoutElement>();
            dle.preferredWidth = 1f;
            dle.preferredHeight = 22f;

            _btnFlip = _kit.CreateButton("BtnFlip", bar, "Inverser côté", 104f, 30f, 13, () => _onFlipSide?.Invoke());
            _btnView = _kit.CreateButton("BtnView", bar, "Vue : Coupe", 122f, 30f, 13, () => _onCycleView?.Invoke());
            _btnSpeed = _kit.CreateButton("BtnSpeed", bar, "Vitesse : 1.0x", 112f, 30f, 13, () => _onCycleSpeed?.Invoke());
            _btnResetView = _kit.CreateButton("BtnReset", bar, "Réinit. vue", 94f, 30f, 13, () => _onResetView?.Invoke());
            _btnBg = _kit.CreateButton("BtnBg", bar, "Fond : Studio", 112f, 30f, 13, () => _onCycleBg?.Invoke());
            _btnMalfToggle = _kit.CreateButton("BtnMalf", bar, "Incidents : ON", 118f, 30f, 13, () => _onToggleMalfunctions?.Invoke());

            _btnFlip.Bg.color = _btnView.Bg.color = _btnSpeed.Bg.color = _btnResetView.Bg.color = _btnBg.Bg.color = _btnMalfToggle.Bg.color = Color.white;
        }

        void BuildBanners()
        {
            // Incident Alert Banner (top-center)
            var inc = _kit.CreatePanel("IncidentBanner", _canvas.transform, ColIncidentBg, ColIncidentBdr,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-60f, -66f), new Vector2(680f, 62f), blocksPointer: false);
            _incidentBannerGo = inc.gameObject;

            var tRow = new GameObject("TitleRow", typeof(RectTransform));
            tRow.transform.SetParent(inc, false);
            var trt = tRow.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0.52f); trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = new Vector2(12f, 0f); trt.offsetMax = new Vector2(-12f, -4f);
            _incidentTitleTxt = _kit.CreateText("Title", tRow.transform, "", 15, true, ColTextAmber, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);

            var hRow = new GameObject("HintRow", typeof(RectTransform));
            hRow.transform.SetParent(inc, false);
            var hrt = hRow.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 0f); hrt.anchorMax = new Vector2(1f, 0.52f);
            hrt.offsetMin = new Vector2(12f, 4f); hrt.offsetMax = new Vector2(-12f, 0f);
            _incidentHintTxt = _kit.CreateText("Hint", hRow.transform, "", 13, true, ColTextMain, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            _incidentBannerGo.SetActive(false);

            // Cleared Notice Banner
            var clr = _kit.CreatePanel("ClearedBanner", _canvas.transform, ColClearedBg, ColClearedBdr,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-60f, -66f), new Vector2(390f, 38f), blocksPointer: false);
            _clearedBannerGo = clr.gameObject;
            _clearedTxt = _kit.CreateText("ClearedText", clr, "", 14, true, new Color(0.62f, 1.0f, 0.76f, 1f), TextAnchor.MiddleCenter, new Vector2(10f, 0f), new Vector2(10f, 0f));
            _clearedBannerGo.SetActive(false);
        }

        void BuildStatusBar()
        {
            var bar = _kit.CreatePanel("StatusBar", _canvas.transform, ColPanelBg, ColPanelBorder,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(12f, 12f), new Vector2(688f, 78f), blocksPointer: true);

            var r1 = new GameObject("Line1", typeof(RectTransform));
            r1.transform.SetParent(bar, false);
            var rt1 = r1.GetComponent<RectTransform>();
            rt1.anchorMin = new Vector2(0f, 0.64f); rt1.anchorMax = new Vector2(1f, 0.96f);
            rt1.offsetMin = new Vector2(12f, 0f); rt1.offsetMax = new Vector2(-12f, 0f);
            _statusLine1 = _kit.CreateText("T1", r1.transform, "", 14, true, ColTextMain, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);

            var r2 = new GameObject("Line2", typeof(RectTransform));
            r2.transform.SetParent(bar, false);
            var rt2 = r2.GetComponent<RectTransform>();
            rt2.anchorMin = new Vector2(0f, 0.34f); rt2.anchorMax = new Vector2(1f, 0.64f);
            rt2.offsetMin = new Vector2(12f, 0f); rt2.offsetMax = new Vector2(-12f, 0f);
            _statusLine2 = _kit.CreateText("T2", r2.transform, "", 13, true, ColTextMain, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);

            var r3 = new GameObject("Line3", typeof(RectTransform));
            r3.transform.SetParent(bar, false);
            var rt3 = r3.GetComponent<RectTransform>();
            rt3.anchorMin = new Vector2(0f, 0.04f); rt3.anchorMax = new Vector2(1f, 0.34f);
            rt3.offsetMin = new Vector2(12f, 0f); rt3.offsetMax = new Vector2(-12f, 0f);
            _statusLine3 = _kit.CreateText("T3", r3.transform,
                "Souris : Clic G / Glisser pièces et munitions  |  Clic D Pivoter (appui en armant : bloquer ouvert)  |  Molette Zoom",
                11, false, ColTextSub, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
        }

        void BuildTooltip()
        {
            _tooltipRect = _kit.CreatePanel("CursorTooltip", _canvas.transform,
                new Color(0.05f, 0.07f, 0.095f, 0.95f), ColPanelBorder,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                Vector2.zero, new Vector2(220f, 30f), blocksPointer: false);
            _tooltipGo = _tooltipRect.gameObject;
            _tooltipTxt = _kit.CreateText("TipTxt", _tooltipRect, "", 13, true, ColTextMain, TextAnchor.MiddleLeft, new Vector2(10f, 0f), new Vector2(10f, 0f));
            _tooltipGo.SetActive(false);
        }

        public bool IsPointerOverHud(Vector2 screenMousePos)
        {
            return _kit.IsPointerOverUi(screenMousePos);
        }

        public void Sync(
            RackRunWeapon active,
            int activeIndex,
            CutawayMode cutMode,
            string speedLabel,
            int speedIdx,
            string bgLabel,
            bool bgActive,
            bool showMalfunctions,
            string tooltipText,
            Vector2 mouseScreenPos)
        {
            if (!active || !_canvas) return;
            UpdateCanvasScale();

            // Keep top-center banners clear of the right-side malfunction drawer when it is open
            float bannerX = showMalfunctions ? -72f : 0f;
            var incRt = _incidentBannerGo.GetComponent<RectTransform>();
            if (Mathf.Abs(incRt.anchoredPosition.x - bannerX) > 0.5f)
            {
                incRt.anchoredPosition = new Vector2(bannerX, -66f);
                _clearedBannerGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(bannerX, -66f);
            }

            // Sync weapon selection buttons
            for (int i = 0; i < _weaponBtns.Count; i++)
            {
                bool has = i < RackRunWeapon.All.Count;
                _weaponBtns[i].Button.gameObject.SetActive(has);
                if (!has) continue;
                var w = RackRunWeapon.All[i];
                string shortName = w.WeaponDisplayName.Contains("A3") ? "M16A3"
                    : w.WeaponDisplayName.Contains("A2") ? "M16A2"
                    : w.WeaponDisplayName.Contains("Glock") ? "Glock 17"
                    : "M590A1";
                SetButtonVisual(_weaponBtns[i], shortName, i == activeIndex, false);
            }

            string cutLabel = cutMode == CutawayMode.Solid ? "Vue : Pleine"
                : cutMode == CutawayMode.XRay ? "Vue : Rayons X"
                : "Vue : Coupe";
            SetButtonVisual(_btnView, cutLabel, cutMode != CutawayMode.Solid, false);
            SetButtonVisual(_btnSpeed, "Vitesse : " + speedLabel, speedIdx > 0, false);
            SetButtonVisual(_btnBg, bgLabel, bgActive, false);
            SetButtonVisual(_btnMalfToggle, showMalfunctions ? "Incidents : ON" : "Incidents", false, showMalfunctions);

            // Incident & Cleared banners
            bool hasIncident = active.ActiveMalfunction != MalfunctionType.None;
            if (_incidentBannerGo.activeSelf != hasIncident) _incidentBannerGo.SetActive(hasIncident);
            if (hasIncident)
            {
                _incidentTitleTxt.text = "INCIDENT : " + active.IncidentTitle;
                _incidentHintTxt.text = active.IncidentHint;
            }

            bool showCleared = !hasIncident && active.LastClearedTimer > 0f && !string.IsNullOrEmpty(active.LastClearedNotice);
            if (_clearedBannerGo.activeSelf != showCleared) _clearedBannerGo.SetActive(showCleared);
            if (showCleared) _clearedTxt.text = active.LastClearedNotice;

            // Malfunctions panel
            _malfPanel.SetVisible(showMalfunctions);
            if (showMalfunctions) _malfPanel.Sync(active);

            // Bottom status card
            _statusLine1.text = $"{active.WeaponDisplayName}  |  État : {RackRunWeapon.GetStateLabel(active.State)}  |  Mode : {active.ModeLabel}  |  {active.ActionStateLabel}";
            _statusLine2.text = active.AmmoLabel;

            // Floating crisp tooltip
            bool hasTip = !string.IsNullOrEmpty(tooltipText);
            if (_tooltipGo.activeSelf != hasTip) _tooltipGo.SetActive(hasTip);
            if (hasTip)
            {
                if (_tooltipTxt.text != tooltipText)
                {
                    _tooltipTxt.text = tooltipText;
                    float prefW = Mathf.Clamp(_tooltipTxt.preferredWidth + 24f, 120f, 680f);
                    _tooltipRect.sizeDelta = new Vector2(Mathf.Round(prefW), 30f);
                }
                float sf = _canvas.scaleFactor > 0.01f ? _canvas.scaleFactor : 1f;
                Vector2 canvasPos = mouseScreenPos / sf;
                Vector2 canvasSize = _canvasRect.rect.size;
                float tx = Mathf.Round(Mathf.Clamp(canvasPos.x + 18f, 8f, canvasSize.x - _tooltipRect.sizeDelta.x - 10f));
                float ty = Mathf.Round(Mathf.Clamp(canvasPos.y + 18f, 10f, canvasSize.y - _tooltipRect.sizeDelta.y - 60f));
                _tooltipRect.anchoredPosition = new Vector2(tx, ty);
            }
        }
    }
}

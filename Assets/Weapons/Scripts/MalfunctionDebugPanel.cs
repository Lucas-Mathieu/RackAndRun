using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static RackRun.Weapons.WeaponHudKit;

namespace RackRun.Weapons
{
    /// <summary>
    /// Panneau de test « INCIDENTS ET RISQUE » : mode dynamique (Désact. / Normal / Jungle), jauge de risque,
    /// remise à zéro et déclenchement manuel de chaque incident supporté par l'arme active.
    /// Extrait de WeaponShowcaseHud pour être réutilisé tel quel par le HUD de l'écran divisé.
    /// </summary>
    public sealed class MalfunctionDebugPanel
    {
        sealed class MalfBtnEntry
        {
            public MalfunctionType Type;
            public ButtonSlot Slot;
        }

        readonly WeaponHudKit _kit;
        readonly Action<MalfunctionType> _onTriggerMalfunction;
        readonly float _width;

        readonly GameObject _panelGo;
        readonly RectTransform _panelRect;
        readonly ButtonSlot _btnDynOff, _btnDynNormal, _btnDynJungle, _btnZeroRisk;
        readonly Text _riskLabelTxt;
        readonly Image _riskFillImg;
        readonly RectTransform _listRoot;
        readonly List<MalfBtnEntry> _malfBtns = new List<MalfBtnEntry>();
        RackRunWeapon _builtFor;

        public RectTransform Root => _panelRect;
        public bool IsVisible => _panelGo.activeSelf;

        public MalfunctionDebugPanel(
            WeaponHudKit kit,
            Transform parent,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 pos,
            float width,
            Action<DynamicMalfunctionPreset> onSetDynamicMode,
            Action onResetRisk,
            Action<MalfunctionType> onTriggerMalfunction)
        {
            _kit = kit;
            _width = width;
            _onTriggerMalfunction = onTriggerMalfunction;

            _panelRect = kit.CreatePanel("MalfunctionPanel", parent, ColPanelBg, ColPanelBorder,
                anchor, anchor, pivot, pos, new Vector2(width, 320f), blocksPointer: true);
            _panelGo = _panelRect.gameObject;

            var vlg = _panelGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 12);
            vlg.spacing = 7f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = _panelGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // En-tête
            var hdr = MakeRow("Header", _panelRect, 20f);
            kit.CreateText("HdrTxt", hdr, "INCIDENTS ET RISQUE", 13, true, ColTextMain, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);

            // Ligne du mode dynamique (Désact. / Normal / Jungle)
            var dynRow = MakeRow("DynRow", _panelRect, 28f);
            var dh = dynRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            dh.spacing = 5f;
            dh.childControlWidth = true;
            dh.childControlHeight = true;
            dh.childForceExpandWidth = true;
            dh.childForceExpandHeight = true;
            _btnDynOff = kit.CreateButton("DynOff", dynRow, "Désact.", 74f, 28f, 12, () => onSetDynamicMode?.Invoke(DynamicMalfunctionPreset.Off));
            _btnDynNormal = kit.CreateButton("DynNorm", dynRow, "Normal", 74f, 28f, 12, () => onSetDynamicMode?.Invoke(DynamicMalfunctionPreset.Normal));
            _btnDynJungle = kit.CreateButton("DynJung", dynRow, "Jungle", 74f, 28f, 12, () => onSetDynamicMode?.Invoke(DynamicMalfunctionPreset.JungleMud));

            // Texte du risque + bouton RÀZ
            var riskRow = MakeRow("RiskRow", _panelRect, 22f);
            var rh = riskRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rh.spacing = 6f;
            rh.childControlWidth = true;
            rh.childControlHeight = true;
            rh.childForceExpandWidth = false;
            rh.childForceExpandHeight = true;

            var riskTxtBox = new GameObject("RiskLabelBox", typeof(RectTransform), typeof(LayoutElement));
            riskTxtBox.transform.SetParent(riskRow, false);
            var rle = riskTxtBox.GetComponent<LayoutElement>();
            rle.flexibleWidth = 1f;
            rle.minWidth = 120f;
            _riskLabelTxt = kit.CreateText("RiskLbl", riskTxtBox.transform, "Risque : 0,0 %", 12, false, ColTextSub, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);

            _btnZeroRisk = kit.CreateButton("BtnZero", riskRow, "RÀZ", 46f, 22f, 11, () => onResetRisk?.Invoke());
            _btnZeroRisk.Button.GetComponent<LayoutElement>().minWidth = 46f;

            // Jauge de risque
            var barBgGo = new GameObject("RiskBarBg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            barBgGo.transform.SetParent(_panelRect, false);
            barBgGo.GetComponent<LayoutElement>().preferredHeight = 10f;
            var barBgImg = barBgGo.GetComponent<Image>();
            barBgImg.sprite = kit.RoundedSprite;
            barBgImg.type = Image.Type.Sliced;
            barBgImg.color = ColBarBg;
            barBgImg.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBgGo.transform, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _riskFillImg = fillGo.GetComponent<Image>();
            _riskFillImg.sprite = kit.RoundedSprite;
            _riskFillImg.type = Image.Type.Sliced;
            _riskFillImg.color = ColBarWarn;
            _riskFillImg.raycastTarget = false;

            // Sous-titre
            var subHdr = MakeRow("SubHdr", _panelRect, 18f);
            kit.CreateText("SubTxt", subHdr, "Déclencher un incident (test) :", 12, false, ColTextSub, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);

            // Conteneur des boutons de déclenchement propres à l'arme (son VerticalLayoutGroup remonte sa hauteur préférée au parent)
            var listGo = new GameObject("MalfList", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listGo.transform.SetParent(_panelRect, false);
            _listRoot = listGo.GetComponent<RectTransform>();
            var lv = listGo.GetComponent<VerticalLayoutGroup>();
            lv.spacing = 6f;
            lv.childControlWidth = true;
            lv.childControlHeight = true;
            lv.childForceExpandWidth = true;
            lv.childForceExpandHeight = false;
        }

        public void SetVisible(bool visible)
        {
            if (_panelGo.activeSelf != visible) _panelGo.SetActive(visible);
        }

        /// <summary>Met à jour le mode, la jauge et les boutons pour l'arme active (à appeler tant que le panneau est visible).</summary>
        public void Sync(RackRunWeapon active)
        {
            if (!active) return;
            if (_builtFor != active)
                RebuildMalfunctionButtons(active);

            var dm = active.MalfunctionConfig.DynamicMode;
            SetButtonVisual(_btnDynOff, "Désact.", dm == DynamicMalfunctionPreset.Off, false);
            SetButtonVisual(_btnDynNormal, "Normal", dm == DynamicMalfunctionPreset.Normal, false);
            SetButtonVisual(_btnDynJungle, "Jungle", false, dm == DynamicMalfunctionPreset.JungleMud);

            float risk = active.CurrentMalfunctionRisk;
            float maxRisk = Mathf.Max(0.05f, active.MalfunctionConfig.MaxRisk);
            string riskTxt = $"Risque : {risk * 100f:F1} %";
            if (active.IsPassiveRiskActive && dm != DynamicMalfunctionPreset.Off)
                riskTxt += " (+Cache ouvert !)";
            _riskLabelTxt.text = riskTxt;

            float norm = Mathf.Clamp01(risk / maxRisk);
            var frt = _riskFillImg.rectTransform;
            frt.anchorMax = new Vector2(norm, 1f);
            _riskFillImg.color = risk > 0.30f ? ColBarDanger : ColBarWarn;

            for (int i = 0; i < _malfBtns.Count; i++)
            {
                var mb = _malfBtns[i];
                SetButtonVisual(mb.Slot, RackRunWeapon.GetMalfunctionShortName(mb.Type), false, active.ActiveMalfunction == mb.Type);
            }
        }

        void RebuildMalfunctionButtons(RackRunWeapon weapon)
        {
            _builtFor = weapon;
            for (int i = _listRoot.childCount - 1; i >= 0; i--)
            {
                var child = _listRoot.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            _malfBtns.Clear();

            var supported = weapon.SupportedMalfunctions;
            for (int i = 0; i < supported.Length; i++)
            {
                var mt = supported[i];
                var slot = _kit.CreateButton($"Malf_{mt}", _listRoot, RackRunWeapon.GetMalfunctionShortName(mt), _width - 28f, 28f, 13, () => _onTriggerMalfunction?.Invoke(mt));
                _malfBtns.Add(new MalfBtnEntry { Type = mt, Slot = slot });
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panelRect);
        }
    }
}

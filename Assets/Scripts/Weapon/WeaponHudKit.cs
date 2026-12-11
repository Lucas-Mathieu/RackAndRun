using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Briques uGUI partagées par les HUD d'arme (vitrine et écran divisé) : palette, polices système,
    /// sprites arrondis 9-slice générés en code, panneaux, textes et boutons. Les deux HUD ont ainsi le même rendu.
    /// </summary>
    public sealed class WeaponHudKit : IDisposable
    {
        // Ardoise sombre à fort contraste, lisible sur fond clair comme sur fond sombre.
        public static readonly Color ColPanelBg     = new Color(0.06f, 0.08f, 0.105f, 0.90f);
        public static readonly Color ColPanelBorder = new Color(0.28f, 0.35f, 0.44f, 0.85f);
        public static readonly Color ColBtnIdle     = new Color(0.14f, 0.18f, 0.23f, 0.95f);
        public static readonly Color ColBtnHover    = new Color(0.22f, 0.28f, 0.36f, 0.98f);
        public static readonly Color ColBtnActive   = new Color(0.09f, 0.34f, 0.44f, 0.98f);
        public static readonly Color ColBtnWarn     = new Color(0.48f, 0.21f, 0.06f, 0.96f);
        public static readonly Color ColBtnWarnHov  = new Color(0.62f, 0.28f, 0.08f, 0.98f);
        public static readonly Color ColTextMain    = new Color(0.95f, 0.97f, 0.99f, 1f);
        public static readonly Color ColTextSub     = new Color(0.73f, 0.80f, 0.88f, 1f);
        public static readonly Color ColTextCyan    = new Color(0.42f, 0.97f, 1.0f, 1f);
        public static readonly Color ColTextAmber   = new Color(1.0f, 0.86f, 0.42f, 1f);
        public static readonly Color ColIncidentBg  = new Color(0.36f, 0.08f, 0.06f, 0.95f);
        public static readonly Color ColIncidentBdr = new Color(0.95f, 0.38f, 0.18f, 0.95f);
        public static readonly Color ColClearedBg   = new Color(0.07f, 0.30f, 0.16f, 0.95f);
        public static readonly Color ColClearedBdr  = new Color(0.32f, 0.88f, 0.52f, 0.95f);
        public static readonly Color ColBarBg       = new Color(0.09f, 0.12f, 0.16f, 1f);
        public static readonly Color ColBarWarn     = new Color(0.96f, 0.64f, 0.14f, 1f);
        public static readonly Color ColBarDanger   = new Color(0.96f, 0.24f, 0.15f, 1f);

        public sealed class ButtonSlot
        {
            public Button Button;
            public Image Bg;
            public Text Label;
            public bool Initialized;
            public bool IsActive;
            public bool IsWarn;
        }

        Font _fontRegular;
        Font _fontBold;
        bool _boldIsNativeFace;
        Texture2D _fillTex;
        Texture2D _bdrTex;
        Sprite _spriteRounded;
        Sprite _spriteBorder;

        // Panneaux interactifs : ils bloquent le pointeur même avant le premier tick de l'EventSystem.
        readonly List<RectTransform> _blockingRects = new List<RectTransform>();

        public Sprite RoundedSprite => _spriteRounded;
        public Sprite BorderSprite => _spriteBorder;

        public WeaponHudKit()
        {
            LoadCrispFonts();
            BuildRoundedSprites();
        }

        public void Dispose()
        {
            if (_spriteRounded) UnityEngine.Object.Destroy(_spriteRounded);
            if (_spriteBorder) UnityEngine.Object.Destroy(_spriteBorder);
            if (_fillTex) UnityEngine.Object.Destroy(_fillTex);
            if (_bdrTex) UnityEngine.Object.Destroy(_bdrTex);
            _blockingRects.Clear();
        }

        public static void EnsureEventSystem()
        {
            var es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (!es)
            {
                var go = new GameObject("RackRun_EventSystem");
                es = go.AddComponent<EventSystem>();
            }
#if ENABLE_INPUT_SYSTEM
            if (!es.GetComponent<InputSystemUIInputModule>())
            {
                var old = es.GetComponent<StandaloneInputModule>();
                if (old) UnityEngine.Object.Destroy(old);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
#else
            if (!es.GetComponent<StandaloneInputModule>())
                es.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        public static Font LoadFont(Font customFont, string[] familyNames, int size, out bool isNativeBold)
        {
            if (customFont != null)
            {
                isNativeBold = false;
                return customFont;
            }

            Font loaded = null;
            isNativeBold = false;
            if (familyNames != null && familyNames.Length > 0)
            {
                try
                {
                    loaded = Font.CreateDynamicFontFromOSFont(familyNames, size);
                    isNativeBold = loaded != null && (loaded.name.Contains("Semibold") || loaded.name.Contains("SemiBold") || loaded.name.Contains("Bold"));
                }
                catch
                {
                    loaded = null;
                    isNativeBold = false;
                }
            }

            return loaded ? loaded : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        void LoadCrispFonts()
        {
            _fontBold = LoadFont(null, new[] { "Segoe UI Semibold", "Segoe UI Bold", "Arial Bold", "Segoe UI", "Arial" }, 32, out _boldIsNativeFace);
            _fontRegular = LoadFont(null, new[] { "Segoe UI", "Arial" }, 30, out _);
        }

        void BuildRoundedSprites()
        {
            // Rectangle arrondi anti-aliasé 64x64 (rayon 10 px), découpé en 9-slice pour les fonds et les bordures de 1 px.
            const int sz = 64;
            const float rad = 10f;
            _fillTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _bdrTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var fp = new Color32[sz * sz];
            var bp = new Color32[sz * sz];
            float half = sz * 0.5f;

            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float px = Mathf.Abs(x + 0.5f - half) - (half - rad - 1f);
                float py = Mathf.Abs(y + 0.5f - half) - (half - rad - 1f);
                float sd = Mathf.Sqrt(Mathf.Max(px, 0f) * Mathf.Max(px, 0f) + Mathf.Max(py, 0f) * Mathf.Max(py, 0f))
                           + Mathf.Min(Mathf.Max(px, py), 0f) - rad;
                float aFill = Mathf.Clamp01(0.5f - sd);
                float aBdr = Mathf.Clamp01(0.5f - sd) * Mathf.Clamp01(sd + 1.5f);
                fp[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(aFill * 255f));
                bp[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(aBdr * 255f));
            }
            _fillTex.SetPixels32(fp); _fillTex.Apply();
            _bdrTex.SetPixels32(bp); _bdrTex.Apply();

            var border = new Vector4(14f, 14f, 14f, 14f);
            _spriteRounded = Sprite.Create(_fillTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _spriteBorder = Sprite.Create(_bdrTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        public RectTransform CreatePanel(string name, Transform parent, Color bg, Color border, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool blocksPointer)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.sprite = _spriteRounded;
            img.type = Image.Type.Sliced;
            img.color = bg;
            img.raycastTarget = blocksPointer;

            var bdrGo = new GameObject("Border", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            bdrGo.transform.SetParent(go.transform, false);
            bdrGo.GetComponent<LayoutElement>().ignoreLayout = true;
            var brt = bdrGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            var bImg = bdrGo.GetComponent<Image>();
            bImg.sprite = _spriteBorder;
            bImg.type = Image.Type.Sliced;
            bImg.color = border;
            bImg.raycastTarget = false;

            if (blocksPointer) _blockingRects.Add(rt);
            return rt;
        }

        /// <summary>
        /// Texte uGUI à sa taille d'affichage : le Canvas porte déjà le facteur d'échelle et les glyphes sont rastérisés
        /// à la taille affichée. Ne pas suréchantillonner à 2x : sans mipmaps, les traits d'un texel (le « À » de « RÀZ »)
        /// s'effacent à la réduction.
        /// </summary>
        public Text CreateText(string name, Transform parent, string content, int logicalPx, bool bold, Color color, TextAnchor align, Vector2 padMin, Vector2 padMax)
        {
            return CreateText(name, parent, content, logicalPx, bold ? _fontBold : _fontRegular, bold && !_boldIsNativeFace, color, align, padMin, padMax);
        }

        public static Text CreateText(string name, Transform parent, string content, int logicalPx, Font font, bool boldStyle, Color color, TextAnchor align, Vector2 padMin, Vector2 padMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = padMin;
            rt.offsetMax = -padMax;

            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = logicalPx;
            txt.fontStyle = boldStyle ? FontStyle.Bold : FontStyle.Normal;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            txt.text = content;
            return txt;
        }

        public ButtonSlot CreateButton(string name, Transform parent, string label, float width, float height, int fontSize, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var img = go.GetComponent<Image>();
            img.sprite = _spriteRounded;
            img.type = Image.Type.Sliced;
            img.color = Color.white; // la teinte exacte est pilotée par le ColorBlock du bouton

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            ApplyButtonColors(btn, false, false);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var txt = CreateText("Label", go.transform, label, fontSize, true, ColTextMain, TextAnchor.MiddleCenter, new Vector2(4f, 0f), new Vector2(4f, 0f));
            return new ButtonSlot { Button = btn, Bg = img, Label = txt };
        }

        public static void ApplyButtonColors(Button btn, bool active, bool warn)
        {
            var cb = btn.colors;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.06f;
            if (warn)
            {
                cb.normalColor = ColBtnWarn;
                cb.highlightedColor = ColBtnWarnHov;
                cb.pressedColor = ColBtnWarn;
                cb.selectedColor = ColBtnWarn;
            }
            else if (active)
            {
                cb.normalColor = ColBtnActive;
                cb.highlightedColor = new Color(0.13f, 0.42f, 0.54f, 1f);
                cb.pressedColor = ColBtnActive;
                cb.selectedColor = ColBtnActive;
            }
            else
            {
                cb.normalColor = ColBtnIdle;
                cb.highlightedColor = ColBtnHover;
                cb.pressedColor = ColBtnActive;
                cb.selectedColor = ColBtnIdle;
            }
            btn.colors = cb;
        }

        public static void SetButtonVisual(ButtonSlot slot, string label, bool active, bool warn)
        {
            if (slot == null) return;
            if (slot.Label.text != label) slot.Label.text = label;
            if (!slot.Initialized || slot.IsActive != active || slot.IsWarn != warn)
            {
                slot.Initialized = true;
                slot.IsActive = active;
                slot.IsWarn = warn;
                slot.Bg.color = Color.white;
                ApplyButtonColors(slot.Button, active, warn);
                slot.Label.color = warn ? ColTextAmber : (active ? ColTextCyan : ColTextMain);
            }
        }

        public static RectTransform MakeRow(string name, Transform parent, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            return go.GetComponent<RectTransform>();
        }

        /// <summary>Déclare un rectangle supplémentaire qui doit bloquer le pointeur (ex. bouton hors panneau).</summary>
        public void RegisterBlockingRect(RectTransform rt)
        {
            if (rt && !_blockingRects.Contains(rt)) _blockingRects.Add(rt);
        }

        /// <summary>Vrai si le pointeur est sur l'UI (EventSystem) ou dans un panneau interactif actif.</summary>
        public bool IsPointerOverUi(Vector2 screenMousePos)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return true;
            for (int i = 0; i < _blockingRects.Count; i++)
            {
                var rt = _blockingRects[i];
                if (!rt || !rt.gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenMousePos, null))
                    return true;
            }
            return false;
        }
    }
}

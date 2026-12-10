using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Habillage pixel art commun des menus (boutons, cases, curseurs, cycleurs, textes, panneaux). Tous les sprites sont
    /// générés en code (FilterMode.Point, 9-slice) et mis en cache : aucune dépendance aux scènes.
    /// </summary>
    /// <remarks>
    /// 1 pixel d'art = <see cref="ArtScale"/> unités du canvas (référence 1920×1080). Survol et sélection passent par la
    /// sélection de l'EventSystem (SpriteSwap) : fond ambre, flèche ► à gauche et contenu décalé d'1 pixel d'art quand
    /// on appuie (voir <see cref="PixelSelectableFx"/>).
    /// </remarks>
    public static class PixelUiSkin
    {
        /// <summary>Taille d'un pixel d'art en unités de canvas.</summary>
        public const int ArtScale = 4;

        // Palette tirée du niveau jungle et des cœurs de PixelHud.
        public static readonly Color Ink = Hex(0x1A1410);
        public static readonly Color Khaki = Hex(0x7D7A45);
        public static readonly Color KhakiLight = Hex(0xA9A36A);
        public static readonly Color KhakiDark = Hex(0x4E4B2A);
        public static readonly Color Wood = Hex(0x5C3A22);
        public static readonly Color WoodDark = Hex(0x3A2418);
        public static readonly Color PanelFill = Hex(0x232B1C);
        public static readonly Color Highlight = Hex(0xF2B33D);
        public static readonly Color HighlightLight = Hex(0xFFD978);
        public static readonly Color HighlightDark = Hex(0xB9781F);
        public static readonly Color TextLight = Hex(0xF5EBD8);
        public static readonly Color TextDim = Hex(0xA9A88A);
        public static readonly Color Disabled = Hex(0x55554A);

        private const string ArrowName = "PixelArrow";

        private static Sprite _panel, _button, _buttonHot, _buttonPressed, _buttonDisabled, _inset, _fill, _arrow, _check;

        /// <summary>Cadre de panneau 9-slice (bord kaki/bois, contour noir, fond vert sombre).</summary>
        public static Sprite PanelSprite => _panel != null ? _panel : _panel = BuildFrame(16, 4, Ink, Khaki, Wood, PanelFill, 240);

        public static Sprite ButtonSprite => _button != null ? _button : _button = BuildFrame(12, 3, Ink, KhakiLight, KhakiDark, Khaki, 255);
        public static Sprite ButtonHotSprite => _buttonHot != null ? _buttonHot : _buttonHot = BuildFrame(12, 3, Ink, HighlightLight, HighlightDark, Highlight, 255);
        public static Sprite ButtonPressedSprite => _buttonPressed != null ? _buttonPressed : _buttonPressed = BuildFrame(12, 3, Ink, HighlightDark, HighlightLight, Highlight, 255);
        public static Sprite ButtonDisabledSprite => _buttonDisabled != null ? _buttonDisabled : _buttonDisabled = BuildFrame(12, 3, Ink, Disabled, KhakiDark, KhakiDark, 255);
        /// <summary>Creux sombre (piste de curseur, fond de case).</summary>
        public static Sprite InsetSprite => _inset != null ? _inset : _inset = BuildFrame(8, 2, Ink, Ink, KhakiDark, PanelFill, 255);
        /// <summary>Remplissage ambre (jauge de curseur, coche).</summary>
        public static Sprite FillSprite => _fill != null ? _fill : _fill = BuildFrame(6, 2, Ink, HighlightLight, HighlightDark, Highlight, 255);
        public static Sprite ArrowSprite => _arrow != null ? _arrow : _arrow = BuildArrow();

        /// <summary>Stylise tous les éléments d'UI sous <paramref name="root"/>, inactifs compris. Idempotent.</summary>
        public static void ApplyTo(Transform root)
        {
            if (root == null)
            {
                return;
            }

            Canvas canvas = root.GetComponentInParent<Canvas>(true);
            float refPpu = canvas != null ? canvas.rootCanvas.referencePixelsPerUnit : 100f;

            foreach (Selectable s in root.GetComponentsInChildren<Selectable>(true))
            {
                switch (s)
                {
                    case Toggle toggle:
                        StyleToggle(toggle, refPpu);
                        break;
                    case Slider slider:
                        StyleBar(slider.targetGraphic as Image, slider.fillRect, refPpu);
                        break;
                    case Scrollbar scrollbar:
                        SetSliced(scrollbar.GetComponent<Image>(), InsetSprite, refPpu);
                        SetSliced(scrollbar.targetGraphic as Image, ButtonSprite, refPpu);
                        break;
                    case Dropdown dropdown:
                        StyleButtonLike(dropdown, refPpu, true);
                        if (dropdown.template != null)
                        {
                            SetSliced(dropdown.template.GetComponent<Image>(), PanelSprite, refPpu);
                        }
                        break;
                    default:
                        // Boutons et cycleurs (OptionCycler) ; les petites flèches des cycleurs n'ont pas de ►.
                        StyleButtonLike(s, refPpu, s is Button && !(s.transform.parent != null && s.GetComponentInParent<OptionCycler>(true) != null));
                        break;
                }
            }

            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (IsPlainPanel(image))
                {
                    float a = image.color.a;
                    SetSliced(image, PanelSprite, refPpu);
                    image.color = new Color(1f, 1f, 1f, a);
                    // L'ancien contour UI (Outline) ferait double emploi avec le cadre pixel art.
                    if (image.TryGetComponent(out Shadow panelShadow))
                    {
                        panelShadow.enabled = false;
                    }
                }
            }

            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                StyleText(text);
            }
        }

        private static void StyleButtonLike(Selectable s, float refPpu, bool withArrow)
        {
            var image = s.targetGraphic as Image;
            if (image == null)
            {
                return;
            }

            SetSliced(image, ButtonSprite, refPpu);
            image.color = Color.white;
            s.transition = Selectable.Transition.SpriteSwap;
            // L'ancienne transition ColorTint a pu laisser une teinte sur le CanvasRenderer.
            image.canvasRenderer.SetColor(Color.white);
            s.spriteState = new SpriteState
            {
                highlightedSprite = ButtonHotSprite,
                selectedSprite = ButtonHotSprite,
                pressedSprite = ButtonPressedSprite,
                disabledSprite = ButtonDisabledSprite,
            };

            var fx = s.GetComponent<PixelSelectableFx>();
            if (fx == null)
            {
                fx = s.gameObject.AddComponent<PixelSelectableFx>();
            }
            fx.Arrow = withArrow ? GetOrCreateArrow(s.transform) : null;
        }

        private static void StyleToggle(Toggle toggle, float refPpu)
        {
            SetSliced(toggle.targetGraphic as Image, InsetSprite, refPpu);
            toggle.transition = Selectable.Transition.ColorTint;
            toggle.colors = HotTint(toggle.colors);
            if (toggle.graphic is Image check)
            {
                SetSliced(check, FillSprite, refPpu);
                check.color = Color.white;
            }
        }

        private static void StyleBar(Image handle, RectTransform fillRect, float refPpu)
        {
            if (handle == null)
            {
                return;
            }

            var slider = handle.GetComponentInParent<Slider>(true);
            SetSliced(handle, ButtonSprite, refPpu);
            handle.color = Color.white;
            handle.canvasRenderer.SetColor(Color.white);
            if (slider != null)
            {
                slider.transition = Selectable.Transition.SpriteSwap;
                slider.spriteState = new SpriteState
                {
                    highlightedSprite = ButtonHotSprite,
                    selectedSprite = ButtonHotSprite,
                    pressedSprite = ButtonPressedSprite,
                    disabledSprite = ButtonDisabledSprite,
                };
                // Piste : l'Image directement sous le curseur qui n'est ni la poignée ni la jauge.
                foreach (Transform child in slider.transform)
                {
                    if (child.TryGetComponent(out Image track) && track != handle)
                    {
                        SetSliced(track, InsetSprite, refPpu);
                        track.color = Color.white;
                        break;
                    }
                }
            }

            if (fillRect != null && fillRect.TryGetComponent(out Image fill))
            {
                SetSliced(fill, FillSprite, refPpu);
                fill.color = Color.white;
            }
        }

        private static ColorBlock HotTint(ColorBlock colors)
        {
            colors.normalColor = Color.white;
            colors.highlightedColor = HighlightLight;
            colors.selectedColor = HighlightLight;
            colors.pressedColor = Highlight;
            colors.disabledColor = Disabled;
            colors.colorMultiplier = 1f;
            return colors;
        }

        private static void StyleText(Text text)
        {
            Color.RGBToHSV(text.color, out _, out float sat, out _);
            // Les couleurs porteuses de sens (rouge d'alerte…) sont gardées ; les gris / blancs / noirs passent en clair.
            if (sat < 0.2f)
            {
                text.color = new Color(TextLight.r, TextLight.g, TextLight.b, text.color.a);
            }

            if (text.GetComponent<Shadow>() == null)
            {
                var outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = Ink;
                outline.effectDistance = new Vector2(2f, -2f);
            }
        }

        /// <summary>Image « nue » (sans sprite ou sprite Unity par défaut), hors contrôle, non plein écran : un panneau.</summary>
        private static bool IsPlainPanel(Image image)
        {
            if (image.GetComponentInParent<Selectable>(true) != null || image.name == ArrowName)
            {
                return false;
            }

            Sprite sprite = image.sprite;
            if (sprite != null && sprite != _panel && sprite.name != "UISprite" && sprite.name != "Background")
            {
                return false;
            }

            RectTransform rt = image.rectTransform;
            // Étirée sur toute la largeur ou toute la hauteur (voile, fond) : pas un panneau.
            bool fullScreen = (rt.anchorMin.x <= 0f && rt.anchorMax.x >= 1f) || (rt.anchorMin.y <= 0f && rt.anchorMax.y >= 1f);
            // Fines lignes (séparateurs) : trop petites pour un cadre, on les laisse telles quelles.
            Rect r = rt.rect;
            // Un côté à 0 = pas encore calculé par la mise en page (ContentSizeFitter) : pas un indice de finesse.
            const float minSide = 3f * 4f * ArtScale;
            bool thin = (r.width > 0f && r.width < minSide) || (r.height > 0f && r.height < minSide);
            return !fullScreen && !thin;
        }

        private static void SetSliced(Image image, Sprite sprite, float refPpu)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            // Pixel d'art = ArtScale unités, réduit pour les petits éléments dont le cadre ne tiendrait pas.
            Rect r = image.rectTransform.rect;
            float minSide = Mathf.Min(r.width, r.height);
            float border = sprite.border.x;
            int scale = ArtScale;
            if (minSide > 0f && border > 0f)
            {
                scale = Mathf.Clamp(Mathf.FloorToInt(minSide / (2f * border + 1f)), 1, ArtScale);
            }
            image.pixelsPerUnitMultiplier = refPpu / (sprite.pixelsPerUnit * scale);
        }

        private static Image GetOrCreateArrow(Transform parent)
        {
            Transform existing = parent.Find(ArrowName);
            if (existing != null && existing.TryGetComponent(out Image found))
            {
                return found;
            }

            var go = new GameObject(ArrowName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.layer = parent.gameObject.layer;
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            // Dans le bouton, côté gauche : 1 pixel d'art de la flèche = 6 unités (plus lisible que 4 à cette taille).
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(3f * ArtScale, 0f);
            rt.sizeDelta = new Vector2(5 * 6, 7 * 6);
            var img = go.GetComponent<Image>();
            img.sprite = ArrowSprite;
            img.raycastTarget = false;
            go.SetActive(false);
            return img;
        }

        private const string TitleName = "PixelTitle";

        /// <summary>
        /// Remplace le rendu d'un texte de titre par des lettres pixel art (police bitmap 5×7 maison, majuscules, contour
        /// noir et ombre). Le Text est gardé (désactivé) : changer son texte puis rappeler la méthode met le titre à jour.
        /// Idempotent. Lettres A–Z (accents ramenés à la lettre de base), « & », « ! », « . », « - », « ' » et espace.
        /// </summary>
        public static void StyleTitle(Text text)
        {
            if (text == null)
            {
                return;
            }

            Transform existing = text.transform.Find(TitleName);
            Image image;
            if (existing != null && existing.TryGetComponent(out image))
            {
                if (image.sprite != null)
                {
                    Object.Destroy(image.sprite.texture);
                    Object.Destroy(image.sprite);
                }
            }
            else
            {
                var go = new GameObject(TitleName, typeof(RectTransform), typeof(Image));
                go.layer = text.gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(text.transform, false);
                image = go.GetComponent<Image>();
                image.raycastTarget = false;
            }

            Sprite sprite = BuildTitle(text.text);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            // Échelle entière la plus grande qui tient dans le rectangle du texte (pixels nets).
            Rect r = text.rectTransform.rect;
            int w = (int)sprite.rect.width, h = (int)sprite.rect.height;
            int scale = r.width > 0f && r.height > 0f ? Mathf.FloorToInt(Mathf.Min(r.width / w, r.height / h)) : 8;
            scale = Mathf.Max(1, scale);
            image.rectTransform.sizeDelta = new Vector2(w * scale, h * scale);
            // Calé comme le texte (TextAnchor : 0-2 haut, 3-5 milieu, 6-8 bas ; colonne gauche / centre / droite).
            int align = (int)text.alignment;
            var anchor = new Vector2(align % 3 * 0.5f, 1f - align / 3 * 0.5f);
            RectTransform irt = image.rectTransform;
            irt.anchorMin = irt.anchorMax = irt.pivot = anchor;
            irt.anchoredPosition = Vector2.zero;
            text.enabled = false;
        }

        // Police 5×7, lignes du haut vers le bas.
        private static readonly System.Collections.Generic.Dictionary<char, string[]> Glyphs = new()
        {
            ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
            ['C'] = new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" },
            ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
            ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
            ['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." },
            ['G'] = new[] { ".####", "#....", "#....", "#..##", "#...#", "#...#", ".###." },
            ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['I'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" },
            ['J'] = new[] { "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.." },
            ['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" },
            ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
            ['M'] = new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" },
            ['N'] = new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" },
            ['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
            ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
            ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
            ['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
            ['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
            ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." },
            ['W'] = new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" },
            ['X'] = new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
            ['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
            ['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" },
            ['&'] = new[] { ".##..", "#..#.", "#.#..", ".#...", "#.#.#", "#..#.", ".##.#" },
            ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
            ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "..#.." },
            ['-'] = new[] { ".....", ".....", ".....", ".###.", ".....", ".....", "....." },
            ['\''] = new[] { "..#..", "..#..", ".....", ".....", ".....", ".....", "....." },
        };

        /// <summary>Rend une ligne de texte en pixel art : remplissage ambre dégradé, contour noir, ombre décalée.</summary>
        private static Sprite BuildTitle(string value)
        {
            string s = string.IsNullOrEmpty(value) ? " " : RemoveAccents(value.ToUpperInvariant());
            const int gw = 5, gh = 7, gap = 1, pad = 1, shadow = 1;
            int w = pad * 2 + shadow + s.Length * (gw + gap) - gap;
            int h = pad * 2 + shadow + gh;
            // Masque des lettres (y du haut vers le bas), puis contour et ombre autour.
            var glyph = new bool[w, h];
            for (int i = 0; i < s.Length; i++)
            {
                if (!Glyphs.TryGetValue(s[i], out string[] rows))
                {
                    continue;
                }

                for (int y = 0; y < gh; y++)
                {
                    for (int x = 0; x < gw; x++)
                    {
                        glyph[pad + i * (gw + gap) + x, pad + y] = rows[y][x] == '#';
                    }
                }
            }

            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var c = new Color32(0, 0, 0, 0);
                    if (glyph[x, y])
                    {
                        int row = y - pad;
                        c = row <= 1 ? HighlightLight : row >= gh - 2 ? HighlightDark : Highlight;
                    }
                    else if (Near(glyph, x, y, w, h) || Get(glyph, x - shadow, y - shadow, w, h)
                             || Near(glyph, x - shadow, y - shadow, w, h))
                    {
                        c = Ink;
                    }
                    px[(h - 1 - y) * w + x] = c;
                }
            }

            return MakeSprite(w, h, px, Vector4.zero);
        }

        private static bool Get(bool[,] m, int x, int y, int w, int h) => x >= 0 && y >= 0 && x < w && y < h && m[x, y];

        private static bool Near(bool[,] m, int x, int y, int w, int h) =>
            Get(m, x - 1, y, w, h) || Get(m, x + 1, y, w, h) || Get(m, x, y - 1, w, h) || Get(m, x, y + 1, w, h);

        private static string RemoveAccents(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s.Normalize(System.Text.NormalizationForm.FormD))
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        // --- Génération des sprites ---

        /// <summary>
        /// Cadre carré : contour <paramref name="outline"/> (coins coupés), biseau clair en haut / à gauche, sombre en bas /
        /// à droite, intérieur <paramref name="fill"/>.
        /// </summary>
        private static Sprite BuildFrame(int size, int border, Color outline, Color light, Color dark, Color fill, byte fillAlpha)
        {
            // Pixels rangés du bas vers le haut : y = last - 1 est la ligne claire du haut, y = 1 la ligne sombre du bas.
            var px = new Color32[size * size];
            int last = size - 1;
            Color32 inner = fill;
            inner.a = fillAlpha;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool edgeX = x == 0 || x == last;
                    bool edgeY = y == 0 || y == last;
                    Color32 c;
                    if (edgeX && edgeY)
                    {
                        c = new Color32(0, 0, 0, 0);
                    }
                    else if (edgeX || edgeY)
                    {
                        c = outline;
                    }
                    else if (y == 1 || x == last - 1)
                    {
                        c = dark;
                    }
                    else if (y == last - 1 || x == 1)
                    {
                        c = light;
                    }
                    else
                    {
                        c = inner;
                    }
                    px[y * size + x] = c;
                }
            }

            return MakeSprite(size, size, px, new Vector4(border, border, border, border));
        }

        private static Sprite BuildArrow()
        {
            // ► 5×7, contour noir, intérieur ambre. Lignes du haut vers le bas.
            string[] mask =
            {
                "O....",
                "OO...",
                "OhO..",
                "OffO.",
                "OdO..",
                "OO...",
                "O....",
            };
            const int w = 5, h = 7;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    char m = mask[h - 1 - y][x];
                    px[y * w + x] = m switch
                    {
                        'O' => (Color32)Ink,
                        'h' => (Color32)HighlightLight,
                        'f' => (Color32)Highlight,
                        'd' => (Color32)HighlightDark,
                        _ => new Color32(0, 0, 0, 0),
                    };
                }
            }
            return MakeSprite(w, h, px, Vector4.zero);
        }

        /// <summary>Pixels rangés du bas vers le haut. PPU 100 : l'échelle est réglée par pixelsPerUnitMultiplier.</summary>
        internal static Sprite MakeSprite(int w, int h, Color32[] bottomUp, Vector4 border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                // Survit aux rechargements de scène (cache statique).
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(bottomUp);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Color Hex(uint rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
    }
}

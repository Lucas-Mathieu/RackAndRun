using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>
    /// Rendu IMGUI pixel art du compteur de vies : tête de soldat (casque M1) + « ×N » en police bitmap,
    /// détourés en #1A1410 directement sous les cœurs (même style que PixelHud, sans cadre ni barres).
    /// </summary>
    public static class PixelLivesHud
    {
        private const int HelmetW = 11;
        private const int HelmetH = 9;
        private const int GlyphW = 5;
        private const int GlyphH = 7;
        private const int CrossW = 5;

        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Ink = Hex(0x1A1410);

        private static readonly Color32 HelmetLight = Hex(0x88A35E);
        private static readonly Color32 HelmetMid = Hex(0x556D3A);
        private static readonly Color32 HelmetDark = Hex(0x364724);
        private static readonly Color32 HelmetBand = Hex(0x28331B);
        private static readonly Color32 Skin = Hex(0xDFB086);
        private static readonly Color32 SkinDark = Hex(0xAE7B56);

        private static readonly Color32 CreamTop = Hex(0xFFF8EB);
        private static readonly Color32 CreamMid = Hex(0xF5EBD8);
        private static readonly Color32 CreamBot = Hex(0xC9B99B);

        private static readonly Color32 RedTop = Hex(0xF57C6E);
        private static readonly Color32 RedMid = Hex(0xD0483B);
        private static readonly Color32 RedBot = Hex(0x9E3329);

        private static readonly Color32 DimTop = Hex(0x969382);
        private static readonly Color32 DimMid = Hex(0x706E60);
        private static readonly Color32 DimBot = Hex(0x4E4D42);

        // Casque M1 de soldat (11x9) : O contour, h reflet, m olive, d ombre, b sangle, s visage, k ombre visage.
        private static readonly string[] HelmetMask =
        {
            "...OOOOO...",
            "..OhmmmmO..",
            ".OhmmmmmdO.",
            ".ObbbbbbbO.",
            ".OmmmmdddO.",
            ".OksOsOskO.",
            "..OsssskO..",
            "..OskkkkO..",
            "...OOOOO...",
        };

        // Chiffres 0-9 et signe × (5x7), cohérents avec la police bitmap de PixelUiSkin.
        private static readonly string[][] DigitMasks =
        {
            new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." },
            new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
            new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" },
            new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
            new[] { "#...#", "#...#", "#...#", "#####", "....#", "....#", "....#" },
            new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
            new[] { ".###.", "#....", "####.", "#...#", "#...#", "#...#", ".###." },
            new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
            new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
            new[] { ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.." },
        };

        private static readonly string[] CrossMask =
        {
            ".....",
            "#...#",
            ".#.#.",
            "..#..",
            ".#.#.",
            "#...#",
            ".....",
        };

        private static Texture2D _helmetTex;

        // 3 palettes pour les chiffres et le signe × : 0 normal (crème), 1 dernière vie / alerte (rouge), 2 zéro (grisé).
        private static readonly Texture2D[,] DigitCache = new Texture2D[3, 10];
        private static readonly Texture2D[] CrossCache = new Texture2D[3];

        public static void Draw(Vector2 positionRef1080, int lives, int basePixelScale, bool blinkRed)
        {
            int px = PixelHud.ScaleFor(basePixelScale);
            float uiScale = Screen.height / (float)PixelHud.ReferenceHeight;

            int shownLives = Mathf.Max(0, lives);
            string digits = shownLives.ToString();
            int palette = shownLives <= 0 ? 2 : (shownLives == 1 || blinkRed ? 1 : 0);

            float x = Mathf.Round(positionRef1080.x * uiScale);
            float y = Mathf.Round(positionRef1080.y * uiScale);

            // Tête de soldat pixel art (+1 px d'ombre portée).
            int cursorX = 0;
            GUI.DrawTexture(new Rect(x, y, (HelmetW + 1) * px, (HelmetH + 1) * px), GetHelmet());
            cursorX += HelmetW + 2;

            // Signe × et chiffre détourés, alignés sur le casque.
            int crossW = CrossW + 3;
            int digitW = GlyphW + 3;
            int glyphH = GlyphH + 3;

            GUI.DrawTexture(new Rect(x + cursorX * px, y, crossW * px, glyphH * px), GetCross(palette));
            cursorX += CrossW + 2;

            for (int i = 0; i < digits.Length; i++)
            {
                int d = digits[i] - '0';
                if (d >= 0 && d <= 9)
                {
                    GUI.DrawTexture(new Rect(x + cursorX * px, y, digitW * px, glyphH * px), GetDigit(palette, d));
                }

                cursorX += GlyphW + 2;
            }
        }

        private static Texture2D GetHelmet()
        {
            if (_helmetTex != null)
            {
                return _helmetTex;
            }

            int w = HelmetW + 1;
            int h = HelmetH + 1;
            var pixels = new Color32[w * h];

            // Ombre portée discrète (+1, +1) pour détacher l'icône sur les fonds clairs comme sombres.
            for (int y = 0; y < HelmetH; y++)
            {
                for (int x = 0; x < HelmetW; x++)
                {
                    if (HelmetMask[y][x] != '.')
                    {
                        pixels[(y + 1) * w + (x + 1)] = new Color32(Ink.r, Ink.g, Ink.b, 180);
                    }
                }
            }

            for (int y = 0; y < HelmetH; y++)
            {
                for (int x = 0; x < HelmetW; x++)
                {
                    Color32 col = HelmetMask[y][x] switch
                    {
                        'O' => Ink,
                        'h' => HelmetLight,
                        'm' => HelmetMid,
                        'd' => HelmetDark,
                        'b' => HelmetBand,
                        's' => Skin,
                        'k' => SkinDark,
                        _ => Clear,
                    };
                    if (col.a > 0)
                    {
                        pixels[y * w + x] = col;
                    }
                }
            }

            _helmetTex = MakeTexture(w, h, pixels);
            return _helmetTex;
        }

        private static Texture2D GetDigit(int palette, int digit)
        {
            if (DigitCache[palette, digit] == null)
            {
                DigitCache[palette, digit] = BuildOutlinedGlyph(DigitMasks[digit], palette);
            }

            return DigitCache[palette, digit];
        }

        private static Texture2D GetCross(int palette)
        {
            if (CrossCache[palette] == null)
            {
                CrossCache[palette] = BuildOutlinedGlyph(CrossMask, palette);
            }

            return CrossCache[palette];
        }

        private static Texture2D BuildOutlinedGlyph(string[] mask, int palette)
        {
            int gw = mask[0].Length;
            int gh = mask.Length;
            // +2 pour le contour 1 px, +1 à droite/en bas pour l'ombre portée.
            int w = gw + 3;
            int h = gh + 3;

            Color32 topCol, midCol, botCol;
            if (palette == 1)
            {
                topCol = RedTop;
                midCol = RedMid;
                botCol = RedBot;
            }
            else if (palette == 2)
            {
                topCol = DimTop;
                midCol = DimMid;
                botCol = DimBot;
            }
            else
            {
                topCol = CreamTop;
                midCol = CreamMid;
                botCol = CreamBot;
            }

            var solid = new bool[w, h];
            for (int y = 0; y < gh; y++)
            {
                for (int x = 0; x < gw; x++)
                {
                    solid[x + 1, y + 1] = mask[y][x] == '#';
                }
            }

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (solid[x, y])
                    {
                        int row = y - 1;
                        pixels[y * w + x] = row <= 1 ? topCol : row >= gh - 2 ? botCol : midCol;
                    }
                    else if (IsNear(solid, x, y, w, h))
                    {
                        pixels[y * w + x] = Ink;
                    }
                    else if (x > 0 && y > 0 && (solid[x - 1, y - 1] || IsNear(solid, x - 1, y - 1, w, h)))
                    {
                        pixels[y * w + x] = new Color32(Ink.r, Ink.g, Ink.b, 180);
                    }
                    else
                    {
                        pixels[y * w + x] = Clear;
                    }
                }
            }

            return MakeTexture(w, h, pixels);
        }

        private static bool IsNear(bool[,] m, int x, int y, int w, int h)
        {
            return (x > 0 && m[x - 1, y])
                || (x + 1 < w && m[x + 1, y])
                || (y > 0 && m[x, y - 1])
                || (y + 1 < h && m[x, y + 1]);
        }

        // Pixels fournis du haut vers le bas.
        private static Texture2D MakeTexture(int w, int h, Color32[] topDown)
        {
            var flipped = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                System.Array.Copy(topDown, y * w, flipped, (h - 1 - y) * w, w);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(flipped);
            tex.Apply(false, true);
            return tex;
        }

        private static Color32 Hex(uint rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
    }
}

using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>État d'un cœur de la barre de vie. Les « HalfSlot » sont le dernier cœur quand la vie max est impaire.</summary>
    public enum HeartFill : byte { Empty, Half, Full, HalfSlotEmpty, HalfSlotFull }

    /// <summary>
    /// Cœurs pixel art de la barre de vie, pour l'IMGUI. Textures générées en code (FilterMode.Point) et mises en cache.
    /// </summary>
    public static class PixelHud
    {
        /// <summary>Hauteur d'écran pour laquelle les échelles de base sont réglées.</summary>
        public const int ReferenceHeight = 1080;

        public const int HeartWidth = 9;
        public const int HeartHeight = 8;

        // Palette de l'équipe (voir JungleArtGenerator).
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Outline = Hex(0x1A1410);
        private static readonly Color32 Red = Hex(0xD0483B);
        private static readonly Color32 RedDark = Hex(0x9E3329);
        private static readonly Color32 Pink = Hex(0xE8609A);
        private static readonly Color32 Brown = Hex(0x4A2E1A);
        private static readonly Color32 BrownDark = Hex(0x3A2418);
        private static readonly Color32 BrownLight = Hex(0x5C3A22);
        private static readonly Color32 Cream = Hex(0xF5EBD8);

        // O contour, f remplissage, d ombre, h reflet, w point de lumière.
        private static readonly string[] HeartMask =
        {
            ".OO...OO.",
            "OwfO.OffO",
            "OhffOfffO",
            "OffffffdO",
            ".OffffdO.",
            "..OffdO..",
            "...OdO...",
            "....O....",
        };

        private static readonly Texture2D[] HeartTextures = new Texture2D[5];

        /// <summary>
        /// Remplit <paramref name="buffer"/> (agrandi si besoin) avec un cœur pour 2 PV et renvoie le nombre de cœurs.
        /// La vie max est arrondie à l'entier ; tant que le joueur est vivant, au moins un demi-cœur reste affiché.
        /// </summary>
        public static int ComputeHearts(float current, float max, ref HeartFill[] buffer)
        {
            int maxUnits = Mathf.Max(1, Mathf.FloorToInt(max + 0.5f));
            int units = max > 0f ? Mathf.FloorToInt(Mathf.Clamp01(current / max) * maxUnits + 0.5f) : 0;
            if (current > 0f && units == 0)
            {
                units = 1;
            }

            int count = (maxUnits + 1) / 2;
            if (buffer == null || buffer.Length < count)
            {
                buffer = new HeartFill[count];
            }

            for (int i = 0; i < count; i++)
            {
                int remaining = units - 2 * i;
                if (maxUnits - 2 * i == 1)
                {
                    buffer[i] = remaining >= 1 ? HeartFill.HalfSlotFull : HeartFill.HalfSlotEmpty;
                }
                else
                {
                    buffer[i] = remaining >= 2 ? HeartFill.Full : remaining == 1 ? HeartFill.Half : HeartFill.Empty;
                }
            }

            return count;
        }

        /// <summary>Taille à l'écran d'un pixel d'art, proportionnelle à la hauteur d'écran, toujours entière.</summary>
        public static int ScaleFor(int baseScale)
        {
            return Mathf.Max(1, Mathf.RoundToInt(baseScale * Screen.height / (float)ReferenceHeight));
        }

        public static Texture2D GetHeart(HeartFill fill)
        {
            int i = (int)fill;
            if (HeartTextures[i] == null)
            {
                HeartTextures[i] = BuildHeart(fill);
            }
            return HeartTextures[i];
        }

        private static Texture2D BuildHeart(HeartFill fill)
        {
            bool halfSlot = fill == HeartFill.HalfSlotEmpty || fill == HeartFill.HalfSlotFull;
            bool leftFull = fill == HeartFill.Full || fill == HeartFill.Half || fill == HeartFill.HalfSlotFull;
            bool rightFull = fill == HeartFill.Full;

            var pixels = new Color32[HeartWidth * HeartHeight];
            for (int y = 0; y < HeartHeight; y++)
            {
                for (int x = 0; x < HeartWidth; x++)
                {
                    char m = HeartMask[y][x];
                    Color32 col;
                    if (m == '.' || (halfSlot && x > 4))
                    {
                        col = Clear;
                    }
                    else if (m == 'O' || (halfSlot && x == 4))
                    {
                        // Le demi-cœur est fermé par un contour sur la colonne centrale.
                        col = Outline;
                    }
                    else
                    {
                        bool full = x <= 4 ? leftFull : rightFull;
                        col = m switch
                        {
                            'w' => full ? Cream : BrownLight,
                            'h' => full ? Pink : Brown,
                            'd' => full ? RedDark : BrownDark,
                            _ => full ? Red : BrownDark,
                        };
                    }
                    pixels[y * HeartWidth + x] = col;
                }
            }
            return MakeTexture(HeartWidth, HeartHeight, pixels);
        }

        /// <summary>Crée une texture pixel art à partir de pixels rangés du haut vers le bas.</summary>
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
                // Survit aux rechargements de scène (cache statique).
                hideFlags = HideFlags.HideAndDontSave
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

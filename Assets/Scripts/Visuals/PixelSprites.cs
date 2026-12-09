using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Sprites pixel art des tirs (flamme de bouche, traçante, étincelles), générés en code à 16 px par unité
    /// comme le décor, et mis en cache par palette : une texture par variante, jamais une par balle.
    /// </summary>
    public static class PixelSprites
    {
        /// <summary>Densité de pixels du niveau.</summary>
        public const float PixelsPerUnit = 16f;

        // Couleurs fixes, reprises du décor (contour et fumée de JungleArtGenerator).
        private static readonly Color32 Outline = new Color32(0x1A, 0x14, 0x10, 0xFF);
        private static readonly Color32 SmokeLight = new Color32(0x7A, 0x74, 0x6B, 0xFF);
        private static readonly Color32 SmokeDark = new Color32(0x4F, 0x4A, 0x44, 0xFF);

        // Flamme de bouche, tir vers la droite. C cœur, F flamme, E braise, D braise sombre, S/s fumée.
        private static readonly string[][] FlashFrames =
        {
            new[]
            {
                ".....E...",
                "..E.FF.E.",
                ".EFFCCFF.",
                "EFCCCCCCF",
                ".EFFCCFF.",
                "..E.FF.E.",
                ".....E...",
            },
            new[]
            {
                ".........",
                "...E.E...",
                "..EFFFE..",
                ".EFCCFFE.",
                "..EFFFE..",
                "...E.E...",
                ".........",
            },
            new[]
            {
                ".........",
                ".........",
                "...ss....",
                "..sSSs...",
                "...sSs.s.",
                "....s....",
                ".........",
            },
        };

        // Étincelle d'impact : rétrécit d'un pixel puis refroidit.
        private static readonly string[][] SparkFrames =
        {
            new[] { "CF", "FC" },
            new[] { "F" },
            new[] { "D" },
        };

        /// <summary>Sprites d'une variante de couleurs.</summary>
        public sealed class Set
        {
            public Sprite[] Flash;
            public Sprite Tracer;
            public Sprite[] Spark;
        }

        private static readonly Dictionary<(int, int, int, int, int), Set> Cache = new Dictionary<(int, int, int, int, int), Set>();

        /// <summary>Renvoie (et génère au premier appel) les sprites de cette palette.</summary>
        public static Set Get(Color32 core, Color32 flame, Color32 ember, Color32 dark, int tracerLength)
        {
            tracerLength = Mathf.Max(2, tracerLength);
            var key = (Pack(core), Pack(flame), Pack(ember), Pack(dark), tracerLength);

            // Les textures peuvent avoir été détruites (sortie du Play mode sans rechargement du domaine).
            if (Cache.TryGetValue(key, out Set set) && set.Tracer != null)
            {
                return set;
            }

            Color32[] palette = { core, flame, ember, dark };
            set = new Set
            {
                Flash = new Sprite[FlashFrames.Length],
                Spark = new Sprite[SparkFrames.Length],
                Tracer = BuildTracer(palette, tracerLength),
            };

            for (int i = 0; i < FlashFrames.Length; i++)
            {
                // Contour sombre sur la flamme comme sur les sprites du décor ; la fumée reste sans contour.
                bool outlined = i < FlashFrames.Length - 1;
                set.Flash[i] = FromRows(FlashFrames[i], palette, outlined, pivotX: 0f);
            }

            for (int i = 0; i < SparkFrames.Length; i++)
            {
                set.Spark[i] = FromRows(SparkFrames[i], palette, outlined: false, pivotX: 0.5f);
            }

            Cache[key] = set;
            return set;
        }

        /// <summary>Trait d'une ligne, braise sombre à la queue, cœur chaud à la tête, pivot sur le bord avant de la tête.</summary>
        private static Sprite BuildTracer(Color32[] palette, int length)
        {
            int w = length + 2;
            const int h = 3;
            var px = new Color32[w * h];
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)(length - 1);
                Color32 c = t < 0.2f ? palette[3] : t < 0.45f ? palette[2] : t < 0.75f ? palette[1] : palette[0];
                px[1 * w + 1 + i] = c;
            }

            AddOutline(px, w, h);
            return ToSprite(px, w, h, new Vector2((w - 1f) / w, 0.5f), "PixelTracer");
        }

        /// <summary>Lignes de texte (haut en premier) vers sprite ; une marge d'un pixel accueille le contour.</summary>
        private static Sprite FromRows(string[] rows, Color32[] palette, bool outlined, float pivotX)
        {
            int w = rows[0].Length + 2;
            int h = rows.Length + 2;
            var px = new Color32[w * h];
            for (int row = 0; row < rows.Length; row++)
            {
                int y = h - 2 - row; // La texture se lit de bas en haut.
                for (int x = 0; x < rows[row].Length; x++)
                {
                    px[y * w + x + 1] = ColorOf(rows[row][x], palette);
                }
            }

            if (outlined)
            {
                AddOutline(px, w, h);
            }

            // pivotX 0 : bord arrière du dessin (la flamme part vers l'avant). 0.5 : centre.
            float pivot = pivotX <= 0f ? 1f / w : pivotX;
            return ToSprite(px, w, h, new Vector2(pivot, 0.5f), "PixelFx");
        }

        private static Color32 ColorOf(char c, Color32[] palette)
        {
            switch (c)
            {
                case 'C': return palette[0];
                case 'F': return palette[1];
                case 'E': return palette[2];
                case 'D': return palette[3];
                case 'S': return SmokeLight;
                case 's': return SmokeDark;
                default: return default; // Transparent.
            }
        }

        /// <summary>Contour 4-voisins, même principe que JungleArtGenerator.Outline.</summary>
        private static void AddOutline(Color32[] px, int w, int h)
        {
            var opaque = new bool[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                opaque[i] = px[i].a > 0;
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (opaque[y * w + x])
                    {
                        continue;
                    }

                    bool near = (x > 0 && opaque[y * w + x - 1]) || (x < w - 1 && opaque[y * w + x + 1])
                                || (y > 0 && opaque[(y - 1) * w + x]) || (y < h - 1 && opaque[(y + 1) * w + x]);
                    if (near)
                    {
                        px[y * w + x] = Outline;
                    }
                }
            }
        }

        private static Sprite ToSprite(Color32[] px, int w, int h, Vector2 pivot, string name)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(px);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, w, h), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static int Pack(Color32 c) => (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
    }
}

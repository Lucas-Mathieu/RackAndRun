using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Sprites pixel art des armes (Glock 17, M16, M590), de leurs pièces mobiles, chargeurs, douilles et cartouches,
    /// générés en code à 16 px/u (FilterMode.Point, contour #1A1410) et mis en cache par arme.
    /// </summary>
    public static class WeaponPixelSprites
    {
        public const float PixelsPerUnit = PixelSprites.PixelsPerUnit;

        private static readonly Color32 Outline = new Color32(0x1A, 0x14, 0x10, 0xFF);
        private static readonly Color32 SteelDark = new Color32(0x2B, 0x2E, 0x30, 0xFF);
        private static readonly Color32 SteelMid = new Color32(0x46, 0x4B, 0x4E, 0xFF);
        private static readonly Color32 SteelLight = new Color32(0x78, 0x80, 0x84, 0xFF);
        private static readonly Color32 Polymer = new Color32(0x24, 0x23, 0x22, 0xFF);
        private static readonly Color32 PolymerLight = new Color32(0x3B, 0x39, 0x36, 0xFF);
        private static readonly Color32 WoodDark = new Color32(0x4A, 0x2E, 0x1A, 0xFF);
        private static readonly Color32 WoodLight = new Color32(0x6E, 0x45, 0x28, 0xFF);
        private static readonly Color32 BrassBright = new Color32(0xF0, 0xC8, 0x62, 0xFF);
        private static readonly Color32 BrassDark = new Color32(0xB4, 0x88, 0x32, 0xFF);
        private static readonly Color32 Copper = new Color32(0xD6, 0x7A, 0x3E, 0xFF);
        private static readonly Color32 ShellRed = new Color32(0xD0, 0x48, 0x3B, 0xFF);
        private static readonly Color32 ShellRedDark = new Color32(0x9E, 0x33, 0x29, 0xFF);

        public sealed class WeaponSet
        {
            public Sprite Body;
            public Sprite Slide;
            public Sprite ChargingHandle;
            public Sprite Magazine;
            public Sprite SpentCase;
            public Sprite LiveRound;
        }

        private static readonly Dictionary<WeaponVisualKind, WeaponSet> Cache = new Dictionary<WeaponVisualKind, WeaponSet>();

        // M16 : poignée de transport, guidon en A, garde-main triangulaire, crosse fixe. Pivot au niveau de la poignée.
        private static readonly string[] M16BodyRows =
        {
            "......mmmmm....m...",
            ".....m....m....m...",
            "pppppMMMMMhhhhhbbbb",
            "pppppmmmmmhhhhh....",
            "pppp..pp..d........",
            ".....pp............",
        };

        private static readonly string[] M16BoltRows =
        {
            "lll",
        };

        private static readonly string[] M16HandleRows =
        {
            "ll",
            "dd",
        };

        private static readonly string[] M16MagRows =
        {
            "mm.",
            "mm.",
            ".mm",
            ".mm",
            ".dd",
        };

        // Glock 17 : carcasse polymère et canon apparent quand la glissière recule.
        private static readonly string[] G17BodyRows =
        {
            "..llllll.",
            ".pppppppp",
            ".pp.d.p..",
            ".pp......",
            "pp.......",
        };

        private static readonly string[] G17SlideRows =
        {
            "lMMMMMMMl",
            "mmmmmmmmm",
        };

        private static readonly string[] G17MagRows =
        {
            ".mm",
            ".mm",
            "mm.",
            "dd.",
        };

        // M590 : crosse bois, long boîtier, canon et tube magasin dessous (pompe mobile dessinée par-dessus).
        private static readonly string[] M590BodyRows =
        {
            ".....MMMMMMbbbbbbbb",
            "WWWWmmmmmmmbbbbbbb.",
            "wwww.mmmm..ddddddd.",
            "www..w.............",
        };

        private static readonly string[] M590PumpRows =
        {
            "pHpHp",
            "ppppp",
        };

        // Douilles et cartouches non tirées : 9 mm, 5,56 et calibre 12 (étui rouge + culot laiton).
        private static readonly string[] Case9mmRows =
        {
            "BB",
            "gg",
        };

        private static readonly string[] Live9mmRows =
        {
            "BBC",
            "ggC",
        };

        private static readonly string[] Case556Rows =
        {
            "BBB",
            "ggg",
        };

        private static readonly string[] Live556Rows =
        {
            "BBCC",
            "ggCC",
        };

        private static readonly string[] Case12gaRows =
        {
            "BRRR",
            "grrr",
        };

        private static readonly string[] Live12gaRows =
        {
            "BRRRR",
            "grrrR",
        };

        public static WeaponSet Get(WeaponVisualKind kind)
        {
            if (Cache.TryGetValue(kind, out WeaponSet set) && set.Body != null)
            {
                return set;
            }

            set = BuildSet(kind);
            Cache[kind] = set;
            return set;
        }

        private static WeaponSet BuildSet(WeaponVisualKind kind)
        {
            switch (kind)
            {
                case WeaponVisualKind.Glock17:
                    return new WeaponSet
                    {
                        Body = BuildSprite(G17BodyRows, new Vector2(2f, 2f), "Weapon_G17_Body"),
                        Slide = BuildSprite(G17SlideRows, new Vector2(4.5f, 1f), "Weapon_G17_Slide"),
                        Magazine = BuildSprite(G17MagRows, new Vector2(1.5f, 3.5f), "Weapon_G17_Mag"),
                        SpentCase = BuildSprite(Case9mmRows, new Vector2(1f, 1f), "Case_9mm"),
                        LiveRound = BuildSprite(Live9mmRows, new Vector2(1.5f, 1f), "Round_9mm"),
                    };

                case WeaponVisualKind.M590:
                    return new WeaponSet
                    {
                        Body = BuildSprite(M590BodyRows, new Vector2(6f, 1.5f), "Weapon_M590_Body"),
                        Slide = BuildSprite(M590PumpRows, new Vector2(2.5f, 1f), "Weapon_M590_Pump"),
                        SpentCase = BuildSprite(Case12gaRows, new Vector2(2f, 1f), "Case_12ga"),
                        LiveRound = BuildSprite(Live12gaRows, new Vector2(2.5f, 1f), "Round_12ga"),
                    };

                default:
                    return new WeaponSet
                    {
                        Body = BuildSprite(M16BodyRows, new Vector2(6f, 2f), "Weapon_M16_Body"),
                        Slide = BuildSprite(M16BoltRows, new Vector2(1.5f, 0.5f), "Weapon_M16_Bolt", outlined: false),
                        ChargingHandle = BuildSprite(M16HandleRows, new Vector2(1f, 1f), "Weapon_M16_Handle"),
                        Magazine = BuildSprite(M16MagRows, new Vector2(1.5f, 4.5f), "Weapon_M16_Mag"),
                        SpentCase = BuildSprite(Case556Rows, new Vector2(1.5f, 1f), "Case_556"),
                        LiveRound = BuildSprite(Live556Rows, new Vector2(2f, 1f), "Round_556"),
                    };
            }
        }

        // Lignes haut vers bas, marge d'un pixel pour le contour #1A1410. pivotInArtPx en pixels depuis le bas-gauche du dessin.
        internal static Sprite BuildSprite(string[] rows, Vector2 pivotInArtPx, string name, bool outlined = true)
        {
            int margin = outlined ? 1 : 0;
            int artW = rows[0].Length;
            int artH = rows.Length;
            int w = artW + margin * 2;
            int h = artH + margin * 2;
            var px = new Color32[w * h];

            for (int row = 0; row < artH; row++)
            {
                int y = (artH - 1 - row) + margin;
                for (int x = 0; x < artW; x++)
                {
                    px[y * w + (x + margin)] = ColorOf(rows[row][x]);
                }
            }

            if (outlined)
            {
                AddOutline(px, w, h);
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(px);
            texture.Apply(false, true);

            Vector2 pivot = new Vector2((pivotInArtPx.x + margin) / w, (pivotInArtPx.y + margin) / h);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, w, h), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static Color32 ColorOf(char c)
        {
            switch (c)
            {
                case 'd': return SteelDark;
                case 'm': return SteelMid;
                case 'M': return SteelLight;
                case 'l': return SteelLight;
                case 'b': return SteelMid;
                case 'p': return Polymer;
                case 'h': return PolymerLight;
                case 'H': return PolymerLight;
                case 'w': return WoodDark;
                case 'W': return WoodLight;
                case 'B': return BrassBright;
                case 'g': return BrassDark;
                case 'C': return Copper;
                case 'R': return ShellRed;
                case 'r': return ShellRedDark;
                default: return default;
            }
        }

        internal static void AddOutline(Color32[] px, int w, int h)
        {
            var opaque = new bool[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                opaque[i] = px[i].a > 0;
            }

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (opaque[y * w + x]) continue;
                bool near = (x > 0 && opaque[y * w + x - 1])
                         || (x < w - 1 && opaque[y * w + x + 1])
                         || (y > 0 && opaque[(y - 1) * w + x])
                         || (y < h - 1 && opaque[(y + 1) * w + x]);
                if (near) px[y * w + x] = Outline;
            }
        }
    }
}

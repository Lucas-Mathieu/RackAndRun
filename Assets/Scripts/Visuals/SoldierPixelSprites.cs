using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Sprites pixel art du soldat (16 px/u, FilterMode.Point, contour #1A1410, palette jungle Vietnam) découpés par
    /// segment articulé pour remplacer les cubes 3D tout en gardant les os et les clips de mort existants.
    /// </summary>
    public static class SoldierPixelSprites
    {
        private static readonly Color32 HelmetLight = new Color32(0x63, 0x7A, 0x47, 0xFF);
        private static readonly Color32 HelmetMid = new Color32(0x49, 0x5E, 0x34, 0xFF);
        private static readonly Color32 HelmetDark = new Color32(0x34, 0x44, 0x26, 0xFF);
        private static readonly Color32 Band = new Color32(0x2B, 0x23, 0x1D, 0xFF);

        private static readonly Color32 SkinLight = new Color32(0xE4, 0xB0, 0x82, 0xFF);
        private static readonly Color32 SkinDark = new Color32(0xBA, 0x82, 0x56, 0xFF);
        private static readonly Color32 Eye = new Color32(0x1A, 0x14, 0x10, 0xFF);
        private static readonly Color32 Hair = new Color32(0x4A, 0x2E, 0x1A, 0xFF);

        private static readonly Color32 UniformLight = new Color32(0x5E, 0x74, 0x45, 0xFF);
        private static readonly Color32 UniformMid = new Color32(0x47, 0x5A, 0x33, 0xFF);
        private static readonly Color32 UniformDark = new Color32(0x33, 0x42, 0x25, 0xFF);

        private static readonly Color32 VestLight = new Color32(0x6C, 0x46, 0x29, 0xFF);
        private static readonly Color32 VestDark = new Color32(0x4A, 0x2E, 0x1A, 0xFF);
        private static readonly Color32 Brass = new Color32(0xE6, 0xBE, 0x58, 0xFF);

        private static readonly Color32 PantsFront = new Color32(0x54, 0x62, 0x40, 0xFF);
        private static readonly Color32 PantsFrontDark = new Color32(0x3F, 0x4B, 0x30, 0xFF);
        private static readonly Color32 PantsBack = new Color32(0x36, 0x40, 0x29, 0xFF);

        private static readonly Color32 BootLight = new Color32(0x4A, 0x2E, 0x1A, 0xFF);
        private static readonly Color32 BootDark = new Color32(0x32, 0x1E, 0x12, 0xFF);

        public sealed class SoldierSet
        {
            public Sprite Head;
            public Sprite Torso;
            public Sprite Hips;
            public Sprite ThighFront;
            public Sprite ThighBack;
            public Sprite ShinFront;
            public Sprite ShinBack;
            public Sprite BootFront;
            public Sprite BootBack;
            public Sprite UpperArmFront;
            public Sprite UpperArmBack;
            public Sprite ForearmFront;
            public Sprite ForearmBack;
        }

        private static SoldierSet _cached;

        // Casque M1 + visage de profil vers la droite.
        private static readonly string[] HeadRows =
        {
            "..kHHH..",
            ".khhhhh.",
            "BBBBBBBB",
            ".rrSSSS.",
            ".rSSSeS.",
            ".rSSSSs.",
            "..ssss..",
        };

        // Buste avec gilet tactique, sangles et ceinturon à boucle laiton.
        private static readonly string[] TorsoRows =
        {
            ".UUUUUU.",
            "UVvUUvVU",
            "UVvUUvVU",
            "uuVvVuuu",
            "uuVvVuuu",
            "uVVVVVuu",
            "dBBGBBBd",
        };

        private static readonly string[] HipsRows =
        {
            "PPPPP",
            "ppppp",
        };

        private static readonly string[] ThighFrontRows =
        {
            "PPP",
            "PPp",
            "PPp",
            "ppp",
        };

        private static readonly string[] ThighBackRows =
        {
            "qqq",
            "qqq",
            "qqq",
            "qqq",
        };

        private static readonly string[] ShinFrontRows =
        {
            "PPp",
            "PPp",
            "pp.",
            "pp.",
        };

        private static readonly string[] ShinBackRows =
        {
            "qqq",
            "qqq",
            "qq.",
            "qq.",
        };

        private static readonly string[] BootFrontRows =
        {
            ".TT..",
            "TTTTT",
            "ttttt",
        };

        private static readonly string[] BootBackRows =
        {
            ".tt..",
            "ttttt",
            "ttttt",
        };

        private static readonly string[] UpperArmFrontRows =
        {
            "UUu",
            "UUu",
            "UUu",
            "uuu",
        };

        private static readonly string[] UpperArmBackRows =
        {
            "ddd",
            "ddd",
            "ddd",
            "ddd",
        };

        private static readonly string[] ForearmFrontRows =
        {
            "SSs",
            "SSs",
            "SSs",
            "sss",
        };

        private static readonly string[] ForearmBackRows =
        {
            "sss",
            "sss",
            "sss",
            "sss",
        };

        public static SoldierSet Get()
        {
            if (_cached != null && _cached.Torso != null)
            {
                return _cached;
            }

            _cached = new SoldierSet
            {
                Head = Build(HeadRows, new Vector2(4f, 0.5f), "Soldier_Head"),
                Torso = Build(TorsoRows, new Vector2(4f, 0.5f), "Soldier_Torso"),
                Hips = Build(HipsRows, new Vector2(2.5f, 1f), "Soldier_Hips"),
                ThighFront = Build(ThighFrontRows, new Vector2(1.5f, 3.5f), "Soldier_ThighR"),
                ThighBack = Build(ThighBackRows, new Vector2(1.5f, 3.5f), "Soldier_ThighL"),
                ShinFront = Build(ShinFrontRows, new Vector2(1.5f, 3.5f), "Soldier_ShinR"),
                ShinBack = Build(ShinBackRows, new Vector2(1.5f, 3.5f), "Soldier_ShinL"),
                BootFront = Build(BootFrontRows, new Vector2(1.5f, 2.5f), "Soldier_BootR"),
                BootBack = Build(BootBackRows, new Vector2(1.5f, 2.5f), "Soldier_BootL"),
                UpperArmFront = Build(UpperArmFrontRows, new Vector2(1.5f, 3.5f), "Soldier_UpperArmR"),
                UpperArmBack = Build(UpperArmBackRows, new Vector2(1.5f, 3.5f), "Soldier_UpperArmL"),
                ForearmFront = Build(ForearmFrontRows, new Vector2(1.5f, 3.5f), "Soldier_ForearmR"),
                ForearmBack = Build(ForearmBackRows, new Vector2(1.5f, 3.5f), "Soldier_ForearmL"),
            };
            return _cached;
        }

        private static Sprite Build(string[] rows, Vector2 pivotInArtPx, string name)
        {
            const int margin = 1;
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

            WeaponPixelSprites.AddOutline(px, w, h);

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
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, w, h), pivot, WeaponPixelSprites.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static Color32 ColorOf(char c)
        {
            switch (c)
            {
                case 'H': return HelmetLight;
                case 'h': return HelmetMid;
                case 'k': return HelmetDark;
                case 'B': return Band;
                case 'S': return SkinLight;
                case 's': return SkinDark;
                case 'e': return Eye;
                case 'r': return Hair;
                case 'U': return UniformLight;
                case 'u': return UniformMid;
                case 'd': return UniformDark;
                case 'V': return VestLight;
                case 'v': return VestDark;
                case 'G': return Brass;
                case 'P': return PantsFront;
                case 'p': return PantsFrontDark;
                case 'q': return PantsBack;
                case 'T': return BootLight;
                case 't': return BootDark;
                default: return default;
            }
        }
    }
}

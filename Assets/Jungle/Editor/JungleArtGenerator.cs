using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Génère tout le pixel art de la jungle (arbres, fougères, fleurs, pont, cascade, eau, tuiles, rayons de lumière).
/// Menu : Tools > Jungle > Regenerate Art. Changer les seeds pour obtenir d'autres variantes.
/// </summary>
public static partial class JungleArtGenerator
{
    public const string ArtDir = "Assets/Jungle/Art";
    public const string TileAssetDir = "Assets/Jungle/Art/TileAssets";

    // ---------------- Palette ----------------
    static Color32 C(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
    static readonly Color32 None = new Color32(0, 0, 0, 0);
    // écorce
    static readonly Color32 BDeep = C("1E120C"), BDark = C("3A2418"), BMid = C("56372A"), BLight = C("74503A"), BHi = C("94694A");
    // feuillage
    static readonly Color32 LDeep = C("0F2A14"), LDark = C("1B4A22"), LMid = C("2C6E2C"), LHi = C("4E9A36"), LHi2 = C("8CCB48");
    // mousse
    static readonly Color32 MDark = C("2F5E24"), MMid = C("4F8A2E"), MHi = C("7DB940");
    // terre
    static readonly Color32 DDeep = C("2A1A0F"), DDark = C("442A18"), DMid = C("5C3A22"), DLight = C("74502F"), DRoot = C("33200F");
    // herbe
    static readonly Color32 GDeep = C("2A5A1E"), GDark = C("3E7F26"), GMid = C("5DA532"), GHi = C("8BCB45"), GHi2 = C("B9E66A");
    // pierre du pont
    static readonly Color32 SMortar = C("2A211D"), SDark = C("4A3B33"), SMid = C("6B5446"), SMid2 = C("7A6150"), SLight = C("93765F"), SHi = C("B39375");
    // eau
    static readonly Color32 WDeep = C("0F3A47"), WMid = C("1B6170"), WLight = C("3A9BA3"), WFoam = C("C4F2E6");
    // cailloux
    static readonly Color32 PDark = C("4F4A44"), PMid = C("7A746B"), PHi = C("A39C90");

    // kinds (pour l'outline et la mousse)
    const byte KBark = 1, KLeaf = 2, KVine = 3, KMoss = 4, KStone = 5, KDirt = 6, KGrass = 7, KWater = 8, KFlower = 9, KOutline = 10;

    // ---------------- Canvas ----------------
    class Cv
    {
        public int W, H, seed; public Color32[] px; public byte[] k; public bool wrap;
        readonly System.Random rng;
        public Cv(int w, int h, int s, bool wr = false) { W = w; H = h; seed = s; wrap = wr; px = new Color32[w * h]; k = new byte[w * h]; rng = new System.Random(s); }
        public float R() => (float)rng.NextDouble();
        public int RI(int a, int b) => rng.Next(a, b);
        int I(int x, int y)
        {
            if (y < 0 || y >= H) return -1;
            if (wrap) x = ((x % W) + W) % W; else if (x < 0 || x >= W) return -1;
            return y * W + x;
        }
        public void Set(int x, int y, Color32 c, byte kind) { int i = I(x, y); if (i < 0) return; px[i] = c; k[i] = c.a == 0 ? (byte)0 : kind; }
        public Color32 Get(int x, int y) { int i = I(x, y); return i < 0 ? None : px[i]; }
        public byte K(int x, int y) { int i = I(x, y); return i < 0 ? (byte)0 : k[i]; }
        public bool Op(int x, int y) => Get(x, y).a > 0;
    }

    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFF) / 65535f;
        }
    }

    static Color32 Bark(int lv) => lv <= 0 ? BDeep : lv == 1 ? BDark : lv == 2 ? BMid : lv == 3 ? BLight : BHi;
    static Color32 LighterStone(Color32 c) => c.Equals(SMid) ? SMid2 : c.Equals(SMid2) ? SLight : c.Equals(SLight) ? SHi : c;

    static void Outline(Cv c, Func<byte, Color32> colFor)
    {
        var add = new List<(int, int, Color32)>();
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                if (c.Op(x, y)) continue;
                byte nk = c.K(x - 1, y); if (nk == 0) nk = c.K(x + 1, y); if (nk == 0) nk = c.K(x, y + 1); if (nk == 0) nk = c.K(x, y - 1);
                if (nk != 0 && nk != KOutline) add.Add((x, y, colFor(nk)));
            }
        foreach (var a in add) c.Set(a.Item1, a.Item2, a.Item3, KOutline);
    }

    static void Moss(Cv c, byte onKind, float patchChance)
    {
        var add = new List<(int, int, Color32)>();
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                if (c.K(x, y) != onKind) continue;
                if (!c.Op(x, y + 1))
                {
                    add.Add((x, y, Hash(x, y, 90) < 0.5f ? MHi : MMid));
                    int drip = Hash(x, 0, c.seed + 91) < 0.3f ? 1 + (int)(Hash(x, 1, c.seed + 91) * 5) : (Hash(x, y, 92) < 0.6f ? 1 : 0);
                    for (int d = 1; d <= drip; d++) if (c.K(x, y - d) == onKind) add.Add((x, y - d, d == drip ? MDark : MMid));
                }
                else if (Hash(x / 4, y / 5, c.seed + 50) < patchChance && Hash(x, y, c.seed + 51) < 0.7f)
                    add.Add((x, y, Hash(x, y, 52) < 0.5f ? MMid : MDark));
            }
        foreach (var a in add) c.Set(a.Item1, a.Item2, a.Item3, KMoss);
    }

    static void Foliage(Cv c, int cx, int cy, int r)
    {
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float edgeN = Hash((cx + x) >> 1, (cy + y) >> 1, c.seed + 7);
                if (d > r - edgeN * 3f) continue;
                float ny = y / (float)r, nx = x / (float)r;
                float n = Hash((cx + x) >> 1, (cy + y) >> 1, c.seed + 3) - 0.5f;
                float l = ny * 0.7f - nx * 0.25f + n * 0.7f;
                Color32 col = l > 0.55f ? LHi2 : l > 0.15f ? LHi : l > -0.3f ? LMid : LDark;
                c.Set(cx + x, cy + y, col, KLeaf);
            }
    }

    static void Vine(Cv c, int x, int y, int len, int ph)
    {
        for (int i = 0; i < len; i++)
        {
            int xx = x + Mathf.RoundToInt(Mathf.Sin((i + ph) * 0.15f) * 1.3f); int yy = y - i;
            c.Set(xx, yy, LDark, KVine);
            if (i % 5 == 2) { c.Set(xx - 1, yy, LMid, KVine); c.Set(xx - 2, yy + 1, LHi, KVine); }
            if (i % 5 == 4) { c.Set(xx + 1, yy, LMid, KVine); c.Set(xx + 2, yy + 1, LHi, KVine); }
        }
        c.Set(x, y - len, LHi, KVine);
    }

    static void DiscLimb(Cv c, float cx, float cy, float r)
    {
        int r0 = Mathf.CeilToInt(r);
        for (int y = -r0; y <= r0; y++)
            for (int x = -r0; x <= r0; x++)
            {
                if (x * x + y * y > r * r + 0.5f) continue;
                int px = Mathf.RoundToInt(cx) + x, py = Mathf.RoundToInt(cy) + y;
                int lv = y >= r * 0.45f ? 3 : y <= -r * 0.5f ? 1 : 2;
                if (y >= r * 0.45f && x < 0) lv = 4;
                if (Hash(px >> 1, py >> 1, c.seed + 5) < 0.07f) lv--;
                c.Set(px, py, Bark(lv), KBark);
            }
    }

    static Sprite Save(Cv c, string rel, Vector2 pivot, bool repeat = false, string dir = null)
    {
        string path = (dir ?? ArtDir) + "/" + rel + ".png";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var t = new Texture2D(c.W, c.H, TextureFormat.RGBA32, false);
        t.SetPixels32(c.px); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = 16; imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        // pas de réduction à l'import pour les très grandes textures (dégradé de fond de la remontée)
        imp.maxTextureSize = Mathf.Max(2048, Mathf.NextPowerOfTwo(Mathf.Max(c.W, c.H)));
        imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect; s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = pivot;
        imp.SetTextureSettings(s); imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ================= ARBRE =================
    public static Sprite Tree(string name, int seed)
    {
        var c = new Cv(128, 192, seed);
        float ph = seed * 1.37f;
        Func<int, float> cxAt = y => c.W / 2f + 7f * Mathf.Sin(y * 0.028f + ph) + 3f * Mathf.Sin(y * 0.07f + ph * 2f);
        Func<int, float> hwAt = y => Mathf.Lerp(15f, 9f, y / (float)c.H) + (y < 28 ? (28 - y) * (28 - y) / 45f : 0f);
        int trunkTop = c.H - 24;

        // racines
        for (int r = 0; r < 5; r++)
        {
            int dir = r % 2 == 0 ? -1 : 1;
            float sy = c.RI(10, 26); float len = c.RI(16, 34) * (r >= 3 ? 0.6f : 1f);
            float sx = cxAt((int)sy) + dir * hwAt((int)sy) * 0.5f;
            int steps = Mathf.CeilToInt(len * 1.5f);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                DiscLimb(c, sx + dir * t * len, sy * Mathf.Pow(1 - t, 1.4f), Mathf.Lerp(r >= 3 ? 5f : 7f, 1.2f, t));
            }
        }
        // tronc torsadé
        for (int y = 0; y < trunkTop; y++)
        {
            float cx = cxAt(y), hw = hwAt(y);
            int x0 = Mathf.RoundToInt(cx - hw), x1 = Mathf.RoundToInt(cx + hw);
            for (int x = x0; x <= x1; x++)
            {
                float u = (x - x0) / (float)Mathf.Max(1, x1 - x0);
                float g = Mathf.Repeat(u * 3.2f + y * 0.04f + 0.25f * Mathf.Sin(y * 0.09f + ph), 1f);
                int lv = u < 0.12f ? 4 : u < 0.38f ? 3 : u < 0.75f ? 2 : 1;
                if (g < 0.14f) lv--;
                if (Hash(x >> 1, y >> 1, seed) < 0.06f) lv--;
                c.Set(x, y, Bark(lv), KBark);
            }
        }
        // branches + feuillage au bout
        int nb = c.RI(2, 4);
        for (int b = 0; b < nb; b++)
        {
            int dir = b % 2 == 0 ? -1 : 1;
            int by = c.RI((int)(c.H * 0.45f), (int)(c.H * 0.72f));
            float sx = cxAt(by) + dir * hwAt(by) * 0.6f;
            float len = c.RI(22, 38); int steps = Mathf.CeilToInt(len * 1.5f);
            Vector2 tip = Vector2.zero;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                tip = new Vector2(sx + dir * t * len, by + t * len * 0.35f + t * t * len * 0.55f);
                DiscLimb(c, tip.x, tip.y, Mathf.Lerp(5f, 1.5f, t));
            }
            Foliage(c, (int)tip.x, (int)tip.y, c.RI(9, 14));
        }
        // canopée
        for (int i = 0; i < 11; i++) Foliage(c, c.RI(8, c.W - 8), c.RI(c.H - 40, c.H - 6), c.RI(11, 20));
        Moss(c, KBark, 0.08f);
        // lianes
        for (int v = 0; v < 9; v++)
        {
            int x = c.RI(8, c.W - 8); int y = c.H - 1;
            while (y > 10 && !(c.K(x, y) == KLeaf && c.K(x, y - 1) != KLeaf)) y--;
            if (y <= 10) continue;
            Vine(c, x, y - 1, c.RI(18, 70), v * 7);
        }
        Outline(c, kk => kk == KLeaf || kk == KVine ? LDeep : BDeep);
        return Save(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    // ================= FOUGÈRE =================
    public static Sprite Fern(string name, int seed)
    {
        var c = new Cv(56, 34, seed);
        float bx = c.W / 2f;
        float[] angs = { -80, -58, -36, -16, 4, 22, 44, 66, 84 };
        int[] order = { 0, 8, 1, 7, 2, 6, 3, 5, 4 };
        foreach (int i in order)
        {
            float a = (angs[i] + c.RI(-6, 6)) * Mathf.Deg2Rad;
            float L = Mathf.Lerp(26f, 15f, Mathf.Abs(angs[i]) / 84f) + c.RI(-2, 3);
            bool back = Mathf.Abs(angs[i]) > 50;
            Vector2 p = new Vector2(bx, 0);
            int steps = (int)(L * 2);
            float sg = a >= 0 ? 1f : -1f;
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                float aa = a + sg * t * t * 1.1f;
                Vector2 fwd = new Vector2(Mathf.Sin(aa), Mathf.Cos(aa));
                p += fwd * 0.5f;
                c.Set(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), back ? LDark : LMid, KLeaf);
                if (s % 3 == 0 && t > 0.08f)
                {
                    float ll = (1 - t) * 6f + 1.5f;
                    Vector2 perp = new Vector2(fwd.y, -fwd.x);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 d = (perp * side * 0.85f + fwd * 0.55f).normalized;
                        bool upper = (perp * side).y > 0;
                        for (float q = 1; q <= ll; q += 0.7f)
                        {
                            Vector2 lp = p + d * q;
                            Color32 col = back ? (upper ? LMid : LDark) : (upper ? (q > ll * 0.6f ? LHi2 : LHi) : LMid);
                            c.Set(Mathf.RoundToInt(lp.x), Mathf.RoundToInt(lp.y), col, KLeaf);
                        }
                    }
                }
            }
        }
        Outline(c, _ => LDeep);
        return Save(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    // ================= BUISSON FLEURI =================
    public static Sprite FlowerBush(string name, int seed, Color32 petal, Color32 petal2)
    {
        var c = new Cv(48, 30, seed);
        Foliage(c, 12, 8, 9); Foliage(c, 36, 8, 9); Foliage(c, 24, 12, 11); Foliage(c, 17, 5, 7); Foliage(c, 31, 5, 7);
        int n = c.RI(5, 8);
        for (int f = 0; f < n; f++)
        {
            int x = c.RI(6, 42), y = c.RI(8, 22), tries = 0;
            while (tries++ < 40 && c.K(x, y) != KLeaf) { x = c.RI(6, 42); y = c.RI(8, 22); }
            Color32 p = f % 3 == 0 ? petal2 : petal;
            c.Set(x - 1, y, p, KFlower); c.Set(x + 1, y, p, KFlower); c.Set(x, y + 1, p, KFlower); c.Set(x, y - 1, p, KFlower);
            c.Set(x, y, C("FFE07A"), KFlower);
        }
        Outline(c, _ => LDeep);
        return Save(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    // ================= PONT EN PIERRE =================
    public static Sprite Bridge(string name, int seed)
    {
        var c = new Cv(128, 60, seed);
        float acx = 63.5f, arx = 46f, ary = 34f;
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 128; x++)
            {
                float ex = (x - acx) / arx, ey = y / ary; float e = ex * ex + ey * ey;
                if (e < 1f) continue;
                Color32 col;
                if (y >= 44)
                {
                    int seg = x / 16;
                    col = x % 16 == 0 ? SMortar : y == 47 ? SHi : y == 44 ? SDark : (Hash(seg, 0, seed) < 0.5f ? SLight : SMid2);
                }
                else if (e < 1.38f)
                {
                    float th = Mathf.Atan2(ey, ex);
                    float segf = th / (Mathf.PI / 13f); int seg = (int)segf; float fr = segf - seg;
                    if (e < 1.06f) col = SDark;
                    else if (fr < 0.12f || e > 1.33f) col = SMortar;
                    else { float l = Hash(seg, 1, seed); col = l < 0.33f ? SMid : l < 0.66f ? SMid2 : SLight; if (e < 1.12f) col = LighterStone(col); }
                }
                else
                {
                    int row = y / 6; int off = (row % 2) * 7; int bx = (x + off) / 14;
                    if (y % 6 == 0 || (x + off) % 14 == 0) col = SMortar;
                    else
                    {
                        float l = Hash(bx, row, seed + 3);
                        col = l < 0.3f ? SMid : l < 0.7f ? SMid2 : SLight;
                        if (y % 6 == 5) col = LighterStone(col); else if (y % 6 == 1) col = SDark;
                    }
                }
                c.Set(x, y, col, KStone);
            }
        // garde-corps
        for (int y = 48; y < 60; y++)
            for (int x = 0; x < 128; x++)
            {
                bool rail = y >= 55; bool post = (x % 16) < 3 || x >= 125;
                if (!(rail || post)) continue;
                Color32 col = y == 59 ? SHi : (y == 55 && !post) ? SDark : ((x % 16) == 0 && !rail) ? SLight : SMid2;
                if (rail && x % 32 == 0) col = SMortar;
                c.Set(x, y, col, KStone);
            }
        Moss(c, KStone, 0.06f);
        for (int v = 0; v < 8; v++)
        {
            int x = c.RI(22, 106); int y = 0;
            while (y < 44 && !c.Op(x, y)) y++;
            if (y >= 44 || y < 6) continue;
            Vine(c, x, y - 1, c.RI(4, Mathf.Min(20, y - 2)), v * 3);
        }
        Outline(c, kk => kk == KLeaf || kk == KVine || kk == KMoss ? LDeep : C("1A1412"));
        return Save(c, "Props/" + name, new Vector2(0.5f, 48f / 60f));
    }

    // ================= CASCADE (4 frames) =================
    public static Sprite[] Waterfall()
    {
        var res = new Sprite[4];
        for (int f = 0; f < 4; f++)
        {
            var c = new Cv(32, 144, 500);
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    int edge = Mathf.Min(x, c.W - 1 - x);
                    int strand = x / 2;
                    int yy = y + f * 6 + (int)(Hash(strand, 9, 21) * 40);   // chaque filet a son propre décalage
                    float s = Hash(strand, yy / 16, 11);
                    float b = Hash(x / 4, 0, 22);
                    Color32 baseCol = b < 0.4f ? WMid : b < 0.8f ? C("23707E") : WLight;
                    Color32 col = s > 0.84f ? WFoam : s > 0.6f ? WLight : baseCol;
                    if (edge < 2) col = s > 0.7f ? WMid : WDeep;
                    else if (edge < 4 && col.Equals(WFoam)) col = WLight;
                    if (y < 16)
                    {
                        float fo = Hash(x / 2, (y + f * 3) / 2, 13);
                        if (fo > y / 16f * 0.85f) col = fo > 0.7f ? WFoam : WLight;
                    }
                    c.Set(x, y, col, KWater);
                }
            res[f] = Save(c, "Props/Waterfall_" + f, new Vector2(0.5f, 0f));
        }
        return res;
    }

    // ================= EAU (tuiles) =================
    public static Sprite[] WaterTop()
    {
        var res = new Sprite[4];
        for (int f = 0; f < 4; f++)
        {
            var c = new Cv(16, 16, 600, true);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    Color32 col = y >= 13 ? WLight : y >= 9 ? WMid : WDeep;
                    if (y == 15) { float w = Mathf.Sin((x + f * 4) * Mathf.PI * 2f / 16f); col = w > 0.25f ? WFoam : w > -0.45f ? WLight : None; }
                    if (y == 14) { float w = Mathf.Sin((x + f * 4 + 2) * Mathf.PI * 2f / 16f); if (w > 0.6f) col = WFoam; }
                    if ((y == 11 || y == 6) && Hash(((x + f * 2 + y) & 15) / 4, y, 7) > 0.6f) col = WLight;
                    c.Set(x, y, col, KWater);
                }
            res[f] = Save(c, "Tiles/Water_Top_" + f, new Vector2(0.5f, 0.5f));
        }
        return res;
    }

    public static Sprite WaterDeep()
    {
        var c = new Cv(16, 16, 601, true);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                Color32 col = Hash(x >> 1, y >> 1, 3) < 0.12f ? WMid : WDeep;
                if (y == 9 && x >= 3 && x <= 7) col = WMid;
                c.Set(x, y, col, KWater);
            }
        return Save(c, "Tiles/Water_Deep", new Vector2(0.5f, 0.5f));
    }

    // ================= RAYONS DE LUMIÈRE =================
    public static Sprite LightRays() => LightRays(new Color32(220, 255, 230, 255), null);

    /// <summary>Rayons de lumière teintés ; dir = dossier d'art (null = jungle).</summary>
    public static Sprite LightRays(Color32 tint, string dir)
    {
        var c = new Cv(256, 240, 700, true);
        var alpha = new float[c.W * c.H];
        for (int b = 0; b < 5; b++)
        {
            float x0 = c.RI(0, 256), w = c.RI(8, 22);
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    float dx = x - (x0 + (c.H - y) * 0.42f); dx -= 256f * Mathf.Round(dx / 256f);
                    float d = Mathf.Abs(dx); if (d > w) continue;
                    float a = (1 - d / w) * Mathf.Pow(y / (float)c.H, 0.6f);
                    alpha[y * c.W + x] = Mathf.Max(alpha[y * c.W + x], a);
                }
        }
        int[,] bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                float a = alpha[y * c.W + x];
                int lvl = a > 0.55f ? 2 : a > 0.25f ? 1 : (a > 0.08f && a * 64f > bayer[y & 3, x & 3]) ? 1 : 0;
                if (lvl == 0) continue;
                c.Set(x, y, new Color32(tint.r, tint.g, tint.b, (byte)(lvl == 2 ? 44 : 22)), 11);
            }
        return Save(c, "Background/LightRays", new Vector2(0.5f, 0f), true, dir);
    }

    // ================= TUILES SOL =================
    static void DirtFill(Cv c, int seed)
    {
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float n = Hash(x >> 1, y >> 1, seed), n2 = Hash(x, y, seed + 1);
                Color32 col = n < 0.18f ? DDark : n > 0.85f ? DLight : DMid;
                if (n2 < 0.05f) col = DDeep;
                c.Set(x, y, col, KDirt);
            }
        if (Hash(seed, 0, 3) < 0.6f)
        {
            int px = 1 + (int)(Hash(seed, 1, 3) * 11), py = 1 + (int)(Hash(seed, 2, 3) * 5);
            c.Set(px, py + 1, PMid, KDirt); c.Set(px + 1, py + 1, PHi, KDirt); c.Set(px + 2, py + 1, PMid, KDirt);
            c.Set(px, py, PDark, KDirt); c.Set(px + 1, py, PMid, KDirt); c.Set(px + 2, py, PDark, KDirt);
        }
        if (Hash(seed, 3, 3) < 0.5f)
        {
            int rx = 1 + (int)(Hash(seed, 5, 3) * 8), ry = 2 + (int)(Hash(seed, 4, 3) * 6);
            for (int i = 0; i < 6; i++) c.Set(rx + i, ry + ((i / 2) % 2), DRoot, KDirt);
        }
    }

    public static Sprite GrassTile(string name, int seed, int edge, bool platform)
    {
        var c = new Cv(16, 16, seed);
        DirtFill(c, seed);
        int[] depth = new int[16];
        for (int x = 0; x < 16; x++)
        {
            int gh = 5 + (Hash(x, 0, seed + 10) < 0.35f ? 1 : 0);
            if (Hash(x, 1, seed + 10) < 0.28f) gh += 1 + (int)(Hash(x, 2, seed + 10) * 3);
            depth[x] = gh;
            bool blade = Hash(x, 3, seed + 10) >= 0.45f;
            for (int d = 0; d < gh; d++)
            {
                Color32 col = d == 0 ? (blade ? GHi2 : None) : d == 1 ? (blade ? GHi : GHi2) : d <= 3 ? GMid : d < gh - 1 ? GDark : GDeep;
                c.Set(x, 15 - d, col, KGrass);
            }
            c.Set(x, 15 - gh, DDeep, KDirt);
        }
        if (platform)
        {
            for (int x = 0; x < 16; x++)
            {
                int b = 2 + (int)(Hash(x >> 1, 5, seed) * 3);
                if (edge == -1) b += Mathf.Max(0, 4 - x) * 2;
                if (edge == 1) b += Mathf.Max(0, x - 11) * 2;
                for (int y = 0; y < b; y++) c.Set(x, y, None, 0);
                if (c.K(x, b) == KDirt) c.Set(x, b, DDeep, KDirt);
                if (Hash(x, 6, seed) < 0.2f) { int rl = 1 + (int)(Hash(x, 7, seed) * 3); for (int i = 1; i <= rl; i++) c.Set(x, b - i, DRoot, KDirt); }
            }
        }
        if (edge != 0)
        {
            int ex = edge < 0 ? 0 : 15, ix = edge < 0 ? 1 : 14;
            for (int y = 0; y < 16; y++)
            {
                if (c.K(ex, y) == KDirt) c.Set(ex, y, DDeep, KDirt);
                if (c.K(ix, y) == KDirt && Hash(ix, y, seed) < 0.5f) c.Set(ix, y, DDark, KDirt);
            }
            int dd = depth[ex] + 2;
            for (int d = 0; d < dd; d++) c.Set(ex, 15 - d, d == 0 ? None : d == 1 ? GHi : d < depth[ex] ? GMid : GDark, KGrass);
            c.Set(ix, 15, GHi2, KGrass);
        }
        return Save(c, "Tiles/" + name, new Vector2(0.5f, 0.5f));
    }

    public static Sprite DirtTile(string name, int seed, int edge)
    {
        var c = new Cv(16, 16, seed);
        DirtFill(c, seed);
        if (edge != 0)
        {
            int ex = edge < 0 ? 0 : 15, ix = edge < 0 ? 1 : 14;
            for (int y = 0; y < 16; y++) { c.Set(ex, y, DDeep, KDirt); if (Hash(ix, y, seed) < 0.5f) c.Set(ix, y, DDark, KDirt); }
        }
        return Save(c, "Tiles/" + name, new Vector2(0.5f, 0.5f));
    }

    static T TileAsset<T>(string name, Action<T> setup, string dir = null) where T : TileBase
    {
        dir = dir ?? TileAssetDir;
        Directory.CreateDirectory(dir);
        string path = dir + "/" + name + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<T>(path);
        bool isNew = t == null;
        if (isNew) t = ScriptableObject.CreateInstance<T>();
        setup(t);
        if (isNew) AssetDatabase.CreateAsset(t, path); else EditorUtility.SetDirty(t);
        return t;
    }

    static Tile SimpleTile(string name, Sprite s, Tile.ColliderType col, string dir = null)
        => TileAsset<Tile>(name, t => { t.sprite = s; t.colliderType = col; }, dir);

    // ================= JOUEUR (explorateur) =================
    static void Rect(Cv c, int x, int y, int w, int h, Color32 col, byte kind) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) c.Set(x + i, y + j, col, kind); }

    // legA/legB : décalage x des jambes avant/arrière ; liftA/liftB : jambe levée ; arm : -1 arrière, 0, 1 avant, 2 levé ; bob : décalage du buste
    static Sprite PlayerFrame(string name, int legA, int legB, int liftA, int liftB, int arm, int bob)
    {
        var c = new Cv(16, 24, 900);
        Color32 skin = C("E2A877"), skinD = C("B97E55"), shirt = C("3F7F3B"), shirtL = C("5FA54A"), shirtD = C("2B5A2A"),
                pants = C("B38B5C"), pantsD = C("8A6A44"), boot = C("3A2418"), bootL = C("5A3A26"),
                hat = C("8A5A32"), hatL = C("B07A44"), hatBand = C("4A2E1A"), scarf = C("D0483B"), scarfD = C("9E3329"),
                hair = C("4A2E1A"), eye = C("1A1410"), belt = C("4A2E1A"), buckle = C("F2C43A");
        const byte K = 20;
        // jambe arrière (plus sombre)
        int bx = 6 + legB; Rect(c, bx, 2 + liftB, 2, 6 - liftB, pantsD, K); Rect(c, bx, liftB, 3, 2, boot, K);
        // jambe avant
        int ax = 8 + legA; Rect(c, ax, 2 + liftA, 2, 6 - liftA, pants, K); Rect(c, ax, liftA, 3, 2, boot, K); c.Set(ax + 2, liftA + 1, bootL, K);
        // bras arrière
        if (arm == 2) { Rect(c, 3, 12 + bob, 2, 4, shirtD, K); c.Set(3, 16 + bob, skinD, K); }
        else { int ox = arm == 1 ? -1 : arm == -1 ? 1 : 0; Rect(c, 4 + ox, 9 + bob, 2, 4, shirtD, K); c.Set(4 + ox, 9 + bob, skinD, K); }
        // buste
        Rect(c, 5, 8 + bob, 6, 6, shirt, K); Rect(c, 5, 9 + bob, 1, 5, shirtL, K); Rect(c, 10, 9 + bob, 1, 5, shirtD, K);
        Rect(c, 5, 8 + bob, 6, 1, belt, K); c.Set(8, 8 + bob, buckle, K);
        // écharpe
        Rect(c, 5, 13 + bob, 7, 1, scarf, K); c.Set(4, 13 + bob, scarfD, K); c.Set(3, 12 + bob, scarfD, K); c.Set(2, 12 + bob, scarf, K);
        // tête
        Rect(c, 6, 14 + bob, 5, 5, skin, K); Rect(c, 6, 14 + bob, 1, 5, skinD, K);
        Rect(c, 6, 17 + bob, 2, 2, hair, K); c.Set(9, 16 + bob, eye, K); c.Set(10, 15 + bob, skinD, K);
        // chapeau
        Rect(c, 4, 19 + bob, 9, 1, hat, K); Rect(c, 6, 20 + bob, 5, 2, hat, K); Rect(c, 6, 20 + bob, 5, 1, hatBand, K);
        Rect(c, 7, 21 + bob, 3, 1, hatL, K); c.Set(12, 19 + bob, hatL, K);
        // bras avant
        if (arm == 2) { Rect(c, 11, 12 + bob, 2, 4, shirtL, K); c.Set(12, 16 + bob, skin, K); }
        else { int ox = arm == 1 ? 1 : arm == -1 ? -1 : 0; Rect(c, 10 + ox, 9 + bob, 2, 4, shirt, K); c.Set(10 + ox, 9 + bob, skin, K); c.Set(11 + ox, 9 + bob, skin, K); }
        Outline(c, _ => C("1A1410"));
        return Save(c, "Characters/" + name, new Vector2(0.5f, 0f));
    }

    public static Sprite[][] PlayerFrames()
    {
        var idle = new[] { PlayerFrame("Player_Idle_0", 0, 0, 0, 0, 0, 0), PlayerFrame("Player_Idle_1", 0, 0, 0, 0, 0, -1) };
        var run = new[] {
            PlayerFrame("Player_Run_0",  2, -2, 0, 1,  1,  0),
            PlayerFrame("Player_Run_1",  0,  0, 1, 0,  0, -1),
            PlayerFrame("Player_Run_2", -2,  2, 1, 0, -1,  0),
            PlayerFrame("Player_Run_3",  0,  0, 0, 1,  0, -1) };
        var jump = new[] { PlayerFrame("Player_Jump", 1, -1, 2, 1, 2, 0) };
        var fall = new[] { PlayerFrame("Player_Fall", 2, -2, 0, 0, 2, 0) };
        return new[] { idle, run, jump, fall };
    }

    // ================= TOUT GÉNÉRER =================
    [MenuItem("Tools/Jungle/Regenerate Art")]
    public static void GenerateAll()
    {
        Tree("Tree_A", 11); Tree("Tree_B", 23); Tree("Tree_C", 37);
        Fern("Fern_A", 3); Fern("Fern_B", 9);
        FlowerBush("FlowerBush_Red", 4, C("E3473A"), C("F28A3A"));
        FlowerBush("FlowerBush_Pink", 8, C("E8609A"), C("F2C43A"));
        Bridge("Bridge", 5);
        Waterfall();
        LightRays();
        PlayerFrames();
        BackgroundArt();
        LevelArt();

        // tuiles
        for (int v = 0; v < 3; v++)
        {
            SimpleTile("Grass_" + v, GrassTile("Grass_" + v, 100 + v, 0, false), Tile.ColliderType.Grid);
            SimpleTile("Dirt_" + v, DirtTile("Dirt_" + v, 200 + v, 0), Tile.ColliderType.Grid);
        }
        SimpleTile("Grass_L", GrassTile("Grass_L", 110, -1, false), Tile.ColliderType.Grid);
        SimpleTile("Grass_R", GrassTile("Grass_R", 111, 1, false), Tile.ColliderType.Grid);
        SimpleTile("Dirt_L", DirtTile("Dirt_L", 210, -1), Tile.ColliderType.Grid);
        SimpleTile("Dirt_R", DirtTile("Dirt_R", 211, 1), Tile.ColliderType.Grid);
        SimpleTile("Plat_L", GrassTile("Plat_L", 120, -1, true), Tile.ColliderType.Grid);
        SimpleTile("Plat_M", GrassTile("Plat_M", 121, 0, true), Tile.ColliderType.Grid);
        SimpleTile("Plat_R", GrassTile("Plat_R", 122, 1, true), Tile.ColliderType.Grid);
        SimpleTile("Water_Deep", WaterDeep(), Tile.ColliderType.None);
        var frames = WaterTop();
        TileAsset<AnimatedTile>("Water_Top", t =>
        {
            t.m_AnimatedSprites = frames; t.m_MinSpeed = 5f; t.m_MaxSpeed = 5f; t.m_TileColliderType = Tile.ColliderType.None;
        });
        AssetDatabase.SaveAssets();
        Debug.Log("[Jungle] Art régénéré dans " + ArtDir);
    }
}

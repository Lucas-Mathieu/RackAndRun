using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Pixel art du niveau souterrain (menu Tools > Underground > Regenerate Art), même style que la jungle et l'eau :
/// tuiles 16 px, contour sombre, auto-raccord. Tout est rangé dans Assets/Underground/Art.
///  - terrains : roche de mine, briques de donjon, roche à cristaux, roche de magma
///  - murs de fond (sans collision) : paroi de grotte, mur de briques
///  - plateformes traversables : planches de mine, rails, dalle de pierre
///  - piques (4 sens), lave (surface animée + fond)
///  - décor : cristaux, stalagmites, tonneau, caisse, wagonnet, pioche, champignons, os, torche, lanterne,
///    stalactite, chaîne, poutres de soutènement
///  - fonds en parallaxe
/// </summary>
public static partial class JungleArtGenerator
{
    public const string UgArtDir = "Assets/Underground/Art";
    public const string UgTileDir = "Assets/Underground/Art/TileAssets";
    public const string UgDecorTileDir = "Assets/Underground/Art/TileAssets/Decor";

    // roche de mine (galets brun-gris)
    static readonly Color32 UcO = C("1A1310"), UcD = C("33261F"), UcM = C("4E3B2F"), UcM2 = C("5E4838"), UcL = C("7A604A"), UcH = C("9E8264"), UcTop = C("BCA27E");
    // paroi de grotte (fond)
    static readonly Color32 UwO = C("100B09"), UwD = C("1A1411"), UwM = C("221A15"), UwL = C("2C221B"), UwH = C("372A21");
    // mur de briques (fond)
    static readonly Color32 UbO = C("0E0B0A"), UbD = C("17120F"), UbM = C("201915"), UbL = C("2A211B"), UbH = C("342920");
    // roche à cristaux (violette)
    static readonly Color32 CrO = C("140C22"), CrD = C("241838"), CrM = C("36284E"), CrM2 = C("44335F"), CrL = C("5E4A7E"), CrH = C("8670A8");
    // cristaux roses et bleus
    static readonly Color32 XpD = C("7A1450"), XpM = C("D63A86"), XpL = C("FF7EBE"), XpH = C("FFD8EE");
    static readonly Color32 XbD = C("1A2E78"), XbM = C("3466D8"), XbL = C("7EB4FF"), XbH = C("DCF0FF");
    // roche de magma
    static readonly Color32 MgO = C("0E0606"), MgD = C("1C0C0B"), MgM = C("2A1311"), MgM2 = C("381A15"), MgEmber = C("5E2014"),
                            MgGlow1 = C("FFB04A"), MgGlow2 = C("F0662A"), MgGlow3 = C("A8321A");
    // lave
    static readonly Color32 LvH = C("FFF0A0"), LvL = C("FFC040"), LvM = C("F57A22"), LvD = C("D04418"), LvDD = C("9A2A14");
    // bois et métal
    static readonly Color32 WdO = C("2E1A0E"), WdD = C("5E3A1E"), WdM = C("8A5A30"), WdL = C("B07840"), WdH = C("D49A5A");
    static readonly Color32 MtO = C("22262C"), MtD = C("4A515C"), MtM = C("7A838F"), MtL = C("AEB6C0"), MtH = C("E4E8EC");

    const byte KUg = 31, KUgWood = 32, KUgMetal = 33, KUgCrystal = 34, KUgGlow = 35, KUgFlame = 36;

    static Sprite USave(Cv c, string rel, Vector2 pivot, bool repeat = false) => Save(c, rel, pivot, repeat, UgArtDir);
    /// <summary>Décor posé : le pied est 2 px sous le bas de la case où on le peint.</summary>
    static Vector2 Stand(int h) => new Vector2(0.5f, 10f / h);
    /// <summary>Décor suspendu : le haut est 2 px au-dessus du haut de la case (accroché au plafond).</summary>
    static Vector2 Hang(int h) => new Vector2(0.5f, 1f - 10f / h);

    static Color32 WithA(Color32 c, byte a) => new Color32(c.r, c.g, c.b, a);

    /// <summary>Halo lumineux tramé autour des pixels opaques (lanternes, torches, cristaux).</summary>
    static void Halo(Cv c, Color32 col, float radius, byte alpha, System.Func<int, int, bool> source)
    {
        var src = new List<Vector2Int>();
        for (int y = 0; y < c.H; y++) for (int x = 0; x < c.W; x++) if (source(x, y)) src.Add(new Vector2Int(x, y));
        var add = new List<(int, int, byte)>();
        int r = Mathf.CeilToInt(radius);
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                if (c.Op(x, y)) continue;
                float best = 99f;
                foreach (var s in src) { float dx = s.x - x, dy = s.y - y; if (Mathf.Abs(dx) <= r && Mathf.Abs(dy) <= r) best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dy * dy)); }
                if (best > radius) continue;
                float f = 1f - best / radius;
                if (f * 16f > Bayer4[y & 3, x & 3] * 0.7f) add.Add((x, y, (byte)(alpha * (0.45f + 0.55f * f))));
            }
        foreach (var a in add) c.Set(a.Item1, a.Item2, WithA(col, a.Item3), KUgGlow);
    }

    // =====================================================================
    //  TERRAINS AUTO-RACCORD (même découpe que la roche de l'eau : EdgeDist)
    // =====================================================================
    // galets : centres fixes, motif périodique sur 16 px, donc continu d'une tuile à l'autre
    static readonly Vector2Int[] CobblePts =
        { new Vector2Int(2, 2), new Vector2Int(9, 2), new Vector2Int(14, 7), new Vector2Int(5, 8), new Vector2Int(11, 11), new Vector2Int(1, 13), new Vector2Int(7, 14) };

    static void Cobble(int x, int y, out int idx, out float vx, out float vy, out float gap)
    {
        float d1 = 1e9f, d2 = 1e9f; idx = 0; vx = vy = 0f;
        for (int i = 0; i < CobblePts.Length; i++)
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    float dx = x + 0.5f - (CobblePts[i].x + 0.5f + ox * 16), dy = y + 0.5f - (CobblePts[i].y + 0.5f + oy * 16);
                    float d = Mathf.Sqrt(dx * dx + dy * dy * 1.6f);
                    if (d < d1) { d2 = d1; d1 = d; idx = i; vx = dx; vy = dy; } else if (d < d2) d2 = d;
                }
        gap = d2 - d1;
    }

    /// <summary>Roche de mine : galets arrondis, dessus poussiéreux clair.</summary>
    static Color32[] CaveRockPixels(int key, int seed)
    {
        bool N = (key & 1) != 0;
        var c = new Cv(16, 16, seed);
        Color32[] stones = { UcM, UcM2, UcM, UcL, UcM2, UcM, UcM2 };
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                Cobble(x, y, out int idx, out float vx, out float vy, out float gap);
                Color32 col;
                if (d == 0) col = UcO;
                else if (!N && 15 - y <= 1 && d <= 2) col = 15 - y == 0 ? UcTop : UcH;
                else if (gap < 1.0f) col = UcD;
                else
                {
                    col = stones[idx];
                    if (vy > 1.4f && gap < 2.6f) col = stones[idx].Equals(UcL) ? UcH : UcL;     // arête éclairée
                    else if (vy < -1.4f && gap < 2.4f) col = UcD;                              // ombre dessous
                    else if (Hash(x, y, seed) < 0.06f) col = UcD;                             // grain
                    else if (Hash(x, y, seed + 1) < 0.04f) col = UcL;
                }
                if (d == 1 && col.Equals(UcD) == false && N) col = UcL;   // flancs
                c.Set(x, y, col, KUg);
            }
        return c.px;
    }

    /// <summary>Briques de donjon 8x4 décalées ; chaperon de pierre sur le dessus.</summary>
    static Color32[] DungeonBrickPixels(int key, int seed)
    {
        bool N = (key & 1) != 0;
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                int row = y >> 2, off = (row & 1) * 4, bx = ((x + off) & 15) >> 3;
                bool mortar = (y & 3) == 0 || ((x + off) & 7) == 0;
                float b = Hash(bx, row, 91);
                Color32 col;
                if (d == 0) col = SMortar;
                else if (!N && y >= 12)
                    col = y == 15 ? SHi : y == 14 ? SLight : y == 13 ? SMid2 : SMortar;    // chaperon
                else if (d == 1) col = SLight;
                else if (mortar) col = SDark;
                else
                {
                    col = b < 0.33f ? SMid : b < 0.7f ? SMid2 : SLight;
                    if ((y & 3) == 3) col = LighterStone(col);
                    else if ((y & 3) == 1 && Hash(x, y, 3) < 0.5f) col = SMid;
                    if (Hash(x, y, seed + 7) < 0.04f) col = SDark;                         // usure
                }
                c.Set(x, y, col, KUg);
            }
        if (Hash(seed, 4, 8) < 0.35f)                                                       // fissure
        {
            int fx = 3 + (int)(Hash(seed, 5, 8) * 10), fy = 3 + (int)(Hash(seed, 6, 8) * 6);
            for (int k = 0; k < 4; k++) if (c.K(fx + (k & 1), fy + k) == KUg && EdgeDist(key, fx, fy + k) > 1) c.Set(fx + (k & 1), fy + k, SMortar, KUg);
        }
        return c.px;
    }

    /// <summary>Roche violette des grottes à cristaux, éclats de cristal incrustés sur les bords.</summary>
    static Color32[] CrystalRockPixels(int key, int seed)
    {
        bool N = (key & 1) != 0, E = (key & 2) != 0, W = (key & 8) != 0;
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                Color32 col;
                if (d == 0) col = CrO;
                else if (d == 1) col = (!N && y >= 13) ? CrH : CrL;
                else if (d == 2) col = CrM2;
                else
                {
                    col = Hash(x >> 1, y >> 1, 7) < 0.28f ? CrM2 : CrM;
                    if (Hash(x >> 2, y >> 2, 9) < 0.2f && Hash(x, y, 2) < 0.5f) col = CrL;   // bosses
                    if (Hash(x, y, seed) < 0.06f) col = CrD;                                  // creux
                }
                c.Set(x, y, col, KUg);
            }
        // éclats de cristal sur les bords exposés
        void Shard(int sx, int sy, int dx, int dy, bool pink)
        {
            Color32 l = pink ? XpL : XbL, m = pink ? XpM : XbM, h = pink ? XpH : XbH;
            for (int k = 0; k < 3; k++)
            {
                int px = sx + dx * k, py = sy + dy * k;
                if (c.K(px, py) != KUg) break;
                c.Set(px, py, k == 2 ? h : l, KUgCrystal);
                int qx = px + dy, qy = py + dx;   // épaisseur, perpendiculaire
                if (k < 2 && c.K(qx, qy) == KUg) c.Set(qx, qy, m, KUgCrystal);
            }
        }
        bool pk = Hash(seed, 1, 3) < 0.5f;
        if (!N && Hash(seed, 2, 3) < 0.55f) Shard(3 + (int)(Hash(seed, 3, 3) * 9), 13, 0, 1, pk);
        if (!W && Hash(seed, 4, 3) < 0.35f) Shard(2, 4 + (int)(Hash(seed, 5, 3) * 7), -1, 0, !pk);
        if (!E && Hash(seed, 6, 3) < 0.35f) Shard(13, 4 + (int)(Hash(seed, 7, 3) * 7), 1, 0, pk);
        return c.px;
    }

    /// <summary>Roche de magma : sombre, bords incandescents, fissures de lave.</summary>
    static Color32[] MagmaRockPixels(int key, int seed)
    {
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                Color32 col;
                if (d == 0) col = MgO;
                else if (d == 1) col = Hash(x, y, seed + 3) < 0.3f ? MgGlow1 : MgGlow2;
                else if (d == 2) col = Hash(x, y, seed + 4) < 0.55f ? MgGlow3 : MgM2;
                else
                {
                    col = Hash(x >> 1, y >> 1, 3) < 0.3f ? MgM2 : MgM;
                    if (Hash(x, y, seed) < 0.08f) col = MgD;
                    else if (Hash(x, y, seed + 1) < 0.03f) col = MgEmber;
                }
                c.Set(x, y, col, KUg);
            }
        if (Hash(seed, 1, 1) < 0.3f)                                                        // fine fissure de lave, à peine rougeoyante
        {
            int fx = 3 + (int)(Hash(seed, 2, 1) * 4), fy = 4 + (int)(Hash(seed, 3, 1) * 7);
            for (int k = 0; k < 7; k++)
            {
                if (EdgeDist(key, fx, fy) > 3) c.Set(fx, fy, k == 3 ? MgGlow2 : MgGlow3, KUg);
                fx++;
                if (Hash(seed, k, 2) < 0.3f) fy += Hash(seed, k, 4) < 0.5f ? 1 : -1;
            }
        }
        return c.px;
    }

    /// <summary>Paroi de grotte en fond : galets sombres, sans collision.</summary>
    static Color32[] CaveWallPixels(int key, int seed)
    {
        var c = new Cv(16, 16, seed);
        Color32[] stones = { UwM, UwL, UwM, UwH, UwL, UwM, UwL };
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                Cobble((x + 5) & 15, (y + 3) & 15, out int idx, out float vx, out float vy, out float gap);
                Color32 col = d == 0 ? UwO : gap < 1f ? UwD : stones[idx];
                if (d > 0 && gap >= 1f && vy > 1.6f && gap < 2.4f) col = UwH;
                if (d > 0 && Hash(x, y, seed) < 0.05f) col = UwD;
                c.Set(x, y, col, KUg);
            }
        return c.px;
    }

    /// <summary>Mur de briques sombres en fond, sans collision.</summary>
    static Color32[] BrickWallPixels(int key, int seed)
    {
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                int row = y >> 2, off = (row & 1) * 4, bx = ((x + off) & 15) >> 3;
                bool mortar = (y & 3) == 0 || ((x + off) & 7) == 0;
                float b = Hash(bx, row, 93);
                Color32 col = d == 0 ? UbO : mortar ? UbD : b < 0.4f ? UbM : b < 0.8f ? UbL : UbH;
                if (!mortar && d > 0 && (y & 3) == 3 && b > 0.3f) col = UbH;
                if (d > 0 && Hash(x, y, seed) < 0.04f) col = UbD;
                c.Set(x, y, col, KUg);
            }
        return c.px;
    }

    // =====================================================================
    //  PLATEFORMES TRAVERSABLES (calque Planks)
    // =====================================================================
    static Sprite MinePlankSprite(int mask)
    {
        bool E = (mask & 2) != 0, W = (mask & 8) != 0;
        var c = new Cv(16, 16, 510 + mask);
        int x0 = W ? 0 : 1, x1 = E ? 15 : 14;
        for (int y = 10; y < 16; y++)
            for (int x = x0; x <= x1; x++)
            {
                Color32 col = y == 15 ? WdH : y == 14 ? WdL : y == 10 ? WdD : WdM;
                if ((x & 7) == 0 && y > 10 && y < 15) col = WdD;                        // bout des planches
                if (y == 12 && Hash(x >> 1, 0, mask) < 0.3f) col = WdD;                  // veinure
                c.Set(x, y, col, KUgWood);
            }
        c.Set(2, 13, MtL, KUgMetal); c.Set(10, 13, MtL, KUgMetal);
        // pieds et jambes de force aux extrémités
        if (!W) { Rect(c, 2, 0, 3, 10, WdM, KUgWood); for (int y = 0; y < 10; y++) c.Set(2, y, WdD, KUgWood); for (int k = 0; k < 5; k++) c.Set(5 + k, 9 - k, WdL, KUgWood); }
        if (!E) { Rect(c, 11, 0, 3, 10, WdM, KUgWood); for (int y = 0; y < 10; y++) c.Set(13, y, WdD, KUgWood); for (int k = 0; k < 5; k++) c.Set(10 - k, 9 - k, WdL, KUgWood); }
        Outline(c, _ => WdO);
        return USave(c, "Tiles/MinePlank_" + mask, new Vector2(0.5f, 0.5f));
    }

    static Sprite RailSprite(int mask)
    {
        bool E = (mask & 2) != 0, W = (mask & 8) != 0;
        var c = new Cv(16, 16, 520 + mask);
        int x0 = W ? 0 : 1, x1 = E ? 15 : 14;
        for (int x = x0; x <= x1; x++)
        {
            if ((x & 7) >= 1 && (x & 7) <= 4)                                             // traverses
                for (int y = 9; y <= 12; y++) c.Set(x, y, y == 12 ? WdL : (x & 7) == 1 ? WdD : WdM, KUgWood);
            c.Set(x, 13, MtD, KUgMetal); c.Set(x, 14, MtM, KUgMetal); c.Set(x, 15, MtH, KUgMetal);
        }
        if (!W) { Rect(c, 1, 12, 4, 4, C("B03A2A"), KUgMetal); Rect(c, 1, 15, 4, 1, C("E0604A"), KUgMetal); }   // butoir
        if (!E) { Rect(c, 11, 12, 4, 4, C("B03A2A"), KUgMetal); Rect(c, 11, 15, 4, 1, C("E0604A"), KUgMetal); }
        Outline(c, _ => MtO);
        return USave(c, "Tiles/Rail_" + mask, new Vector2(0.5f, 0.5f));
    }

    static Sprite StoneSlabSprite(int mask)
    {
        bool E = (mask & 2) != 0, W = (mask & 8) != 0;
        var c = new Cv(16, 16, 530 + mask);
        int x0 = W ? 0 : 1, x1 = E ? 15 : 14;
        for (int y = 10; y < 16; y++)
            for (int x = x0; x <= x1; x++)
            {
                Color32 col = y == 15 ? SHi : y == 14 ? SLight : y == 10 ? SDark : (Hash(x >> 2, y, mask) < 0.4f ? SMid2 : SMid);
                if ((x & 7) == 0 && y > 10 && y < 15) col = SDark;
                c.Set(x, y, col, KUg);
            }
        if (!W) for (int y = 5; y < 10; y++) for (int x = 2; x < 2 + (y - 4); x++) c.Set(x, y, x == 2 ? SDark : SMid, KUg);
        if (!E) for (int y = 5; y < 10; y++) for (int x = 13 - (y - 5); x <= 13; x++) c.Set(x, y, x == 13 ? SDark : SMid, KUg);
        Outline(c, _ => SMortar);
        return USave(c, "Tiles/StoneSlab_" + mask, new Vector2(0.5f, 0.5f));
    }

    // =====================================================================
    //  PIQUES ET LAVE
    // =====================================================================
    static Cv SpikesUp()
    {
        var c = new Cv(16, 16, 540);
        Rect(c, 0, 0, 16, 3, MtD, KUgMetal); Rect(c, 0, 2, 16, 1, MtM, KUgMetal);
        for (int x = 0; x < 16; x += 4) c.Set(x + 1, 1, MtL, KUgMetal);                  // rivets
        foreach (int cx in new[] { 2, 6, 10, 14 })
        {
            int top = 11 + (cx % 3 == 0 ? 1 : 0);
            for (int y = 3; y <= top; y++)
            {
                int hw = Mathf.RoundToInt((top - y) / (float)(top - 3) * 1.6f);
                for (int dx = -hw; dx <= hw; dx++)
                    c.Set(cx + dx, y, dx < 0 ? MtH : dx == 0 ? MtL : MtM, KUgMetal);
            }
            c.Set(cx, top, MtH, KUgMetal);
        }
        return c;
    }

    static Sprite[] LavaTopFrames()
    {
        var frames = new Sprite[4];
        for (int f = 0; f < 4; f++)
        {
            var c = new Cv(16, 16, 550 + f);
            for (int x = 0; x < 16; x++)
            {
                int h = 12 + Mathf.RoundToInt(Mathf.Sin((x + f * 4) * Mathf.PI * 2f / 16f) * 1.2f);
                for (int y = 0; y <= h; y++)
                {
                    Color32 col = y == h ? LvH : y == h - 1 ? LvL : y >= h - 3 ? LvM : LvD;
                    if (y < h - 3 && Hash((x + f) >> 1, y >> 1, 5) < 0.18f) col = LvM;
                    if (y < h - 5 && Hash(x >> 1, y >> 1, 6) < 0.12f) col = LvDD;
                    c.Set(x, y, col, KUg);
                }
            }
            // bulle qui monte et éclate
            int bx = 4 + (f % 2) * 7, by = 3 + f * 3;
            if (by < 12) { c.Set(bx, by, LvL, KUg); c.Set(bx + 1, by, LvL, KUg); c.Set(bx, by + 1, LvH, KUg); }
            frames[f] = USave(c, "Tiles/Lava_Top_" + f, new Vector2(0.5f, 0.5f));
        }
        return frames;
    }

    static Sprite LavaDeep()
    {
        var c = new Cv(16, 16, 560);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                Color32 col = LvD;
                if (Hash(x >> 1, y >> 1, 5) < 0.2f) col = LvM;
                else if (Hash(x >> 1, y >> 1, 6) < 0.18f) col = LvDD;
                if (Hash(x, y, 7) < 0.02f) col = LvL;
                c.Set(x, y, col, KUg);
            }
        return USave(c, "Tiles/Lava_Deep", new Vector2(0.5f, 0.5f));
    }

    // =====================================================================
    //  DÉCOR
    // =====================================================================
    static Sprite CrystalCluster(string name, bool pink)
    {
        Color32 d = pink ? XpD : XbD, m = pink ? XpM : XbM, l = pink ? XpL : XbL, h = pink ? XpH : XbH;
        var c = new Cv(24, 26, pink ? 601 : 602);
        // (pied x, angle, longueur, demi-largeur)
        var shards = new[] { (11f, -0.45f, 12f, 2.2f), (13f, 0.05f, 19f, 2.6f), (15f, 0.5f, 10f, 2f), (9f, -0.9f, 7f, 1.6f) };
        foreach (var s in shards)
        {
            float ax = Mathf.Sin(s.Item2), ay = Mathf.Cos(s.Item2);
            for (float t = 0; t <= s.Item3; t += 0.5f)
            {
                float w = s.Item4 * Mathf.Min(1f, (s.Item3 - t) / (s.Item3 * 0.35f));
                for (float u = -w; u <= w; u += 0.5f)
                {
                    int px = Mathf.RoundToInt(s.Item1 + ax * t + ay * u), py = Mathf.RoundToInt(2 + ay * t - ax * u);
                    Color32 col = u < -w * 0.2f ? l : u > w * 0.35f ? m : (t > s.Item3 * 0.4f ? h : l);
                    c.Set(px, py, col, KUgCrystal);
                }
            }
        }
        // cailloux au pied
        for (int x = 6; x < 19; x++) for (int y = 0; y < 3; y++) if (Hash(x, y, 3) < (y == 0 ? 0.9f : y == 1 ? 0.6f : 0.2f) && !c.Op(x, y)) c.Set(x, y, y == 0 ? UcD : UcM, KUg);
        Outline(c, k => k == KUg ? UcO : d);
        Halo(c, m, 3f, 70, (x, y) => c.K(x, y) == KUgCrystal);
        return USave(c, "Decor/" + name, Stand(c.H));
    }

    static Sprite Stalagmite(string name, bool hanging)
    {
        int w = hanging ? 12 : 14, hgt = hanging ? 22 : 22;
        var c = new Cv(w, hgt, hanging ? 611 : 612);
        for (int i = 0; i < hgt - 1; i++)
        {
            int y = hanging ? hgt - 1 - i : i;
            float hw = (w / 2f - 1f) * Mathf.Pow(1f - i / (float)(hgt - 1), 0.8f);
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - w / 2f;
                if (Mathf.Abs(dx) > hw) continue;
                Color32 col = dx < -hw * 0.4f ? UcL : dx > hw * 0.35f ? UcD : UcM;
                if (i % 5 == 2 && Hash(x, i, 3) < 0.6f) col = UcM2;
                c.Set(x, y, col, KUg);
            }
        }
        Outline(c, _ => UcO);
        return USave(c, "Decor/" + name, hanging ? Hang(c.H) : Stand(c.H));
    }

    static Sprite Barrel()
    {
        var c = new Cv(14, 17, 620);
        for (int y = 0; y < 16; y++)
        {
            int hw = 5 + (y >= 4 && y <= 11 ? 1 : 0);
            for (int x = 7 - hw; x < 7 + hw; x++)
            {
                Color32 col = (x - 7 + hw) % 3 == 0 ? WdD : x < 7 - hw / 2 ? WdL : WdM;
                if (y == 2 || y == 3 || y == 12 || y == 13) col = y == 3 || y == 13 ? MtL : MtM;
                c.Set(x, y, col, KUgWood);
            }
        }
        for (int x = 3; x < 11; x++) c.Set(x, 15, x < 5 ? WdH : WdL, KUgWood);
        Outline(c, _ => WdO);
        return USave(c, "Decor/Barrel", Stand(c.H));
    }

    static Sprite Crate()
    {
        var c = new Cv(16, 16, 621);
        for (int y = 0; y < 15; y++)
            for (int x = 1; x < 15; x++)
            {
                bool frame = x <= 2 || x >= 12 || y <= 1 || y >= 13;
                Color32 col = frame ? WdM : (y % 4 == 0 ? WdD : WdL);
                if (!frame && (x - 3 == y - 2 || x - 3 == y - 1)) col = WdM;   // écharpe
                if (frame && (y == 14 || x == 1)) col = WdL;
                c.Set(x, y, col, KUgWood);
            }
        foreach (var p in new[] { (2, 1), (12, 1), (2, 13), (12, 13) }) c.Set(p.Item1, p.Item2, MtL, KUgMetal);
        Outline(c, _ => WdO);
        return USave(c, "Decor/Crate", Stand(c.H));
    }

    static Sprite Minecart()
    {
        var c = new Cv(32, 20, 622);
        for (int y = 5; y <= 14; y++)
        {
            int inset = (14 - y) / 3;
            for (int x = 3 + inset; x <= 28 - inset; x++)
            {
                Color32 col = y == 14 ? MtH : y == 13 ? MtL : y == 8 || y == 9 ? MtD : MtM;
                if ((x == 8 || x == 23) && y > 5 && y < 13) col = MtD;
                c.Set(x, y, col, KUgMetal);
            }
        }
        foreach (int x in new[] { 5, 12, 19, 26 }) c.Set(x, 11, MtH, KUgMetal);
        foreach (int wx in new[] { 9, 22 })                                                    // roues
            for (int y = 0; y <= 6; y++) for (int x = wx - 3; x <= wx + 3; x++)
                { float dx = x - wx, dy = y - 3; float r = Mathf.Sqrt(dx * dx + dy * dy); if (r <= 3.2f) c.Set(x, y, r < 1.2f ? MtL : r < 2.2f ? MtO : MtD, KUgMetal); }
        // chargement : cailloux et cristaux bleus
        for (int x = 6; x <= 25; x++)
        {
            int top = 16 + Mathf.RoundToInt(Mathf.Sin(x * 0.7f) * 1.2f + (x > 12 && x < 18 ? 1 : 0));
            for (int y = 15; y <= top; y++) c.Set(x, y, Hash(x >> 1, y, 4) < 0.3f ? XbL : Hash(x, y, 5) < 0.5f ? UcL : UcM, KUg);
        }
        c.Set(15, 18, XbH, KUgCrystal); c.Set(16, 18, XbL, KUgCrystal); c.Set(15, 19, XbH, KUgCrystal);
        Outline(c, k => k == KUg ? UcO : MtO);
        return USave(c, "Decor/Minecart", Stand(c.H));
    }

    static Sprite PickaxeRocks()
    {
        var c = new Cv(24, 14, 623);
        foreach (var r in new[] { (6f, 2f, 4f), (12f, 3f, 4.5f), (18f, 2f, 3.5f), (10f, 6f, 3f) })
            for (int y = 0; y < c.H; y++) for (int x = 0; x < c.W; x++)
            {
                float dx = x - r.Item1, dy = (y - r.Item2) * 1.3f; if (dx * dx + dy * dy > r.Item3 * r.Item3) continue;
                c.Set(x, y, dy > r.Item3 * 0.3f ? UcL : dx > r.Item3 * 0.3f ? UcD : UcM, KUg);
            }
        for (int k = 0; k < 11; k++) { c.Set(13 + k / 2, 4 + k, WdM, KUgWood); c.Set(14 + k / 2, 4 + k, WdL, KUgWood); }   // manche
        for (int k = -5; k <= 5; k++) { int y = 13 - Mathf.Abs(k) / 3; c.Set(19 + k, y, MtL, KUgMetal); c.Set(19 + k, y - 1, Mathf.Abs(k) > 3 ? MtM : MtD, KUgMetal); }
        Outline(c, k => k == KUg ? UcO : k == KUgWood ? WdO : MtO);
        return USave(c, "Decor/PickaxeRocks", Stand(c.H));
    }

    static Sprite Mushrooms()
    {
        Color32 cd = C("1E6A7A"), cm = C("3ACFCF"), cl = C("9AF4F0"), st = C("D8E8E0"), sd = C("8AA0A0");
        var c = new Cv(18, 14, 624);
        foreach (var m in new[] { (5, 7, 3), (11, 9, 4), (15, 5, 2) })
        {
            int mx = m.Item1, h = m.Item2, r = m.Item3;
            for (int y = 0; y < h; y++) { c.Set(mx, y, st, KUg); c.Set(mx + 1, y, sd, KUg); }
            for (int y = 0; y <= r; y++) for (int x = -r - 1; x <= r + 1; x++)
                { float f = (x * x) / (float)((r + 1) * (r + 1)) + (y * y) / (float)(r * r + 0.5f); if (f <= 1f) c.Set(mx + x, h + y, y == r || f > 0.7f && x < 0 ? cl : y == 0 ? cd : cm, KUgFlame); }
            c.Set(mx - 1, h + r - 1, C("FFFFFF"), KUgFlame);
        }
        Outline(c, k => k == KUg ? C("3A4A4A") : cd);
        Halo(c, cm, 3f, 60, (x, y) => c.K(x, y) == KUgFlame);
        return USave(c, "Decor/Mushrooms", Stand(c.H));
    }

    static Sprite Bones()
    {
        Color32 b = C("E8E0C8"), bm = C("B8AE94"), bd = C("6A6050");
        var c = new Cv(18, 10, 625);
        for (int y = 0; y < 7; y++) for (int x = 2; x < 9; x++)                                 // crâne
        { float dx = x - 5.5f, dy = y - 3.5f; if (dx * dx / 12f + dy * dy / 11f <= 1f) c.Set(x, y, dy > 1 ? b : bm, KUg); }
        c.Set(4, 3, bd, KUg); c.Set(7, 3, bd, KUg); c.Set(5, 1, bd, KUg); c.Set(6, 1, bd, KUg);
        for (int x = 9; x < 17; x++) { c.Set(x, 1 + (x - 9) / 4, x % 2 == 0 ? b : bm, KUg); }   // os
        c.Set(9, 2, b, KUg); c.Set(16, 3, b, KUg); c.Set(16, 2, bm, KUg);
        Outline(c, _ => C("2A241C"));
        return USave(c, "Decor/Bones", Stand(c.H));
    }

    static Sprite[] TorchFrames()
    {
        var frames = new Sprite[4];
        for (int f = 0; f < 4; f++)
        {
            var c = new Cv(18, 24, 630 + f);
            Rect(c, 7, 2, 4, 2, MtD, KUgMetal); Rect(c, 8, 0, 2, 3, MtM, KUgMetal);               // support mural
            for (int y = 3; y < 11; y++) { c.Set(8, y, WdM, KUgWood); c.Set(9, y, WdD, KUgWood); }
            Rect(c, 7, 10, 4, 2, MtM, KUgMetal);                                                 // coupelle
            float sway = Mathf.Sin(f * Mathf.PI / 2f) * 1f;
            for (int y = 12; y < 22; y++)
            {
                float t = (y - 12) / 10f, hw = 2.6f * (1f - t) * (t < 0.2f ? t / 0.2f * 0.6f + 0.4f : 1f) + (f % 2 == 0 ? 0.2f : 0f);
                float cx = 9f + sway * t;
                for (int x = 0; x < 18; x++)
                {
                    float dx = x + 0.5f - cx; if (Mathf.Abs(dx) > hw) continue;
                    c.Set(x, y, Mathf.Abs(dx) < hw * 0.35f && t < 0.6f ? LvH : Mathf.Abs(dx) < hw * 0.7f ? LvL : LvM, KUgFlame);
                }
            }
            Outline(c, k => k == KUgFlame ? None : k == KUgWood ? WdO : MtO);
            Halo(c, LvL, 5f + (f % 2), 55, (x, y) => c.K(x, y) == KUgFlame);
            frames[f] = USave(c, "Decor/Torch_" + f, new Vector2(0.5f, 7f / 24f));
        }
        return frames;
    }

    static Sprite Lantern()
    {
        var c = new Cv(24, 32, 640);
        for (int y = 20; y < 32; y++) { bool v = (y & 3) < 2; c.Set(11, y, v ? MtM : MtD, KUgMetal); if (!v) c.Set(12, y, MtD, KUgMetal); }   // chaîne
        Rect(c, 8, 18, 8, 2, MtD, KUgMetal); Rect(c, 10, 20, 4, 1, MtM, KUgMetal);               // chapeau
        for (int y = 8; y < 18; y++)
            for (int x = 8; x < 16; x++)
            {
                bool bar = x == 8 || x == 15 || x == 11 && y > 9 && y < 16;
                c.Set(x, y, bar ? MtD : (x >= 10 && x <= 13 && y >= 10 && y <= 15) ? C("FFF2C0") : C("FFC85A"), bar ? KUgMetal : KUgFlame);
            }
        Rect(c, 8, 7, 8, 1, MtD, KUgMetal); Rect(c, 10, 5, 4, 2, MtM, KUgMetal);                 // fond
        Outline(c, k => k == KUgFlame ? MtO : MtO);
        Halo(c, C("FFC85A"), 7f, 60, (x, y) => c.K(x, y) == KUgFlame);
        return USave(c, "Decor/Lantern", Hang(c.H));
    }

    static Sprite Chain()
    {
        var c = new Cv(6, 32, 641);
        for (int y = 0; y < 32; y++)
        {
            int k = y % 6;
            if (k < 4) { c.Set(2, y, k == 0 || k == 3 ? MtM : MtL, KUgMetal); c.Set(3, y, k == 0 || k == 3 ? MtD : MtM, KUgMetal); }
            else { c.Set(1, y, MtD, KUgMetal); c.Set(4, y, MtD, KUgMetal); }
        }
        Outline(c, _ => MtO);
        return USave(c, "Decor/Chain", Hang(c.H));
    }

    // poutres de soutènement : tuiles 16x16 qui se raccordent (poteau vertical, traverse horizontale, croisement)
    static Sprite Beam(string name, bool vertical, bool horizontal)
    {
        var c = new Cv(16, 16, 650);
        void Wood(int a, int along, bool vert)
        {
            // a : position en travers (0..5), along : position le long de la poutre
            Color32 col = a == 0 ? WdO : a == 1 ? WdL : a == 5 ? WdD : a == 6 ? WdO : WdM;
            if (a >= 2 && a <= 4 && Hash(along >> 1, a, vert ? 1 : 2) < 0.18f) col = WdD;
            if (vert) c.Set(4 + a, along, col, KUgWood); else c.Set(along, 11 - a, col, KUgWood);
        }
        for (int t = 0; t < 16; t++) for (int a = 0; a <= 6; a++) { if (horizontal) Wood(a, t, false); }
        for (int t = 0; t < 16; t++) for (int a = 0; a <= 6; a++) { if (vertical) Wood(a, t, true); }
        if (vertical && horizontal)
        {
            Rect(c, 3, 3, 9, 9, MtD, KUgMetal); Rect(c, 4, 4, 7, 7, MtM, KUgMetal);
            foreach (var p in new[] { (5, 5), (9, 5), (5, 9), (9, 9) }) c.Set(p.Item1, p.Item2, MtH, KUgMetal);
        }
        return USave(c, "Decor/" + name, new Vector2(0.5f, 0.5f));
    }

    // =====================================================================
    //  FONDS EN PARALLAXE
    // =====================================================================
    static float WrapDx(float x, float cx, int w) { float d = x - cx; d -= Mathf.Round(d / w) * w; return d; }

    static void UndergroundBackgroundArt()
    {
        // 0 : obscurité, très légèrement plus chaude en bas
        {
            var c = new Cv(64, 240, 700, true);
            Color32 top = C("0B0809"), bot = C("1A1214");
            for (int y = 0; y < c.H; y++)
            {
                float f = y / (float)(c.H - 1);
                for (int x = 0; x < c.W; x++)
                {
                    float g = Mathf.Clamp01(f + (Bayer4[y & 3, x & 3] / 16f - 0.5f) * 0.06f);
                    c.Set(x, y, Color32.Lerp(bot, top, g), 12);
                }
            }
            USave(c, "Background/Cave_Back", new Vector2(0.5f, 0f), true);
        }
        // piliers lointains, qui se raccordent en X et en Y (240 px de haut = 15 unités)
        Sprite Pillars(string file, int seed, int count, float wMin, float wMax, Color32 body, Color32 lit, Color32 dark, bool beams)
        {
            var c = new Cv(256, 240, seed, true);
            var cols = new List<(float cx, float w, float ph, int k)>();
            for (int i = 0; i < count; i++)
                cols.Add((i * 256f / count + Hash(i, 1, seed) * 30f, Mathf.Lerp(wMin, wMax, Hash(i, 2, seed)), Hash(i, 3, seed) * 6.28f, 1 + (int)(Hash(i, 4, seed) * 2)));
            for (int y = 0; y < 240; y++)
                for (int x = 0; x < 256; x++)
                {
                    foreach (var p in cols)
                    {
                        // largeur qui ondule avec une période qui divise 240 : continu en Y
                        float w = p.w * (1f + 0.35f * Mathf.Sin(y * Mathf.PI * 2f * p.k / 240f + p.ph) + 0.12f * Mathf.Sin(y * Mathf.PI * 2f * 5f / 240f + p.ph * 2f));
                        float dx = WrapDx(x + 0.5f, p.cx, 256);
                        if (Mathf.Abs(dx) > w) continue;
                        Color32 col = dx < -w + 2f ? lit : dx > w - 3f ? dark : body;
                        if (Hash(x >> 2, y >> 2, seed + 9) < 0.12f) col = dark;
                        c.Set(x, y, col, 12);
                        break;
                    }
                }
            if (beams)
            {
                // galeries de mine : poteaux et traverses en silhouette
                foreach (float bx in new[] { 40f, 168f })
                {
                    for (int y = 0; y < 240; y++) for (int x = (int)bx; x < bx + 5; x++) c.Set(x, y, x == (int)bx ? C("4A3624") : C("3A2A1C"), 12);
                    foreach (int by in new[] { 52, 172 })
                        for (int x = (int)bx - 30; x < bx + 35; x++) for (int y = by; y < by + 5; y++) c.Set(x, y, y == by + 4 ? C("4A3624") : C("3A2A1C"), 12);
                }
            }
            // reflets de cristaux lointains
            for (int i = 0; i < 14; i++)
            {
                int gx = (int)(Hash(i, 7, seed) * 256), gy = (int)(Hash(i, 8, seed) * 240);
                if (!c.Op(gx, gy)) continue;
                Color32 g = Hash(i, 9, seed) < 0.5f ? C("6A3A6A") : C("3A4A7A");
                c.Set(gx, gy, g, 12); c.Set(gx, gy + 1, g, 12); c.Set(gx + 1, gy, WithA(g, 160), 12);
            }
            return USave(c, "Background/" + file, new Vector2(0.5f, 0f), true);
        }
        Pillars("Far_Cave", 710, 6, 10f, 22f, C("161117"), C("1D161D"), C("110D12"), false);
        Pillars("Mid_Cave", 720, 3, 16f, 30f, C("231A1C"), C("2F2424"), C("1A1314"), true);

        // éboulis au niveau du sol de départ (fixe en Y)
        {
            var c = new Cv(256, 80, 730, true);
            for (int x = 0; x < 256; x++)
            {
                float h = 14f + 8f * Mathf.Sin(x * Mathf.PI * 2f * 3f / 256f) + 5f * Mathf.Sin(x * Mathf.PI * 2f * 7f / 256f + 1f) + Hash(x >> 2, 0, 3) * 3f;
                for (int y = 0; y < h; y++) c.Set(x, y, y > h - 2 ? C("3A2C2A") : Hash(x >> 1, y >> 1, 4) < 0.15f ? C("221A19") : C("2C2221"), 12);
            }
            USave(c, "Background/Near_Rubble", new Vector2(0.5f, 0f), true);
        }
        // stalactites collées en haut de l'écran
        {
            var c = new Cv(256, 80, 740, true);
            for (int x = 0; x < 256; x++) for (int y = 72; y < 80; y++) c.Set(x, y, C("120C0E"), 12);
            for (int i = 0; i < 22; i++)
            {
                float cx = i * 256f / 22f + Hash(i, 1, 740) * 8f, len = 10f + Hash(i, 2, 740) * 55f, w = 3f + Hash(i, 3, 740) * 6f;
                for (int y = 0; y < len; y++)
                {
                    float hw = w * (1f - y / len);
                    for (int x = Mathf.FloorToInt(cx - hw); x <= Mathf.CeilToInt(cx + hw); x++)
                        if (Mathf.Abs(x + 0.5f - cx) <= hw) c.Set(x, 79 - y, x + 0.5f < cx - hw + 1.5f ? C("1E1618") : C("120C0E"), 12);
                }
            }
            USave(c, "Background/Foreground_Stalactites", new Vector2(0.5f, 1f), true);
        }
        // premier plan : rochers en silhouette, presque noirs, qui défilent plus vite que le jeu (bas de l'écran)
        {
            var c = new Cv(256, 40, 750, true);
            Color32 body = C("050304"), rim = C("140D0F");
            void Mound(float cx, float hw, float h, int seed)
            {
                for (int x = Mathf.FloorToInt(cx - hw); x <= Mathf.CeilToInt(cx + hw); x++)
                {
                    float d = Mathf.Abs(x + 0.5f - cx) / hw; if (d > 1f) continue;
                    float top = h * Mathf.Sqrt(1f - d * d) * (0.85f + 0.15f * Hash(x >> 2, 1, seed));
                    for (int y = 0; y < top; y++) c.Set(x, y, y >= top - 1f ? rim : body, 12);
                }
            }
            void Spire(float cx, float hw, float h)
            {
                for (int y = 0; y < h; y++)
                {
                    float w = hw * (1f - y / h);
                    for (int x = Mathf.FloorToInt(cx - w); x <= Mathf.CeilToInt(cx + w); x++)
                        if (Mathf.Abs(x + 0.5f - cx) <= w) c.Set(x, y, x + 0.5f < cx - w + 1.2f ? rim : body, 12);
                }
            }
            Mound(30f, 26f, 16f, 1); Mound(52f, 14f, 22f, 2); Spire(60f, 5f, 34f);
            Mound(150f, 34f, 13f, 3); Mound(172f, 12f, 19f, 4);
            Mound(226f, 18f, 11f, 5); Spire(222f, 4f, 26f);
            USave(c, "Background/Foreground_Rocks", new Vector2(0.5f, 0f), true);
        }
        // pont de rails sur tréteaux, au loin (entre les galeries et les éboulis)
        {
            var c = new Cv(256, 112, 760, true);
            Color32 wd = C("2A1D15"), wl = C("3A291D"), mt = C("3C3B40");
            for (int x = 0; x < 256; x++)
            {
                for (int y = 96; y < 100; y++) c.Set(x, y, y == 99 ? wl : wd, 12);          // tablier
                if ((x & 7) < 3) for (int y = 100; y < 102; y++) c.Set(x, y, wd, 12);        // traverses
                c.Set(x, 102, mt, 12); c.Set(x, 103, C("55545A"), 12);                       // rail
            }
            for (int k = 0; k < 4; k++)
            {
                int bx = k * 64 + 20;
                for (int y = 0; y < 96; y++)
                {
                    c.Set(bx, y, wl, 12); c.Set(bx + 1, y, wd, 12); c.Set(bx + 2, y, wd, 12);
                    c.Set(bx + 30, y, wl, 12); c.Set(bx + 31, y, wd, 12); c.Set(bx + 32, y, wd, 12);
                }
                for (int seg = 0; seg < 3; seg++)                                              // croisillons
                {
                    int y0 = seg * 32;
                    for (int t = 0; t < 32; t++)
                    {
                        int x1 = bx + 2 + t * 28 / 32, x2 = bx + 30 - t * 28 / 32;
                        c.Set(x1, y0 + t, wd, 12); c.Set(x2, y0 + t, wd, 12);
                    }
                    for (int x = bx; x <= bx + 32; x++) c.Set(x, y0 + 31, wl, 12);
                }
            }
            USave(c, "Background/Mid_Trestle", new Vector2(0.5f, 0f), true);
        }
    }

    // =====================================================================
    //  GÉNÉRATION
    // =====================================================================
    static Tile DecorTileU(string name, Sprite s) => SimpleTile(name, s, Tile.ColliderType.None, UgDecorTileDir);

    [MenuItem("Tools/Underground/Regenerate Art")]
    public static void GenerateUndergroundArt()
    {
        UndergroundBackgroundArt();

        BuildTerrainTile("CaveRock", 2, CaveRockPixels, UgTileDir);
        BuildTerrainTile("DungeonBrick", 2, DungeonBrickPixels, UgTileDir);
        BuildTerrainTile("CrystalRock", 2, CrystalRockPixels, UgTileDir);
        BuildTerrainTile("MagmaRock", 2, MagmaRockPixels, UgTileDir);
        BuildTerrainTile("CaveWall", 2, CaveWallPixels, UgTileDir);
        BuildTerrainTile("BrickWall", 2, BrickWallPixels, UgTileDir);
        foreach (var n in new[] { "CaveWall", "BrickWall" })   // murs de fond : jamais de collision, même posés sur Terrain
        {
            var t = AssetDatabase.LoadAssetAtPath<JungleTerrainTile>(UgTileDir + "/" + n + ".asset");
            t.colliderType = Tile.ColliderType.None; EditorUtility.SetDirty(t);
        }

        int[] pk = { 0, 2, 8, 10 };
        void Platform(string name, System.Func<int, Sprite> draw)
        {
            var ps = new Sprite[pk.Length];
            for (int i = 0; i < pk.Length; i++) ps[i] = draw(pk[i]);
            TileAsset<JungleTerrainTile>(name, t => { t.keys = pk; t.sprites = ps; t.variants = 1; t.horizontalOnly = true; t.colliderType = Tile.ColliderType.Grid; }, UgTileDir);
        }
        Platform("MinePlank", MinePlankSprite);
        Platform("Rail", RailSprite);
        Platform("StoneSlab", StoneSlabSprite);

        var up = SpikesUp();
        foreach (var d in new[] { ('u', "Up"), ('d', "Down"), ('r', "Right"), ('l', "Left") })
            SimpleTile("Spikes_" + d.Item2, USave(Rotate(up, d.Item1), "Tiles/Spikes_" + d.Item2, new Vector2(0.5f, 0.5f)), Tile.ColliderType.None, UgTileDir);
        var lava = LavaTopFrames();
        TileAsset<AnimatedTile>("Lava_Top", t => { t.m_AnimatedSprites = lava; t.m_MinSpeed = 4f; t.m_MaxSpeed = 4f; t.m_TileColliderType = Tile.ColliderType.None; }, UgTileDir);
        SimpleTile("Lava_Deep", LavaDeep(), Tile.ColliderType.None, UgTileDir);

        DecorTileU("Crystal_Pink", CrystalCluster("Crystal_Pink", true));
        DecorTileU("Crystal_Blue", CrystalCluster("Crystal_Blue", false));
        DecorTileU("Stalagmite", Stalagmite("Stalagmite", false));
        DecorTileU("Stalactite", Stalagmite("Stalactite", true));
        DecorTileU("Barrel", Barrel());
        DecorTileU("Crate", Crate());
        DecorTileU("Minecart", Minecart());
        DecorTileU("PickaxeRocks", PickaxeRocks());
        DecorTileU("Mushrooms", Mushrooms());
        DecorTileU("Bones", Bones());
        DecorTileU("Lantern", Lantern());
        DecorTileU("Chain", Chain());
        DecorTileU("Beam_V", Beam("Beam_V", true, false));
        DecorTileU("Beam_H", Beam("Beam_H", false, true));
        DecorTileU("Beam_Joint", Beam("Beam_Joint", true, true));
        var torch = TorchFrames();
        TileAsset<AnimatedTile>("Torch", t => { t.m_AnimatedSprites = torch; t.m_MinSpeed = 7f; t.m_MaxSpeed = 9f; t.m_TileColliderType = Tile.ColliderType.None; }, UgDecorTileDir);
        HideoutArt();   // cachettes d'ennemis et accessoires (JungleArtGenerator.Hideouts.cs)

        AssetDatabase.SaveAssets();
        foreach (var tm in Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None)) { tm.RefreshAllTiles(); EditorUtility.SetDirty(tm); }
        Debug.Log("[Underground] Art régénéré dans " + UgArtDir);
    }
}

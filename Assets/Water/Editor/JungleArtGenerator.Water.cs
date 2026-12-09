using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Pixel art du niveau « Grotte engloutie » (thème eau) : même moteur, même taille de pixel et même style
/// (ombrage en 4-5 tons, contour sombre) que la jungle, avec une palette roche bleue / algues / corail.
/// Menu : Tools > Water > Regenerate Art. Tout est écrit dans Assets/Water/Art (la jungle n'est pas touchée).
/// </summary>
public static partial class JungleArtGenerator
{
    public const string WaterArtDir = "Assets/Water/Art";
    public const string WaterTileAssetDir = "Assets/Water/Art/TileAssets";

    // roche de la grotte
    static readonly Color32 RDeep = C("0E1A26"), RDark = C("1A2E3E"), RMid = C("27445A"), RLight = C("365E72"), RHi = C("4C7E8C");
    // algues (le « gazon » de la grotte)
    static readonly Color32 AgDeep = C("1D4A42"), AgDark = C("2A6B58"), AgMid = C("3F9474"), AgHi = C("6CC08E"), AgHi2 = C("B0E8B4");
    // sable, bernacles
    static readonly Color32 SaD = C("A08A64"), SaM = C("C8B080"), SaL = C("E6D4A0"), Barn = C("CFE0DC");
    // coraux : rose, violet, orange
    static readonly Color32 CoPD = C("8E2E5E"), CoPM = C("D0507E"), CoPL = C("F08AA8"), CoPH = C("FFC4D0");
    static readonly Color32 CoVD = C("4A2A6E"), CoVM = C("7A48A8"), CoVL = C("A877D6"), CoVH = C("D6B0F0");
    static readonly Color32 CoOD = C("8E3A1E"), CoOM = C("D8692E"), CoOL = C("F5A050");
    // oursins
    static readonly Color32 UrD = C("1E0F2A"), UrM = C("3E2058"), UrL = C("6A3C8E"), UrTip = C("E0B8F0");
    // bois flotté
    static readonly Color32 DwD = C("3E3630"), DwM = C("7A6E5E"), DwL = C("A89A82"), DwH = C("D2C6A8");
    // pierre du temple
    static readonly Color32 TMortar = C("14303A"), TDark = C("2B5560"), TMid = C("40727A"), TMid2 = C("4F8488"), TLight = C("6BA4A2"), THi = C("9CCFC0");
    // eau du lagon (plus claire que celle de la jungle)
    static readonly Color32 LgDeep = C("0E4A63"), LgMid = C("17738A"), LgLight = C("35A8B8"), LgFoam = C("D2FAF2");
    // varech
    static readonly Color32 KpD = C("1E5A3A"), KpM = C("2E8048"), KpL = C("4FA858"), KpH = C("8ED070");
    // méduse
    static readonly Color32 JD = C("A0508E"), JM = C("E07AC0"), JL = C("F5A8DC"), JH = C("FFE0F4");
    // coquillage du point de contrôle, perle
    static readonly Color32 ShD = C("5A4A78"), ShM = C("8E7AB0"), ShL = C("C0B0DC"), PeGlow = C("8EE8FF"), PeM = C("DDF6FF");

    const byte KCoral = 21, KUrchin = 22, KJelly = 23, KKelp = 24, KShell = 25;

    static Sprite WSave(Cv c, string rel, Vector2 pivot, bool repeat = false) => Save(c, rel, pivot, repeat, WaterArtDir);

    /// <summary>Comme Moss, avec les couleurs des algues : dessus vert menthe, coulures dessous.</summary>
    static void Algae(Cv c, byte onKind, float patchChance)
    {
        var add = new List<(int, int, Color32)>();
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                if (c.K(x, y) != onKind) continue;
                if (!c.Op(x, y + 1))
                {
                    add.Add((x, y, Hash(x, y, 90) < 0.5f ? AgHi : AgMid));
                    int drip = Hash(x, 0, c.seed + 91) < 0.3f ? 1 + (int)(Hash(x, 1, c.seed + 91) * 5) : (Hash(x, y, 92) < 0.6f ? 1 : 0);
                    for (int d = 1; d <= drip; d++) if (c.K(x, y - d) == onKind) add.Add((x, y - d, d == drip ? AgDark : AgMid));
                }
                else if (Hash(x / 4, y / 5, c.seed + 50) < patchChance && Hash(x, y, c.seed + 51) < 0.7f)
                    add.Add((x, y, Hash(x, y, 52) < 0.5f ? AgMid : AgDark));
            }
        foreach (var a in add) c.Set(a.Item1, a.Item2, a.Item3, KMoss);
    }

    /// <summary>Algue qui pend (équivalent de la liane de la jungle).</summary>
    static void Seaweed(Cv c, int x, int y, int len, int ph)
    {
        for (int i = 0; i < len; i++)
        {
            int xx = x + Mathf.RoundToInt(Mathf.Sin((i + ph) * 0.2f) * 1.4f); int yy = y - i;
            c.Set(xx, yy, KpD, KVine);
            if (i % 4 == 1) c.Set(xx - 1, yy, KpM, KVine);
            if (i % 4 == 3) c.Set(xx + 1, yy, KpM, KVine);
        }
        c.Set(x, y - len, KpL, KVine);
    }

    // =====================================================================
    //  TERRAIN AUTO-RACCORD : roche en strates, algues dessus, coulures dessous, bernacles sur les flancs
    // =====================================================================
    static Color32[] WaterTerrainPixels(int key, int seed)
    {
        bool N = (key & 1) != 0, E = (key & 2) != 0, S = (key & 4) != 0, W = (key & 8) != 0;
        bool NE = (key & 16) != 0, SE = (key & 32) != 0, SW = (key & 64) != 0, NW = (key & 128) != 0;
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = 99;
                if (!N) d = Mathf.Min(d, 15 - y);
                if (!S) d = Mathf.Min(d, y);
                if (!W) d = Mathf.Min(d, x);
                if (!E) d = Mathf.Min(d, 15 - x);
                if (N && E && !NE) d = Mathf.Min(d, Mathf.Max(15 - x, 15 - y));
                if (S && E && !SE) d = Mathf.Min(d, Mathf.Max(15 - x, y));
                if (S && W && !SW) d = Mathf.Min(d, Mathf.Max(x, y));
                if (N && W && !NW) d = Mathf.Min(d, Mathf.Max(x, 15 - y));
                int cut = 99;
                if (!N && !E) cut = Mathf.Min(cut, (15 - x) + (15 - y));
                if (!S && !E) cut = Mathf.Min(cut, (15 - x) + y);
                if (!S && !W) cut = Mathf.Min(cut, x + y);
                if (!N && !W) cut = Mathf.Min(cut, x + (15 - y));
                if (cut < 2) continue;
                if (cut == 2) d = 0;
                float n = Hash(x >> 1, y >> 1, seed), n2 = Hash(x, y, seed + 1);
                Color32 col;
                if (d == 0) col = RDeep;
                else if (d <= 2) col = n < 0.5f ? RHi : RLight;
                else if (d <= 4) col = n2 < 0.15f ? RLight : RMid;
                else
                {
                    col = n < 0.2f ? RMid : RDark;
                    // strates horizontales : elles dépendent de y seul, donc se prolongent d'une tuile à l'autre
                    if ((y == 4 || y == 12) && Hash(x >> 2, y, seed + 77) < 0.75f) col = RDeep;
                    else if ((y == 5 || y == 13) && n2 < 0.5f) col = RMid;
                }
                c.Set(x, y, col, KStone);
            }
        // coquillage fossile à l'intérieur
        if (Hash(seed, 9, 2) < 0.35f)
        {
            int px = 4 + (int)(Hash(seed, 1, 2) * 7), py = 4 + (int)(Hash(seed, 2, 2) * 6);
            if (c.K(px, py) == KStone && c.K(px + 2, py + 1) == KStone)
            { c.Set(px, py, SaD, KStone); c.Set(px + 1, py, SaM, KStone); c.Set(px + 2, py, SaD, KStone); c.Set(px + 1, py + 1, SaL, KStone); c.Set(px, py + 1, SaM, KStone); }
        }
        if (!N)
        {
            for (int x = 0; x < 16; x++)
            {
                int top = 15; while (top > 0 && !c.Op(x, top)) top--;
                if (!c.Op(x, top)) continue;
                // même épaisseur que l'herbe de la jungle : la surface où l'on marche doit se lire tout de suite
                int gh = 5 + (Hash(x, 0, seed + 10) < 0.35f ? 1 : 0);
                if (Hash(x, 1, seed + 10) < 0.25f) gh += 1 + (int)(Hash(x, 2, seed + 10) * 2);
                bool blade = Hash(x, 3, seed + 10) >= 0.3f;
                bool coral = Hash(x, 4, seed + 10) < 0.06f;
                for (int k = 0; k < gh; k++)
                {
                    int y = top - k; if (y < 0) break;
                    if (k == 0 && !blade) { c.Set(x, y, None, 0); continue; }
                    Color32 g = k == 0 ? (coral ? CoPL : AgHi2) : k == 1 ? (blade ? AgHi : AgHi2) : k <= 3 ? AgMid : k < gh - 1 ? AgDark : AgDeep;
                    c.Set(x, y, g, KMoss);
                }
            }
            if (!W) for (int k = 0; k < 4; k++) { int y = 12 - k; if (c.Op(0, y)) c.Set(0, y, k < 2 ? AgMid : AgDark, KMoss); }
            if (!E) for (int k = 0; k < 4; k++) { int y = 12 - k; if (c.Op(15, y)) c.Set(15, y, k < 2 ? AgMid : AgDark, KMoss); }
        }
        else
        {
            if (E && !NE) { c.Set(15, 15, AgMid, KMoss); c.Set(14, 15, AgDark, KMoss); }
            if (W && !NW) { c.Set(0, 15, AgMid, KMoss); c.Set(1, 15, AgDark, KMoss); }
        }
        if (!S)
        {
            // dessous : algues qui coulent de la roche
            for (int x = 0; x < 16; x++)
            {
                int b = 0; while (b < 15 && !c.Op(x, b)) b++;
                if (Hash(x, 4, seed) < 0.3f && c.Op(x, b) && b < 14) { c.Set(x, b, None, 0); b++; c.Set(x, b, RDeep, KStone); }
                if (Hash(x, 5, seed) < 0.22f) for (int k = 1; k < 4; k++) if (c.K(x, b + k) == KStone) c.Set(x, b + k, k == 1 ? AgDeep : AgDark, KMoss);
            }
        }
        // bernacles sur les flancs
        if (!W) for (int y = 1; y < 14; y++) if (Hash(1, y, seed + 20) < 0.12f && c.K(1, y) == KStone) { c.Set(1, y, Barn, KStone); c.Set(2, y, RLight, KStone); }
        if (!E) for (int y = 1; y < 14; y++) if (Hash(14, y, seed + 21) < 0.12f && c.K(14, y) == KStone) { c.Set(14, y, Barn, KStone); c.Set(13, y, RLight, KStone); }
        return c.px;
    }

    // =====================================================================
    //  AUTRES TERRAINS (même découpe auto-raccord que la roche)
    // =====================================================================
    /// <summary>Forme commune des terrains : -1 = pixel vide (coin arrondi), sinon distance au bord (0 = contour).</summary>
    static int EdgeDist(int key, int x, int y)
    {
        bool N = (key & 1) != 0, E = (key & 2) != 0, S = (key & 4) != 0, W = (key & 8) != 0;
        bool NE = (key & 16) != 0, SE = (key & 32) != 0, SW = (key & 64) != 0, NW = (key & 128) != 0;
        int d = 99;
        if (!N) d = Mathf.Min(d, 15 - y);
        if (!S) d = Mathf.Min(d, y);
        if (!W) d = Mathf.Min(d, x);
        if (!E) d = Mathf.Min(d, 15 - x);
        if (N && E && !NE) d = Mathf.Min(d, Mathf.Max(15 - x, 15 - y));
        if (S && E && !SE) d = Mathf.Min(d, Mathf.Max(15 - x, y));
        if (S && W && !SW) d = Mathf.Min(d, Mathf.Max(x, y));
        if (N && W && !NW) d = Mathf.Min(d, Mathf.Max(x, 15 - y));
        int cut = 99;
        if (!N && !E) cut = Mathf.Min(cut, (15 - x) + (15 - y));
        if (!S && !E) cut = Mathf.Min(cut, (15 - x) + y);
        if (!S && !W) cut = Mathf.Min(cut, x + y);
        if (!N && !W) cut = Mathf.Min(cut, x + (15 - y));
        if (cut < 2) return -1;
        return cut == 2 ? 0 : d;
    }

    /// <summary>Sable tassé : rides, cailloux, petits coquillages ; dessus clair.</summary>
    static Color32[] SandPixels(int key, int seed)
    {
        bool N = (key & 1) != 0;
        Color32 edge = C("6E5A3C"), top = C("F4E8C0");
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                float n = Hash(x >> 1, y >> 1, seed), n2 = Hash(x, y, seed + 1);
                Color32 col;
                if (d == 0) col = edge;
                else if (!N && 15 - y <= 2 && d <= 2) col = 15 - y == 1 ? top : SaL;
                else if (d <= 1) col = n < 0.5f ? SaL : SaM;
                else
                {
                    col = n < 0.25f ? SaL : SaM;
                    // rides : elles dépendent de la position seule, donc continuent d'une tuile à l'autre
                    int wave = (y + Mathf.RoundToInt(Mathf.Sin(x * 0.55f) * 1.2f)) & 7;
                    if (wave == 0) col = SaD; else if (wave == 1 && n2 < 0.6f) col = SaL;
                    if (n2 > 0.97f) col = RMid;          // caillou
                }
                c.Set(x, y, col, KStone);
            }
        if (Hash(seed, 3, 4) < 0.4f)                       // petit coquillage
        {
            int px = 3 + (int)(Hash(seed, 5, 4) * 9), py = 3 + (int)(Hash(seed, 6, 4) * 7);
            if (c.K(px, py) == KStone && c.K(px + 1, py + 1) == KStone)
            { c.Set(px, py, ShM, KStone); c.Set(px + 1, py, ShL, KStone); c.Set(px, py + 1, ShL, KStone); c.Set(px + 1, py + 1, C("F4F0FF"), KStone); }
        }
        if (!N)                                            // touffes d'algues sur le dessus
            for (int x = 1; x < 15; x++)
                if (Hash(x, 7, seed) < 0.12f)
                {
                    int t = 15; while (t > 0 && !c.Op(x, t)) t--;
                    c.Set(x, t, AgMid, KMoss); if (t + 1 < 16) c.Set(x, t + 1, AgHi, KMoss);
                }
        return c.px;
    }

    /// <summary>Pierre de temple : briques 8x4 décalées (alignées d'une tuile à l'autre), mousse dessus.</summary>
    static Color32[] TempleStonePixels(int key, int seed)
    {
        bool N = (key & 1) != 0;
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                int row = y >> 2, bx = (x + (row & 1) * 4) >> 3;
                float b = Hash(bx + seed % 7, row, 61);
                bool mortar = (y & 3) == 0 || ((x + (row & 1) * 4) & 7) == 0;
                Color32 col;
                if (d == 0) col = TMortar;
                else if (d == 1) col = THi;
                else if (mortar) col = TDark;
                else
                {
                    col = b < 0.33f ? TMid : b < 0.66f ? TMid2 : TLight;
                    if ((y & 3) == 3) col = b < 0.5f ? TLight : THi;          // arête éclairée de chaque brique
                    if (Hash(x, y, seed + 3) < 0.05f) col = TDark;          // usure
                }
                c.Set(x, y, col, KStone);
            }
        if (Hash(seed, 8, 6) < 0.3f)                                         // glyphe gravé
        {
            int gx = 4 + (int)(Hash(seed, 9, 6) * 2) * 8, gy = 5 + (int)(Hash(seed, 10, 6) * 2) * 4;
            if (c.K(gx, gy) == KStone && c.K(gx + 2, gy + 1) == KStone && EdgeDist(key, gx, gy) > 2)
            { c.Set(gx, gy, PeGlow, KStone); c.Set(gx + 1, gy + 1, PeGlow, KStone); c.Set(gx + 2, gy, PeGlow, KStone); }
        }
        if (!N)
            for (int x = 0; x < 16; x++)
            {
                int t = 15; while (t > 0 && !c.Op(x, t)) t--;
                if (!c.Op(x, t)) continue;
                int gh = 2 + (Hash(x, 0, seed + 10) < 0.4f ? 1 : 0) + (Hash(x, 1, seed + 10) < 0.15f ? 2 : 0);
                for (int k = 0; k < gh; k++) { int y = t - k; if (y < 0) break; c.Set(x, y, k == 0 ? AgHi : k == 1 ? AgMid : AgDark, KMoss); }
            }
        return c.px;
    }

    /// <summary>Récif de corail : roche rose poreuse, taches violettes, bourgeons sur le dessus.</summary>
    static Color32[] CoralReefPixels(int key, int seed)
    {
        bool N = (key & 1) != 0;
        var c = new Cv(16, 16, seed);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int d = EdgeDist(key, x, y); if (d < 0) continue;
                Color32 dk = CoPD, md = CoPM, lt = CoPL;
                // pores : petits trous sur une grille 4x4 décalée
                int cx = (x & ~3) + 1 + (int)(Hash(x >> 2, y >> 2, seed + 7) * 2), cy = (y & ~3) + 1 + (int)(Hash(x >> 2, y >> 2, seed + 8) * 2);
                bool pore = x == cx && y == cy && Hash(x >> 2, y >> 2, seed + 9) < 0.55f;
                Color32 col;
                if (d == 0) col = C("4A1630");
                else if (d == 1) col = lt;
                else if (pore) col = dk;
                else if (x == cx && y == cy + 1 && Hash(x >> 2, y >> 2, seed + 9) < 0.55f) col = lt;   // bord éclairé du pore
                else
                {
                    float n = Hash(x, y, seed + 2);
                    col = n < 0.15f ? lt : md;
                    if (n > 0.93f) col = CoVM;                                   // petites taches violettes
                    else if (Hash(x >> 1, y >> 1, seed + 4) < 0.12f) col = dk;   // grain plus sombre
                }
                c.Set(x, y, col, KCoral);
            }
        if (!N)
            for (int x = 0; x < 16; x++)
            {
                int t = 15; while (t > 0 && !c.Op(x, t)) t--;
                if (!c.Op(x, t)) continue;
                // silhouette bosselée : on creuse le haut de certaines colonnes, puis pointes claires
                int dig = Hash(x >> 1, 2, seed + 11) < 0.4f ? 1 : 0;
                for (int k = 0; k < dig; k++) c.Set(x, t - k, None, 0);
                int top = t - dig;
                c.Set(x, top, CoPH, KCoral); if (top - 1 >= 0) c.Set(x, top - 1, CoPL, KCoral);
                if (Hash(x, 3, seed + 11) < 0.12f && top - 2 >= 0) c.Set(x, top - 2, CoOL, KCoral);     // polype orangé
            }
        return c.px;
    }

    /// <summary>Corniche de pierre fine (traversable par en dessous), avec consoles aux extrémités.</summary>
    static Sprite StoneLedgeSprite(int mask)
    {
        bool E = (mask & 2) != 0, W = (mask & 8) != 0;
        var c = new Cv(16, 16, 330 + mask);
        int x0 = W ? 0 : 1, x1 = E ? 15 : 14;
        for (int y = 10; y < 16; y++)
            for (int x = x0; x <= x1; x++)
            {
                Color32 col = y == 15 ? THi : y == 14 ? TLight : y == 10 ? TDark : (Hash(x >> 2, y, mask) < 0.4f ? TMid2 : TMid);
                if ((x & 7) == 0 && y > 10 && y < 15) col = TDark;   // joints
                c.Set(x, y, col, 16);
            }
        for (int x = x0; x <= x1; x++) if (Hash(x, 2, mask) < 0.5f) c.Set(x, 15, AgHi, 16);   // mousse
        if (!W) for (int y = 5; y < 10; y++) for (int x = 2; x < 2 + (y - 4); x++) c.Set(x, y, x == 2 ? TDark : TMid, 16);
        if (!E) for (int y = 5; y < 10; y++) for (int x = 13 - (y - 5); x <= 13; x++) c.Set(x, y, x == 13 ? TDark : TMid, 16);
        Outline(c, _ => TMortar);
        return WSave(c, "Tiles/StoneLedge_" + mask, new Vector2(0.5f, 0.5f));
    }

    // =====================================================================
    //  PLANCHES EN BOIS FLOTTÉ (traversables par en dessous)
    // =====================================================================
    static Sprite DriftwoodSprite(int mask)
    {
        bool E = (mask & 2) != 0, W = (mask & 8) != 0;
        var c = new Cv(16, 16, 310 + mask);
        int x0 = W ? 0 : 1, x1 = E ? 15 : 14;
        for (int y = 10; y < 16; y++)
            for (int x = x0; x <= x1; x++)
            {
                Color32 col = y == 15 ? DwH : y == 14 ? DwL : y == 10 ? DwD : DwM;
                if (x == 7 && y > 10 && y < 15) col = DwD;
                if (y == 12 && Hash(x >> 1, 0, mask) < 0.35f) col = DwD;
                if (y == 11 && Hash(x, 3, mask) < 0.12f) col = AgDark;   // un peu d'algue sous la planche
                c.Set(x, y, col, 16);
            }
        c.Set(3, 13, Barn, 16); c.Set(11, 13, Barn, 16);
        if (!W) { for (int y = 10; y < 16; y++) { c.Set(2, y, Rope, 16); c.Set(3, y, y % 2 == 0 ? RopeD : Rope, 16); } for (int y = 4; y < 10; y++) c.Set(2, y, y % 2 == 0 ? Rope : RopeD, 16); }
        if (!E) { for (int y = 10; y < 16; y++) { c.Set(13, y, Rope, 16); c.Set(12, y, y % 2 == 0 ? RopeD : Rope, 16); } for (int y = 4; y < 10; y++) c.Set(13, y, y % 2 == 0 ? Rope : RopeD, 16); }
        Outline(c, _ => C("1E1A16"));
        return WSave(c, "Tiles/Driftwood_" + mask, new Vector2(0.5f, 0.5f));
    }

    // =====================================================================
    //  OURSINS (équivalent des épines, 4 directions)
    // =====================================================================
    static void Urchin(Cv c, int cx, int cy, int r, int seed)
    {
        // piquants d'abord, le corps par-dessus
        int spikes = 11;
        for (int s = 0; s < spikes; s++)
        {
            float a = Mathf.Lerp(-10f, 190f, s / (spikes - 1f)) * Mathf.Deg2Rad + (Hash(s, 0, seed) - 0.5f) * 0.2f;
            float len = r + 3 + Hash(s, 1, seed) * 2.5f;
            for (float t = r - 1; t <= len; t += 0.5f)
            {
                int x = Mathf.RoundToInt(cx + Mathf.Cos(a) * t), y = Mathf.RoundToInt(cy + Mathf.Sin(a) * t);
                c.Set(x, y, t >= len - 1f ? UrTip : UrL, KUrchin);
            }
        }
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                if (x * x + y * y > r * r + 1) continue;
                float l = (-x + y) / (float)r;
                c.Set(cx + x, cy + y, l > 0.7f ? UrL : l < -0.6f ? UrD : UrM, KUrchin);
            }
        c.Set(cx - 1, cy + 1, UrTip, KUrchin);
    }

    static Cv UrchinsUp(int seed)
    {
        var c = new Cv(16, 16, seed);
        // socle de roche couvert d'algues
        for (int x = 0; x < 16; x++)
        {
            int h = 2 + (Hash(x >> 1, 0, seed) < 0.5f ? 1 : 0);
            for (int y = 0; y < h; y++) c.Set(x, y, y == h - 1 ? AgMid : y == 0 ? RDark : RMid, KStone);
        }
        Urchin(c, 4, 5, 3, seed); Urchin(c, 12, 4, 2, seed + 1);
        Outline(c, kk => kk == KStone ? RDeep : C("12081A"));
        return c;
    }

    // =====================================================================
    //  MÉDUSE (rebond), DALLE DE CORAIL (s'effondre), COQUILLAGE (point de contrôle), TEMPLE (fin)
    // =====================================================================
    static Sprite JellySprite(string name, float rx, float ry, int baseY, int tentLen)
    {
        var c = new Cv(32, 32, 61);
        // tentacules
        for (int k = -2; k <= 2; k++)
        {
            float x0 = 15.5f + k * rx * 0.36f;
            int len = tentLen - Mathf.Abs(k) * 2;
            for (int i = 1; i <= len; i++)
            {
                int xx = Mathf.RoundToInt(x0 + Mathf.Sin(i * 0.55f + k * 1.3f) * 1.2f);
                c.Set(xx, baseY - i, i % 3 == 0 ? JL : JM, KJelly);
            }
        }
        // bras centraux, plus épais
        for (int i = 1; i <= tentLen - 2; i++)
        {
            int xx = 15 + Mathf.RoundToInt(Mathf.Sin(i * 0.4f) * 1.5f);
            c.Set(xx, baseY - i, JL, KJelly); c.Set(xx + 1, baseY - i, i % 2 == 0 ? JH : JM, KJelly);
        }
        // ombrelle
        for (int y = baseY; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = x - 15.5f, dy = y - baseY;
                float e = dx * dx / (rx * rx) + dy * dy / (ry * ry);
                if (e > 1f) continue;
                float l = -dx / rx * 0.4f + dy / ry * 0.8f + (Hash(x >> 1, y >> 1, 5) - 0.5f) * 0.25f;
                Color32 col = dy < 1.5f ? JD : l > 0.85f ? JH : l > 0.35f ? JL : JM;
                if (e > 0.32f && e < 0.42f && dy > 1.5f) col = JL;   // anneau intérieur
                c.Set(x, y, col, KJelly);
            }
        // bord festonné
        for (int x = 0; x < 32; x++) if (Mathf.Abs(x - 15.5f) < rx - 1 && (x / 2) % 2 == 0) c.Set(x, baseY - 1, JD, KJelly);
        c.Set(11, baseY + (int)(ry * 0.6f), C("FFFFFF"), KJelly);
        Outline(c, _ => C("3A1438"));
        return WSave(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    static Sprite CoralSlabSprite(string name, bool cracked)
    {
        var c = new Cv(48, 16, 89);
        for (int y = 2; y <= 13; y++)
            for (int x = 2; x <= 45; x++)
            {
                // coins arrondis
                int ex = Mathf.Min(x - 2, 45 - x), ey = Mathf.Min(y - 2, 13 - y);
                if (ex + ey < 2) continue;
                Color32 col = y == 13 ? CoPH : y == 12 ? CoPL : y <= 3 ? CoPD : CoPM;
                // trous du corail poreux
                if (y > 3 && y < 12 && Hash(x >> 1, y >> 1, 9) < 0.16f) col = Hash(x, y, 3) < 0.5f ? CoPD : C("6A2048");
                c.Set(x, y, col, KCoral);
            }
        Algae(c, KCoral, 0f);
        for (int x = 4; x < 44; x += 7) if (Hash(x, 2, 7) < 0.6f) c.Set(x, 3, Barn, KCoral);
        if (cracked)
        {
            foreach (int cx in new[] { 15, 31 })
                for (int y = 2; y <= 13; y++) c.Set(cx + ((y / 2) % 2), y, C("3A1020"), KCoral);
            for (int x = 7; x < 42; x += 5) c.Set(x, 13, None, 0);
        }
        Outline(c, _ => C("3A1020"));
        return WSave(c, "Props/" + name, new Vector2(0.5f, 0.5f));
    }

    /// <summary>Coquillage sur un socle : fermé = éteint ; ouvert = perle qui brille (2 images).</summary>
    static Sprite ClamSprite(string name, int glow)
    {
        var c = new Cv(16, 32, 67);
        // socle en pierre du temple
        for (int y = 0; y <= 17; y++)
            for (int x = 5; x <= 10; x++)
            {
                Color32 col = x == 5 ? TLight : x >= 9 ? TDark : TMid;
                if (y == 5 || y == 12) col = TMortar;
                c.Set(x, y, col, KStone);
            }
        for (int x = 3; x <= 12; x++) { c.Set(x, 18, TDark, KStone); c.Set(x, 19, x == 3 ? THi : TLight, KStone); }
        c.Set(4, 0, AgMid, KMoss); c.Set(5, 1, AgHi, KMoss); c.Set(11, 0, AgDark, KMoss); c.Set(10, 1, AgMid, KMoss);
        // valve du bas
        for (int y = 20; y <= 23; y++)
        {
            int half = 6 - (23 - y);
            for (int x = 8 - half; x < 8 + half; x++) c.Set(x, y, (x % 2 == 0) ? ShM : ShL, KShell);
        }
        for (int x = 3; x < 13; x++) c.Set(x, 20, ShD, KShell);
        if (glow < 0)
        {
            // fermé : valve du haut posée dessus
            for (int y = 24; y <= 26; y++) { int half = 6 - (y - 24) * 2; for (int x = 8 - half; x < 8 + half; x++) c.Set(x, y, y == 26 ? ShL : (x % 2 == 0 ? ShD : ShM), KShell); }
        }
        else
        {
            // ouvert : valve du haut relevée derrière, perle au centre
            for (int y = 25; y <= 31; y++) { int half = Mathf.Max(1, 6 - Mathf.Abs(y - 28)); for (int x = 8 - half; x < 8 + half; x++) c.Set(x, y, x % 2 == 0 ? ShM : ShD, KShell); }
            for (int x = 3; x < 13; x++) c.Set(x, 24, ShL, KShell);
            c.Set(7, 24, PeM, 26); c.Set(8, 24, PeM, 26); c.Set(7, 25, C("FFFFFF"), 26); c.Set(8, 25, PeM, 26);
            if (glow == 0) { c.Set(6, 25, PeGlow, 26); c.Set(9, 25, PeGlow, 26); c.Set(7, 26, PeGlow, 26); c.Set(8, 26, PeGlow, 26); }
            else { c.Set(5, 26, PeGlow, 26); c.Set(10, 26, PeGlow, 26); c.Set(7, 27, PeGlow, 26); c.Set(8, 22, PeGlow, 26); }
        }
        Outline(c, _ => C("101A24"));
        return WSave(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    static Sprite TempleSprite()
    {
        var c = new Cv(56, 56, 45);
        Func<int, int, int, Color32> brick = (x, y, s) =>
        {
            int row = y / 4; int off = (row % 2) * 5; int bx = (x + off) / 10;
            if (y % 4 == 0 || (x + off) % 10 == 0) return TMortar;
            float l = Hash(bx, row, s);
            Color32 col = l < 0.3f ? TMid : l < 0.7f ? TMid2 : TLight;
            if (y % 4 == 3) col = col.Equals(TLight) ? THi : TLight;
            return col;
        };
        // marches
        for (int y = 0; y <= 2; y++) for (int x = 0; x <= 55; x++) c.Set(x, y, y == 2 ? THi : brick(x, y, 1), KStone);
        for (int y = 3; y <= 5; y++) for (int x = 3; x <= 52; x++) c.Set(x, y, y == 5 ? THi : brick(x, y, 4), KStone);
        // fond de la porte : sombre, quelques bulles
        for (int y = 6; y <= 40; y++) for (int x = 15; x <= 40; x++) c.Set(x, y, y > 34 && Hash(x, y, 3) < 0.5f ? C("163A46") : C("0E2630"), 27);
        foreach (var b in new[] { (22, 14), (31, 22), (26, 30), (34, 11) }) { c.Set(b.Item1, b.Item2, C("5FB8C8"), 27); c.Set(b.Item1 + 1, b.Item2 + 1, C("3A8A9C"), 27); }
        // colonnes cannelées
        foreach (int cx in new[] { 7, 41 })
        {
            for (int y = 6; y <= 37; y++)
                for (int x = cx; x <= cx + 7; x++)
                {
                    int u = x - cx;
                    Color32 col = u == 0 ? THi : u == 7 ? TDark : (u % 2 == 1 ? TLight : TMid2);
                    if (u >= 5 && u < 7) col = u % 2 == 1 ? TMid : TDark;
                    if (y % 9 == 0) col = TMortar;   // tambours de la colonne
                    c.Set(x, y, col, KStone);
                }
            for (int y = 38; y <= 40; y++) for (int x = cx - 2; x <= cx + 9; x++) c.Set(x, y, y == 40 ? THi : y == 38 ? TDark : TLight, KStone);
        }
        // linteau
        for (int y = 41; y <= 46; y++) for (int x = 2; x <= 53; x++) c.Set(x, y, y == 46 ? THi : y == 41 ? TDark : brick(x, y, 2), KStone);
        // fronton triangulaire avec une vague gravée
        for (int y = 47; y <= 55; y++)
        {
            int half = (55 - y) * 3 + 1;
            for (int x = 28 - half; x <= 27 + half; x++) if (x >= 2 && x <= 53) c.Set(x, y, x == 28 - half || y == 55 ? THi : TMid2, KStone);
        }
        for (int x = 14; x <= 41; x++) { int wy = 50 + Mathf.RoundToInt(Mathf.Sin(x * 0.5f) * 1.2f); if (c.K(x, wy) == KStone) c.Set(x, wy, TDark, KStone); }
        // angle cassé (ruine)
        for (int y = 44; y <= 55; y++) for (int x = 47; x <= 55; x++) if ((x - 47) + (55 - y) * 0.6f > 6f + Hash(x, y, 5) * 2f) c.Set(x, y, None, 0);
        Algae(c, KStone, 0.05f);
        for (int v = 0; v < 6; v++) Seaweed(c, 16 + v * 5, 40, 3 + (int)(Hash(v, 0, 3) * 9), v * 4);
        Outline(c, kk => kk == KVine || kk == KMoss ? AgDeep : C("0A161C"));
        return WSave(c, "Props/Temple", new Vector2(0.5f, 0f));
    }

    // =====================================================================
    //  DÉCOR : varech (animé), grand varech, coraux, anémone, coquillages, rocher
    // =====================================================================
    static Sprite KelpSprite(string rel, int seed, int w, int h, int stalks, int thick, int frame)
    {
        var c = new Cv(w, h, seed);
        float fp = frame * Mathf.PI / 2f;   // 4 images qui bouclent
        for (int s = 0; s < stalks; s++)
        {
            float bx = (s + 0.5f) * w / stalks + (Hash(s, 0, seed) - 0.5f) * w / stalks * 0.5f;
            int len = h - 3 - (int)(Hash(s, 1, seed) * h * 0.4f);
            float ph = Hash(s, 2, seed) * 6f;
            int x = 0;
            for (int y = 0; y < len; y++)
            {
                float t = y / (float)h;
                float sway = Mathf.Sin(y * 0.09f + ph + fp) * 2.5f * t + Mathf.Sin(fp + ph) * 1.5f * t * t;
                x = Mathf.RoundToInt(bx + sway);
                for (int k = 0; k < thick; k++) c.Set(x + k, y, k == 0 ? KpL : k == thick - 1 ? KpD : KpM, KKelp);
                // feuilles alternées
                if (y > 4 && y % 5 == s % 5)
                {
                    int dir = (y / 5) % 2 == 0 ? -1 : 1;
                    int bl = 3 + (int)(Hash(s, y, seed) * (3 + thick));
                    for (int i = 1; i <= bl; i++)
                    {
                        int lx = dir < 0 ? x - i : x + thick - 1 + i;
                        int ly = y + i / 2;
                        c.Set(lx, ly, i == bl ? KpH : KpL, KKelp);
                        c.Set(lx, ly - 1, KpM, KKelp);
                    }
                }
                // flotteurs
                if (thick >= 2 && y > 10 && y % 23 == (s * 7) % 23) { c.Set(x - 1, y, KpH, KKelp); c.Set(x - 2, y, KpL, KKelp); c.Set(x - 1, y + 1, KpL, KKelp); }
            }
            c.Set(x, len, KpH, KKelp);
        }
        Outline(c, _ => C("0C2A1E"));
        return WSave(c, "Props/" + rel, new Vector2(0.5f, 0f));
    }

    static void CoralBranch(Cv c, float x, float y, float ang, float len, int depth, Color32 d, Color32 m, Color32 l, Color32 h)
    {
        int steps = Mathf.CeilToInt(len * 2f);
        float ex = x, ey = y;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            ex = x + Mathf.Sin(ang) * len * t; ey = y + Mathf.Cos(ang) * len * t;
            int px = Mathf.RoundToInt(ex), py = Mathf.RoundToInt(ey);
            c.Set(px, py, m, KCoral);
            if (depth >= 2) { c.Set(px + 1, py, d, KCoral); c.Set(px - 1, py, l, KCoral); }
        }
        if (depth <= 0) { c.Set(Mathf.RoundToInt(ex), Mathf.RoundToInt(ey) + 1, h, KCoral); c.Set(Mathf.RoundToInt(ex), Mathf.RoundToInt(ey), l, KCoral); return; }
        float spread = 0.45f + Hash(depth, (int)x, c.seed) * 0.25f;
        CoralBranch(c, ex, ey, ang - spread, len * 0.72f, depth - 1, d, m, l, h);
        CoralBranch(c, ex, ey, ang + spread, len * 0.72f, depth - 1, d, m, l, h);
    }

    static Sprite CoralSprite(string name, int seed, bool fan)
    {
        var c = new Cv(32, 28, seed);
        if (fan)
        {
            // gorgone : éventail en treillis
            for (int y = 2; y < 28; y++)
                for (int x = 0; x < 32; x++)
                {
                    float dx = x - 15.5f, dy = y - 1f; float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 13f + Hash(x >> 1, y >> 1, seed) * 2.5f || dy < 0) continue;
                    float a = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                    if (Mathf.Abs(a) > 75f) continue;
                    bool rib = Mathf.Abs(Mathf.Repeat(a + 90f, 15f) - 7.5f) < 1.6f;
                    bool ring = Mathf.Abs(Mathf.Repeat(r, 4f) - 2f) < 0.6f;
                    if (!(rib || ring)) continue;
                    c.Set(x, y, r > 11f ? CoVH : ring ? CoVL : CoVM, KCoral);
                }
            for (int y = 0; y < 4; y++) { c.Set(15, y, CoVD, KCoral); c.Set(16, y, CoVM, KCoral); }
        }
        else CoralBranch(c, 15.5f, 0f, 0f, 9f, 3, CoPD, CoPM, CoPL, CoPH);
        for (int x = 11; x <= 20; x++) { c.Set(x, 0, RMid, KStone); if (x > 12 && x < 19) c.Set(x, 1, RLight, KStone); }
        Outline(c, kk => kk == KStone ? RDeep : fan ? C("24123A") : C("3A1020"));
        return WSave(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    static Sprite AnemoneSprite()
    {
        var c = new Cv(24, 16, 71);
        for (int y = 0; y < 6; y++) for (int x = 6; x < 18; x++)
            {
                float dx = (x - 11.5f) / 6f, dy = y / 6f; if (dx * dx + dy * dy > 1f) continue;
                c.Set(x, y, x < 10 ? CoOL : x > 14 ? CoOD : CoOM, KCoral);
            }
        for (int k = 0; k < 9; k++)
        {
            float bx = 7f + k * 1.2f; float a = (k - 4) * 0.22f;
            int len = 6 + (int)(Hash(k, 0, 71) * 4);
            for (int i = 0; i < len; i++)
            {
                int x = Mathf.RoundToInt(bx + Mathf.Sin(a) * i + Mathf.Sin(i * 0.8f + k) * 0.6f), y = 5 + i;
                c.Set(x, y, i >= len - 1 ? CoPH : i > len / 2 ? CoPL : CoPM, KCoral);
            }
        }
        Outline(c, _ => C("3A1020"));
        return WSave(c, "Props/Anemone", new Vector2(0.5f, 0f));
    }

    static Sprite ShellsSprite()
    {
        var c = new Cv(28, 12, 72);
        for (int x = 0; x < 28; x++) { int h = 2 + (int)(Mathf.Sin(x / 27f * Mathf.PI) * 2f); for (int y = 0; y < h; y++) c.Set(x, y, y == h - 1 ? SaL : y == 0 ? SaD : SaM, KDirt); }
        // étoile de mer
        for (int k = 0; k < 5; k++)
        {
            float a = k * Mathf.PI * 2f / 5f + 0.3f;
            for (float t = 0; t <= 4.5f; t += 0.5f) c.Set(Mathf.RoundToInt(8 + Mathf.Sin(a) * t), Mathf.RoundToInt(6 + Mathf.Cos(a) * t * 0.8f), t > 3.5f ? CoOL : CoOM, KCoral);
        }
        c.Set(8, 6, CoOL, KCoral);
        // coquille spirale
        for (int y = 3; y <= 8; y++) for (int x = 17; x <= 23; x++)
            {
                float dx = (x - 20f) / 3.5f, dy = (y - 5.5f) / 3f; if (dx * dx + dy * dy > 1f) continue;
                c.Set(x, y, (x + y) % 3 == 0 ? ShD : dx < 0 ? ShL : ShM, KShell);
            }
        Outline(c, _ => C("2A1E14"));
        return WSave(c, "Props/Shells", new Vector2(0.5f, 0f));
    }

    /// <summary>Gros rocher couvert d'algues et de coraux (rôle des arbres de la jungle : grand décor en arrière).</summary>
    static Sprite CoralRockSprite(string name, int seed)
    {
        var c = new Cv(80, 56, seed);
        for (int b = 0; b < 4; b++)
        {
            float cx = 18 + b * 14 + c.RI(-4, 4), cy = 10 + c.RI(0, 10); float r = 12 + c.RI(0, 8);
            DiscRock(c, cx, cy, r);
        }
        Algae(c, KStone, 0.06f);
        for (int k = 0; k < 3; k++)
        {
            int x = c.RI(14, 66); int y = c.H - 1; while (y > 0 && !c.Op(x, y)) y--;
            if (k == 1) CoralBranch(c, x, y, 0f, 7f, 2, CoVD, CoVM, CoVL, CoVH);
            else CoralBranch(c, x, y, (k - 1) * 0.3f, 6f, 2, CoPD, CoPM, CoPL, CoPH);
        }
        Outline(c, kk => kk == KMoss || kk == KVine ? AgDeep : kk == KCoral ? C("3A1020") : RDeep);
        return WSave(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    static void DiscRock(Cv c, float cx, float cy, float r)
    {
        int r0 = Mathf.CeilToInt(r);
        for (int y = -r0; y <= r0; y++)
            for (int x = -r0; x <= r0; x++)
            {
                if (x * x + y * y > r * r + 0.5f) continue;
                int px = Mathf.RoundToInt(cx) + x, py = Mathf.RoundToInt(cy) + y;
                if (py < 0) continue;
                float l = (-x * 0.4f + y) / r + (Hash(px >> 1, py >> 1, c.seed + 5) - 0.5f) * 0.4f;
                c.Set(px, py, l > 0.65f ? RHi : l > 0.2f ? RLight : l > -0.4f ? RMid : RDark, KStone);
            }
    }

    // =====================================================================
    //  EAU DU LAGON (tuiles)
    // =====================================================================
    static Sprite[] LagoonTop()
    {
        var res = new Sprite[4];
        for (int f = 0; f < 4; f++)
        {
            var c = new Cv(16, 16, 600, true);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    Color32 col = y >= 13 ? LgLight : y >= 9 ? LgMid : LgDeep;
                    if (y == 15) { float w = Mathf.Sin((x + f * 4) * Mathf.PI * 2f / 16f); col = w > 0.25f ? LgFoam : w > -0.45f ? LgLight : None; }
                    if (y == 14) { float w = Mathf.Sin((x + f * 4 + 2) * Mathf.PI * 2f / 16f); if (w > 0.6f) col = LgFoam; }
                    if ((y == 11 || y == 6) && Hash(((x + f * 2 + y) & 15) / 4, y, 7) > 0.6f) col = LgLight;
                    c.Set(x, y, col, KWater);
                }
            res[f] = WSave(c, "Tiles/Lagoon_Top_" + f, new Vector2(0.5f, 0.5f));
        }
        return res;
    }

    static Sprite LagoonDeep()
    {
        var c = new Cv(16, 16, 601, true);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                Color32 col = Hash(x >> 1, y >> 1, 3) < 0.12f ? LgMid : LgDeep;
                if (y == 9 && x >= 3 && x <= 7) col = LgMid;
                if (y == 4 && x == 12) col = LgLight;   // petite bulle
                c.Set(x, y, col, KWater);
            }
        return WSave(c, "Tiles/Lagoon_Deep", new Vector2(0.5f, 0.5f));
    }

    static Sprite BubbleSprite()
    {
        var c = new Cv(8, 8, 1);
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                float dx = x - 3.5f, dy = y - 3.5f; float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 3.6f) continue;
                c.Set(x, y, r > 2.6f ? new Color32(207, 246, 255, 230) : new Color32(160, 225, 240, 60), 1);
            }
        c.Set(2, 5, new Color32(255, 255, 255, 255), 1);
        return WSave(c, "Background/Bubble", new Vector2(0.5f, 0.5f));
    }

    // =====================================================================
    //  FONDS : tout boucle en X, et en Y pour les couches lointaine et moyenne
    // =====================================================================
    static void WaterBackgroundArt()
    {
        // « ciel » de la grotte : clair en haut (lumière de la surface), sombre en bas
        {
            var c = new Cv(64, 240, 1, true);
            Color32[] stops = { C("0B2440"), C("15486A"), C("1F6E90"), C("3A9EB8"), C("6FD0D8") };
            int n = 9; var pal = new Color32[n];
            for (int i = 0; i < n; i++) { float t = i / (n - 1f) * (stops.Length - 1); int k = Mathf.Min((int)t, stops.Length - 2); pal[i] = Color32.Lerp(stops[k], stops[k + 1], t - k); }
            for (int y = 0; y < c.H; y++)
            {
                float t = y / (c.H - 1f) * (n - 1); int i = Mathf.Min((int)t, n - 2); float f = t - i;
                for (int x = 0; x < c.W; x++) c.Set(x, y, f * 16f > Bayer4[y & 3, x & 3] + 0.5f ? pal[i + 1] : pal[i], 12);
            }
            WSave(c, "Background/Sky", new Vector2(0.5f, 0f), true);
        }
        // ruines lointaines : colonnes droites + arches à des hauteurs au hasard (boucle en Y)
        {
            var c = new Cv(256, 240, 2, true);
            Color32 body = C("2E7F98"), lit = C("3E95AC"), dark = C("287288");
            System.Action<int, int, Color32> setY = (x, y, col) => c.Set(x, ((y % c.H) + c.H) % c.H, col, 12);
            int cols = 7; var cx = new int[cols]; var cw = new int[cols];
            for (int k = 0; k < cols; k++)
            {
                cx[k] = k * 256 / cols + c.RI(-6, 6); cw[k] = c.RI(6, 11);
                for (int y = 0; y < c.H; y++)
                    for (int dx = 0; dx < cw[k]; dx++)
                    {
                        Color32 col = dx == 0 ? lit : dx >= cw[k] - 2 ? dark : body;
                        if (y % 20 == 0) col = dark;   // tambours
                        if (dx > 0 && dx < cw[k] - 2 && c.R() < 0.03f) col = dark;
                        c.Set(cx[k] + dx, y, col, 12);
                    }
            }
            // arches entre deux colonnes voisines
            for (int k = 0; k < cols; k++)
            {
                int a = cx[k] + cw[k], b = cx[(k + 1) % cols] + (k + 1 == cols ? 256 : 0);
                if (c.R() < 0.25f) continue;
                int span = b - a; int y0 = c.RI(0, c.H);
                for (int x = a; x < b; x++)
                {
                    float u = (x - a) / (float)span; int rise = Mathf.RoundToInt(Mathf.Sin(u * Mathf.PI) * span * 0.25f);
                    for (int t = 0; t < 5; t++) setY(x, y0 + rise + t, t == 4 ? lit : body);
                    for (int t = 5; t < 9; t++) setY(x, y0 + span / 4 + t, t == 8 ? lit : body);   // dessus plat de l'aqueduc
                }
            }
            WSave(c, "Background/Far_Ruins", new Vector2(0.5f, 0f), true);
        }
        // piliers rocheux moyens + algues qui pendent + coraux accrochés (boucle en Y)
        {
            var c = new Cv(256, 240, 3, true);
            Color32 mBody = C("1B5670"), mLit = C("287089"), mDark = C("164860"), weed = C("1D5E54"), leaf = C("2A7A62"), coral = C("4A4E86"), coralL = C("6A64A0");
            System.Action<int, int, Color32> setY = (x, y, col) => c.Set(x, ((y % c.H) + c.H) % c.H, col, 12);
            for (int k = 0; k < 5; k++)
            {
                int cx = k * 256 / 5 + c.RI(-12, 12); int w = c.RI(12, 20);
                BGTrunk(c, cx, w, 0, 4f, k * 1.9f, mBody, mLit, mDark, 0.05f);
                for (int b = 0; b < 4; b++)
                {
                    // touffe de corail sur le flanc du pilier
                    int by = c.RI(0, c.H); int side = b % 2 == 0 ? -1 : 1; int bx = cx + side * (w / 2 + 1);
                    for (int y = -3; y <= 3; y++) for (int x = -3; x <= 3; x++) if (x * x + y * y <= 9 && c.R() < 0.85f) setY(bx + x, by + y, y > 0 ? coralL : coral);
                }
            }
            for (int v = 0; v < 45; v++)
            {
                int x = c.RI(0, 256); int y = c.RI(0, c.H); int len = c.RI(15, 80);
                for (int i = 0; i < len; i++)
                {
                    int xx = x + Mathf.RoundToInt(Mathf.Sin(i * 0.15f + v) * 1.5f); setY(xx, y - i, weed);
                    if (i % 4 == 1) setY(xx - 1, y - i, leaf); if (i % 4 == 3) setY(xx + 1, y - i, leaf);
                }
            }
            WSave(c, "Background/Mid_Rocks", new Vector2(0.5f, 0f), true);
        }
        // récif proche (au niveau du sol de la salle de départ)
        {
            var c = new Cv(256, 80, 4, true);
            Color32 bDark = C("102C40"), bMid = C("1C4A5E"), bHi = C("2E6E7C"), bHi2 = C("4A9494"), cMid = C("4E3A78"), cHi = C("7A5AA6");
            for (int x = 0; x < c.W; x += 12) Blob(c, x + c.RI(-4, 4), c.RI(10, 26), c.RI(10, 20), bMid, 12);
            for (int x = 0; x < c.W; x++) for (int y = 0; y < 14; y++) c.Set(x, y, bMid, 12);
            // massifs de corail : dômes (coraux cerveau) et touffes branchues, en alternance
            for (int k = 0; k < 12; k++)
            {
                int x = k * 256 / 12 + c.RI(-6, 6); int y = c.H - 1; while (y > 0 && !c.Op(x, y)) y--;
                if (k % 2 == 0)
                {
                    int r = c.RI(5, 9);
                    for (int dy = -1; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) if (dx * dx + dy * dy <= r * r) c.Set(x + dx, y + dy, cMid, KCoral);
                }
                else
                {
                    for (int b = -1; b <= 1; b++) CoralBranch(c, x + b * 3, y - 1, b * 0.35f, c.RI(5, 8), 2, cMid, cMid, cMid, cHi);
                }
            }
            var outp = (Color32[])c.px.Clone();
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    if (!c.Op(x, y)) continue;
                    if (c.K(x, y) == KCoral) { outp[y * c.W + x] = c.Op(x, y + 1) ? cMid : cHi; continue; }
                    int d = 0; while (d < 12 && c.Op(x, y + d + 1)) d++;
                    float r = c.R();
                    outp[y * c.W + x] = d == 0 ? (r < 0.8f ? bHi2 : bHi) : d <= 3 ? (r < 0.75f ? bHi : bMid) : d <= 8 ? (r < 0.85f ? bMid : bDark) : (r < 0.6f ? bDark : bMid);
                }
            c.px = outp;
            WSave(c, "Background/Near_Reef", new Vector2(0.5f, 0f), true);
        }
        // premier plan : stalactites et algues qui pendent en haut de l'écran
        {
            var c = new Cv(256, 80, 11, true);
            Color32 fg = C("071722"), fg2 = C("0C2230"), weed = C("0F2A2A");
            for (int x = 0; x < c.W; x++)
            {
                int e = 11 + (int)(WaveX(c, x, 3, 2, 0.4f) + WaveX(c, x, 3, 5, 1) + WaveX(c, x, 2, 13, 2));
                for (int y = c.H - e; y < c.H; y++) c.Set(x, y, c.R() < 0.08f ? fg2 : fg, 12);
            }
            // stalactites
            for (int k = 0; k < 14; k++)
            {
                int x = k * 256 / 14 + c.RI(-6, 6); int len = c.RI(8, 26); int w = c.RI(3, 7);
                int y = c.H - 1; while (y > 0 && c.Op(x, y)) y--;
                for (int i = 0; i < len; i++) { int hw = Mathf.Max(0, Mathf.RoundToInt(w * (1f - i / (float)len))); for (int dx = -hw; dx <= hw; dx++) c.Set(x + dx, y - i, fg, 12); }
            }
            for (int v = 0; v < 12; v++)
            {
                int x = v * 256 / 12 + c.RI(-8, 8) + 9; int y = c.H - 1; while (y > 0 && c.Op(x, y)) y--; int len = c.RI(10, 44);
                for (int i = 0; i < len; i++)
                {
                    int xx = x + Mathf.RoundToInt(Mathf.Sin(i * 0.15f + v) * 1.5f); c.Set(xx, y - i, fg, 12);
                    if (i % 5 == 2) c.Set(xx - 1, y - i, weed, 12); if (i % 5 == 4) c.Set(xx + 1, y - i, weed, 12);
                }
            }
            WSave(c, "Background/Foreground_Stalactites", new Vector2(0.5f, 1f), true);
        }
    }

    // =====================================================================
    //  REMONTÉE : geyser, plateforme à bulles, dégradé de profondeur, ciel de la surface
    // =====================================================================
    /// <summary>Colonne d'eau du geyser : 4 images qui se raccordent en Y (rendu en mode Tiled sur toute la hauteur).</summary>
    static void GeyserJet()
    {
        for (int f = 0; f < 4; f++)
        {
            var c = new Cv(24, 32, 520);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 24; x++)
                {
                    int edge = Mathf.Min(x, 23 - x);
                    // bords irréguliers qui « bouillonnent », raccordés en haut et en bas (motif de 32 px)
                    float wob = Mathf.Sin((y - f * 8) * Mathf.PI * 2f / 32f + x) * 1.2f;
                    if (edge + wob < 1.5f) continue;
                    int strand = x / 3;
                    int yy = ((y - f * 8 + (int)(Hash(strand, 1, 21) * 32)) % 32 + 32) % 32;   // l'eau monte
                    float s = Hash(strand, yy / 8, 31);
                    Color32 col = s > 0.78f ? LgFoam : s > 0.45f ? C("A6EEF2") : C("6AD2E0");
                    if (edge < 3) col = s > 0.6f ? C("6AD2E0") : LgLight;
                    c.Set(x, y, col, KWater);
                }
            Save(c, "Props/Geyser_Jet_" + f, new Vector2(0.5f, 0f), true, WaterArtDir);
        }
    }

    static Sprite GeyserVent()
    {
        var c = new Cv(32, 12, 521);
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = (x - 15.5f) / 15f, dy = y / 10f; if (dx * dx + dy * dy > 1f) continue;
                float l = (-dx * 0.4f + dy) + (Hash(x >> 1, y >> 1, 3) - 0.5f) * 0.3f;
                c.Set(x, y, l > 0.75f ? RHi : l > 0.35f ? RLight : RMid, KStone);
            }
        // bouche du geyser
        for (int y = 5; y < 10; y++) for (int x = 12; x < 20; x++) if (Mathf.Abs(x - 15.5f) < 4 - (9 - y) * 0.3f) c.Set(x, y, RDeep, KStone);
        for (int x = 12; x < 20; x++) c.Set(x, 10, x % 2 == 0 ? LgFoam : LgLight, KWater);
        Algae(c, KStone, 0.1f);
        Outline(c, kk => kk == KMoss ? AgDeep : RDeep);
        return WSave(c, "Props/Geyser_Vent", new Vector2(0.5f, 0f));
    }

    /// <summary>Dalle de roche portée par un panache de bulles. Le pivot est au centre de la dalle (dessus à +0,375).</summary>
    static Sprite FloatSlab()
    {
        var c = new Cv(48, 24, 522);
        for (int y = 10; y <= 21; y++)
            for (int x = 2; x <= 45; x++)
            {
                int ex = Mathf.Min(x - 2, 45 - x), ey = Mathf.Min(y - 10, 21 - y);
                if (ex + ey < 2) continue;
                float n = Hash(x >> 1, y >> 1, 9);
                Color32 col = y >= 20 ? RHi : y >= 18 ? RLight : y <= 11 ? RDark : n < 0.2f ? RLight : RMid;
                if (y == 15 && Hash(x >> 2, 0, 4) < 0.7f) col = RDark;
                c.Set(x, y, col, KStone);
            }
        Algae(c, KStone, 0f);
        // panache de bulles sous la dalle
        int[] bx = { 9, 14, 20, 27, 33, 38 };
        for (int i = 0; i < bx.Length; i++)
            for (int k = 0; k < 3; k++)
            {
                int x = bx[i] + (k % 2 == 0 ? 0 : 1), y = 8 - k * 3 - (int)(Hash(i, k, 5) * 2);
                if (y < 0) continue;
                bool big = Hash(i, k, 6) < 0.4f;
                c.Set(x, y, C("CFF6FF"), 30);
                if (big) { c.Set(x + 1, y, C("8ED8E8"), 30); c.Set(x, y + 1, C("8ED8E8"), 30); c.Set(x + 1, y + 1, C("CFF6FF"), 30); }
            }
        Outline(c, kk => kk == 30 ? None : kk == KMoss ? AgDeep : RDeep);
        return WSave(c, "Props/FloatSlab", new Vector2(0.5f, 16f / 24f));
    }

    /// <summary>Fond de la remontée : très sombre au fond du puits, de plus en plus clair vers la surface.</summary>
    static void DepthGradient(int heightUnits)
    {
        var c = new Cv(64, heightUnits * 16, 5, true);
        Color32[] stops = { C("040C1C"), C("08203A"), C("0F3A5A"), C("1A5E80"), C("2A86A8"), C("56B8CC"), C("9EE2E8") };
        int n = 19; var pal = new Color32[n];
        for (int i = 0; i < n; i++) { float t = i / (n - 1f) * (stops.Length - 1); int k = Mathf.Min((int)t, stops.Length - 2); pal[i] = Color32.Lerp(stops[k], stops[k + 1], t - k); }
        for (int y = 0; y < c.H; y++)
        {
            float t = y / (c.H - 1f) * (n - 1); int i = Mathf.Min((int)t, n - 2); float f = t - i;
            for (int x = 0; x < c.W; x++) c.Set(x, y, f * 16f > Bayer4[y & 3, x & 3] + 0.5f ? pal[i + 1] : pal[i], 12);
        }
        WSave(c, "Background/Depth", new Vector2(0.5f, 0f), true);
    }

    /// <summary>Ciel au-dessus du puits : bleu clair, soleil, nuages en bas (raccord en X).</summary>
    static void SurfaceSky()
    {
        var c = new Cv(512, 256, 6, true);   // 32 cases de large : plus que l'écran, donc un seul soleil visible
        Color32 top = C("5EC4F0"), bottom = C("C6F0FF");
        for (int y = 0; y < c.H; y++)
        {
            float t = y / (c.H - 1f) * 4f; int i = (int)t; float f = t - i;
            for (int x = 0; x < c.W; x++)
            {
                Color32 a = Color32.Lerp(bottom, top, i / 4f), b = Color32.Lerp(bottom, top, Mathf.Min(4, i + 1) / 4f);
                c.Set(x, y, f * 16f > Bayer4[y & 3, x & 3] + 0.5f ? b : a, 12);
            }
        }
        // soleil
        for (int y = -14; y <= 14; y++) for (int x = -14; x <= 14; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y);
                if (d < 9f) c.Set(150 + x, 200 + y, d < 7f ? C("FFFBE0") : C("FFF0A8"), 12);
                else if (d < 14f && Bayer4[(y + 14) & 3, (x + 14) & 3] < (14f - d) * 3f) c.Set(150 + x, 200 + y, C("E8FAFF"), 12);
            }
        // nuages : bandes de cercles, ombrés dessous
        for (int k = 0; k < 16; k++)
        {
            int cx = k * 512 / 16 + c.RI(-8, 8), cy = c.RI(14, 60);
            for (int b = 0; b < 5; b++)
            {
                int bx = cx + (b - 2) * 7 + c.RI(-2, 2), by = cy + (b == 2 ? 5 : b % 2 == 0 ? 0 : 3), r = c.RI(5, 9);
                for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
                        if (x * x + y * y <= r * r && y >= -r / 2) c.Set(bx + x, by + y, y < 0 ? C("D6EEF8") : C("FFFFFF"), 12);
            }
        }
        WSave(c, "Background/Surface_Sky", new Vector2(0.5f, 0f), true);
    }

    // =====================================================================
    [MenuItem("Tools/Water/Regenerate Art")]
    public static void GenerateWaterArt()
    {
        WaterBackgroundArt();
        LightRays(new Color32(200, 240, 255, 255), WaterArtDir);
        BubbleSprite();

        BuildTerrainTile("WaterTerrain", 2, WaterTerrainPixels, WaterTileAssetDir);
        int[] pk = { 0, 2, 8, 10 };
        var ps = new Sprite[pk.Length];
        for (int i = 0; i < pk.Length; i++) ps[i] = DriftwoodSprite(pk[i]);
        TileAsset<JungleTerrainTile>("Driftwood", t =>
        { t.keys = pk; t.sprites = ps; t.variants = 1; t.horizontalOnly = true; t.colliderType = Tile.ColliderType.Grid; }, WaterTileAssetDir);
        BuildTerrainTile("Sand", 2, SandPixels, WaterTileAssetDir);
        BuildTerrainTile("TempleStone", 2, TempleStonePixels, WaterTileAssetDir);
        BuildTerrainTile("CoralReef", 2, CoralReefPixels, WaterTileAssetDir);
        var ls = new Sprite[pk.Length];
        for (int i = 0; i < pk.Length; i++) ls[i] = StoneLedgeSprite(pk[i]);
        TileAsset<JungleTerrainTile>("StoneLedge", t =>
        { t.keys = pk; t.sprites = ls; t.variants = 1; t.horizontalOnly = true; t.colliderType = Tile.ColliderType.Grid; }, WaterTileAssetDir);

        // oursins : pas de collider sur la tuile, comme les épines (hitbox gérées par le code gameplay)
        var up = UrchinsUp(410);
        foreach (var d in new[] { ('u', "Up"), ('d', "Down"), ('r', "Right"), ('l', "Left") })
        {
            var sp = Save(Rotate(up, d.Item1), "Tiles/Urchins_" + d.Item2, new Vector2(0.5f, 0.5f), false, WaterArtDir);
            SimpleTile("Urchins_" + d.Item2, sp, Tile.ColliderType.None, WaterTileAssetDir);
        }

        SimpleTile("Water_Deep", LagoonDeep(), Tile.ColliderType.None, WaterTileAssetDir);
        var frames = LagoonTop();
        TileAsset<AnimatedTile>("Water_Top", t =>
        { t.m_AnimatedSprites = frames; t.m_MinSpeed = 5f; t.m_MaxSpeed = 5f; t.m_TileColliderType = Tile.ColliderType.None; }, WaterTileAssetDir);

        JellySprite("Jellyfish", 11f, 9f, 13, 12);
        JellySprite("Jellyfish_Squash", 13f, 6f, 9, 8);
        CoralSlabSprite("CoralSlab", false);
        CoralSlabSprite("CoralSlab_Cracked", true);
        ClamSprite("Clam_Closed", -1);
        ClamSprite("Clam_Open_0", 0);
        ClamSprite("Clam_Open_1", 1);
        TempleSprite();

        for (int f = 0; f < 4; f++)
        {
            KelpSprite("Kelp_A_" + f, 31, 24, 40, 2, 1, f);
            KelpSprite("Kelp_B_" + f, 47, 28, 30, 3, 1, f);
        }
        KelpSprite("BigKelp_A", 53, 72, 176, 4, 3, 0);
        KelpSprite("BigKelp_B", 59, 64, 150, 3, 3, 1);
        CoralSprite("Coral_Pink", 81, false);
        CoralSprite("Coral_Purple", 83, true);
        AnemoneSprite();
        ShellsSprite();
        CoralRockSprite("CoralRock_A", 91);
        CoralRockSprite("CoralRock_B", 97);
        GeyserJet();
        GeyserVent();
        FloatSlab();
        DepthGradient(140);
        SurfaceSky();
        AssetDatabase.SaveAssets();

        // les terrains auto-raccord viennent d'être redessinés : les tilemaps ouvertes doivent reprendre les nouvelles images
        foreach (var tm in UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            tm.RefreshAllTiles();
            EditorUtility.SetDirty(tm);
        }
        Debug.Log("[Water] Art régénéré dans " + WaterArtDir);
    }
}

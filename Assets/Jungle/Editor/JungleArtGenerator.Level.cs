using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>Pixel art du level design : terrain auto-raccord, planches, épines, champignon, rondin, cristal, totem, sanctuaire, fonds.</summary>
public static partial class JungleArtGenerator
{
    static readonly Color32 ThDark = C("4A1A26"), ThMid = C("7A2E3A"), ThLight = C("C25A5A"), ThTip = C("F0C8A0"), VineD = C("23381A"), VineM = C("3D5E26");
    static readonly Color32 WoodD = C("3E2614"), WoodM = C("6E4526"), WoodL = C("9A6537"), WoodH = C("C08A4E"), Rope = C("C9B27A"), RopeD = C("8F7A4A");
    static readonly Color32 CapD = C("8E2A24"), CapM = C("C8443A"), CapL = C("EE7656"), Spot = C("F5EBD8"), StemD = C("B8A57C"), StemM = C("E6DBB6");
    static readonly Color32 GemD = C("1E7A5A"), GemM = C("3FC28A"), GemL = C("9BF2C2"), GemH = C("F2FFF6");
    static readonly Color32 FlameD = C("D0483B"), FlameM = C("F28A3A"), FlameL = C("FFE07A");
    static readonly int[,] Bayer4 = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };

    static float WaveX(Cv c, int x, float amp, int freq, float ph) => amp * Mathf.Sin(x * Mathf.PI * 2f * freq / c.W + ph);
    static void Blob(Cv c, int cx, int cy, int r, Color32 col, byte kind)
    {
        for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++) if (x * x + y * y <= r * r + r / 2) c.Set(cx + x, cy + y, col, kind);
    }

    // =====================================================================
    //  FONDS (plus hauts : 240 px = 15 unités, pour les passages verticaux)
    // =====================================================================
    static void BGTrunk(Cv c, int cx, int w, int flare, float swayAmp, float ph, Color32 body, Color32 lit, Color32 dark, float bark)
    {
        for (int y = 0; y < c.H; y++)
        {
            int sway = Mathf.RoundToInt(Mathf.Sin(y * 0.025f + ph) * swayAmp);
            int ww = w + (y < flare ? (flare - y) / 2 : 0);
            int x0 = cx + sway - ww / 2;
            for (int dx = 0; dx < ww; dx++)
            {
                Color32 col = dx == 0 ? lit : dx >= ww - 2 ? dark : body;
                if (dx > 0 && dx < ww - 2 && c.R() < bark) col = dark;
                c.Set(x0 + dx, y, col, 12);
            }
        }
    }

    public static void BackgroundArt()
    {
        // ciel
        {
            var c = new Cv(64, 240, 1, true);
            Color32[] stops = { C("8ED6B6"), C("5BAE98"), C("327B74"), C("1B4D52"), C("0D2B33") };
            int n = 9; var pal = new Color32[n];
            for (int i = 0; i < n; i++) { float t = i / (n - 1f) * (stops.Length - 1); int k = Mathf.Min((int)t, stops.Length - 2); pal[i] = Color32.Lerp(stops[k], stops[k + 1], t - k); }
            for (int y = 0; y < c.H; y++)
            {
                float t = y / (c.H - 1f) * (n - 1); int i = Mathf.Min((int)t, n - 2); float f = t - i;
                for (int x = 0; x < c.W; x++) c.Set(x, y, f * 16f > Bayer4[y & 3, x & 3] + 0.5f ? pal[i + 1] : pal[i], 12);
            }
            Save(c, "Background/Sky", new Vector2(0.5f, 0f), true);
        }
        // forêt lointaine
        {
            var c = new Cv(256, 240, 2, true);
            for (int k = 0; k < 18; k++) BGTrunk(c, c.RI(0, 256), c.RI(3, 8), 12, 1.5f, c.R() * 6f, C("4E9888"), C("6DB5A2"), C("438A7C"), 0.03f);
            for (int x = 0; x < c.W; x++)
            {
                int h = 22 + (int)(WaveX(c, x, 6, 3, 0) + WaveX(c, x, 3, 7, 1.3f) + WaveX(c, x, 1.5f, 17, 2f));
                for (int y = 0; y < h; y++) c.Set(x, y, y >= h - 1 ? C("A3E0C4") : C("84CDB0"), 12);
            }
            Save(c, "Background/Far_Trees", new Vector2(0.5f, 0f), true);
        }
        // forêt milieu
        {
            var c = new Cv(256, 240, 3, true);
            Color32 mBody = C("2B635D"), mLit = C("3F8379"), mDark = C("214E49"), can = C("1A4440"), canHi = C("2A5E55"), vine = C("1C4A44"), leaf = C("2E6E55");
            for (int k = 0; k < 6; k++)
            {
                int cx = k * 256 / 6 + c.RI(-12, 12); int w = c.RI(9, 15);
                BGTrunk(c, cx, w, 26, 3f, k * 1.7f, mBody, mLit, mDark, 0.06f);
                for (int b = 0; b < 3; b++)
                {
                    int by = c.RI((int)(c.H * 0.35f), (int)(c.H * 0.8f)); int dir = b % 2 == 0 ? -1 : 1; int len = c.RI(14, 30);
                    for (int i = 0; i < len; i++) for (int t = 0; t < 3; t++) c.Set(cx + dir * (w / 2 + i), by + i / 2 + t, t == 2 ? mLit : mBody, 12);
                }
            }
            for (int x = 0; x < c.W; x += 7) Blob(c, x + c.RI(-3, 3), c.RI(c.H - 14, c.H + 6), c.RI(10, 19), can, 12);
            for (int i = 0; i < c.px.Length; i++) if (c.px[i].Equals(can) && c.R() < 0.12f) c.px[i] = canHi;
            for (int v = 0; v < 40; v++)
            {
                int x = c.RI(0, 256); int y = c.H - 1; while (y > 0 && c.Op(x, y)) y--; int len = c.RI(15, 90);
                for (int i = 0; i < len; i++)
                {
                    int xx = x + Mathf.RoundToInt(Mathf.Sin(i * 0.12f + v) * 1.2f); c.Set(xx, y - i, vine, 12);
                    if (i % 5 == 2) { c.Set(xx - 1, y - i, leaf, 12); c.Set(xx + 1, y - i - 1, leaf, 12); }
                }
            }
            Color32 bushM = C("1F5048");
            for (int x = 0; x < c.W; x += 9) Blob(c, x + c.RI(-3, 3), c.RI(0, 6), c.RI(9, 17), bushM, 12);
            for (int i = 0; i < c.px.Length; i++) if (c.px[i].Equals(bushM) && c.R() < 0.15f) c.px[i] = C("2B6658");
            Save(c, "Background/Mid_Trees", new Vector2(0.5f, 0f), true);
        }
        // buissons proches
        {
            var c = new Cv(256, 80, 4, true);
            Color32 bDark = C("173D1F"), bMid = C("2A6A2A"), bHi = C("4C9A34"), bHi2 = C("86C846");
            for (int x = 0; x < c.W; x += 10) Blob(c, x + c.RI(-4, 4), c.RI(14, 34), c.RI(12, 24), bMid, 12);
            for (int x = 0; x < c.W; x++) for (int y = 0; y < 16; y++) c.Set(x, y, bMid, 12);
            var outp = (Color32[])c.px.Clone();
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    if (!c.Op(x, y)) continue; int d = 0; while (d < 12 && c.Op(x, y + d + 1)) d++;
                    float r = c.R();
                    outp[y * c.W + x] = d == 0 ? (r < 0.8f ? bHi2 : bHi) : d <= 3 ? (r < 0.75f ? bHi : bMid) : d <= 8 ? (r < 0.85f ? bMid : bDark) : (r < 0.6f ? bDark : bMid);
                }
            c.px = outp;
            Save(c, "Background/Near_Bushes", new Vector2(0.5f, 0f), true);
        }
        // premier plan (canopée qui pend en haut de l'écran)
        {
            var c = new Cv(256, 80, 11, true);
            Color32 fg = C("0B1F1B"), fg2 = C("12302A"), leaf = C("173A2F");
            for (int x = 0; x < c.W; x++)
            {
                int e = 12 + (int)(WaveX(c, x, 4, 2, 0.4f) + WaveX(c, x, 3, 5, 1) + WaveX(c, x, 2, 13, 2));
                for (int y = c.H - e; y < c.H; y++) c.Set(x, y, c.R() < 0.08f ? fg2 : fg, 12);
                if (c.R() < 0.25f) { c.Set(x, c.H - e - 1, fg, 12); if (c.R() < 0.5f) c.Set(x, c.H - e - 2, fg, 12); }
            }
            for (int v = 0; v < 11; v++)
            {
                int x = v * 256 / 11 + c.RI(-8, 8); int y = c.H - 1; while (y > 0 && c.Op(x, y)) y--; int len = c.RI(14, 60);
                for (int i = 0; i < len; i++)
                {
                    int xx = x + Mathf.RoundToInt(Mathf.Sin(i * 0.09f + v) * 1.5f); c.Set(xx, y - i, fg, 12);
                    if (i % 7 == 4) { c.Set(xx - 1, y - i, leaf, 12); c.Set(xx - 2, y - i + 1, leaf, 12); }
                    if (i % 7 == 0 && i > 0) { c.Set(xx + 1, y - i, leaf, 12); c.Set(xx + 2, y - i + 1, leaf, 12); }
                }
            }
            Save(c, "Background/Foreground_Canopy", new Vector2(0.5f, 1f), true);
        }
    }

    // =====================================================================
    //  TERRAIN AUTO-RACCORD (47 cas x 2 variantes)
    // =====================================================================
    static Color32[] TerrainPixels(int key, int seed)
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
                if (d == 0) col = DDeep;
                else if (d <= 2) col = n < 0.5f ? DLight : DMid;
                else if (d <= 4) col = n2 < 0.1f ? DLight : DMid;
                else
                {
                    col = n < 0.15f ? DDeep : n > 0.88f ? DMid : DDark;
                    if (((x - y + seed * 3) & 7) == 0 && Hash(x >> 2, y >> 2, seed + 5) < 0.4f) col = DRoot;
                }
                c.Set(x, y, col, KDirt);
            }
        // caillou à l'intérieur
        if (Hash(seed, 9, 2) < 0.45f)
        {
            int px = 4 + (int)(Hash(seed, 1, 2) * 7), py = 4 + (int)(Hash(seed, 2, 2) * 6);
            if (c.K(px, py) == KDirt && c.K(px + 2, py + 1) == KDirt)
            { c.Set(px, py + 1, PMid, KDirt); c.Set(px + 1, py + 1, PHi, KDirt); c.Set(px + 2, py + 1, PMid, KDirt); c.Set(px, py, PDark, KDirt); c.Set(px + 1, py, PMid, KDirt); c.Set(px + 2, py, PDark, KDirt); }
        }
        if (!N)
        {
            for (int x = 0; x < 16; x++)
            {
                int top = 15; while (top > 0 && !c.Op(x, top)) top--;
                if (!c.Op(x, top)) continue;
                int gh = 4 + (Hash(x, 0, seed + 10) < 0.35f ? 1 : 0);
                if (Hash(x, 1, seed + 10) < 0.25f) gh += 1 + (int)(Hash(x, 2, seed + 10) * 2);
                bool blade = Hash(x, 3, seed + 10) >= 0.45f;
                for (int k = 0; k < gh; k++)
                {
                    int y = top - k; if (y < 0) break;
                    if (k == 0 && !blade) { c.Set(x, y, None, 0); continue; }
                    Color32 g = k == 0 ? GHi2 : k == 1 ? (blade ? GHi : GHi2) : k <= 2 ? GMid : k < gh - 1 ? GDark : GDeep;
                    c.Set(x, y, g, KGrass);
                }
            }
            if (!W) for (int k = 0; k < 5; k++) { int y = 12 - k; if (c.Op(0, y)) c.Set(0, y, k < 2 ? GMid : GDark, KGrass); }
            if (!E) for (int k = 0; k < 5; k++) { int y = 12 - k; if (c.Op(15, y)) c.Set(15, y, k < 2 ? GMid : GDark, KGrass); }
        }
        else
        {
            if (E && !NE) { c.Set(15, 15, GMid, KGrass); c.Set(14, 15, GDark, KGrass); }
            if (W && !NW) { c.Set(0, 15, GMid, KGrass); c.Set(1, 15, GDark, KGrass); }
        }
        if (!S)
        {
            for (int x = 0; x < 16; x++)
            {
                int b = 0; while (b < 15 && !c.Op(x, b)) b++;
                if (Hash(x, 4, seed) < 0.3f && c.Op(x, b) && b < 14) { c.Set(x, b, None, 0); b++; c.Set(x, b, DDeep, KDirt); }
                if (Hash(x, 5, seed) < 0.2f) for (int k = 1; k < 4; k++) if (c.K(x, b + k) == KDirt) c.Set(x, b + k, DRoot, KDirt);
                if (Hash(x, 6, seed) < 0.15f && c.K(x, b + 1) == KDirt) c.Set(x, b + 1, MDark, KMoss);
            }
        }
        if (!W && N) for (int y = 0; y < 16; y++) if (Hash(1, y, seed + 20) < 0.2f && c.K(1, y) == KDirt) c.Set(1, y, Hash(2, y, seed) < 0.5f ? MMid : MDark, KMoss);
        if (!E && N) for (int y = 0; y < 16; y++) if (Hash(14, y, seed + 21) < 0.2f && c.K(14, y) == KDirt) c.Set(14, y, Hash(13, y, seed) < 0.5f ? MMid : MDark, KMoss);
        return c.px;
    }

    static void BuildTerrainTile(string assetName, int variants)
    {
        var keys = new SortedSet<int>();
        for (int m = 0; m < 256; m++) keys.Add(JungleTerrainTile.Reduce(m));
        var keyList = new List<int>(keys);

        System.IO.Directory.CreateDirectory(TileAssetDir);
        string path = TileAssetDir + "/" + assetName + ".asset";
        var tile = AssetDatabase.LoadAssetAtPath<JungleTerrainTile>(path);
        if (tile == null) { tile = ScriptableObject.CreateInstance<JungleTerrainTile>(); AssetDatabase.CreateAsset(tile, path); }
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Sprite || o is Texture2D) UnityEngine.Object.DestroyImmediate(o, true);

        int count = keyList.Count * variants, cols = 16, rows = (count + cols - 1) / cols;
        var tex = new Texture2D(cols * 16, rows * 16, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = assetName + "_Atlas" };
        tex.SetPixels32(new Color32[tex.width * tex.height]);
        for (int k = 0; k < keyList.Count; k++)
            for (int v = 0; v < variants; v++)
            {
                int i = k * variants + v;
                tex.SetPixels32((i % cols) * 16, (i / cols) * 16, 16, 16, TerrainPixels(keyList[k], 1000 + keyList[k] * 7 + v * 131));
            }
        tex.Apply();
        AssetDatabase.AddObjectToAsset(tex, tile);
        var sprites = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            var sp = Sprite.Create(tex, new Rect((i % cols) * 16, (i / cols) * 16, 16, 16), new Vector2(0.5f, 0.5f), 16, 0, SpriteMeshType.FullRect);
            sp.name = assetName + "_" + keyList[i / variants] + "_" + (i % variants);
            AssetDatabase.AddObjectToAsset(sp, tile);
            sprites[i] = sp;
        }
        tile.keys = keyList.ToArray(); tile.sprites = sprites; tile.variants = variants;
        tile.colliderType = Tile.ColliderType.Grid; tile.horizontalOnly = false;
        EditorUtility.SetDirty(tile);
        AssetDatabase.SaveAssets();
    }

    // =====================================================================
    //  PLANCHES (traversables par en dessous)
    // =====================================================================
    static Sprite PlankSprite(int mask)
    {
        bool E = (mask & 2) != 0, W = (mask & 8) != 0;
        var c = new Cv(16, 16, 300 + mask);
        int x0 = W ? 0 : 1, x1 = E ? 15 : 14;
        for (int y = 10; y < 16; y++)
            for (int x = x0; x <= x1; x++)
            {
                Color32 col = y == 15 ? WoodH : y == 14 ? WoodL : y == 10 ? WoodD : WoodM;
                if (x == 7 && y > 10 && y < 15) col = WoodD;
                if (y == 12 && Hash(x >> 1, 0, mask) < 0.35f) col = WoodD;
                c.Set(x, y, col, 16);
            }
        c.Set(3, 13, PHi, 16); c.Set(11, 13, PHi, 16);
        if (!W) { for (int y = 10; y < 16; y++) { c.Set(2, y, Rope, 16); c.Set(3, y, y % 2 == 0 ? RopeD : Rope, 16); } for (int y = 4; y < 10; y++) c.Set(2, y, y % 2 == 0 ? Rope : RopeD, 16); }
        if (!E) { for (int y = 10; y < 16; y++) { c.Set(13, y, Rope, 16); c.Set(12, y, y % 2 == 0 ? RopeD : Rope, 16); } for (int y = 4; y < 10; y++) c.Set(13, y, y % 2 == 0 ? Rope : RopeD, 16); }
        Outline(c, _ => C("1E120C"));
        return Save(c, "Tiles/Plank_" + mask, new Vector2(0.5f, 0.5f));
    }

    // =====================================================================
    //  ÉPINES (4 directions)
    // =====================================================================
    static Cv ThornsUp(int seed)
    {
        var c = new Cv(16, 16, seed);
        for (int x = 0; x < 16; x++)
        {
            int vy = 1 + Mathf.RoundToInt(Mathf.Sin(x * 0.8f + seed) * 0.8f + 0.8f);
            for (int y = vy - 1; y <= vy + 1; y++) c.Set(x, y, y == vy + 1 ? VineM : VineD, 13);
        }
        int[] cx = { 2, 6, 10, 14 };
        for (int i = 0; i < 4; i++)
        {
            int h = 8 + (int)(Hash(i, 0, seed) * 3);
            for (int y = 3; y <= h; y++)
            {
                int half = Mathf.RoundToInt((h - y) / (float)(h - 3) * 2f);
                for (int x = cx[i] - half; x <= cx[i] + half; x++)
                {
                    Color32 col = x < cx[i] ? ThLight : x == cx[i] ? ThMid : ThDark;
                    if (y >= h - 1) col = ThTip;
                    c.Set(x, y, col, 13);
                }
            }
        }
        Outline(c, _ => C("2A0E14"));
        return c;
    }

    static Cv Rotate(Cv src, char dir)
    {
        var d = new Cv(16, 16, 0);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                var col = src.Get(x, y); if (col.a == 0) continue;
                switch (dir)
                {
                    case 'd': d.Set(x, 15 - y, col, 13); break;
                    case 'r': d.Set(y, x, col, 13); break;
                    case 'l': d.Set(15 - y, x, col, 13); break;
                    default: d.Set(x, y, col, 13); break;
                }
            }
        return d;
    }

    // =====================================================================
    //  OBJETS
    // =====================================================================
    static Sprite MushroomSprite(string name, float rx, float ry, int capBase)
    {
        var c = new Cv(32, 32, 77);
        for (int y = 0; y < capBase; y++)
            for (int x = 12; x <= 19; x++)
                c.Set(x, y, x == 12 ? C("F5EED6") : x >= 18 ? StemD : StemM, 14);
        for (int y = capBase; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = x - 15.5f, dy = y - capBase;
                if (dx * dx / (rx * rx) + dy * dy / (ry * ry) > 1f) continue;
                float l = -dx / rx * 0.5f + dy / ry * 0.8f + (Hash(x >> 1, y >> 1, 5) - 0.5f) * 0.3f;
                c.Set(x, y, dy < 1.5f ? CapD : l > 0.75f ? CapL : l > 0.1f ? CapM : CapD, 14);
            }
        float[,] spots = { { -0.5f, 0.5f }, { 0.35f, 0.65f }, { 0.65f, 0.25f }, { -0.1f, 0.2f }, { -0.75f, 0.15f } };
        for (int s = 0; s < spots.GetLength(0); s++)
        {
            int sx = Mathf.RoundToInt(15.5f + spots[s, 0] * rx), sy = Mathf.RoundToInt(capBase + spots[s, 1] * ry);
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                if (Mathf.Abs(x) + Mathf.Abs(y) <= 1 && c.K(sx + x, sy + y) == 14 && c.Get(sx + x, sy + y).Equals(CapD) == false) c.Set(sx + x, sy + y, Spot, 14);
        }
        for (int x = 0; x < 32; x++) if (Mathf.Abs(x - 15.5f) < rx - 2) c.Set(x, capBase - 1, StemD, 14);
        Outline(c, _ => C("3A1410"));
        return Save(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    static Sprite LogSprite(string name, bool cracked)
    {
        var c = new Cv(48, 16, 88);
        for (int y = 2; y <= 13; y++)
            for (int x = 3; x <= 44; x++)
            {
                Color32 col = y == 13 ? WoodL : y == 2 ? WoodD : (y % 3 == 0 && Hash(x >> 2, y, 9) < 0.6f) ? WoodD : WoodM;
                if (y == 12 && Hash(x, 1, 9) < 0.3f) col = WoodH;
                c.Set(x, y, col, KBark);
            }
        foreach (int ex in new[] { 3, 44 })
            for (int y = 2; y <= 13; y++)
                for (int x = ex - 3; x <= ex + 3; x++)
                {
                    float fx = (x - ex) / 2.6f, fy = (y - 7.5f) / 6f; float r = Mathf.Sqrt(fx * fx + fy * fy);
                    if (r > 1f) continue;
                    c.Set(x, y, r > 0.8f ? WoodD : r > 0.55f ? C("C9A06A") : r > 0.3f ? C("A27A48") : C("C9A06A"), KBark);
                }
        Moss(c, KBark, 0f);
        if (cracked)
        {
            foreach (int cx in new[] { 16, 31 })
                for (int y = 2; y <= 13; y++) c.Set(cx + ((y / 2) % 2), y, BDeep, KBark);
            for (int x = 8; x < 40; x += 5) c.Set(x, 13, None, 0);
        }
        Outline(c, _ => BDeep);
        return Save(c, "Props/" + name, new Vector2(0.5f, 0.5f));
    }

    static Sprite GemSprite()
    {
        var c = new Cv(16, 16, 55);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float dx = x - 7.5f, dy = y - 7.5f; float m = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (m > 6.5f) continue;
                Color32 col = dy > 0 && dx < 0 ? GemL : dy > 0 ? GemM : dx < 0 ? GemM : GemD;
                if (m > 5.5f) col = dy > 0 ? GemM : GemD;
                c.Set(x, y, col, 15);
            }
        c.Set(5, 10, GemH, 15); c.Set(6, 11, GemH, 15); c.Set(6, 10, GemH, 15);
        Outline(c, _ => C("0E3B2B"));
        var glow = GemL; glow.a = 70;
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float m = Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f);
                if (!c.Op(x, y) && m >= 8f && m <= 9f) c.Set(x, y, glow, 17);
            }
        return Save(c, "Props/Gem", new Vector2(0.5f, 0.5f));
    }

    static Sprite TotemSprite(string name, int flame)
    {
        var c = new Cv(16, 32, 66);
        for (int y = 0; y <= 21; y++)
            for (int x = 5; x <= 10; x++)
            {
                Color32 col = x == 5 ? WoodL : x >= 9 ? WoodD : WoodM;
                if (y == 4 || y == 10) col = (x % 2 == 0) ? Rope : RopeD;
                c.Set(x, y, col, 18);
            }
        Color32 eye = flame >= 0 ? FlameL : BDeep;
        c.Set(6, 16, eye, 18); c.Set(6, 17, eye, 18); c.Set(9, 16, eye, 18); c.Set(9, 17, eye, 18);
        for (int x = 5; x <= 10; x++) c.Set(x, 18, WoodD, 18);
        c.Set(7, 13, BDeep, 18); c.Set(8, 13, BDeep, 18); c.Set(7, 14, WoodD, 18); c.Set(8, 14, WoodD, 18);
        for (int x = 3; x <= 12; x++) c.Set(x, 22, PDark, 18);
        for (int x = 2; x <= 13; x++) { c.Set(x, 23, PMid, 18); c.Set(x, 24, PMid, 18); c.Set(x, 25, PHi, 18); }
        c.Set(4, 0, MMid, KMoss); c.Set(5, 1, MMid, KMoss); c.Set(11, 0, MDark, KMoss); c.Set(10, 1, MMid, KMoss);
        if (flame >= 0)
        {
            for (int y = 26; y <= 31; y++)
            {
                int h = y - 26; int half = h < 2 ? 3 : h < 4 ? 2 : h < 5 ? 1 : 0;
                int cx = 7 + (flame == 1 && h >= 3 ? 1 : 0) - (flame == 0 && h >= 4 ? 1 : 0);
                for (int x = cx - half; x <= cx + half + 1; x++)
                {
                    float off = Mathf.Abs(x - (cx + 0.5f));
                    Color32 col = off < half - 0.5f && h < 4 ? FlameL : off < half + 0.5f && h < 5 ? FlameM : FlameD;
                    c.Set(x, y, col, 19);
                }
            }
        }
        else { c.Set(6, 26, C("5A2A20"), 18); c.Set(9, 26, C("5A2A20"), 18); }
        Outline(c, _ => C("1A1410"));
        return Save(c, "Props/" + name, new Vector2(0.5f, 0f));
    }

    static Sprite ShrineSprite()
    {
        var c = new Cv(48, 48, 44);
        Func<int, int, int, Color32> brick = (x, y, s) =>
        {
            int row = y / 4; int off = (row % 2) * 5; int bx = (x + off) / 10;
            if (y % 4 == 0 || (x + off) % 10 == 0) return SMortar;
            float l = Hash(bx, row, s);
            Color32 col = l < 0.3f ? SMid : l < 0.7f ? SMid2 : SLight;
            if (y % 4 == 3) col = LighterStone(col);
            return col;
        };
        for (int y = 0; y <= 5; y++) for (int x = 1; x <= 46; x++) c.Set(x, y, y == 5 ? SHi : brick(x, y, 1), KStone);
        for (int y = 6; y <= 33; y++)
        {
            for (int x = 5; x <= 11; x++) c.Set(x, y, x == 5 ? SLight : x == 11 ? SDark : brick(x, y, 2), KStone);
            for (int x = 36; x <= 42; x++) c.Set(x, y, x == 36 ? SLight : x == 42 ? SDark : brick(x, y, 3), KStone);
        }
        for (int y = 34; y <= 40; y++) for (int x = 1; x <= 46; x++)
                c.Set(x, y, y == 40 ? SHi : y == 34 ? SDark : (x % 12 == 0 ? SMortar : (Hash(x / 12, 0, 7) < 0.5f ? SMid2 : SLight)), KStone);
        for (int y = 41; y <= 46; y++) { int half = (46 - y) * 3 + 2; for (int x = 24 - half; x <= 23 + half; x++) if (x >= 6 && x <= 41) c.Set(x, y, y == 46 || x == 24 - half ? SHi : SMid2, KStone); }
        Moss(c, KStone, 0.05f);
        for (int v = 0; v < 5; v++) Vine(c, 8 + v * 8, 33, 4 + (int)(Hash(v, 0, 3) * 10), v * 5);
        // grand cristal qui flotte sous le linteau
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
            {
                float dx = x - 23.5f, dy = y - 21f; float m = Mathf.Abs(dx) * 1.3f + Mathf.Abs(dy);
                if (m > 8f || c.Op(x, y)) continue;
                c.Set(x, y, dy > 0 && dx < 0 ? GemL : dy > 0 ? GemM : dx < 0 ? GemM : GemD, 15);
            }
        c.Set(21, 24, GemH, 15); c.Set(22, 25, GemH, 15); c.Set(21, 25, GemH, 15);
        Outline(c, kk => kk == KLeaf || kk == KVine || kk == KMoss ? LDeep : kk == 15 ? C("0E3B2B") : C("1A1412"));
        var glow = GemL; glow.a = 60;
        for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++)
            {
                float m = Mathf.Abs(x - 23.5f) * 1.3f + Mathf.Abs(y - 21f);
                if (!c.Op(x, y) && m >= 10f && m <= 12f) c.Set(x, y, glow, 17);
            }
        return Save(c, "Props/Shrine", new Vector2(0.5f, 0f));
    }

    // =====================================================================
    public static void LevelArt()
    {
        BuildTerrainTile("JungleTerrain", 2);

        // planches auto-raccord gauche/droite
        int[] pk = { 0, 2, 8, 10 };
        var ps = new Sprite[pk.Length];
        for (int i = 0; i < pk.Length; i++) ps[i] = PlankSprite(pk[i]);
        TileAsset<JungleTerrainTile>("Plank", t =>
        { t.keys = pk; t.sprites = ps; t.variants = 1; t.horizontalOnly = true; t.colliderType = Tile.ColliderType.Grid; });

        // épines : hitbox réduite (zone des pointes uniquement, plus juste pour le joueur)
        var up = ThornsUp(400);
        foreach (var d in new[] { ('u', "Up"), ('d', "Down"), ('r', "Right"), ('l', "Left") })
        {
            // pas de collider sur la tuile : HazardTilemap crée des hitbox réduites au lancement
            var sp = Save(Rotate(up, d.Item1), "Tiles/Thorns_" + d.Item2, new Vector2(0.5f, 0.5f));
            string path = TileAssetDir + "/Thorns_" + d.Item2 + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Tile>(path) != null && AssetDatabase.IsSubAsset(AssetDatabase.LoadAssetAtPath<Tile>(path).sprite)) AssetDatabase.DeleteAsset(path);
            SimpleTile("Thorns_" + d.Item2, sp, Tile.ColliderType.None);
        }

        MushroomSprite("Mushroom", 13f, 11f, 10);
        MushroomSprite("Mushroom_Squash", 15f, 8f, 7);
        LogSprite("Log", false);
        LogSprite("Log_Cracked", true);
        GemSprite();
        TotemSprite("Totem_Unlit", -1);
        TotemSprite("Totem_Lit_0", 0);
        TotemSprite("Totem_Lit_1", 1);
        ShrineSprite();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Jungle/Regenerate Level Art Only")]
    public static void GenerateLevelArtOnly()
    {
        BackgroundArt();
        LightRays();
        LevelArt();
        Debug.Log("[Jungle] Art du niveau régénéré");
    }
}

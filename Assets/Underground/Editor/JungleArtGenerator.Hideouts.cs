using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Cachettes d'ennemis façon tunnels creusés : trou camouflé avec trappe, entrée de tunnel étayée,
/// et accessoires (sacs de sable, caisse de munitions, pieux de bambou).
/// Généré avec le reste du souterrain (Tools > Underground > Regenerate Art).
/// </summary>
public static partial class JungleArtGenerator
{
    // bambou, feuilles, toile kaki, caisse militaire
    static readonly Color32 BbO = C("2A200C"), BbD = C("5E4A22"), BbM = C("8E7438"), BbL = C("B89A58"), BbH = C("D8C07E");
    static readonly Color32 LfD = C("2E3618"), LfM = C("4A5626"), LfL = C("6E7C38");
    static readonly Color32 SbO = C("2E2618"), SbD = C("5E5034"), SbM = C("8A7650"), SbL = C("A8946A"), SbH = C("C4B288");
    static readonly Color32 AmO = C("1C2010"), AmD = C("3A4422"), AmM = C("4E5A2E"), AmL = C("6E7A40"), AmY = C("D8C060");
    static readonly Color32 HoleD = C("050304"), HoleM = C("0E0A09"), DirtD = C("2A1F18"), DirtM = C("3E2E22"), DirtL = C("5A4432");

    /// <summary>Trappe en bambou recouverte de terre et de feuilles (dessus à y = 3..5 au-dessus du sol).</summary>
    static void Lid(Cv c, int x0, int x1, int y0, bool upright)
    {
        if (!upright)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y < y0 + 3; y++)
                {
                    Color32 col = y == y0 + 2 ? (Hash(x, 1, 91) < 0.45f ? DirtL : DirtM) : ((x - x0) % 4 == 0 ? BbD : y == y0 + 1 ? BbM : BbD);
                    if (y == y0 + 2 && Hash(x >> 1, 2, 92) < 0.25f) col = LfM;
                    c.Set(x, y, col, KUgWood);
                }
            foreach (int lx in new[] { x0 + 3, x1 - 6 })                                   // deux feuilles posées
                for (int k = 0; k < 4; k++) c.Set(lx + k, y0 + 3 + (k == 1 || k == 2 ? 1 : 0), k == 0 ? LfD : LfL, KUgWood);
        }
        else
        {
            // trappe relevée, appuyée contre sa charnière (à droite), vue par la tranche du dessous
            for (int y = y0; y < y0 + 15; y++)
            {
                int lean = (y - y0) / 5;
                for (int x = x0 - lean; x < x0 + 3 - lean; x++)
                {
                    Color32 col = x == x0 - lean ? BbL : (y % 4 == 0 ? BbD : BbM);
                    c.Set(x, y, col, KUgWood);
                }
            }
            for (int k = 0; k < 3; k++) c.Set(x0 - 3 + k, y0 + 15 + k % 2, LfM, KUgWood);     // terre qui en tombe
        }
    }

    static Sprite SpiderHoleClosed()
    {
        var c = new Cv(32, 10, 900);
        // le bord du trou se devine à peine : une fente sombre et un peu de terre remuée
        for (int x = 3; x <= 28; x++) { c.Set(x, 2, HoleM, KUg); if (Hash(x, 0, 901) < 0.5f) c.Set(x, 1, DirtD, KUg); }
        Lid(c, 4, 27, 3, false);
        foreach (int x in new[] { 2, 3, 28, 29 }) c.Set(x, 3, DirtM, KUg);
        Outline(c, k => k == KUg ? UcO : BbO);
        return USave(c, "Hideouts/SpiderHole_Closed", new Vector2(0.5f, 3f / 10f));
    }

    static Sprite SpiderHoleOpen()
    {
        var c = new Cv(32, 24, 902);
        // ouverture noire creusée dans le sol, bord de terre éboulée
        for (int y = 0; y <= 4; y++)
            for (int x = 2; x <= 26; x++)
            {
                float dx = (x + 0.5f - 14.5f) / 12.5f, dy = (y + 0.5f - 4.5f) / 4.5f;
                float r = dx * dx + dy * dy;
                if (r > 1f) continue;
                c.Set(x, y, r > 0.75f ? DirtD : r > 0.45f ? HoleM : HoleD, KUg);
            }
        for (int x = 1; x <= 27; x++) if (x < 4 || x > 24 || Hash(x, 3, 903) < 0.3f) c.Set(x, 5, Hash(x, 4, 904) < 0.5f ? DirtM : DirtL, KUg);
        Lid(c, 28, 0, 5, true);
        Outline(c, k => k == KUg ? UcO : BbO);
        return USave(c, "Hideouts/SpiderHole_Open", new Vector2(0.5f, 5f / 24f));
    }

    static Sprite TunnelEntrance()
    {
        var c = new Cv(48, 48, 910);
        const float cx = 24f;
        // terre creusée autour de l'ouverture
        for (int y = 0; y < 44; y++)
            for (int x = 0; x < 48; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - cx);
                float archOuter = y < 26 ? 22f : Mathf.Sqrt(Mathf.Max(0f, 22f * 22f - (y - 26f) * (y - 26f) * 2.6f));
                float archInner = y < 24 ? 14f : Mathf.Sqrt(Mathf.Max(0f, 14f * 14f - (y - 24f) * (y - 24f) * 2.2f));
                if (dx > archOuter) continue;
                if (dx <= archInner)
                {
                    // intérieur : noir au fond, à peine éclairé près du bord
                    float edge = archInner - dx, depth = Mathf.Min(edge, 34f - y);
                    Color32 col = depth > 4f ? HoleD : depth > 2f ? HoleM : DirtD;
                    if (y < 2 && edge > 2f) col = DirtD;                                     // sol du tunnel
                    c.Set(x, y, col, KUgGlow);
                }
                else
                {
                    float f = (dx - archInner) / Mathf.Max(1f, archOuter - archInner);
                    Color32 col = f < 0.3f ? DirtD : Hash(x >> 1, y >> 1, 911) < 0.3f ? DirtL : DirtM;
                    c.Set(x, y, col, KUg);
                }
            }
        // étais : deux poteaux et un linteau, comme dans les galeries
        foreach (int px in new[] { 8, 37 })
            for (int y = 0; y < 34; y++)
                for (int x = px; x < px + 3; x++) c.Set(x, y, x == px ? BbL : y % 9 == 0 ? BbD : BbM, KUgWood);
        for (int x = 6; x < 42; x++)
            for (int y = 33; y < 37; y++) c.Set(x, y, y == 36 ? BbH : y == 33 ? BbD : BbM, KUgWood);
        foreach (int lx in new[] { 6, 41 }) c.Set(lx, 37, LfL, KUgWood);
        // racines et feuilles qui pendent du linteau
        foreach (int rx in new[] { 13, 19, 27, 33 })
        {
            int len = 3 + (int)(Hash(rx, 5, 912) * 5);
            for (int y = 0; y < len; y++) c.Set(rx + (y > 3 ? 1 : 0), 32 - y, y == len - 1 ? LfL : LfM, KUgWood);
        }
        Outline(c, k => k == KUgWood ? BbO : UcO);
        return USave(c, "Hideouts/TunnelEntrance", new Vector2(0.5f, 0f));
    }

    static Sprite Sandbags()
    {
        var c = new Cv(32, 16, 920);
        void Bag(int x0, int y0, int w, int h)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                {
                    float dx = (x + 0.5f - (x0 + w / 2f)) / (w / 2f), dy = (y + 0.5f - (y0 + h / 2f)) / (h / 2f);
                    if (dx * dx * dx * dx + dy * dy > 1f) continue;
                    Color32 col = dy > 0.5f ? SbH : dy > 0f ? SbL : dy > -0.6f ? SbM : SbD;
                    if (Mathf.Abs(dx) > 0.85f && dy > -0.3f) col = SbD;                       // coutures
                    c.Set(x, y, col, KUg);
                }
        }
        Bag(1, 0, 11, 6); Bag(11, 0, 11, 6); Bag(21, 0, 10, 6);
        Bag(5, 5, 11, 6); Bag(16, 5, 11, 6);
        Bag(10, 10, 12, 5);
        Outline(c, _ => SbO);
        return USave(c, "Decor/Sandbags", Stand(c.H));
    }

    static Sprite AmmoCrate()
    {
        var c = new Cv(20, 12, 930);
        for (int y = 0; y < 10; y++)
            for (int x = 1; x < 19; x++)
            {
                Color32 col = y == 9 ? AmL : y == 0 ? AmD : (x == 1 || x == 18 || x == 6 || x == 13) ? AmD : AmM;
                c.Set(x, y, col, KUgMetal);
            }
        for (int x = 2; x < 18; x++) c.Set(x, 10, AmD, KUgMetal);                              // couvercle
        foreach (int x in new[] { 8, 9, 10, 11 }) c.Set(x, 5, AmY, KUgMetal);                  // marquage
        c.Set(8, 6, AmY, KUgMetal); c.Set(11, 4, AmY, KUgMetal);
        foreach (int hx in new[] { 0, 19 }) { c.Set(hx, 5, MtD, KUgMetal); c.Set(hx, 6, MtD, KUgMetal); }   // poignées
        Outline(c, _ => AmO);
        return USave(c, "Decor/AmmoCrate", Stand(c.H));
    }

    static Sprite PunjiStakes()
    {
        var c = new Cv(16, 16, 940);
        for (int x = 0; x < 16; x++) for (int y = 0; y < 3; y++) c.Set(x, y, y == 2 ? DirtL : DirtM, KUg);   // terre
        foreach (var (sx, top, lean) in new[] { (1, 11, 1), (4, 13, 0), (7, 10, -1), (10, 13, 1), (13, 12, 0) })
        {
            for (int y = 3; y <= top; y++)
            {
                int x = sx + (lean * (y - 3)) / 6;
                bool tip = y >= top - 2;
                c.Set(x, y, tip ? (y == top ? C("6A2A1A") : BbH) : BbL, KUgWood);                 // pointe tachée
                if (!tip) c.Set(x + 1, y, y % 5 == 0 ? BbD : BbM, KUgWood);
            }
        }
        Outline(c, k => k == KUg ? UcO : BbO);
        return USave(c, "Tiles/Punji_Up", new Vector2(0.5f, 0.5f));
    }

    /// <summary>Sprites des cachettes et tuiles d'accessoires (appelé par GenerateUndergroundArt).</summary>
    static void HideoutArt()
    {
        SpiderHoleClosed(); SpiderHoleOpen(); TunnelEntrance();
        DecorTileU("Sandbags", Sandbags());
        DecorTileU("AmmoCrate", AmmoCrate());
        SimpleTile("Punji_Up", PunjiStakes(), Tile.ColliderType.None, UgTileDir);
    }
}

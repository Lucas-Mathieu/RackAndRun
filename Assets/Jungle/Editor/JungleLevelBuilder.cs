using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// <summary>
/// Construit le niveau "Jungle" en 6 salles (menu Tools > Jungle > Build Level).
/// Chaque salle introduit UNE idée, inspirée de l'esprit Celeste mais sans dash ni escalade :
///  1. Départ      : courir, sauter, planche traversable, premier cristal, petit trou d'épines
///  2. Épines      : piliers au-dessus d'un fossé d'épines, plafond épineux
///  3. Champignons : rebond pour franchir un grand mur, cristal en hauteur
///  4. Rondins     : traversée d'un lac sur des rondins qui s'effondrent, cascade
///  5. Montée      : puits vertical en zigzag sur des planches, cristal risqué près des épines
///  6. Descente    : îlots au-dessus des épines (dont un rondin), pont, sanctuaire de fin
/// Unités : 1 case = 1 unité. "Surface" = hauteur où se posent les pieds.
/// </summary>
public static class JungleLevelBuilder
{
    const string A = "Assets/Jungle/Art/";
    static readonly HashSet<Vector3Int> terrainCells = new HashSet<Vector3Int>();
    static readonly Dictionary<Vector3Int, TileBase> hazardCells = new Dictionary<Vector3Int, TileBase>();
    static readonly HashSet<Vector3Int> plankCells = new HashSet<Vector3Int>();
    static readonly Dictionary<Vector3Int, TileBase> waterCells = new Dictionary<Vector3Int, TileBase>();
    static TileBase tTerrain, tPlank, tThU, tThD, tThR, tThL, tWaterTop, tWaterDeep;
    static Transform props, gameplay;

    static Sprite Sp(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(A + n + ".png");
    static T Ta<T>(string n) where T : Object => AssetDatabase.LoadAssetAtPath<T>(A + "TileAssets/" + n + ".asset");

    // ------------------------------------------------------------------ primitives
    static void Solid(int x0, int y0, int x1, int y1)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector3Int(x, y, 0);
                terrainCells.Add(p); hazardCells.Remove(p); plankCells.Remove(p); waterCells.Remove(p);
            }
    }
    static void Thorns(int x0, int x1, int y, char dir) { for (int x = x0; x <= x1; x++) Hazard(new Vector3Int(x, y, 0), dir); }
    static void ThornsV(int x, int y0, int y1, char dir) { for (int y = y0; y <= y1; y++) Hazard(new Vector3Int(x, y, 0), dir); }
    static void Hazard(Vector3Int p, char dir)
    {
        if (terrainCells.Contains(p)) return;
        hazardCells[p] = dir == 'd' ? tThD : dir == 'r' ? tThR : dir == 'l' ? tThL : tThU;
    }
    static void Plank(int x0, int x1, int y) { for (int x = x0; x <= x1; x++) plankCells.Add(new Vector3Int(x, y, 0)); }
    static void Water(int x0, int x1, int top, int bottom)
    {
        for (int x = x0; x <= x1; x++)
            for (int y = bottom; y <= top; y++) waterCells[new Vector3Int(x, y, 0)] = y == top ? tWaterTop : tWaterDeep;
    }

    static GameObject SpriteGO(string name, string sprite, Vector3 pos, int order, Transform parent, bool flip = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sp(sprite); sr.sortingOrder = order; sr.flipX = flip;
        return go;
    }

    static void Mushroom(float x, float surface)
    {
        var go = SpriteGO("Mushroom", "Props/Mushroom", new Vector3(x, surface - 0.05f, 0), 7, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1.5f, 0.5f); bc.offset = new Vector2(0f, 1.05f);
        var b = go.AddComponent<Bouncer>(); b.bounceVelocity = 22f; b.idleSprite = Sp("Props/Mushroom"); b.squashedSprite = Sp("Props/Mushroom_Squash");
    }

    /// <summary>Rondin de 3 cases ; (x,y) = case en bas à gauche, surface ≈ y+1.</summary>
    static void Crumble(int x, int y)
    {
        var go = SpriteGO("CrumbleLog", "Props/Log", new Vector3(x + 1.5f, y + 0.5f, 0), 6, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(2.8f, 0.75f);
        var cp = go.AddComponent<CrumblePlatform>(); cp.normalSprite = Sp("Props/Log"); cp.crackedSprite = Sp("Props/Log_Cracked");
    }

    static void Gem(float x, float y)
    {
        var go = SpriteGO("Gem", "Props/Gem", new Vector3(x, y, 0), 9, gameplay);
        var cc = go.AddComponent<CircleCollider2D>(); cc.isTrigger = true; cc.radius = 0.4f;
        go.AddComponent<Collectible>();
    }

    static GameObject Totem(float x, float surface, bool start)
    {
        var go = SpriteGO(start ? "Checkpoint_Start" : "Checkpoint", "Props/Totem_Unlit", new Vector3(x, surface, 0), 3, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1f, 2f); bc.offset = new Vector2(0f, 1f);
        var cp = go.AddComponent<Checkpoint>();
        cp.unlitSprite = Sp("Props/Totem_Unlit"); cp.litFrames = new[] { Sp("Props/Totem_Lit_0"), Sp("Props/Totem_Lit_1") }; cp.startActive = start;
        return go;
    }

    static void Goal(float x, float surface)
    {
        var go = SpriteGO("Goal_Shrine", "Props/Shrine", new Vector3(x, surface - 0.1f, 0), 3, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(2f, 2.5f); bc.offset = new Vector2(0f, 1.3f);
        var cp = go.AddComponent<Checkpoint>(); cp.isGoal = true;
    }

    static void KillBox(float cx, float cy, float w, float h)
    {
        var go = new GameObject("Water_KillZone"); go.transform.SetParent(gameplay, false); go.transform.position = new Vector3(cx, cy, 0);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(w, h);
        go.AddComponent<KillZone>();
    }

    static void Tree(string s, float x, float surface, bool flip) => SpriteGO("Tree", "Props/" + s, new Vector3(x, surface - 0.45f, 0), -5, props, flip);
    static void Plant(string s, float x, float surface, bool front, bool flip) => SpriteGO("Plant", "Props/" + s, new Vector3(x, surface - 0.2f, 0), front ? 8 : 4, props, flip);

    static void Waterfall(float x, float bottom, float scaleY)
    {
        var wf = SpriteGO("Waterfall", "Props/Waterfall_0", new Vector3(x, bottom, 0), -12, props);
        wf.transform.localScale = new Vector3(1.25f, scaleY, 1f);
        var an = wf.AddComponent<SpriteFrameAnimator>(); an.fps = 10f;
        an.frames = new[] { Sp("Props/Waterfall_0"), Sp("Props/Waterfall_1"), Sp("Props/Waterfall_2"), Sp("Props/Waterfall_3") };
    }

    // ------------------------------------------------------------------ le niveau
    static Vector3 LayoutLevel()
    {
        // ===== Salle 1 : Départ (x -16..24) =====
        Solid(-16, -12, -11, 22);             // mur gauche
        Solid(-10, 7, 10, 22);                // plafond massif
        Solid(-10, -12, 8, -5);               // sol, surface -4
        Plank(-2, 0, -2);                     // planche, surface -1
        Solid(3, 0, 6, 1);                    // bloc, surface 2
        Gem(4.5f, 3.2f);
        Solid(9, -12, 13, -4);                // marche, surface -3
        Solid(14, -12, 16, -7); Thorns(14, 16, -6, 'u');   // petit trou d'épines
        Solid(17, -12, 24, -4);               // surface -3
        Totem(-7f, -4f, true);
        Tree("Tree_A", -5f, -4f, false); Tree("Tree_B", 21f, -3f, true);
        Plant("Fern_A", -9f, -4f, true, false); Plant("FlowerBush_Red", -3f, -4f, false, false); Plant("Fern_B", 1.5f, -4f, true, true);
        Plant("FlowerBush_Pink", 7f, -4f, true, false); Plant("Fern_A", 11.5f, -3f, false, true); Plant("Fern_B", 19f, -3f, true, false);

        // ===== Salle 2 : Épines (x 25..47) =====
        Solid(25, -12, 47, -7); Thorns(25, 47, -6, 'u');
        Solid(28, -6, 29, -5);                // pilier surface -4
        Solid(33, -6, 34, -3);                // pilier surface -2
        Solid(38, -6, 39, -4);                // pilier surface -3
        Plank(42, 45, -3);                    // planche surface -2
        Solid(30, 4, 46, 9); Thorns(31, 45, 3, 'd');       // plafond épineux
        Solid(25, 10, 60, 22);                // masse haute

        // ===== Salle 3 : Champignons (x 48..76) =====
        Solid(48, -12, 60, -3);               // rive, surface -2
        Totem(50f, -2f, false);
        Mushroom(57.5f, -2f);
        Gem(57.5f, 6.8f);
        Solid(61, -12, 66, 4);                // grand mur, surface 5
        Solid(67, -12, 76, -1);               // surface 0
        Mushroom(68.5f, 0f);
        Solid(70, 5, 74, 6);                  // corniche, surface 7
        Gem(72.5f, 8f);
        Totem(75.5f, 0f, false);
        Tree("Tree_C", 53f, -2f, false); Tree("Tree_A", 64f, 5f, true);
        Plant("Fern_A", 52.5f, -2f, true, false); Plant("FlowerBush_Red", 63f, 5f, true, false); Plant("Fern_B", 72.5f, 0f, true, true);

        // ===== Salle 4 : Rondins (x 77..94) =====
        Solid(77, -12, 94, -12); Water(77, 94, -3, -11);   // eau visible : le danger se lit
        Crumble(79, -1); Crumble(84, 0); Crumble(89, -1);
        Gem(85.5f, 3f);
        Solid(80, 9, 92, 14);                 // rocher d'où sort la cascade
        Waterfall(86.5f, -2.4f, 1.31f);
        KillBox(85.5f, -3.2f, 18f, 1.6f);

        // ===== Salle 5 : Montée (x 95..124) =====
        Solid(95, -12, 116, -1);              // sol, surface 0
        Totem(101f, 0f, false);
        Solid(103, 4, 105, 16);               // mur gauche du puits (on entre par dessous)
        Solid(117, -12, 124, 12);             // mur droit, surface 13
        Solid(103, 17, 142, 22);              // plafond
        Plank(106, 110, 2); Plank(112, 116, 5); Plank(106, 110, 8); Plank(112, 116, 11);
        ThornsV(106, 13, 15, 'r');            // épines sur la paroi
        Gem(108f, 13.2f);
        Tree("Tree_A", 98f, 0f, true);
        Plant("Fern_A", 96f, 0f, true, false); Plant("FlowerBush_Pink", 113.5f, 0f, true, false);
        Totem(121f, 13f, false);
        Plant("Fern_B", 119f, 13f, true, false); Plant("FlowerBush_Red", 123.5f, 13f, false, true);

        // ===== Salle 6 : Descente & fin (x 125..172) =====
        Solid(125, -12, 143, -7); Thorns(125, 143, -6, 'u');
        Solid(128, 9, 131, 10);               // îlot surface 11
        Crumble(134, 7);                      // rondin surface ~8
        Gem(135.5f, 10.5f);
        Solid(140, 3, 143, 4);                // îlot surface 5
        Solid(144, -12, 145, -1);             // sol, surface 0
        Solid(146, -12, 152, -6); Water(146, 152, -2, -5);
        var bridge = SpriteGO("StoneBridge", "Props/Bridge", new Vector3(149.5f, 0f, 0), 6, props);
        var bbc = bridge.AddComponent<BoxCollider2D>(); bbc.size = new Vector2(8f, 0.5f); bbc.offset = new Vector2(0f, -0.25f);
        Waterfall(149.5f, -1.4f, 1.3f);
        KillBox(149f, -2.8f, 7f, 1.6f);
        Solid(153, -12, 172, -1);             // sol, surface 0
        Solid(166, -12, 172, 22);             // mur de fin
        Goal(160f, 0f);
        Tree("Tree_B", 156f, 0f, false);
        Plant("Fern_A", 154.5f, 0f, true, false); Plant("FlowerBush_Pink", 163.5f, 0f, true, true);

        return new Vector3(-7f, -4f, 0f);     // point de départ
    }

    // ------------------------------------------------------------------ construction
    [MenuItem("Tools/Jungle/Build Level")]
    public static void Build()
    {
        tTerrain = Ta<TileBase>("JungleTerrain"); tPlank = Ta<TileBase>("Plank");
        tThU = Ta<TileBase>("Thorns_Up"); tThD = Ta<TileBase>("Thorns_Down"); tThR = Ta<TileBase>("Thorns_Right"); tThL = Ta<TileBase>("Thorns_Left");
        tWaterTop = Ta<TileBase>("Water_Top"); tWaterDeep = Ta<TileBase>("Water_Deep");
        terrainCells.Clear(); hazardCells.Clear(); plankCells.Clear(); waterCells.Clear();

        var root = GameObject.Find("Jungle");
        if (root == null) { root = new GameObject("Jungle"); Undo.RegisterCreatedObjectUndo(root, "Build Level"); }
        foreach (var n in new[] { "Grid", "Props", "Gameplay" })
        { var t = root.transform.Find(n); if (t != null) Undo.DestroyObjectImmediate(t.gameObject); }
        foreach (var n in new[] { "SpawnPoint", "KillZones" })
        { var g = GameObject.Find(n); if (g != null) Undo.DestroyObjectImmediate(g); }

        props = new GameObject("Props").transform; props.SetParent(root.transform, false);
        gameplay = new GameObject("Gameplay").transform; gameplay.SetParent(root.transform, false);

        // tilemaps
        var grid = new GameObject("Grid"); grid.transform.SetParent(root.transform, false); grid.AddComponent<Grid>();
        Tilemap MakeMap(string name, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(grid.transform, false);
            var tm = go.AddComponent<Tilemap>(); go.AddComponent<TilemapRenderer>().sortingOrder = order;
            return tm;
        }
        var water = MakeMap("Water", 4);
        var terrain = MakeMap("Terrain", 5);
        var planks = MakeMap("Planks", 6);
        var hazards = MakeMap("Hazards", 7);
        water.animationFrameRate = 1f;
        {
            var col = terrain.gameObject.AddComponent<TilemapCollider2D>();
            terrain.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var comp = terrain.gameObject.AddComponent<CompositeCollider2D>(); comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
            col.compositeOperation = Collider2D.CompositeOperation.Merge;
        }
        {
            var col = planks.gameObject.AddComponent<TilemapCollider2D>();
            planks.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var comp = planks.gameObject.AddComponent<CompositeCollider2D>(); comp.usedByEffector = true;
            col.compositeOperation = Collider2D.CompositeOperation.Merge;
            var eff = planks.gameObject.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
        }
        hazards.gameObject.AddComponent<HazardTilemap>();

        Vector3 spawn = LayoutLevel();

        void Apply(Tilemap tm, ICollection<Vector3Int> cells, System.Func<Vector3Int, TileBase> tileFor)
        {
            var pos = new Vector3Int[cells.Count]; var tiles = new TileBase[cells.Count]; int i = 0;
            foreach (var p in cells) { pos[i] = p; tiles[i] = tileFor(p); i++; }
            tm.SetTiles(pos, tiles);
        }
        Apply(terrain, terrainCells, _ => tTerrain);
        Apply(planks, plankCells, _ => tPlank);
        Apply(hazards, hazardCells.Keys, p => hazardCells[p]);
        Apply(water, waterCells.Keys, p => waterCells[p]);
        terrain.RefreshAllTiles(); planks.RefreshAllTiles();

        SetupBackground(root.transform);
        SetupPlayerAndCamera(spawn);

        var hud = GameObject.Find("HUD");
        if (hud == null) { hud = new GameObject("HUD"); hud.AddComponent<GameHUD>(); Undo.RegisterCreatedObjectUndo(hud, "HUD"); }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[Jungle] Niveau construit : {terrainCells.Count} cases de terrain, {plankCells.Count} planches, {hazardCells.Count} épines.");
    }

    static void SetupBackground(Transform root)
    {
        var bg = root.Find("Background"); if (bg == null) return;
        void L(string name, string sprite, float y, float h, float fx, float fy)
        {
            var t = bg.Find(name); if (t == null) return;
            var sr = t.GetComponent<SpriteRenderer>(); sr.sprite = Sp("Background/" + sprite); sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(224f, h); t.position = new Vector3(78f, y, 0f); t.localScale = Vector3.one;
            var p = t.GetComponent<ParallaxLayer>(); p.factorX = fx; p.factorY = fy; p.loopWidth = 16f;
        }
        L("0_Sky", "Sky", -8f, 15f, 1f, 1f);
        L("1_FarTrees", "Far_Trees", -5.8f, 15f, 0.85f, 0.9f);
        L("1b_LightRays", "LightRays", -5.5f, 15f, 0.8f, 0.85f);
        L("2_MidTrees", "Mid_Trees", -5.4f, 15f, 0.6f, 0.75f);
        L("3_NearBushes", "Near_Bushes", -6.3f, 5f, 0.3f, 0.5f);
        L("9_ForegroundCanopy", "Foreground_Canopy", 6.7f, 5f, -0.15f, 1f);

        var ff = root.Find("Fireflies");
        if (ff != null)
        {
            ff.position = new Vector3(78f, 4f, 0f);
            var ps = ff.GetComponent<ParticleSystem>();
            var sh = ps.shape; sh.scale = new Vector3(190f, 22f, 0.1f);
            var em = ps.emission; em.rateOverTime = 70f;
            var main = ps.main; main.maxParticles = 400;
        }
    }

    static void SetupPlayerAndCamera(Vector3 spawn)
    {
        var player = GameObject.Find("Player");
        var start = GameObject.Find("Checkpoint_Start");
        if (player != null)
        {
            player.transform.position = spawn + Vector3.up * 0.05f;
            var pc = player.GetComponent<PlayerController2D>();
            if (pc != null && start != null) pc.spawnPoint = start.transform;
            pc.killY = -20f; pc.jumpVelocity = 15f; // apex ≈ 3.8 cases : marge confortable sur les écarts de 3
        }
        var cam = Camera.main;
        cam.orthographicSize = 6.75f;
        var ppc = cam.GetComponent<PixelPerfectCamera>();
        if (ppc == null) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = 16; ppc.refResolutionX = 384; ppc.refResolutionY = 216;
        var cf = cam.GetComponent<CameraFollow2D>();
        if (cf == null) cf = cam.gameObject.AddComponent<CameraFollow2D>();
        if (player != null) cf.target = player.transform;
        cf.offset = new Vector2(0f, 2f);
        cf.minX = -4f; cf.maxX = 160f; cf.minY = -0.5f; cf.maxY = 11.25f;
        cam.transform.position = new Vector3(Mathf.Clamp(spawn.x + 1.5f, cf.minX, cf.maxX), Mathf.Clamp(spawn.y + 2f, cf.minY, cf.maxY), -10f);
    }
}

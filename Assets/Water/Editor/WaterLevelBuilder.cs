using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using RackAndRun.Level;

/// <summary>
/// Construit le niveau « Remontée du puits » (thème eau) : menu Tools > Water > Build Level.
/// Contrairement à la jungle (course de gauche à droite), c'est une ASCENSION VERTICALE : on part du fond
/// d'un puits inondé, sombre, et on remonte jusqu'à la lumière de la surface. 6 étages, une idée par étage :
///  1. Fond du puits    : sauts, planches de bois flotté, bassin
///  2. Geysers          : se laisser porter par un jet, puis un jet qui crache par intermittence sous des oursins
///  3. Plateformes à bulles : dalles qui montent et descendent, sauter au bon moment
///  4. Méduses          : rebondir de méduse en méduse au-dessus d'oursins
///  5. Dalles de corail : dalles qui s'effondrent, puis un grand geyser intermittent
///  6. Surface          : sortie du puits à l'air libre, temple de fin au soleil
/// Règles de taille (joueur : saut de 3,2 cases, ~5 cases en longueur) : marche de 3 → trou de 2 cases max,
/// marche de 2 → trou de 3, même hauteur → trou de 4.
/// Les comportements nouveaux sont déjà branchés ici (Assets/Scripts/Level) : Geyser, FloatingPlatform, Bouncer (méduses).
/// Les autres objets gardent les noms de la jungle, pour le code qui les branche :
///  - CrumbleLog (ici une dalle de corail) : plateforme qui s'effondre (sprite fissuré : Props/CoralSlab_Cracked)
///  - Checkpoint(_Start) (ici un coquillage) : sprites ouverts Props/Clam_Open_0/1
///  - Goal_Shrine (ici le temple) : fin du niveau
///  - Water_KillZone : mort dans l'eau ; tilemap Hazards = oursins (sans collider)
/// </summary>
public static class WaterLevelBuilder
{
    const string A = "Assets/Water/Art/";
    const string ScenePath = "Assets/Scenes/WaterMap.unity";
    const string SourceScenePath = "Assets/Scenes/JungleMap.unity";
    const string RootName = "WaterLevel";   // pas "Water" : c'est déjà le nom de la tilemap d'eau

    static readonly HashSet<Vector3Int> terrainCells = new HashSet<Vector3Int>();
    static readonly Dictionary<Vector3Int, TileBase> hazardCells = new Dictionary<Vector3Int, TileBase>();
    static readonly HashSet<Vector3Int> plankCells = new HashSet<Vector3Int>();
    static readonly Dictionary<Vector3Int, TileBase> waterCells = new Dictionary<Vector3Int, TileBase>();
    static TileBase tTerrain, tPlank, tUrU, tUrD, tUrR, tUrL, tWaterTop, tWaterDeep;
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
    static void Urchins(int x0, int x1, int y, char dir) { for (int x = x0; x <= x1; x++) Hazard(new Vector3Int(x, y, 0), dir); }
    static void UrchinsV(int x, int y0, int y1, char dir) { for (int y = y0; y <= y1; y++) Hazard(new Vector3Int(x, y, 0), dir); }
    static void Hazard(Vector3Int p, char dir)
    {
        if (terrainCells.Contains(p)) return;
        hazardCells[p] = dir == 'd' ? tUrD : dir == 'r' ? tUrR : dir == 'l' ? tUrL : tUrU;
    }
    static void Plank(int x0, int x1, int y) { for (int x = x0; x <= x1; x++) plankCells.Add(new Vector3Int(x, y, 0)); }
    /// <summary>Bassin d'eau mortelle : eau de top à bottom, fond en roche, trigger de mort sur la surface.</summary>
    static void Pool(int x0, int x1, int top, int bottom)
    {
        for (int x = x0; x <= x1; x++)
            for (int y = bottom; y <= top; y++) waterCells[new Vector3Int(x, y, 0)] = y == top ? tWaterTop : tWaterDeep;
        KillBox((x0 + x1 + 1) * 0.5f, top - 0.2f, x1 - x0 + 1, 1.6f);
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

    /// <summary>Méduse de rebond (Bouncer déjà branché). Nommée « Mushroom » comme le champignon de la jungle.</summary>
    static void Jelly(float x, float surface)
    {
        var go = SpriteGO("Mushroom_Jellyfish", "Props/Jellyfish", new Vector3(x, surface, 0), 7, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1.4f, 0.5f); bc.offset = new Vector2(0f, 1.25f);
        var so = new SerializedObject(go.AddComponent<Bouncer>());
        so.FindProperty("_renderer").objectReferenceValue = go.GetComponent<SpriteRenderer>();
        so.FindProperty("_idleSprite").objectReferenceValue = Sp("Props/Jellyfish");
        so.FindProperty("_squashedSprite").objectReferenceValue = Sp("Props/Jellyfish_Squash");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Geyser posé sur une surface : bouche, colonne d'eau animée et zone de poussée de la hauteur donnée.
    /// offTime = 0 : jet continu.</summary>
    static void GeyserAt(float x, float surface, float height, float onTime, float offTime, float phase = 0f)
    {
        var go = new GameObject("Geyser"); go.transform.SetParent(gameplay, false); go.transform.position = new Vector3(x, surface, 0);
        SpriteGO("Geyser_Vent", "Props/Geyser_Vent", new Vector3(x, surface - 0.1f, 0), 6, go.transform);
        var jet = SpriteGO("Geyser_Jet", "Props/Geyser_Jet_0", new Vector3(x, surface + 0.3f, 0), 3, go.transform);
        var sr = jet.GetComponent<SpriteRenderer>(); sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(1.5f, height - 0.3f);
        var an = jet.AddComponent<SpriteFrameAnimator>(); an.fps = 12f;
        an.frames = new[] { Sp("Props/Geyser_Jet_0"), Sp("Props/Geyser_Jet_1"), Sp("Props/Geyser_Jet_2"), Sp("Props/Geyser_Jet_3") };
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1.2f, height); bc.offset = new Vector2(0f, height * 0.5f);
        var so = new SerializedObject(go.AddComponent<Geyser>());
        so.FindProperty("_onDuration").floatValue = Mathf.Max(0.1f, onTime);
        so.FindProperty("_offDuration").floatValue = offTime;
        so.FindProperty("_phase").floatValue = phase;
        so.FindProperty("_jet").objectReferenceValue = sr;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Plateforme à bulles de 3 cases ; surface = hauteur des pieds au milieu de son mouvement.</summary>
    static void Floater(float x, float surface, float phase)
    {
        var go = SpriteGO("FloatingPlatform", "Props/FloatSlab", new Vector3(x, surface - 0.375f, 0), 6, gameplay);
        go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(2.8f, 0.75f);
        var so = new SerializedObject(go.AddComponent<FloatingPlatform>());
        so.FindProperty("_amplitude").floatValue = 1.2f;
        so.FindProperty("_period").floatValue = 3.5f;
        so.FindProperty("_phase").floatValue = phase;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Dalle de corail de 3 cases ; (x,y) = case en bas à gauche, surface ≈ y+1.</summary>
    static void Crumble(int x, int y)
    {
        var go = SpriteGO("CrumbleLog", "Props/CoralSlab", new Vector3(x + 1.5f, y + 0.5f, 0), 6, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(2.8f, 0.75f);
    }

    static void Clam(float x, float surface, bool start)
    {
        var go = SpriteGO(start ? "Checkpoint_Start" : "Checkpoint", "Props/Clam_Closed", new Vector3(x, surface, 0), 3, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1f, 2f); bc.offset = new Vector2(0f, 1f);
    }

    static void Goal(float x, float surface)
    {
        var go = SpriteGO("Goal_Shrine", "Props/Temple", new Vector3(x, surface - 0.1f, 0), 3, gameplay);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(2f, 2.5f); bc.offset = new Vector2(0f, 1.3f);
    }

    static void KillBox(float cx, float cy, float w, float h)
    {
        var go = new GameObject("Water_KillZone"); go.transform.SetParent(gameplay, false); go.transform.position = new Vector3(cx, cy, 0);
        var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(w, h);
    }

    // grand décor en arrière (rôle des arbres de la jungle) ; sink l'enfonce dans le sol si la salle est basse
    static void Big(string s, float x, float surface, bool flip, float sink = 0f) => SpriteGO("BigDecor", "Props/" + s, new Vector3(x, surface - 0.3f - sink, 0), -5, props, flip);
    static void Deco(string s, float x, float surface, bool front, bool flip) => SpriteGO("Deco", "Props/" + s, new Vector3(x, surface - 0.15f, 0), front ? 8 : 4, props, flip);
    /// <summary>Varech qui ondule (4 images). v = "A" ou "B".</summary>
    static void Kelp(string v, float x, float surface, bool front, bool flip)
    {
        var go = SpriteGO("Kelp", "Props/Kelp_" + v + "_0", new Vector3(x, surface - 0.15f, 0), front ? 8 : 4, props, flip);
        var an = go.AddComponent<SpriteFrameAnimator>(); an.fps = 4f + (Mathf.Abs(x * 7.3f) % 2f);
        an.frames = new[] { Sp("Props/Kelp_" + v + "_0"), Sp("Props/Kelp_" + v + "_1"), Sp("Props/Kelp_" + v + "_2"), Sp("Props/Kelp_" + v + "_3") };
    }

    static void Waterfall(float x, float bottom, float scaleY)
    {
        const string J = "Assets/Jungle/Art/Props/Waterfall_";   // la cascade de la jungle sert telle quelle
        var wf = new GameObject("Waterfall"); wf.transform.SetParent(props, false); wf.transform.position = new Vector3(x, bottom, 0);
        var sr = wf.AddComponent<SpriteRenderer>(); sr.sortingOrder = -12;
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(J + "0.png");
        wf.transform.localScale = new Vector3(1.25f, scaleY, 1f);
        var an = wf.AddComponent<SpriteFrameAnimator>(); an.fps = 10f;
        an.frames = new Sprite[4];
        for (int i = 0; i < 4; i++) an.frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(J + i + ".png");
    }

    // ------------------------------------------------------------------ le niveau
    const int Top = 107;          // hauteur de la surface (sortie du puits)
    const float CenterX = 14f;    // milieu du puits (intérieur x 0..27)

    static Vector3 LayoutLevel()
    {
        Solid(-10, -10, -1, Top - 1);         // paroi gauche
        Solid(28, -10, 37, Top - 1);          // paroi droite

        // ===== 1. Fond du puits (y 1..12) =====
        Solid(0, -10, 9, 0);                  // sol, surface 1
        Solid(10, -10, 13, -5); Pool(10, 13, 0, -4);       // bassin
        Solid(14, -10, 27, 0);
        Solid(17, 1, 20, 2);                  // surface 3
        Solid(23, 1, 27, 4);                  // surface 5
        Plank(17, 21, 7);                     // surface 8
        Plank(9, 13, 9);                      // surface 10
        Solid(0, 9, 8, 11);                   // corniche gauche, surface 12
        Clam(4f, 1f, true);
        Big("BigKelp_A", 1.5f, 1f, false); Big("CoralRock_A", 22.5f, 5f, true);
        Kelp("A", 7.5f, 1f, true, false); Deco("Shells", 15.5f, 1f, true, false); Deco("Coral_Pink", 18.5f, 3f, true, false); Kelp("B", 26f, 5f, false, true);

        // ===== 2. Geysers (y 12..40) =====
        Clam(2f, 12f, false);
        GeyserAt(7.5f, 12f, 13f, 1f, 0f);     // jet continu : on se laisse porter jusqu'à 25
        UrchinsV(0, 16, 21, 'r');             // oursins sur la paroi : ne pas dériver à gauche
        Solid(10, 22, 14, 23);                // surface 24
        Plank(18, 22, 25);                    // surface 26
        Solid(24, 24, 27, 26);                // surface 27
        GeyserAt(25.5f, 27f, 13f, 1.6f, 1.4f);   // jet intermittent jusqu'à 40
        Solid(22, 45, 27, 49); Urchins(23, 27, 44, 'd');   // plafond d'oursins au-dessus du jet
        Solid(17, 38, 21, 39);                // surface 40
        Clam(19f, 40f, false);
        Deco("Anemone", 12f, 24f, true, false); Kelp("A", 20.5f, 26f, false, true);
        Waterfall(3.5f, 12f, 4.9f);           // grande chute d'eau derrière les étages 2 à 4

        // ===== 3. Plateformes à bulles (y 40..53) : la 2e est en opposition de phase =====
        Floater(13.5f, 42f, 0f);
        Floater(7.5f, 45.5f, 0.5f);
        Floater(13.5f, 49f, 0f);
        Solid(18, 50, 27, 52);                // surface 53 : il faut sauter quand la dalle est en haut
        Clam(24f, 53f, false);
        Kelp("B", 26.5f, 53f, true, true);

        // ===== 4. Méduses (y 53..71) =====
        Solid(0, 56, 10, 57); Urchins(0, 10, 58, 'u');     // corniche couverte d'oursins
        Jelly(19.5f, 53f);                    // rebond jusqu'à ~63
        Plank(4, 15, 61);                     // surface 62, au-dessus des oursins
        Jelly(5.5f, 62f);                     // rebond jusqu'à ~72
        UrchinsV(0, 60, 68, 'r'); UrchinsV(27, 57, 65, 'l');
        Solid(8, 68, 13, 70);                 // surface 71
        Clam(11f, 71f, false);

        // ===== 5. Dalles de corail et grand geyser (y 71..101) =====
        Crumble(16, 72);                      // surface ~73
        Crumble(21, 74);                      // surface ~75
        Plank(23, 27, 77);                    // surface 78
        Solid(17, 78, 20, 80);                // surface 81
        GeyserAt(18.5f, 81f, 19f, 2.2f, 1.6f, 0.8f);   // grand jet intermittent jusqu'à 100
        UrchinsV(0, 74, 94, 'r'); UrchinsV(27, 80, 95, 'l');
        Solid(8, 98, 16, 100);                // surface 101
        Clam(10f, 101f, false);
        Waterfall(25f, 78f, 2.2f);
        Deco("Coral_Purple", 12f, 101f, false, false);

        // ===== 6. Surface (y 101..) : on sort du puits à l'air libre =====
        Plank(17, 21, 103);                   // surface 104
        Solid(0, 105, 15, 106);               // surface 107 = haut des parois
        Goal(6f, Top);
        Big("BigKelp_B", 1.5f, Top, false); Deco("Shells", 10f, Top, true, false); Kelp("A", 13.5f, Top, true, true);

        return new Vector3(4f, 1f, 0f);       // point de départ, au fond du puits
    }

    // ------------------------------------------------------------------ scène
    /// <summary>Crée Assets/Scenes/WaterMap.unity à partir de la scène jungle (caméra, fonds, particules) si elle n'existe pas.</summary>
    static bool OpenOrCreateScene()
    {
        if (!File.Exists(ScenePath))
        {
            if (!AssetDatabase.CopyAsset(SourceScenePath, ScenePath)) { Debug.LogError("[Water] Copie de " + SourceScenePath + " impossible"); return false; }
            var s = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in s.GetRootGameObjects())
                if (go.name != "Main Camera" && go.name != "Jungle") Object.DestroyImmediate(go);   // ne garder que caméra + carte
            var root = s.GetRootGameObjects().First(g => g.name == "Jungle"); root.name = RootName;
            var bg = root.transform.Find("Background");
            void Rename(string from, string to) { var t = bg.Find(from); if (t != null) t.name = to; }
            Rename("1_FarTrees", "1_FarRuins"); Rename("2_MidTrees", "2_MidRocks"); Rename("3_NearBushes", "3_NearReef"); Rename("9_ForegroundCanopy", "9_ForegroundStalactites");
            var ff = root.transform.Find("Fireflies"); if (ff != null) ff.name = "Bubbles";
            EditorSceneManager.SaveScene(s);
            return true;
        }
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        return true;
    }

    [MenuItem("Tools/Water/Build Level")]
    public static void Build()
    {
        if (Ta<TileBase>("WaterTerrain") == null) JungleArtGenerator.GenerateWaterArt();
        if (!OpenOrCreateScene()) return;

        tTerrain = Ta<TileBase>("WaterTerrain"); tPlank = Ta<TileBase>("Driftwood");
        tUrU = Ta<TileBase>("Urchins_Up"); tUrD = Ta<TileBase>("Urchins_Down"); tUrR = Ta<TileBase>("Urchins_Right"); tUrL = Ta<TileBase>("Urchins_Left");
        tWaterTop = Ta<TileBase>("Water_Top"); tWaterDeep = Ta<TileBase>("Water_Deep");
        terrainCells.Clear(); hazardCells.Clear(); plankCells.Clear(); waterCells.Clear();

        var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (root == null) { Debug.LogError("[Water] Racine " + RootName + " absente de " + ScenePath); return; }
        foreach (var n in new[] { "Grid", "Props", "Gameplay" })
        { var t = root.transform.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }

        props = new GameObject("Props").transform; props.SetParent(root.transform, false);
        gameplay = new GameObject("Gameplay").transform; gameplay.SetParent(root.transform, false);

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

        SetupCamera(spawn);
        SetupBackground(root.transform);

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log($"[Water] Niveau construit : {terrainCells.Count} cases de terrain, {plankCells.Count} planches, {hazardCells.Count} oursins.");
    }

    static void SetupBackground(Transform root)
    {
        var bg = root.Find("Background"); if (bg == null) return;
        Vector2 camRef = Camera.main.transform.position;
        void L(string name, string sprite, float y, float h, float fx, float fy, float loopH = 0f)
        {
            var t = bg.Find(name); if (t == null) { Debug.LogWarning("[Water] Couche de fond absente : " + name); return; }
            t.gameObject.SetActive(true);
            var sr = t.GetComponent<SpriteRenderer>(); sr.sprite = Sp("Background/" + sprite); sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(96f, h); t.position = new Vector3(CenterX, y, 0f); t.localScale = Vector3.one;
            var p = t.GetComponent<ParallaxLayer>(); p.factorX = fx; p.factorY = fy; p.loopWidth = 16f; p.loopHeight = loopH;
            p.useReferenceCamera = true; p.referenceCameraPosition = camRef;
            p.anchorToViewTop = false; p.topOverlap = 0.45f;
        }
        // fond fixé au monde en Y : sa couleur dit la profondeur (presque noir au fond, clair vers la surface)
        L("0_Sky", "Depth", -12f, 140f, 1f, 0f);
        L("1b_LightRays", "LightRays", -5.5f, 15f, 0.8f, 1f);
        // ruines et piliers : bouclent en Y, donc continus sur toute la hauteur du puits
        L("1_FarRuins", "Far_Ruins", -5.8f, 45f, 0.85f, 0.9f, 15f);
        L("2_MidRocks", "Mid_Rocks", -5.4f, 45f, 0.6f, 0.78f, 15f);
        // récif : seulement au fond du puits
        L("3_NearReef", "Near_Reef", -1.5f, 5f, 0.3f, 0f);
        // pas de stalactites collées en haut de l'écran : on doit voir où l'on monte
        var fg = bg.Find("9_ForegroundStalactites"); if (fg != null) fg.gameObject.SetActive(false);

        // ciel de la surface, devant les piliers : au sommet, le puits s'ouvre sur l'extérieur
        var sky = bg.Find("4_SurfaceSky");
        if (sky == null) { sky = new GameObject("4_SurfaceSky").transform; sky.SetParent(bg, false); sky.gameObject.AddComponent<SpriteRenderer>(); }
        var ssr = sky.GetComponent<SpriteRenderer>(); ssr.sprite = Sp("Background/Surface_Sky"); ssr.drawMode = SpriteDrawMode.Tiled;
        ssr.size = new Vector2(32f, 16f);   // une seule fois la texture : un seul soleil ssr.sortingOrder = -25; sky.position = new Vector3(CenterX, Top - 0.5f, 0f);

        // bulles qui montent dans tout le puits (à la place des lucioles)
        var bub = root.Find("Bubbles");
        if (bub != null)
        {
            bub.position = new Vector3(CenterX, Top * 0.5f, 0f);
            var ps = bub.GetComponent<ParticleSystem>();
            var sh = ps.shape; sh.scale = new Vector3(30f, Top + 6f, 0.1f);
            var em = ps.emission; em.rateOverTime = 60f;
            var main = ps.main; main.maxParticles = 400; main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startColor = new Color(0.85f, 0.97f, 1f, 0.75f); main.startSpeed = 0.05f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.8f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            var noise = ps.noise; noise.strength = 0.25f; noise.frequency = 0.6f;
            var r = bub.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = BubbleMaterial(r.sharedMaterial);
        }
    }

    /// <summary>Copie du matériau des lucioles avec la texture de bulle (Assets/Water/Art/Bubble.mat).</summary>
    static Material BubbleMaterial(Material source)
    {
        const string path = A + "Bubble.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            AssetDatabase.CreateAsset(mat, path);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(A + "Background/Bubble.png");
        mat.mainTexture = tex;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Caméra pixel-perfect + CameraController2D borné au puits : elle suit surtout la montée.</summary>
    static void SetupCamera(Vector3 spawn)
    {
        var cam = Camera.main;
        cam.orthographicSize = 6.75f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0x04, 0x0C, 0x1C, 0xFF);
        var ppc = cam.GetComponent<PixelPerfectCamera>();
        if (ppc == null) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = 16; ppc.refResolutionX = 384; ppc.refResolutionY = 216;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
        var cc = cam.GetComponent<CameraController2D>();
        if (cc == null) cc = cam.gameObject.AddComponent<CameraController2D>();
        cc.offset = new Vector2(0f, 2f);
        cc.minX = CenterX - 2f; cc.maxX = CenterX + 2f; cc.minY = 4f; cc.maxY = Top + 6f;
        cam.transform.position = new Vector3(Mathf.Clamp(spawn.x + 1.5f, cc.minX, cc.maxX), Mathf.Clamp(spawn.y + 2f, cc.minY, cc.maxY), -10f);
    }
}

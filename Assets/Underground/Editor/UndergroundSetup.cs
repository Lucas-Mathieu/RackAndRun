using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// <summary>
/// Niveau souterrain à construire à la main (voir Assets/Underground/LISEZMOI.md).
///  - Tools > Underground > Create Palette : palette « Underground Palette »
///  - Tools > Underground > Create Empty Scene : Assets/Scenes/UndergroundMap.unity, vide mais prête à peindre
///    (calques, collisions, caméra, fonds). Ne remplace jamais une scène existante.
/// </summary>
public static class UndergroundSetup
{
    public const string ScenePath = "Assets/Scenes/UndergroundMap.unity";
    const string SourceScenePath = "Assets/Scenes/JungleMap.unity";
    const string RootName = "UndergroundLevel";
    const string ArtDir = JungleArtGenerator.UgArtDir + "/";
    const string PaletteDir = "Assets/Underground/Palette";
    const string PrefabDir = "Assets/Underground/Prefabs";

    static TileBase T(string n) => AssetDatabase.LoadAssetAtPath<TileBase>(JungleArtGenerator.UgTileDir + "/" + n + ".asset");
    static TileBase D(string n) => AssetDatabase.LoadAssetAtPath<TileBase>(JungleArtGenerator.UgDecorTileDir + "/" + n + ".asset");
    static Sprite Sp(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + n + ".png");

    [MenuItem("Tools/Underground/Setup All (art + palette + scène vide)")]
    public static void SetupAll()
    {
        JungleArtGenerator.GenerateUndergroundArt();
        CreateKillZonePrefab();
        CreateHideoutPrefabs();
        CreatePalette();
        CreateEmptyScene();
    }

    // ------------------------------------------------------------------ palette
    [MenuItem("Tools/Underground/Create Palette")]
    public static void CreatePalette()
    {
        if (T("CaveRock") == null) JungleArtGenerator.GenerateUndergroundArt();
        Directory.CreateDirectory(PaletteDir);
        string path = PaletteDir + "/Underground Palette.prefab";
        AssetDatabase.DeleteAsset(path);
        GridPaletteUtility.CreateNewPalette(PaletteDir, "Underground Palette", GridLayout.CellLayout.Rectangle,
            GridPalette.CellSizing.Manual, Vector3.one, GridLayout.CellSwizzle.XYZ);
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is GridPalette gp) { gp.cellSizing = GridPalette.CellSizing.Manual; EditorUtility.SetDirty(gp); }

        // une ligne par famille, du bas vers le haut (voir le tableau du LISEZMOI)
        var rows = new List<TileBase[]>
        {
            new[] { T("Spikes_Up"), T("Spikes_Down"), T("Spikes_Left"), T("Spikes_Right"), T("Punji_Up"), T("Lava_Top"), T("Lava_Deep") },
            new[] { T("CaveRock"), T("DungeonBrick"), T("CrystalRock"), T("MagmaRock"), T("MinePlank"), T("Rail"), T("StoneSlab") },
            new[] { T("CaveWall"), T("BrickWall"), D("Beam_V"), D("Beam_H"), D("Beam_Joint"), D("Torch") },
            new[] { D("Crystal_Pink"), D("Crystal_Blue"), D("Stalagmite"), D("Barrel"), D("Crate"), D("Minecart"), D("PickaxeRocks"), D("Mushrooms"), D("Bones"), D("Sandbags"), D("AmmoCrate") },
            new[] { D("Lantern"), D("Stalactite"), D("Chain") },
        };

        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var tm = root.GetComponentInChildren<Tilemap>();
            tm.ClearAllTiles();
            float prevTop = 0f; int y = 0; bool first = true;
            foreach (var row in rows)
            {
                // place de chaque tuile autour du centre de sa case : gauche, droite, haut, bas (en unités)
                var ext = row.Select(Extent).ToArray();
                float down = ext.Max(e => e.w);
                y = first ? 0 : Mathf.Max(y + 1, Mathf.CeilToInt(prevTop - 0.5f + down - 0.2f));
                first = false;
                float right = float.NegativeInfinity; int x = 0; float top = 0f;
                for (int i = 0; i < row.Length; i++)
                {
                    var e = ext[i];
                    x = i == 0 ? 0 : Mathf.Max(x + 1, Mathf.CeilToInt(right - 0.5f + e.x - 0.2f));
                    tm.SetTile(new Vector3Int(x, y, 0), row[i]);
                    right = x + 0.5f + e.y;
                    top = Mathf.Max(top, y + 0.5f + e.z);
                }
                prevTop = top;
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log("[Underground] Palette : " + path);
    }

    /// <summary>(gauche, droite, haut, bas) du dessin autour du centre de la case, en unités.</summary>
    static Vector4 Extent(TileBase t)
    {
        Sprite s = t is Tile tile ? tile.sprite : t is AnimatedTile at && at.m_AnimatedSprites.Length > 0 ? at.m_AnimatedSprites[0] : null;
        if (s == null) return new Vector4(0.5f, 0.5f, 0.5f, 0.5f);
        float ppu = s.pixelsPerUnit;
        return new Vector4(s.pivot.x / ppu, (s.rect.width - s.pivot.x) / ppu, (s.rect.height - s.pivot.y) / ppu, s.pivot.y / ppu);
    }

    // ------------------------------------------------------------------ zone de mort pour la lave
    [MenuItem("Tools/Underground/Create Lava KillZone Prefab")]
    public static void CreateKillZonePrefab()
    {
        Directory.CreateDirectory(PrefabDir);
        var go = new GameObject("Lava_KillZone");   // le code du jeu reconnaît les objets dont le nom finit par « KillZone »
        try
        {
            var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(4f, 1.6f);
            PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Lava_KillZone.prefab");
        }
        finally { Object.DestroyImmediate(go); }
    }

    // ------------------------------------------------------------------ arche de fin
    public const string GoalPrefab = PrefabDir + "/Goal_Shrine.prefab";

    /// <summary>
    /// Fin du niveau : une arche de pierre, comme le portique de la jungle et le temple de l'eau. Même nom
    /// (« Goal_Shrine ») et même zone de déclenchement qu'eux, pour que le code de fin de niveau la reconnaisse.
    /// </summary>
    [MenuItem("Tools/Underground/Create Goal Arch Prefab")]
    public static void CreateGoalPrefab()
    {
        if (Sp("Props/Exit_Arch") == null) JungleArtGenerator.GenerateUndergroundArt();
        Directory.CreateDirectory(PrefabDir);
        var go = new GameObject("Goal_Shrine");
        try
        {
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Sp("Props/Exit_Arch"); sr.sortingOrder = 3;
            var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(2f, 2.5f); bc.offset = new Vector2(0f, 1.3f);
            PrefabUtility.SaveAsPrefabAsset(go, GoalPrefab);
        }
        finally { Object.DestroyImmediate(go); }
    }

    // ------------------------------------------------------------------ cachettes
    public const string SpiderHolePrefab = PrefabDir + "/SpiderHole.prefab";
    public const string TunnelPrefab = PrefabDir + "/TunnelEntrance.prefab";

    /// <summary>
    /// Trou camouflé (la trappe tremble, s'ouvre et se referme à l'approche du joueur) et entrée de tunnel, avec le
    /// script EnemyHideout mais <b>sans ennemi</b> : sa liste Enemies est à remplir par l'équipe. Le point vide
    /// « SortieEnnemi », posé sur le sol, est l'endroit d'où les ennemis sortent.
    /// Pose-les avec leur point d'origine sur le sol, là où marchent les personnages.
    /// </summary>
    [MenuItem("Tools/Underground/Create Hideout Prefabs")]
    public static void CreateHideoutPrefabs()
    {
        if (Sp("Hideouts/SpiderHole_Closed") == null) JungleArtGenerator.GenerateUndergroundArt();
        Directory.CreateDirectory(PrefabDir);

        void Make(string path, string name, string child, string sprite, int order, EnemyHideout.HideMode mode, bool withLid)
        {
            var root = new GameObject(name);
            try
            {
                var art = new GameObject(child); art.transform.SetParent(root.transform, false);
                var sr = art.AddComponent<SpriteRenderer>(); sr.sprite = Sp(sprite); sr.sortingOrder = order;
                var exit = new GameObject("SortieEnnemi"); exit.transform.SetParent(root.transform, false);
                var h = root.AddComponent<EnemyHideout>();
                h.mode = mode; h.enemies = new GameObject[0]; h.spawnPoint = exit.transform;
                if (withLid) { h.lid = sr; h.closedSprite = Sp("Hideouts/SpiderHole_Closed"); h.openSprite = Sp("Hideouts/SpiderHole_Open"); }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        // la trappe passe devant le terrain (6) ; l'ouverture du tunnel est contre la paroi, derrière le jeu (-5)
        Make(SpiderHolePrefab, "SpiderHole", "Trappe", "Hideouts/SpiderHole_Closed", 6, EnemyHideout.HideMode.PopAndDuck, true);
        Make(TunnelPrefab, "TunnelEntrance", "Ouverture", "Hideouts/TunnelEntrance", -5, EnemyHideout.HideMode.Ambush, false);
        Debug.Log("[Underground] Cachettes (sans ennemi) : " + SpiderHolePrefab + ", " + TunnelPrefab);
    }

    // ------------------------------------------------------------------ scène vide
    [MenuItem("Tools/Underground/Create Empty Scene")]
    public static void CreateEmptyScene()
    {
        if (File.Exists(ScenePath))
        {
            Debug.Log("[Underground] " + ScenePath + " existe déjà : rien n'est remplacé.");
            if (EditorSceneManager.GetActiveScene().path != ScenePath && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return;
        }
        if (T("CaveRock") == null) JungleArtGenerator.GenerateUndergroundArt();
        if (!AssetDatabase.CopyAsset(SourceScenePath, ScenePath)) { Debug.LogError("[Underground] Copie de " + SourceScenePath + " impossible"); return; }

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects())
            if (go.name != "Main Camera" && go.name != "Jungle") Object.DestroyImmediate(go);
        var root = scene.GetRootGameObjects().First(g => g.name == "Jungle"); root.name = RootName;
        foreach (Transform child in root.transform.Cast<Transform>().ToArray())
            if (child.name != "Background" && child.name != "Fireflies") Object.DestroyImmediate(child.gameObject);

        new GameObject("Props").transform.SetParent(root.transform, false);
        new GameObject("Gameplay").transform.SetParent(root.transform, false);
        var grid = new GameObject("Grid"); grid.transform.SetParent(root.transform, false); grid.AddComponent<Grid>();
        Tilemap Map(string name, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(grid.transform, false);
            var tm = go.AddComponent<Tilemap>(); go.AddComponent<TilemapRenderer>().sortingOrder = order;
            return tm;
        }
        Map("Fond", -10);           // murs du fond : derrière tout le jeu, sans collision
        Map("Decor", 4);            // poutres, cristaux, lanternes… : derrière la roche et le joueur
        Map("Lava", 4).animationFrameRate = 1f;
        var terrain = Map("Terrain", 5);
        var planks = Map("Planks", 6);
        Map("Hazards", 7);
        {
            var col = terrain.gameObject.AddComponent<TilemapCollider2D>();
            terrain.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            terrain.gameObject.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Polygons;
            col.compositeOperation = Collider2D.CompositeOperation.Merge;
        }
        {
            var col = planks.gameObject.AddComponent<TilemapCollider2D>();
            planks.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            planks.gameObject.AddComponent<CompositeCollider2D>().usedByEffector = true;
            col.compositeOperation = Collider2D.CompositeOperation.Merge;
            var eff = planks.gameObject.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
        }

        SetupCamera();
        SetupBackground(root.transform);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Underground] Scène vide prête : " + ScenePath);
    }

    static void SetupCamera()
    {
        var cam = Camera.main;
        cam.orthographicSize = 6.75f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0x0B, 0x08, 0x09, 0xFF);
        var ppc = cam.GetComponent<PixelPerfectCamera>();
        if (ppc == null) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = 16; ppc.refResolutionX = 384; ppc.refResolutionY = 216;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
        var cc = cam.GetComponent<CameraController2D>();
        if (cc == null) cc = cam.gameObject.AddComponent<CameraController2D>();
        // bornes larges par défaut : à resserrer sur le niveau une fois construit (voir LISEZMOI)
        cc.offset = new Vector2(0f, 2f);
        cc.minX = 12f; cc.maxX = 400f; cc.minY = 4f; cc.maxY = 80f;
        cam.transform.position = new Vector3(12f, 4f, -10f);
    }

    /// <summary>Fonds en parallaxe, calés sur la position actuelle de la caméra (la position de référence).</summary>
    internal static void SetupBackground(Transform root)
    {
        var bg = root.Find("Background"); if (bg == null) return;
        void Rename(string from, string to) { var t = bg.Find(from); if (t != null) t.name = to; }
        Rename("1_FarTrees", "1_FarCave"); Rename("2_MidTrees", "2_MidCave"); Rename("3_NearBushes", "3_NearRubble");
        Rename("9_ForegroundCanopy", "9_ForegroundStalactites");
        // couches propres au souterrain, copiées d'une couche existante (sprite + parallaxe)
        void Clone(string from, string to)
        {
            if (bg.Find(to) != null) return;
            var src = bg.Find(from); if (src == null) return;
            var copy = Object.Instantiate(src.gameObject, bg); copy.name = to;
        }
        Clone("2_MidCave", "2b_MidTrestle");
        Clone("3_NearRubble", "9b_ForegroundRocks");
        Vector2 camRef = Camera.main.transform.position;
        float cy = camRef.y;
        void L(string name, string sprite, float y, float h, float fx, float fy, float loopH = 0f, bool top = false, int order = int.MinValue)
        {
            var t = bg.Find(name); if (t == null) { Debug.LogWarning("[Underground] Couche de fond absente : " + name); return; }
            t.gameObject.SetActive(true);
            var sr = t.GetComponent<SpriteRenderer>(); sr.sprite = Sp("Background/" + sprite); sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(96f, h); t.position = new Vector3(camRef.x, y, 0f); t.localScale = Vector3.one;
            if (order != int.MinValue) sr.sortingOrder = order;
            var p = t.GetComponent<ParallaxLayer>(); p.factorX = fx; p.factorY = fy; p.loopWidth = 16f; p.loopHeight = loopH;
            p.useReferenceCamera = true; p.referenceCameraPosition = camRef;
            p.anchorToViewTop = top; p.topOverlap = 0.45f;
        }
        L("0_Sky", "Cave_Back", cy - 7.5f, 15f, 1f, 1f);
        L("1_FarCave", "Far_Cave", cy - 9.8f, 45f, 0.85f, 0.9f, 15f);
        L("2_MidCave", "Mid_Cave", cy - 9.4f, 45f, 0.6f, 0.78f, 15f);
        L("2b_MidTrestle", "Mid_Trestle", cy - 6.5f, 7f, 0.45f, 0.6f, 0f, false, -25);
        L("3_NearRubble", "Near_Rubble", cy - 5.5f, 5f, 0.3f, 0f);
        L("9_ForegroundStalactites", "Foreground_Stalactites", cy + 2.7f, 5f, 0.1f, 1f, 0f, true, 2);
        // rochers noirs au premier plan : réglés mais désactivés, car ils débordaient sur le sol comme des ombres décalées.
        // Pour les essayer : active Background > 9b_ForegroundRocks dans la scène.
        L("9b_ForegroundRocks", "Foreground_Rocks", cy - 7.7f, 2.5f, -0.45f, 1f, 0f, false, 20);
        var fgRocks = bg.Find("9b_ForegroundRocks"); if (fgRocks != null) fgRocks.gameObject.SetActive(false);
        var rays = bg.Find("1b_LightRays"); if (rays != null) rays.gameObject.SetActive(false);   // pas de soleil sous terre

        // braises qui flottent (à la place des lucioles)
        var ff = root.Find("Fireflies");
        if (ff != null)
        {
            ff.name = "Embers";
            ff.position = new Vector3(camRef.x, cy, 0f);
            var ps = ff.GetComponent<ParticleSystem>();
            var sh = ps.shape; sh.scale = new Vector3(60f, 20f, 0.1f);
            var em = ps.emission; em.rateOverTime = 25f;
            var main = ps.main; main.startColor = new Color(1f, 0.62f, 0.25f, 0.8f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f); vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.4f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);   // les 3 axes dans le même mode (deux constantes)
        }
    }
}

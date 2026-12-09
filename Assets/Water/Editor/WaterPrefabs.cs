using System.Collections.Generic;
using System.IO;
using RackAndRun.Level;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Crée les briques pour modifier le niveau eau à la main (menu Tools > Water > Create Prefabs And Palette) :
///  - Assets/Water/Prefabs/Gameplay : geyser, plateforme à bulles, méduse, dalle qui s'effondre, checkpoint, fin, zone de mort
///  - Assets/Water/Prefabs/Decor    : varech, coraux, rochers, coquillages, cascade
///  - Assets/Water/Palette/Water Palette : les tuiles à peindre (terrains, planches, oursins, eau, décor)
/// Les noms des prefabs gameplay sont ceux que le code gameplay reconnaît (Mushroom…, CrumbleLog, Checkpoint, Goal_Shrine, …KillZone).
/// Le constructeur du niveau (WaterLevelBuilder) pose ces mêmes prefabs : modifier un prefab modifie tous ses exemplaires.
/// </summary>
public static class WaterPrefabs
{
    public const string Dir = "Assets/Water/Prefabs";
    public const string GameplayDir = Dir + "/Gameplay";
    public const string DecorDir = Dir + "/Decor";
    const string PaletteDir = "Assets/Water/Palette";
    const string A = "Assets/Water/Art/";

    static Sprite Sp(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(A + n + ".png");

    public static string GameplayPath(string name) => GameplayDir + "/" + name + ".prefab";
    public static string DecorPath(string name) => DecorDir + "/" + name + ".prefab";

    [MenuItem("Tools/Water/Create Prefabs And Palette")]
    public static void CreateAll()
    {
        if (Sp("Props/Jellyfish") == null) JungleArtGenerator.GenerateWaterArt();
        Directory.CreateDirectory(GameplayDir); Directory.CreateDirectory(DecorDir); Directory.CreateDirectory(PaletteDir);

        // ---------------- gameplay ----------------
        Save(GameplayDir, "Geyser", go =>
        {
            Child(go, "Geyser_Vent", "Props/Geyser_Vent", new Vector3(0f, -0.1f, 0f), 6);
            var jet = Child(go, "Geyser_Jet", "Props/Geyser_Jet_0", new Vector3(0f, 0.3f, 0f), 3);
            var sr = jet.GetComponent<SpriteRenderer>(); sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(1.5f, 9.7f);
            var an = jet.AddComponent<SpriteFrameAnimator>(); an.fps = 12f;
            an.frames = new[] { Sp("Props/Geyser_Jet_0"), Sp("Props/Geyser_Jet_1"), Sp("Props/Geyser_Jet_2"), Sp("Props/Geyser_Jet_3") };
            var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1.2f, 10f); bc.offset = new Vector2(0f, 5f);
            var so = new SerializedObject(go.AddComponent<Geyser>());
            so.FindProperty("_height").floatValue = 10f;
            so.FindProperty("_jet").objectReferenceValue = sr;
            so.ApplyModifiedPropertiesWithoutUndo();
        });
        Save(GameplayDir, "FloatingPlatform", go =>
        {
            Renderer(go, "Props/FloatSlab", 6);
            go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(2.8f, 0.75f);
            go.AddComponent<FloatingPlatform>();
        });
        Save(GameplayDir, "Mushroom_Jellyfish", go =>
        {
            var sr = Renderer(go, "Props/Jellyfish", 7);
            var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1.4f, 0.5f); bc.offset = new Vector2(0f, 1.25f);
            var so = new SerializedObject(go.AddComponent<Bouncer>());
            so.FindProperty("_renderer").objectReferenceValue = sr;
            so.FindProperty("_idleSprite").objectReferenceValue = Sp("Props/Jellyfish");
            so.FindProperty("_squashedSprite").objectReferenceValue = Sp("Props/Jellyfish_Squash");
            so.ApplyModifiedPropertiesWithoutUndo();
        });
        Save(GameplayDir, "CrumbleLog", go =>
        {
            Renderer(go, "Props/CoralSlab", 6);
            var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(2.8f, 0.75f);
        });
        foreach (var n in new[] { "Checkpoint", "Checkpoint_Start" })
            Save(GameplayDir, n, go =>
            {
                Renderer(go, "Props/Clam_Closed", 3);
                var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(1f, 2f); bc.offset = new Vector2(0f, 1f);
            });
        Save(GameplayDir, "Goal_Shrine", go =>
        {
            Renderer(go, "Props/Temple", 3);
            var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(2f, 2.5f); bc.offset = new Vector2(0f, 1.3f);
        });
        Save(GameplayDir, "Water_KillZone", go =>
        {
            var bc = go.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(4f, 1.6f);
        });

        // ---------------- décor ----------------
        foreach (var v in new[] { "A", "B" })
            Save(DecorDir, "Kelp_" + v, go =>
            {
                Renderer(go, "Props/Kelp_" + v + "_0", 8);
                var an = go.AddComponent<SpriteFrameAnimator>(); an.fps = 4.5f;
                an.frames = new[] { Sp("Props/Kelp_" + v + "_0"), Sp("Props/Kelp_" + v + "_1"), Sp("Props/Kelp_" + v + "_2"), Sp("Props/Kelp_" + v + "_3") };
            });
        foreach (var n in new[] { "BigKelp_A", "BigKelp_B", "CoralRock_A", "CoralRock_B" })
            Save(DecorDir, n, go => Renderer(go, "Props/" + n, -5));
        foreach (var n in new[] { "Coral_Pink", "Coral_Purple", "Anemone", "Shells" })
            Save(DecorDir, n, go => Renderer(go, "Props/" + n, 8));
        Save(DecorDir, "Waterfall", go =>
        {
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = -12;
            const string J = "Assets/Jungle/Art/Props/Waterfall_";   // la cascade de la jungle sert telle quelle
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(J + "0.png");
            go.transform.localScale = new Vector3(1.25f, 1f, 1f);
            var an = go.AddComponent<SpriteFrameAnimator>(); an.fps = 10f; an.frames = new Sprite[4];
            for (int i = 0; i < 4; i++) an.frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(J + i + ".png");
        });

        CreatePalette();
        AssetDatabase.SaveAssets();
        Debug.Log("[Water] Prefabs dans " + Dir + ", palette dans " + PaletteDir);
    }

    // ------------------------------------------------------------------ décor à peindre
    const string DecorTileDir = A + "TileAssets/Decor";

    /// <summary>
    /// Tuile de décor : même dessin que le prefab, mais posé sur le bas de la case (pied enfoncé de 2 px dans le sol)
    /// pour qu'on le peigne sur la case juste au-dessus du sol.
    /// </summary>
    static TileBase DecorTile(string name, string[] frames)
    {
        Directory.CreateDirectory(DecorTileDir);
        string path = DecorTileDir + "/" + name + ".asset";
        bool animated = frames.Length > 1;
        var tile = AssetDatabase.LoadAssetAtPath<TileBase>(path);
        if (tile != null && (tile is AnimatedTile) != animated) { AssetDatabase.DeleteAsset(path); tile = null; }
        if (tile == null)
        {
            tile = animated ? ScriptableObject.CreateInstance<AnimatedTile>() : (TileBase)ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Sprite) Object.DestroyImmediate(o, true);

        var sprites = new Sprite[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            var src = Sp(frames[i]);
            var r = src.rect;
            var sp = Sprite.Create(src.texture, r, new Vector2(0.5f, 10f / r.height), src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sp.name = name + (animated ? "_" + i : "");
            AssetDatabase.AddObjectToAsset(sp, tile);
            sprites[i] = sp;
        }
        if (tile is AnimatedTile at)
        {
            at.m_AnimatedSprites = sprites; at.m_MinSpeed = 4f; at.m_MaxSpeed = 5.5f;
            at.m_TileColliderType = Tile.ColliderType.None;
        }
        else
        {
            var t = (Tile)tile; t.sprite = sprites[0]; t.colliderType = Tile.ColliderType.None;
        }
        EditorUtility.SetDirty(tile);
        return tile;
    }

    static string[] KelpFrames(string v) => new[] { "Props/Kelp_" + v + "_0", "Props/Kelp_" + v + "_1", "Props/Kelp_" + v + "_2", "Props/Kelp_" + v + "_3" };

    // ------------------------------------------------------------------ palette de tuiles
    static void CreatePalette()
    {
        // recréée à chaque fois : cases de taille fixe (1 unité), sinon Unity les agrandit à la taille du plus grand décor
        string path = PaletteDir + "/Water Palette.prefab";
        AssetDatabase.DeleteAsset(path);
        GridPaletteUtility.CreateNewPalette(PaletteDir, "Water Palette", GridLayout.CellLayout.Rectangle,
            GridPalette.CellSizing.Manual, Vector3.one, GridLayout.CellSwizzle.XYZ);
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is GridPalette gp) { gp.cellSizing = GridPalette.CellSizing.Manual; EditorUtility.SetDirty(gp); }

        TileBase Ta(string n) => AssetDatabase.LoadAssetAtPath<TileBase>(A + "TileAssets/" + n + ".asset");

        // rangée du bas : dangers et eau ; au-dessus : terrains solides puis planches
        var rows = new List<TileBase[]>
        {
            new[] { Ta("Urchins_Up"), Ta("Urchins_Down"), Ta("Urchins_Left"), Ta("Urchins_Right"), Ta("Water_Top"), Ta("Water_Deep") },
            new[] { Ta("WaterTerrain"), Ta("Sand"), Ta("TempleStone"), Ta("CoralReef"), Ta("Driftwood"), Ta("StoneLedge") },
            new[] { DecorTile("Kelp_A", KelpFrames("A")), DecorTile("Kelp_B", KelpFrames("B")),
                    DecorTile("Coral_Pink", new[] { "Props/Coral_Pink" }), DecorTile("Coral_Purple", new[] { "Props/Coral_Purple" }),
                    DecorTile("Anemone", new[] { "Props/Anemone" }), DecorTile("Shells", new[] { "Props/Shells" }) },
            new[] { DecorTile("CoralRock_A", new[] { "Props/CoralRock_A" }), DecorTile("CoralRock_B", new[] { "Props/CoralRock_B" }),
                    DecorTile("BigKelp_A", new[] { "Props/BigKelp_A" }), DecorTile("BigKelp_B", new[] { "Props/BigKelp_B" }) },
        };

        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var tm = root.GetComponentInChildren<Tilemap>();
            tm.ClearAllTiles();
            int y = 0;
            foreach (var row in rows)
            {
                // les décors dépassent de leur case : on les espace juste assez pour qu'ils ne se chevauchent pas
                float right = 0f, tallest = 1f;
                for (int i = 0; i < row.Length; i++)
                {
                    var sp = PreviewSprite(row[i]);
                    float w = sp != null ? sp.rect.width / sp.pixelsPerUnit : 1f, h = sp != null ? sp.rect.height / sp.pixelsPerUnit : 1f;
                    int x = i == 0 ? 0 : Mathf.Max(Mathf.CeilToInt(right), Mathf.CeilToInt(right + w * 0.5f - 0.5f));
                    tm.SetTile(new Vector3Int(x, y, 0), row[i]);
                    right = x + 0.5f + Mathf.Max(0.5f, w * 0.5f);
                    tallest = Mathf.Max(tallest, h - 0.125f);
                }
                y += Mathf.CeilToInt(tallest);
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Sprite PreviewSprite(TileBase t)
    {
        if (t is Tile tile) return tile.sprite;
        if (t is AnimatedTile at && at.m_AnimatedSprites != null && at.m_AnimatedSprites.Length > 0) return at.m_AnimatedSprites[0];
        return null;   // terrains auto-raccord : une case
    }

    // ------------------------------------------------------------------ outils
    static void Save(string dir, string name, System.Action<GameObject> build)
    {
        var go = new GameObject(name);
        try { build(go); PrefabUtility.SaveAsPrefabAsset(go, dir + "/" + name + ".prefab"); }
        finally { Object.DestroyImmediate(go); }
    }

    static SpriteRenderer Renderer(GameObject go, string sprite, int order)
    {
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Sp(sprite); sr.sortingOrder = order;
        return sr;
    }

    static GameObject Child(GameObject parent, string name, string sprite, Vector3 localPos, int order)
    {
        var go = new GameObject(name); go.transform.SetParent(parent.transform, false); go.transform.localPosition = localPos;
        Renderer(go, sprite, order);
        return go;
    }
}

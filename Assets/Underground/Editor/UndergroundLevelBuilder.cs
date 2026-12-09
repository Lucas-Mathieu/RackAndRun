using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// <summary>
/// Construit dans Assets/Scenes/UndergroundMap.unity le niveau « La Mine oubliée » du croquis
/// (Assets/Underground/Croquis_Souterrain.png) : 4 zones de gauche à droite, avec les lumières qui font l'ambiance.
/// Menu Tools > Underground > Build Level (croquis). Tout reste modifiable ensuite à la main (palette, lumières).
///
/// Repères (1 case = 1 unité) : le sol est la rangée 0 (on marche à y = 1), le plafond commence à la rangée 12.
/// Le joueur saute 3,2 cases de haut, 4 cases de trou au plus ; il lui faut 5 cases sous le plafond pour sauter
/// sans se cogner, d'où des plateformes à 7 au plus haut.
/// </summary>
public static class UndergroundLevelBuilder
{
    const string RootName = "UndergroundLevel";
    const string KillZonePrefab = "Assets/Underground/Prefabs/Lava_KillZone.prefab";
    const float CamY = 6f;                       // caméra fixe en hauteur : du fond des fosses au plafond
    const float CamMinX = 12f, CamMaxX = 95f;    // bords de l'écran : x = 0 (mur de gauche) à x = 107 (mur de droite)

    static TileBase T(string n) => AssetDatabase.LoadAssetAtPath<TileBase>(JungleArtGenerator.UgTileDir + "/" + n + ".asset");
    static TileBase D(string n) => AssetDatabase.LoadAssetAtPath<TileBase>(JungleArtGenerator.UgDecorTileDir + "/" + n + ".asset");

    static Tilemap fond, decor, lava, terrain, planks, hazards;
    static Transform lights, hideouts;

    // couleurs des lumières
    static readonly Color Warm = new Color(1f, 0.74f, 0.42f), Fire = new Color(1f, 0.52f, 0.22f), Lava = new Color(1f, 0.42f, 0.14f),
        Pink = new Color(1f, 0.42f, 0.78f), Blue = new Color(0.45f, 0.66f, 1f), Teal = new Color(0.4f, 1f, 0.88f), Cold = new Color(0.55f, 0.65f, 1f);

    [MenuItem("Tools/Underground/Build Level (croquis)")]
    public static void BuildFromMenu()
    {
        if (!System.IO.File.Exists(UndergroundSetup.ScenePath)) UndergroundSetup.SetupAll();
        if (EditorSceneManager.GetActiveScene().path != UndergroundSetup.ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(UndergroundSetup.ScenePath, OpenSceneMode.Single);
        }
        var root = FindRoot();
        if (root != null && root.GetComponentsInChildren<Tilemap>().Any(t => t.GetUsedTilesCount() > 0)
            && !EditorUtility.DisplayDialog("Construire le niveau souterrain",
                "La scène UndergroundMap contient déjà des tuiles. Elles seront effacées et remplacées par le niveau du croquis.",
                "Remplacer", "Annuler"))
            return;
        Build();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    static Transform FindRoot() => EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == RootName)?.transform;

    public static void Build()
    {
        var root = FindRoot();
        if (root == null) { Debug.LogError("[Underground] Objet « " + RootName + " » introuvable : lance d'abord Tools > Underground > Create Empty Scene."); return; }
        if (T("CaveRock") == null || AssetDatabase.LoadAssetAtPath<Sprite>(JungleArtGenerator.UgArtDir + "/Background/Foreground_Rocks.png") == null)
            JungleArtGenerator.GenerateUndergroundArt();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(KillZonePrefab) == null) UndergroundSetup.CreateKillZonePrefab();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(UndergroundSetup.TunnelPrefab) == null) UndergroundSetup.CreateHideoutPrefabs();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(UndergroundSetup.GoalPrefab) == null) UndergroundSetup.CreateGoalPrefab();

        var grid = root.Find("Grid");
        Tilemap M(string n) { var tm = grid.Find(n).GetComponent<Tilemap>(); tm.ClearAllTiles(); return tm; }
        fond = M("Fond"); decor = M("Decor"); lava = M("Lava"); terrain = M("Terrain"); planks = M("Planks"); hazards = M("Hazards");

        var gameplay = Reset(root, "Gameplay");
        lights = Reset(root, "Lights");

        SetupCamera();
        UndergroundSetup.SetupBackground(root);

        Global();
        BuildShell();
        hideouts = new GameObject("Cachettes").transform; hideouts.SetParent(gameplay, false);
        ZoneA_Mine();
        ZoneB_Crystals();
        ZoneC_Dungeon();
        ZoneD_Magma(gameplay, root);

        foreach (var tm in new[] { fond, decor, lava, terrain, planks, hazards }) { tm.CompressBounds(); EditorUtility.SetDirty(tm); }
        var tc = terrain.GetComponent<TilemapCollider2D>(); if (tc != null) tc.ProcessTilemapChanges();
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("[Underground] Niveau « La Mine oubliée » construit dans " + root.gameObject.scene.path);
    }

    static Transform Reset(Transform root, string name)
    {
        var t = root.Find(name);
        if (t != null) Object.DestroyImmediate(t.gameObject);
        t = new GameObject(name).transform; t.SetParent(root, false);
        return t;
    }

    // ------------------------------------------------------------------ outils de peinture
    static void Fill(Tilemap tm, TileBase t, int x0, int y0, int x1, int y1)
    {
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) tm.SetTile(new Vector3Int(x, y, 0), t);
    }
    static void P(Tilemap tm, TileBase t, int x, int y) => tm.SetTile(new Vector3Int(x, y, 0), t);
    static void Dec(string n, int x, int y) => P(decor, D(n), x, y);

    /// <summary>Mur du fond sur une zone, avec des trous ovales qui laissent voir la grotte lointaine.</summary>
    static void Wall(TileBase t, int x0, int x1, int y0, int y1, params Vector4[] holes)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                bool hole = holes.Any(h => Sq((x + 0.5f - h.x) / h.z) + Sq((y + 0.5f - h.y) / h.w) < 1f);
                if (!hole) P(fond, t, x, y);
            }
    }
    static float Sq(float v) => v * v;

    static void Hideout(string prefab, float x, float y)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), hideouts);
        go.transform.position = new Vector3(x, y, 0f);
    }

    // ------------------------------------------------------------------ lumières
    static Light2D Light(string name, float x, float y, Color col, float intensity, float radius, float flicker = 0f, float speed = 6f)
    {
        var go = new GameObject(name); go.transform.SetParent(lights, false); go.transform.position = new Vector3(x, y, 0f);
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = col; l.intensity = intensity;
        l.pointLightOuterRadius = radius; l.pointLightInnerRadius = radius * 0.08f;
        l.falloffIntensity = 0.65f;
        if (flicker > 0f) { var f = go.AddComponent<LightFlicker>(); f.intensityAmount = flicker; f.speed = speed; }
        return l;
    }

    static void Lantern(int x, int y) { Dec("Lantern", x, y); Light("Lantern", x + 0.5f, y - 0.1f, Warm, 1.3f, 6.5f, 0.06f, 3f); }
    static void Torch(int x, int y) { Dec("Torch", x, y); Light("Torch", x + 0.5f, y + 1.1f, Fire, 1.5f, 6.5f, 0.22f, 9f); }
    static void Crystal(bool pink, int x, int y)
    {
        Dec(pink ? "Crystal_Pink" : "Crystal_Blue", x, y);
        Light(pink ? "Crystal_Pink" : "Crystal_Blue", x + 0.5f, y + 0.6f, pink ? Pink : Blue, 1.1f, 3.8f, 0.08f, 1.5f);
    }
    static void Mushrooms(int x, int y) { Dec("Mushrooms", x, y); Light("Mushrooms", x + 0.5f, y + 0.3f, Teal, 0.8f, 2.8f, 0.1f, 1f); }

    /// <summary>Rai de lumière froide qui tombe d'une fissure du plafond.</summary>
    static void Shaft(float x, float yTop)
    {
        var l = Light("Shaft", x, yTop, Cold, 0.7f, 12f);
        l.pointLightInnerAngle = 14f; l.pointLightOuterAngle = 42f;
        l.transform.rotation = Quaternion.Euler(0f, 0f, 180f);   // vers le bas
    }

    static void Global()
    {
        // pénombre bleutée : tout ce qui n'est pas éclairé s'enfonce dans le noir
        var go = new GameObject("Global Light 2D"); go.transform.SetParent(lights, false);
        var g = go.AddComponent<Light2D>(); g.lightType = Light2D.LightType.Global;
        g.color = new Color(0.5f, 0.52f, 0.8f); g.intensity = 0.2f;

        // halo doux qui suit la caméra : le centre de l'écran (le joueur) reste lisible, les bords s'assombrissent
        var halo = Light("Halo caméra (suit l'écran)", CamMinX, CamY - 1f, new Color(1f, 0.92f, 0.82f), 0.42f, 12f);
        halo.pointLightInnerRadius = 2f;
        var p = halo.gameObject.AddComponent<ParallaxLayer>();
        p.factorX = 1f; p.factorY = 1f; p.useReferenceCamera = true; p.referenceCameraPosition = new Vector2(CamMinX, CamY);
    }

    static void SetupCamera()
    {
        var cam = Camera.main;
        cam.transform.position = new Vector3(CamMinX, CamY, -10f);
        var cc = cam.GetComponent<CameraController2D>();
        if (cc != null) { cc.minX = CamMinX; cc.maxX = CamMaxX; cc.minY = CamY; cc.maxY = CamY; cc.offset = new Vector2(0f, 2f); EditorUtility.SetDirty(cc); }
    }

    // ------------------------------------------------------------------ enveloppe : plafond, murs, fond
    static void BuildShell()
    {
        TileBase rock = T("CaveRock"), cry = T("CrystalRock"), brick = T("DungeonBrick"), mag = T("MagmaRock");
        Fill(terrain, rock, -6, 12, 25, 16); Fill(terrain, cry, 26, 12, 51, 16);
        Fill(terrain, brick, 52, 12, 77, 16); Fill(terrain, mag, 78, 12, 112, 16);
        Fill(terrain, rock, -6, -4, -1, 11);    // mur de gauche
        Fill(terrain, mag, 107, -4, 112, 11);   // mur de droite

        TileBase cave = T("CaveWall"), bricks = T("BrickWall");
        // mur du fond plein : des trous à bords en escalier ressemblaient à des ombres décalées
        Wall(cave, -6, 51, -1, 11);
        Wall(bricks, 52, 77, -1, 11);
        Wall(cave, 78, 112, -2, 11);
    }

    // ------------------------------------------------------------------ 1 · entrée de la mine (x 0 à 25)
    static void ZoneA_Mine()
    {
        TileBase rock = T("CaveRock");
        Fill(terrain, rock, 0, -4, 14, 0);
        Fill(terrain, rock, 2, 10, 7, 11);                  // plafond plus bas à l'entrée
        // fosse à piques, franchie par une voie ferrée cassée (trou de 2)
        Fill(terrain, rock, 15, -4, 21, -2);
        Fill(hazards, T("Punji_Up"), 15, -1, 21, -1);        // pieux de bambou
        Fill(planks, T("Rail"), 15, 0, 16, 0); Fill(planks, T("Rail"), 19, 0, 21, 0);
        Dec("Beam_V", 15, -1); Dec("Beam_V", 20, -1);
        Fill(terrain, rock, 22, -4, 25, 0);

        // étais de mine : deux poteaux et une traverse
        for (int y = 1; y <= 9; y++) if (y != 6) Dec("Beam_V", 5, y);
        for (int y = 1; y <= 11; y++) if (y != 6) Dec("Beam_V", 12, y);
        for (int x = 4; x <= 13; x++) if (x != 5 && x != 12) Dec("Beam_H", x, 6);
        Dec("Beam_Joint", 5, 6); Dec("Beam_Joint", 12, 6);
        Fill(planks, T("MinePlank"), 8, 2, 11, 2);          // échafaudage (+2)

        Dec("Minecart", 2, 1); Dec("Barrel", 7, 1); Dec("Barrel", 10, 3); Dec("PickaxeRocks", 13, 1);
        Hideout(UndergroundSetup.TunnelPrefab, 24f, 1f);       // entrée de tunnel au bout des rails
        Dec("AmmoCrate", 14, 1);
        Dec("Stalactite", 4, 9); Dec("Stalactite", 16, 11); Dec("Stalactite", 22, 11);
        Lantern(2, 9); Lantern(9, 11); Lantern(18, 11);
    }

    // ------------------------------------------------------------------ 2 · grotte de cristaux (x 26 à 51)
    static void ZoneB_Crystals()
    {
        TileBase cry = T("CrystalRock");
        Fill(terrain, cry, 26, -4, 51, 0);
        Fill(terrain, cry, 29, 10, 33, 11);                 // bosse au plafond
        Fill(terrain, cry, 32, 1, 35, 1);                   // marche +1
        Fill(hazards, T("Punji_Up"), 36, 1, 37, 1);
        Fill(terrain, cry, 38, 1, 41, 3);                   // marche +2, trou de 2
        Fill(hazards, T("Punji_Up"), 42, 1, 43, 1);
        Fill(terrain, cry, 44, 1, 51, 5);                   // marche +2, trou de 2
        Fill(hazards, T("Spikes_Down"), 39, 11, 42, 11);    // piques au plafond, 6 cases au-dessus de la marche

        Mushrooms(27, 1); Dec("Stalagmite", 29, 1); Crystal(false, 31, 1);
        Crystal(true, 34, 2); Crystal(false, 40, 4);
        Crystal(true, 44, 6); Dec("Sandbags", 46, 6); Crystal(false, 50, 6);
        Hideout(UndergroundSetup.SpiderHolePrefab, 48.5f, 6f);   // trou camouflé sur la dernière marche
        Dec("Stalactite", 31, 9); Dec("Stalactite", 36, 11); Dec("Stalactite", 45, 11); Dec("Stalactite", 49, 11);
        Shaft(30.5f, 10f); Shaft(47f, 12f);   // sous la roche, jamais dedans (la bosse du plafond descend à 10)
    }

    // ------------------------------------------------------------------ 3 · donjon (x 52 à 77)
    static void ZoneC_Dungeon()
    {
        TileBase brick = T("DungeonBrick"), slab = T("StoneSlab");
        Fill(terrain, brick, 52, -4, 77, 0);
        Fill(terrain, brick, 52, 1, 55, 5);                 // rebord d'entrée (même hauteur que la dernière marche)
        Fill(hazards, T("Spikes_Up"), 56, 1, 71, 1);        // fosse à piques sur toute la longueur
        Fill(planks, slab, 59, 5, 61, 5);                   // trou de 3
        Fill(planks, slab, 65, 5, 68, 5);                   // trou de 3
        Fill(terrain, brick, 72, 1, 77, 5);                 // trou de 3

        Torch(57, 8); Torch(63, 8); Torch(70, 8);
        for (int y = 9; y <= 11; y++) { Dec("Chain", 60, y); Dec("Chain", 66, y); }
        Dec("Bones", 53, 6); Dec("Bones", 64, 2); Dec("Sandbags", 73, 6); Dec("AmmoCrate", 77, 6);
        Hideout(UndergroundSetup.SpiderHolePrefab, 75.5f, 6f);   // trou camouflé sur le rebord de sortie
        Dec("Stalactite", 55, 11); Dec("Stalactite", 73, 11);
    }

    // ------------------------------------------------------------------ 4 · cœur de magma (x 78 à 107)
    static void ZoneD_Magma(Transform gameplay, Transform root)
    {
        TileBase mag = T("MagmaRock");
        Fill(terrain, mag, 78, -4, 80, 5);                  // rebord d'entrée
        Fill(terrain, mag, 81, -4, 96, -2);                 // fond du bassin
        Fill(lava, T("Lava_Deep"), 81, -1, 96, 2);
        Fill(lava, T("Lava_Top"), 81, 3, 96, 3);
        void Pillar(int x, int top) { Fill(terrain, mag, x, -1, x + 1, top); for (int y = -1; y <= 3; y++) { lava.SetTile(new Vector3Int(x, y, 0), null); lava.SetTile(new Vector3Int(x + 1, y, 0), null); } }
        Pillar(84, 5);                                       // trou de 3
        Pillar(89, 6);                                       // trou de 3, +1
        Pillar(93, 5);                                       // trou de 2
        Fill(terrain, mag, 97, -4, 106, 5);                 // sortie, trou de 2
        for (int x = 87; x <= 92; x++) terrain.SetTile(new Vector3Int(x, 12, 0), null);   // plafond creusé au-dessus du pilier haut

        // la lave tue : une zone KillZone sur tout le bassin
        var kz = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(KillZonePrefab), gameplay);
        kz.transform.position = new Vector3(89f, 1.4f, 0f);
        kz.GetComponent<BoxCollider2D>().size = new Vector2(16f, 4.8f);

        foreach (float x in new[] { 82.5f, 87.5f, 91.8f, 95.6f }) Light("Lava", x, 4.2f, Lava, 1.8f, 6.5f, 0.18f, 1.2f);
        LavaSparks(root);

        Dec("Bones", 79, 6); Dec("Stalactite", 82, 11); Dec("Stalactite", 86, 11); Dec("Stalactite", 95, 11); Dec("Stalactite", 99, 11);
        Crystal(true, 97, 6);
        Hideout(UndergroundSetup.TunnelPrefab, 99.5f, 6f);     // tunnel juste avant la sortie
        Dec("AmmoCrate", 101, 6);
        Lantern(102, 11);

        // fin du niveau : l'arche, comme dans la jungle et l'eau, avec la lumière du jour qui entre
        var goal = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(UndergroundSetup.GoalPrefab), gameplay);
        goal.transform.position = new Vector3(104.5f, 6f - 0.1f, 0f);
        Light("Sortie", 104.5f, 7.6f, new Color(1f, 0.92f, 0.72f), 1.4f, 5f);
    }

    /// <summary>Vitesse des particules : légère dérive en X, montée en Y. Unity exige le même mode sur les 3 axes.</summary>
    static void Drift(ParticleSystem ps, float yMin, float yMax)
    {
        var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
        v.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        v.y = new ParticleSystem.MinMaxCurve(yMin, yMax);
        v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
    }

    /// <summary>Étincelles qui montent de la lave (copie des braises, resserrée sur le bassin).</summary>
    static void LavaSparks(Transform root)
    {
        var old = root.Find("LavaSparks"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var embers = root.Find("Embers"); if (embers == null) return;
        embers.position = new Vector3(CamMinX, CamY, 0f);
        { var e = embers.GetComponent<ParticleSystem>().emission; e.rateOverTime = 12f; }   // quelques braises, pas une pluie
        Drift(embers.GetComponent<ParticleSystem>(), 0.1f, 0.4f);
        var go = Object.Instantiate(embers.gameObject, root); go.name = "LavaSparks";
        go.transform.position = new Vector3(89f, 4f, 0f);
        var ps = go.GetComponent<ParticleSystem>();
        var sh = ps.shape; sh.scale = new Vector3(16f, 0.4f, 0.1f);
        var em = ps.emission; em.rateOverTime = 18f;
        var main = ps.main; main.startColor = new Color(1f, 0.55f, 0.18f, 1f); main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2.2f);
        Drift(ps, 0.8f, 2f);
    }
}

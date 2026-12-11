using System.Collections.Generic;
using System.Linq;
using RackAndRun.Level;
using RackAndRun.Tutorial;
using RackAndRun.Weapon;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Construit la scène du tutoriel (Assets/Scenes/Tutoriel_Jungle.unity) à partir du premier niveau de la jungle :
    /// même décor, mêmes tuiles, même joueur, même zone de l'arme. Les ennemis et le tracé du niveau sont retirés,
    /// puis le parcours du tutoriel est dessiné avec les tuiles du niveau, de gauche à droite :
    /// se déplacer, sauter, monter sur une plateforme, en descendre, passer accroupi sous des troncs,
    /// sauter par-dessus des épines, rebondir sur un champignon, ramasser l'arme.
    /// Relancer le menu reconstruit la scène de zéro (les réglages faits à la main dans la scène sont perdus) :
    /// le tracé se change ici, les textes et réglages dans les composants après reconstruction.
    /// </summary>
    public static class TutorialSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Tutoriel_Jungle.unity";
        private const string SourceScene = "Assets/Scenes/Demo_JungleMap.unity";
        // Scène chargée après le tutoriel : le premier niveau.
        private const string NextScene = "Demo_JungleMap";

        // Tracé, en cases de la grille (1 case = 1 m). Le sol est à y = Ground (cases pleines jusqu'à Ground - 1).
        private const int Ground = -4;
        private const int Bottom = -12;
        private const int Top = 22;
        private const int LeftWall = -16;   // mur de gauche : de -16 à -11
        private const int RightEnd = 95;    // mur de droite : de 92 à 95

        // Plateau de l'arme, atteint par le rebond du champignon (le rebond monte les pieds vers y = 5,8).
        private const int PlateauTop = 4;

        private const float PlayerStartX = -7f;

        [MenuItem("Tools/Rack & Run/Créer la scène Tutoriel (jungle)")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Build();
        }

        /// <summary>Construit (ou reconstruit) la scène du tutoriel, l'ouvre et l'ajoute aux Build Settings.</summary>
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                AssetDatabase.DeleteAsset(ScenePath);
            }

            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath))
            {
                Debug.LogError($"[Tutoriel] Copie impossible de {SourceScene}.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            ClearLevel(out GameObject checkpointTemplate, out GameObject mushroomTemplate, out GameObject logTemplate,
                out GameObject plankTemplate, out GameObject thornTemplate, out Dictionary<string, GameObject> propTemplates);
            DrawLayout(plankTemplate, thornTemplate, logTemplate);
            PlaceGameplay(checkpointTemplate, mushroomTemplate);
            PlaceProps(propTemplates);
            SetupSystems();
            BuildTutorial();

            Object.DestroyImmediate(checkpointTemplate);
            Object.DestroyImmediate(mushroomTemplate);
            Object.DestroyImmediate(logTemplate);
            Object.DestroyImmediate(plankTemplate);
            Object.DestroyImmediate(thornTemplate);
            foreach (GameObject prop in propTemplates.Values)
            {
                Object.DestroyImmediate(prop);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            Debug.Log($"[Tutoriel] Scène construite : {ScenePath}");
        }

        // Niveau d'origine vidé : on garde un exemplaire de chaque objet réutilisé comme modèle.
        private static void ClearLevel(out GameObject checkpoint, out GameObject mushroom, out GameObject log,
            out GameObject plank, out GameObject thorn, out Dictionary<string, GameObject> props)
        {
            Transform gameplay = Find("Jungle/Gameplay");
            checkpoint = Detach(gameplay.GetComponentsInChildren<Checkpoint>(true).First().gameObject);
            mushroom = Detach(gameplay.GetComponentsInChildren<Bouncer>(true).First().gameObject);
            log = Detach(gameplay.Cast<Transform>().First(t => t.name == "CrumbleLog").gameObject);
            plank = Detach(Find("OneWayPlatforms").GetChild(0).gameObject);
            thorn = Detach(Find("ThornZones").GetChild(0).gameObject);

            // Un modèle par sprite de décor (arbres, fougères, buissons).
            props = new Dictionary<string, GameObject>();
            foreach (Transform prop in Find("Jungle/Props").Cast<Transform>().ToList())
            {
                var renderer = prop.GetComponent<SpriteRenderer>();
                string key = renderer != null && renderer.sprite != null ? renderer.sprite.name : null;
                if (key != null && !props.ContainsKey(key) && prop.GetComponent<Collider2D>() == null)
                {
                    props[key] = Detach(prop.gameObject);
                }
            }

            DestroyChildren(gameplay, keep: "Checkpoint_Start");
            DestroyChildren(Find("Jungle/Props"));
            DestroyChildren(Find("OneWayPlatforms"));
            DestroyChildren(Find("ThornZones"));

            GameObject enemies = GameObject.Find("Enemies");
            if (enemies != null)
            {
                Object.DestroyImmediate(enemies);
            }
        }

        // Tracé du parcours avec les tuiles du niveau.
        private static void DrawLayout(GameObject plankTemplate, GameObject thornTemplate, GameObject logTemplate)
        {
            Tilemap terrain = Find("Jungle/Grid/Terrain").GetComponent<Tilemap>();
            Tilemap planks = Find("Jungle/Grid/Planks").GetComponent<Tilemap>();
            Tilemap hazards = Find("Jungle/Grid/Hazards").GetComponent<Tilemap>();
            Tilemap water = Find("Jungle/Grid/Water").GetComponent<Tilemap>();

            TileBase ground = FirstTile(terrain, null);
            TileBase plank = FirstTile(planks, null);
            TileBase spikes = FirstTile(hazards, "Thorns_Up");

            terrain.ClearAllTiles();
            planks.ClearAllTiles();
            hazards.ClearAllTiles();
            water.ClearAllTiles();

            // Sol et murs de bout.
            Fill(terrain, ground, LeftWall, Bottom, RightEnd, Ground - 1);
            Fill(terrain, ground, LeftWall, Ground, LeftWall + 5, Top);
            Fill(terrain, ground, RightEnd - 3, Ground, RightEnd, Top);

            // 2. Sauter : un talus de deux cases.
            Fill(terrain, ground, 7, Ground, 8, Ground + 1);

            // 3. Monter sur une plateforme : planche à 3 m, puis un plateau trop haut pour un saut depuis le sol.
            AddPlank(planks, plank, plankTemplate, 14, 18, Ground + 2);
            Fill(terrain, ground, 20, Ground, 30, 0);

            // 4. Descendre : passerelle en planches au ras du plateau, fermée à droite par une paroi.
            AddPlank(planks, plank, plankTemplate, 31, 37, 0);

            // 5. S'accroupir : la paroi surplombe le sol ; des troncs sous son bord ne laissent passer qu'accroupi.
            Fill(terrain, ground, 38, Ground + 2, 47, Top);
            var logs = new GameObject("Troncs_Bas").transform;
            logs.SetParent(Find("Jungle/Gameplay"), false);
            var logCollider = logTemplate.GetComponent<BoxCollider2D>();
            float logBottom = Ground + 1.3f;
            for (float x = 39.5f; x < 48f; x += 3f)
            {
                GameObject instance = Clone(logTemplate, logs, "Tronc");
                instance.transform.position = new Vector3(x, logBottom - logCollider.offset.y + logCollider.size.y * 0.5f, 0f);
            }

            // 6. Épines : une fosse de quatre cases.
            Clear(terrain, 54, Ground - 2, 57, Ground - 1);
            Fill(hazards, spikes, 54, Ground - 2, 57, Ground - 2);
            GameObject thorns = Clone(thornTemplate, Find("ThornZones"), "Epines_Fosse");
            thorns.transform.position = new Vector3(56f, Ground - 1.5f, 0f);
            var thornBox = thorns.GetComponent<BoxCollider2D>();
            thornBox.size = new Vector2(3.7f, thornBox.size.y);

            // 7. Champignon : le plateau de l'arme est trop haut pour un saut normal.
            Fill(terrain, ground, 69, Ground, RightEnd - 4, PlateauTop - 1);

            // Les colliders des tuiles ne se recalculent pas seuls hors Play mode : sans ça, la scène garderait
            // la collision du niveau d'origine.
            foreach (Tilemap tilemap in new[] { terrain, planks, hazards, water })
            {
                RebuildCollision(tilemap);
            }
        }

        private static void RebuildCollision(Tilemap tilemap)
        {
            tilemap.CompressBounds();
            if (tilemap.TryGetComponent(out TilemapCollider2D tilemapCollider))
            {
                tilemapCollider.ProcessTilemapChanges();
            }

            if (tilemap.TryGetComponent(out CompositeCollider2D composite))
            {
                composite.GenerateGeometry();
            }
        }

        private static void PlaceGameplay(GameObject checkpointTemplate, GameObject mushroomTemplate)
        {
            Transform gameplay = Find("Jungle/Gameplay");

            // Checkpoints : avant les épines, avant le champignon.
            AddCheckpoint(checkpointTemplate, gameplay, 1, new Vector2(50f, Ground));
            AddCheckpoint(checkpointTemplate, gameplay, 2, new Vector2(61f, Ground));

            GameObject mushroom = Clone(mushroomTemplate, gameplay, "Mushroom");
            mushroom.transform.position = new Vector3(66f, Ground - 0.05f, 0f);

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            player.transform.position = new Vector3(PlayerStartX, Ground, 0f);
            Transform start = gameplay.Find("Checkpoint_Start");
            if (start != null)
            {
                start.position = new Vector3(PlayerStartX, Ground, 0f);
            }
        }

        private static void PlaceProps(Dictionary<string, GameObject> templates)
        {
            Transform parent = Find("Jungle/Props");
            // Sprite, x, sol sous le décor. Les arbres sont 1,15 m sous le sol, les plantes 0,2 m.
            var props = new (string Sprite, float X, float GroundY)[]
            {
                ("Tree_A", -5f, Ground), ("Fern_A", -9f, Ground), ("FlowerBush_Red", -3f, Ground),
                ("Fern_B", 1.5f, Ground), ("Tree_B", 12f, Ground), ("FlowerBush_Pink", 4.5f, Ground),
                ("Tree_C", 25f, 1f), ("Fern_A", 23f, 1f), ("FlowerBush_Red", 28.5f, 1f),
                ("Fern_B", 33f, Ground), ("FlowerBush_Pink", 51.5f, Ground), ("Tree_A", 60f, Ground),
                ("Fern_A", 63.5f, Ground), ("Fern_B", 74f, PlateauTop), ("Tree_C", 85f, PlateauTop), ("FlowerBush_Red", 88.5f, PlateauTop),
            };

            foreach ((string sprite, float x, float groundY) in props)
            {
                if (!templates.TryGetValue(sprite, out GameObject template))
                {
                    continue;
                }

                GameObject prop = Clone(template, parent, template.name);
                float drop = sprite.StartsWith("Tree") ? 1.15f : 0.2f;
                prop.transform.position = new Vector3(x, groundY - drop, template.transform.position.z);
            }
        }

        // Vies infinies, joueur sans arme, caméra bornée au parcours.
        private static void SetupSystems()
        {
            var session = Object.FindFirstObjectByType<LevelSession>();
            SetBool(session, "_infiniteLives", true);

            var weaponZone = Object.FindFirstObjectByType<WeaponZoneController>();
            SetBool(weaponZone, "_startUnarmed", true);

            Camera camera = Camera.main;
            if (camera != null)
            {
                foreach (MonoBehaviour behaviour in camera.GetComponents<MonoBehaviour>())
                {
                    var so = new SerializedObject(behaviour);
                    SerializedProperty max = so.FindProperty("_boundsMax");
                    if (max != null)
                    {
                        max.vector2Value = new Vector2(RightEnd + 1f, max.vector2Value.y);
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                camera.transform.position = new Vector3(PlayerStartX + 4f, camera.transform.position.y, camera.transform.position.z);
            }
        }

        // Le tutoriel : son chef d'orchestre, le bandeau, la zone de l'arme vide, les étapes et l'arme au sol.
        private static void BuildTutorial()
        {
            var root = new GameObject("Tutoriel");
            var manager = root.AddComponent<TutorialManager>();
            root.AddComponent<TutorialPromptDisplay>();
            root.AddComponent<EmptyWeaponZonePanel>();
            var managerSo = new SerializedObject(manager);
            managerSo.FindProperty("_nextScene").stringValue = NextScene;
            managerSo.ApplyModifiedPropertiesWithoutUndo();

            var steps = new GameObject("Etapes").transform;
            steps.SetParent(root.transform, false);

            AddStep(steps, "1_Deplacement", "{MoveLeft} {MoveRight} : se déplacer", TutorialGoal.Move,
                new Rect(-11f, Ground, 14f, 6f), value: 3f);
            AddStep(steps, "2_Saut", "{Jump} : sauter", TutorialGoal.Jump, new Rect(3f, Ground, 6f, 6f));
            AddStep(steps, "3_Plateforme", "{Jump} : saute sur la plateforme", TutorialGoal.LandOnPlatform,
                new Rect(11f, Ground, 9f, 7f));
            AddStep(steps, "4_Descendre", "{Down} : descends de la plateforme", TutorialGoal.DropThroughPlatform,
                new Rect(29f, 0.5f, 9f, 5f));
            AddStep(steps, "5_Accroupi", "Maintiens {Crouch} pour passer sous les troncs", TutorialGoal.Crouch,
                new Rect(32f, Ground, 8f, 3.5f));
            Transform afterPit = AddPoint(steps, "Apres_Fosse", new Vector2(58.5f, Ground));
            AddStep(steps, "6_Epines", "{Jump} : saute par-dessus les épines", TutorialGoal.PassPoint,
                new Rect(51f, Ground - 2f, 8f, 8f), goalPoint: afterPit);
            Transform high = AddPoint(steps, "Haut_Plateau", new Vector2(70f, PlateauTop - 0.5f));
            AddStep(steps, "7_Champignon", "{Jump} : saute sur le champignon pour rebondir", TutorialGoal.LandAbovePoint,
                new Rect(62f, Ground, 10f, 13f), goalPoint: high);
            TutorialPromptTrigger pickupStep = AddStep(steps, "8_Arme", "{MoveRight} : avance jusqu'à l'arme pour la ramasser",
                TutorialGoal.External, new Rect(69f, PlateauTop, 10f, 6f));

            var pickup = new GameObject("Arme_Au_Sol");
            pickup.transform.SetParent(root.transform, false);
            pickup.transform.position = new Vector3(82f, PlateauTop + 0.4f, 0f);
            var box = pickup.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.6f, 1.6f);
            box.offset = new Vector2(0f, 0.4f);
            var weaponPickup = pickup.AddComponent<WeaponPickup>();
            var pickupSo = new SerializedObject(weaponPickup);
            pickupSo.FindProperty("_step").objectReferenceValue = pickupStep;
            pickupSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TutorialPromptTrigger AddStep(Transform parent, string name, string prompt, TutorialGoal goal,
            Rect zone, float value = 2f, Transform goalPoint = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(zone.center.x, zone.center.y, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = zone.size;
            var trigger = go.AddComponent<TutorialPromptTrigger>();
            var so = new SerializedObject(trigger);
            so.FindProperty("_prompt").stringValue = prompt;
            so.FindProperty("_goal").enumValueIndex = (int)goal;
            so.FindProperty("_value").floatValue = value;
            so.FindProperty("_goalPoint").objectReferenceValue = goalPoint;
            so.ApplyModifiedPropertiesWithoutUndo();
            return trigger;
        }

        private static Transform AddPoint(Transform parent, string name, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        private static void AddCheckpoint(GameObject template, Transform parent, int index, Vector2 position)
        {
            GameObject checkpoint = Clone(template, parent, $"Checkpoint_{index}");
            checkpoint.transform.position = position;
            var so = new SerializedObject(checkpoint.GetComponent<Checkpoint>());
            so.FindProperty("_index").intValue = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Planche : tuiles pour le visuel, collider traversable (copie de ceux du niveau) pour la physique.
        private static void AddPlank(Tilemap tilemap, TileBase tile, GameObject template, int xMin, int xMax, int y)
        {
            Fill(tilemap, tile, xMin, y, xMax, y);
            GameObject plank = Clone(template, Find("OneWayPlatforms"), "Plank_OneWay");
            int width = xMax - xMin + 1;
            var box = plank.GetComponent<BoxCollider2D>();
            // Comme dans le niveau : collider de 0,4 m dont le dessus affleure le haut de la case.
            plank.transform.position = new Vector3(xMin + width * 0.5f, y + 1f - box.size.y * 0.5f - box.offset.y, 0f);
            box.size = new Vector2(width, box.size.y);
        }

        private static void SetBool(Object target, string property, bool value)
        {
            if (target == null)
            {
                Debug.LogWarning($"[Tutoriel] Composant introuvable pour {property}.");
                return;
            }

            var so = new SerializedObject(target);
            so.FindProperty(property).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            scenes.RemoveAll(s => s.path == ScenePath);
            // Juste après le menu principal.
            int menu = scenes.FindIndex(s => s.path.EndsWith("MainMenu.unity"));
            scenes.Insert(menu >= 0 ? menu + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static TileBase FirstTile(Tilemap tilemap, string name)
        {
            foreach (Vector3Int position in tilemap.cellBounds.allPositionsWithin)
            {
                TileBase tile = tilemap.GetTile(position);
                if (tile != null && (name == null || tile.name == name))
                {
                    return tile;
                }
            }

            Debug.LogError($"[Tutoriel] Tuile {name ?? "(quelconque)"} introuvable dans {tilemap.name}.");
            return null;
        }

        private static void Fill(Tilemap tilemap, TileBase tile, int xMin, int yMin, int xMax, int yMax)
        {
            for (int x = xMin; x <= xMax; x++)
            {
                for (int y = yMin; y <= yMax; y++)
                {
                    tilemap.SetTile(new Vector3Int(x, y, 0), tile);
                }
            }
        }

        private static void Clear(Tilemap tilemap, int xMin, int yMin, int xMax, int yMax)
        {
            Fill(tilemap, null, xMin, yMin, xMax, yMax);
        }

        private static GameObject Clone(GameObject template, Transform parent, string name)
        {
            GameObject instance = Object.Instantiate(template, parent);
            instance.name = name;
            instance.SetActive(true);
            return instance;
        }

        private static GameObject Detach(GameObject go)
        {
            go.transform.SetParent(null, true);
            go.SetActive(false);
            return go;
        }

        private static void DestroyChildren(Transform parent, string keep = null)
        {
            foreach (Transform child in parent.Cast<Transform>().ToList())
            {
                if (child.name != keep)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static Transform Find(string path)
        {
            GameObject go = GameObject.Find(path);
            if (go == null)
            {
                throw new System.InvalidOperationException($"[Tutoriel] Objet introuvable dans {SourceScene} : {path}");
            }

            return go.transform;
        }
    }
}

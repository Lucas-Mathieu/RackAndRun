using System;
using System.Collections.Generic;
using System.IO;
using RackAndRun.CameraSystem;
using RackAndRun.Combat;
using RackAndRun.Level;
using RackAndRun.Player;
using RackAndRun.UI;
using RackAndRun.Visuals;
using RackAndRun.Weapon;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Assemble les scènes démo : une map de la jungle + le soldat piloté par le PlayerController + les ennemis.
    /// Les démos manquantes ou d'une version antérieure du générateur sont générées automatiquement au chargement
    /// de l'éditeur, puis à la demande via Tools > Rack &amp; Run > Build Demo Scenes.
    ///
    /// Chaque scène démo est une copie du fichier de sa map, complétée puis enregistrée : les scènes des maps ne sont
    /// jamais modifiées. Relancer le menu après un changement de map met la démo à jour (les réglages faits à la main
    /// dans une scène démo sont alors écrasés).
    ///
    /// Ce que le générateur branche : layer Ground sur les colliders solides, géométrie de collision du terrain
    /// (vide dans les fichiers des maps), planches one-way, joueur (soldat +
    /// contrôleur + tir placeholder), caméra de suivi bornée à la map, ennemis posés sur le terrain, zones mortelles
    /// (eau), zone de chute sous la map, épines et rebond des champignons, ennemis des cachettes (trappes, tunnels),
    /// checkpoint au milieu du niveau et session de niveau (vies, reprise au checkpoint).
    /// Ce qu'il ne branche pas, faute de code gameplay : rondins qui s'effondrent et fin de niveau.
    /// </summary>
    [InitializeOnLoad]
    public static class DemoSceneBuilder
    {
        // À incrémenter quand le contenu généré change : les démos d'une version antérieure sont régénérées
        // automatiquement au chargement de l'éditeur. La version est portée par un objet marqueur dans la scène.
        private const int BuilderVersion = 24;
        private static readonly string VersionMarkerName = $"DemoBuildInfo (v{BuilderVersion})";
        private static readonly string AutoBuildSessionKey = $"RackAndRun.DemoSceneBuilder.AutoBuildTried.v{BuilderVersion}";

        private const string SoldierPrefabPath = "Assets/Art/Characters/Player/Soldier.prefab";
        private const string EnemyFolder = "Assets/Art/Characters/Enemies";
        private const string BulletPrefabPath = "Assets/Prefabs/Placeholders/PlaceholderBullet.prefab";
        private const string GroundLayerName = "Ground";
        private const string EnemyLayerName = "Enemy";
        private const string Infantry = "Infantry";
        private const string Cafard = "Cafard";
        private const string Heavy = "Heavy";
        private const string Support = "Support";
        private const string TunnelAmbusher = "TunnelAmbusher";
        private const string JungleProps = "Assets/Jungle/Art/Props/";
        private const string WaterProps = "Assets/Water/Art/Props/";
        // Distance maximale entre le point demandé et un checkpoint de la map pour le reprendre (sinon un nouveau est posé).
        private const float CheckpointSearchRadius = 8f;

        // Les limites des maps sont calées sur la cible 1920x1080.
        private const float TargetAspect = 16f / 9f;

        // Personnages devant le terrain (5) et les planches (6), derrière les plantes de premier plan (8).
        private const int CharacterSortingOrder = 7;

        // Le pivot du soldat est aux pieds. Caméra centrée à peine au-dessus des pieds (6 unités visibles en dessous)
        // pour voir les plateformes plus bas ; la zone morte haute est réduite d'autant pour que la tête du soldat
        // (1,8 au-dessus des pieds) reste sous le bord haut de l'écran (6,75 + 0,75 au-dessus du niveau de référence).
        private const float CameraVerticalOffset = 0.75f;
        private const float CameraDeadZoneUp = 5.1f;

        // Plateau de l'arme (3D) : très loin sous les maps, hors de portée de la caméra de jeu.
        private static readonly Vector3 WeaponStagePosition = new Vector3(0f, -500f, 0f);
        private static readonly Vector2 StandingMuzzleOffset = new Vector2(0f, 1.25f);
        private static readonly Vector2 CrouchingMuzzleOffset = new Vector2(0f, 0.55f);

        // Épines : chaque piqûre retire la moitié de la vie maximale (dégâts répétés tant qu'on reste dedans).
        private const float ThornDamage = 1f;
        private const float ThornMaxHealthFraction = 0.5f;
        private const float ThornInterval = 0.75f;
        private const float ThornZoneInset = 0.3f;

        // Épaisseur du collider d'une planche one-way, calé sur le dessus de ses cases.
        private const float PlankThickness = 0.4f;

        // Zone de chute : sous le bas de l'écran le plus bas que la caméra peut montrer.
        private const float FallZoneMargin = 1.5f;
        private const float FallZoneHeight = 10f;
        private const float FallZoneSideExtra = 30f;

        private const string MushroomSquashSpritePath = "Assets/Jungle/Art/Props/Mushroom_Squash.png";

        private readonly struct Spawn
        {
            public readonly string Prefab;
            public readonly float X;
            public readonly float HintY;

            public Spawn(string prefab, float x, float hintY)
            {
                Prefab = prefab;
                X = x;
                HintY = hintY;
            }
        }

        private sealed class DemoDefinition
        {
            public string SourcePath;
            public string OutputPath;
            public Vector2 PlayerSpawn;
            // Arme imposée par la démo (nom de son prefab). Le tiroir de debug du HUD permet d'en changer pour tester.
            public string WeaponPrefab;
            public Spawn[] Enemies;
            // Ennemi placé dans les trappes vides de la map (trous camouflés EnemyHideout). Null = trappes laissées vides.
            public string TrapdoorEnemy;
            // Ennemis qui sortent, l'un après l'autre, des entrées de tunnel vides de la map (cachettes « Ambush »).
            public string[] TunnelEnemies;
            // Checkpoint du milieu du niveau : celui de la map le plus proche de ce point, ou un nouveau posé au sol ici.
            public Vector2? Checkpoint;
        }

        // Positions : x libre, la hauteur n'est qu'un repère (le générateur pose les pieds sur le terrain juste en dessous).
        private static readonly DemoDefinition[] Demos =
        {
            new DemoDefinition
            {
                SourcePath = "Assets/Scenes/JungleMap.unity",
                OutputPath = "Assets/Scenes/Demo_JungleMap.unity",
                PlayerSpawn = new Vector2(-7f, -4f),
                WeaponPrefab = "M16A3",
                // Totem de la map à mi-parcours (départ x = -7, temple x = 160).
                Checkpoint = new Vector2(75.5f, 0f),
                Enemies = new[]
                {
                    // Salle 1 : départ.
                    new Spawn(Cafard, 2f, -4f),
                    new Spawn(Infantry, 4.5f, 2f),
                    new Spawn(Infantry, 12f, -3f),
                    new Spawn(Support, 16f, -3f),
                    new Spawn(Cafard, 20f, -3f),
                    new Spawn(Infantry, 23f, -3f),
                    // Salle 3 : rive avant le grand mur. Trois ennemis espacés : le joueur arrive par les piliers
                    // au-dessus des épines, sans abri, et un groupe serré au bord de la fosse s'y gêne.
                    new Spawn(Infantry, 51f, -2f),
                    new Spawn(Heavy, 55f, -2f),
                    new Spawn(Infantry, 59f, -2f),
                    // Au-delà du grand mur (atteignable une fois le rebond des champignons codé).
                    new Spawn(Infantry, 64f, 5f),
                    new Spawn(Cafard, 72f, 0f),
                    new Spawn(Infantry, 72f, 7f),
                    new Spawn(Infantry, 98f, 0f),
                    new Spawn(Support, 99f, 0f),
                    new Spawn(Cafard, 100f, 0f),
                    new Spawn(Infantry, 120f, 13f),
                    new Spawn(Infantry, 156f, 0f),
                    new Spawn(Heavy, 160f, 0f),
                    new Spawn(Infantry, 164f, 0f),
                },
            },
            new DemoDefinition
            {
                SourcePath = "Assets/Scenes/JungleMap_Demo.unity",
                OutputPath = "Assets/Scenes/Demo_JungleMapDemo.unity",
                PlayerSpawn = new Vector2(-2f, -4f),
                WeaponPrefab = "M590",
                Checkpoint = new Vector2(41f, -2f),
                Enemies = new[]
                {
                    new Spawn(Cafard, 8f, -4f),
                    new Spawn(Infantry, 14f, -4f),
                    new Spawn(Infantry, 18.5f, -1f),
                    new Spawn(Cafard, 27f, -4f),
                    new Spawn(Support, 30f, -4f),
                    new Spawn(Infantry, 35f, 2f),
                    new Spawn(Cafard, 38f, -4f),
                    new Spawn(Infantry, 44f, -2f),
                    new Spawn(Cafard, 49f, -4f),
                    new Spawn(Infantry, 53f, 0f),
                    new Spawn(Cafard, 65f, -4f),
                    new Spawn(Infantry, 70f, 1f),
                    new Spawn(Cafard, 74f, -4f),
                    new Spawn(Infantry, 80f, -4f),
                    new Spawn(Heavy, 83f, -4f),
                    new Spawn(Infantry, 86f, -4f),
                },
            },
            new DemoDefinition
            {
                // Niveau souterrain « La Mine oubliée » : les embusqués de tunnel sortent de ses trappes.
                SourcePath = "Assets/Scenes/UndergroundMap.unity",
                OutputPath = "Assets/Scenes/Demo_UndergroundMap.unity",
                PlayerSpawn = new Vector2(3f, 2f),
                WeaponPrefab = "Glock17",
                Enemies = new[]
                {
                    // 1 · Entrée de la mine (sol en y = 1).
                    new Spawn(Cafard, 9f, 1f),
                    new Spawn(Infantry, 13f, 1f),
                    // 2 · Grotte de cristaux : marches de plus en plus hautes.
                    new Spawn(Infantry, 30f, 1f),
                    new Spawn(Cafard, 34f, 2f),
                    new Spawn(Infantry, 40f, 4f),
                    // 3 · Donjon : le frelon survole la fosse à piques, un tireur garde la sortie.
                    new Spawn(Support, 63f, 6f),
                    new Spawn(Infantry, 73f, 6f),
                    // 4 · Cœur de magma : le lourd attend sur la sortie.
                    new Spawn(Heavy, 100f, 6f),
                },
                TrapdoorEnemy = TunnelAmbusher,
                TunnelEnemies = new[] { Infantry, Cafard },
                // Rebord d'entrée du donjon, au milieu des quatre zones.
                Checkpoint = new Vector2(53.5f, 6f),
            },
            // Niveau eau « Remontée du puits » : on monte de y = 0 au sanctuaire (y = 108). Ennemis sur les paliers,
            // à l'écart des checkpoints, des geysers et des méduses-champignons. Les ennemis y portent masque et tuba
            // (DivingGear, posé dans la map).
            new DemoDefinition
            {
                SourcePath = "Assets/Scenes/WaterMap.unity",
                OutputPath = "Assets/Scenes/Demo_WaterMap.unity",
                PlayerSpawn = new Vector2(3f, 2f),
                WeaponPrefab = "Glock17",
                Enemies = new[]
                {
                    new Spawn(Cafard, 15.5f, 2f),
                    new Spawn(Infantry, 25.5f, 6f),
                    new Spawn(Infantry, 6.5f, 13f),
                    new Spawn(Cafard, 12f, 25f),
                    // Sur une planche one-way (hors du terrain solide) : posé directement sur son dessus.
                    new Spawn(Infantry, 20f, 26.02f),
                    new Spawn(Support, 12f, 35f),
                    new Spawn(Heavy, 27f, 54f),
                    new Spawn(Infantry, 3f, 59f),
                    new Spawn(Cafard, 12f, 62.02f),
                    new Spawn(Infantry, 25.5f, 78.02f),
                    new Spawn(Support, 13f, 88f),
                    new Spawn(Heavy, 15f, 102f),
                    new Spawn(Infantry, 19.5f, 104.02f),
                },
                // Coquillage du 3e étage (plateformes à bulles), à mi-hauteur du puits.
                Checkpoint = new Vector2(24f, 53f),
            },
        };

        static DemoSceneBuilder()
        {
            if (Application.isBatchMode || SessionState.GetBool(AutoBuildSessionKey, false) || AllDemosUpToDate())
            {
                return;
            }

            EditorApplication.delayCall += TryAutoBuild;
        }

        /// <summary>
        /// Génération automatique des démos manquantes ou périmées.
        /// Une seule tentative par session : en cas d'échec, le menu reste disponible.
        /// </summary>
        private static void TryAutoBuild()
        {
            if (AllDemosUpToDate())
            {
                return;
            }

            // En Play mode on ne touche à aucune scène : on réessaie au retour en mode édition.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged += RetryAfterPlayMode;
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryAutoBuild;
                return;
            }

            SessionState.SetBool(AutoBuildSessionKey, true);
            try
            {
                AutoBuild();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Debug.LogWarning("[RackAndRun] Génération automatique des scènes démo impossible. " +
                                 "Lance-la à la main : Tools > Rack & Run > Build Demo Scenes.");
            }
        }

        /// <summary>
        /// Une démo périmée ouverte dans l'éditeur ne peut pas être régénérée sur place. Si elle est la seule scène
        /// ouverte et que rien n'est à enregistrer, on passe sur sa map le temps de la génération puis on la rouvre.
        /// </summary>
        private static void AutoBuild()
        {
            string reopenPath = null;
            foreach (DemoDefinition demo in Demos)
            {
                if (!IsSceneLoaded(demo.OutputPath) || IsUpToDate(demo) || !File.Exists(demo.SourcePath))
                {
                    continue;
                }

                if (SceneManager.sceneCount > 1 || SceneManager.GetActiveScene().isDirty)
                {
                    Debug.LogWarning($"[RackAndRun] {demo.OutputPath} est ouverte et doit être régénérée : " +
                                     "Tools > Rack & Run > Build Demo Scenes.");
                }
                else
                {
                    reopenPath = demo.OutputPath;
                    EditorSceneManager.OpenScene(demo.SourcePath, OpenSceneMode.Single);
                }
                break;
            }

            BuildAll(true);

            if (reopenPath != null)
            {
                EditorSceneManager.OpenScene(reopenPath, OpenSceneMode.Single);
            }
        }

        private static void RetryAfterPlayMode(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            EditorApplication.playModeStateChanged -= RetryAfterPlayMode;
            EditorApplication.delayCall += TryAutoBuild;
        }

        [MenuItem("Tools/Rack & Run/Build Demo Scenes")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Rack & Run", "Quitte le Play mode avant de générer les scènes démo.", "OK");
                return;
            }

            var existing = new List<string>();
            foreach (DemoDefinition demo in Demos)
            {
                if (File.Exists(demo.OutputPath))
                {
                    existing.Add(demo.OutputPath);
                }
            }

            if (existing.Count > 0 && !EditorUtility.DisplayDialog("Rack & Run",
                    "Ces scènes démo existent déjà :\n" + string.Join("\n", existing) +
                    "\n\nLes régénérer écrase leur contenu (réglages faits dans l'Inspector compris).",
                    "Régénérer", "Annuler"))
            {
                return;
            }

            // Une démo ouverte ne peut pas être régénérée sur place, et la première démo est ouverte à la fin :
            // on propose d'abord d'enregistrer les scènes en cours.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            foreach (DemoDefinition demo in Demos)
            {
                if (IsSceneLoaded(demo.OutputPath) && File.Exists(demo.SourcePath))
                {
                    EditorSceneManager.OpenScene(demo.SourcePath, OpenSceneMode.Single);
                    break;
                }
            }

            string firstBuilt = BuildAll(false);
            if (firstBuilt != null)
            {
                EditorSceneManager.OpenScene(firstBuilt, OpenSceneMode.Single);
            }
        }

        /// <summary>
        /// Génère les scènes démo sans poser de question et renvoie le chemin de la première générée (null si aucune).
        /// Avec <paramref name="onlyOutdated"/>, les démos déjà à la version du générateur sont laissées telles quelles.
        /// Les scènes ouvertes dans l'éditeur ne sont pas modifiées.
        /// </summary>
        public static string BuildAll(bool onlyOutdated)
        {
            int groundLayer = LayerMask.NameToLayer(GroundLayerName);
            int enemyLayer = LayerMask.NameToLayer(EnemyLayerName);
            if (groundLayer < 0 || enemyLayer < 0)
            {
                Debug.LogError($"[RackAndRun] Layers \"{GroundLayerName}\" et \"{EnemyLayerName}\" requis " +
                               "(Project Settings > Tags and Layers). Scènes démo non générées.");
                return null;
            }

            var soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefabPath);
            var bulletPrefab = AssetDatabase.LoadAssetAtPath<PlaceholderProjectile>(BulletPrefabPath);
            if (soldierPrefab == null || bulletPrefab == null)
            {
                Debug.LogError($"[RackAndRun] Prefab manquant : {SoldierPrefabPath} (menu RackAndRun > Generate Soldier Model) " +
                               $"ou {BulletPrefabPath} (menu Tools > Créer scène de test). Scènes démo non générées.");
                return null;
            }

            string firstBuilt = null;
            foreach (DemoDefinition demo in Demos)
            {
                if (onlyOutdated && IsUpToDate(demo))
                {
                    continue;
                }

                if (!File.Exists(demo.SourcePath))
                {
                    Debug.LogWarning($"[RackAndRun] Map introuvable, démo ignorée : {demo.SourcePath}");
                    continue;
                }

                if (IsSceneLoaded(demo.OutputPath))
                {
                    Debug.LogWarning($"[RackAndRun] {demo.OutputPath} est ouverte : ferme-la ou passe par le menu pour la régénérer.");
                    continue;
                }

                if (BuildDemo(demo, soldierPrefab, bulletPrefab, groundLayer, enemyLayer))
                {
                    firstBuilt ??= demo.OutputPath;
                    Debug.Log($"[RackAndRun] Scène démo générée : {demo.OutputPath} (à partir de {demo.SourcePath})");
                }
                else
                {
                    Debug.LogError($"[RackAndRun] Enregistrement impossible : {demo.OutputPath}");
                }
            }

            return firstBuilt;
        }

        /// <summary>
        /// Copie le fichier de la map sous le nom de la démo, ouvre cette copie à côté des scènes en cours,
        /// la complète, l'enregistre et la referme. Ni la map ni les scènes ouvertes ne sont modifiées.
        /// </summary>
        private static bool BuildDemo(DemoDefinition demo, GameObject soldierPrefab, PlaceholderProjectile bulletPrefab,
            int groundLayer, int enemyLayer)
        {
            // Le .meta d'une démo existante est gardé : son GUID ne change pas d'une génération à l'autre.
            File.Copy(demo.SourcePath, demo.OutputPath, true);
            AssetDatabase.ImportAsset(demo.OutputPath, ImportAssetOptions.ForceSynchronousImport);

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(demo.OutputPath, OpenSceneMode.Additive);
            try
            {
                // Les objets créés par script vont dans la scène active.
                SceneManager.SetActiveScene(scene);
                Populate(scene, demo, soldierPrefab, bulletPrefab, groundLayer, enemyLayer);
                return EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }

                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool AllDemosUpToDate()
        {
            foreach (DemoDefinition demo in Demos)
            {
                if (File.Exists(demo.SourcePath) && !IsUpToDate(demo))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Une démo est à jour si son fichier contient le marqueur de la version courante du générateur.
        /// Recherche dans le texte de la scène : on n'ouvre pas la scène juste pour lire sa version.
        /// </summary>
        private static bool IsUpToDate(DemoDefinition demo)
        {
            return File.Exists(demo.OutputPath)
                   && File.ReadAllText(demo.OutputPath).Contains("m_Name: " + VersionMarkerName);
        }

        private static bool IsSceneLoaded(string path)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (string.Equals(SceneManager.GetSceneAt(i).path, path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------
        // Contenu ajouté à la copie de la map
        // ------------------------------------------------------------------

        private static void Populate(Scene scene, DemoDefinition demo, GameObject soldierPrefab,
            PlaceholderProjectile bulletPrefab, int groundLayer, int enemyLayer)
        {
            int planks = SplitOneWayTilemaps(scene);
            List<Tilemap> solidTilemaps = SetupMapColliders(scene, groundLayer);
            RegenerateTilemapColliders(scene, demo.OutputPath);
            int killZones = AddKillZones(scene);
            int thornZones = AddThornZones(scene);
            int bouncers = AddBouncers(scene);

            Camera camera = FindMainCamera(scene);
            if (camera == null)
            {
                Debug.LogError($"[RackAndRun] {demo.SourcePath} : aucune caméra taguée MainCamera, joueur non branché.");
                return;
            }

            AddFallZone(scene, camera);

            // Écran divisé : zone de l'arme à droite, plateau de l'arme loin sous le niveau.
            SplitScreenSceneBuilder.AddWeaponZone(camera, WeaponStagePosition, demo.WeaponPrefab,
                out SplitScreenLayout layout, out WeaponZoneController weaponZone);

            GameObject player = CreatePlayer(soldierPrefab, bulletPrefab, camera, groundLayer,
                ResolveGroundPosition(solidTilemaps, demo.PlayerSpawn, demo.SourcePath), layout, weaponZone);
            SetupCamera(camera, player.transform);
            int enemies = PlaceEnemies(demo, solidTilemaps, enemyLayer);
            int trapdoors = FillHideouts(scene, EnemyHideout.HideMode.PopAndDuck,
                string.IsNullOrEmpty(demo.TrapdoorEnemy) ? null : new[] { demo.TrapdoorEnemy });
            int tunnels = FillHideouts(scene, EnemyHideout.HideMode.Ambush, demo.TunnelEnemies);
            bool checkpoint = AddMiddleCheckpoint(scene, demo, solidTilemaps);

            // Vies et reprise au checkpoint.
            new GameObject("LevelSession").AddComponent<LevelSession>();

            // Viseur holographique à la place du curseur de la souris.
            var crosshair = new SerializedObject(new GameObject("Crosshair").AddComponent<CrosshairCursor>());
            crosshair.FindProperty("_layout").objectReferenceValue = layout;
            crosshair.ApplyModifiedPropertiesWithoutUndo();

            // Menu de pause (Échap).
            PauseMenuBuilder.Build();

            // Marqueur de version, lu par IsUpToDate pour savoir si la démo doit être régénérée.
            new GameObject(VersionMarkerName);

            Debug.Log($"[RackAndRun] {demo.OutputPath} : {enemies} ennemis, {trapdoors} trappes et {tunnels} tunnels occupés, checkpoint {(checkpoint ? "posé" : "absent")}, {planks} planches one-way, " +
                      $"{killZones} zones mortelles, {thornZones} zones d'épines, {bouncers} champignons.");
        }

        /// <summary>
        /// Les planches de la map forment un seul collider composite pour tout le niveau. Le PlayerController attend
        /// un collider par plateforme (il compare ses pieds au haut du collider) : on crée donc un collider one-way
        /// par rangée de planches contiguës et on coupe ceux de la tilemap, qui ne sert plus qu'à l'affichage.
        /// </summary>
        private static int SplitOneWayTilemaps(Scene scene)
        {
            int count = 0;
            Transform parent = null;

            foreach (Tilemap tilemap in FindAll<Tilemap>(scene))
            {
                if (!tilemap.TryGetComponent(out PlatformEffector2D sourceEffector))
                {
                    continue;
                }

                foreach (Vector3Int run in FindHorizontalRuns(tilemap))
                {
                    if (parent == null)
                    {
                        parent = new GameObject("OneWayPlatforms").transform;
                    }

                    // run : x de début, x de fin, y de la rangée.
                    Vector3 topLeft = tilemap.CellToWorld(new Vector3Int(run.x, run.z + 1, 0));
                    Vector3 topRight = tilemap.CellToWorld(new Vector3Int(run.y + 1, run.z + 1, 0));

                    var go = new GameObject("Plank_OneWay");
                    go.transform.SetParent(parent, false);
                    go.transform.position = new Vector3((topLeft.x + topRight.x) * 0.5f, topLeft.y - PlankThickness * 0.5f, 0f);

                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(topRight.x - topLeft.x, PlankThickness);
                    box.usedByEffector = true;

                    var effector = go.AddComponent<PlatformEffector2D>();
                    effector.useOneWay = true;
                    effector.surfaceArc = sourceEffector.surfaceArc;
                    effector.useColliderMask = false;
                    count++;
                }

                foreach (Collider2D collider in tilemap.GetComponents<Collider2D>())
                {
                    collider.enabled = false;
                }
                sourceEffector.enabled = false;
            }

            return count;
        }

        /// <summary>Rangées de cases contiguës d'une tilemap : (x de début, x de fin, y) dans chaque Vector3Int.</summary>
        private static List<Vector3Int> FindHorizontalRuns(Tilemap tilemap)
        {
            var runs = new List<Vector3Int>();
            BoundsInt bounds = tilemap.cellBounds;

            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                int runStart = int.MinValue;
                for (int x = bounds.xMin; x <= bounds.xMax; x++)
                {
                    bool hasTile = x < bounds.xMax && tilemap.HasTile(new Vector3Int(x, y, 0));
                    if (hasTile && runStart == int.MinValue)
                    {
                        runStart = x;
                    }
                    else if (!hasTile && runStart != int.MinValue)
                    {
                        runs.Add(new Vector3Int(runStart, x - 1, y));
                        runStart = int.MinValue;
                    }
                }
            }

            return runs;
        }

        /// <summary>
        /// Passe tous les colliders solides de la map sur le layer Ground (lu par le joueur et par ses balles)
        /// et renvoie les tilemaps de terrain plein, qui servent à poser les personnages.
        /// </summary>
        private static List<Tilemap> SetupMapColliders(Scene scene, int groundLayer)
        {
            var solidTilemaps = new List<Tilemap>();
            foreach (Collider2D collider in FindAll<Collider2D>(scene))
            {
                if (collider.isTrigger || !collider.enabled)
                {
                    continue;
                }

                collider.gameObject.layer = groundLayer;

                // Les planches one-way ne comptent pas comme terrain où poser un personnage.
                if (collider is TilemapCollider2D
                    && collider.GetComponent<PlatformEffector2D>() == null
                    && collider.TryGetComponent(out Tilemap tilemap))
                {
                    solidTilemaps.Add(tilemap);
                }
            }

            return solidTilemaps;
        }

        /// <summary>
        /// Les maps sont enregistrées avec un collider composite vide : leur générateur sauvegarde la scène avant que
        /// la tilemap ait produit ses formes, et Unity recharge ensuite cette géométrie vide telle quelle (le joueur
        /// traverse le sol). On force donc la génération ici, pour que la démo soit enregistrée avec sa vraie géométrie.
        /// </summary>
        private static void RegenerateTilemapColliders(Scene scene, string outputPath)
        {
            foreach (TilemapCollider2D tilemapCollider in FindAll<TilemapCollider2D>(scene))
            {
                if (!tilemapCollider.enabled)
                {
                    continue;
                }

                // Désactiver puis réactiver oblige la tilemap à renvoyer toutes ses formes au composite.
                tilemapCollider.enabled = false;
                tilemapCollider.enabled = true;
                tilemapCollider.ProcessTilemapChanges();

                CompositeCollider2D composite = tilemapCollider.composite;
                if (composite != null)
                {
                    composite.GenerateGeometry();
                    EditorUtility.SetDirty(composite);
                }

                int shapes = composite != null ? composite.shapeCount : tilemapCollider.shapeCount;
                if (shapes == 0)
                {
                    Debug.LogError($"[RackAndRun] {outputPath} : la tilemap \"{tilemapCollider.name}\" n'a produit " +
                                   "aucune forme de collision, les personnages vont la traverser.", tilemapCollider);
                }
            }
        }

        /// <summary>Les triggers « KillZone » posés par la map (eau) deviennent mortels.</summary>
        private static int AddKillZones(Scene scene)
        {
            int count = 0;
            foreach (Collider2D collider in FindAll<Collider2D>(scene))
            {
                if (!collider.isTrigger || !collider.name.Contains("KillZone"))
                {
                    continue;
                }

                // Les KillZone de la map sont l'eau : mort par noyade.
                ConfigureDamageZone(collider.gameObject, true, DeathType.Drowning);
                count++;
            }

            return count;
        }

        /// <summary>
        /// La tilemap « Hazards » (épines) n'a pas de collider : on crée un trigger par rangée d'épines contiguës.
        /// </summary>
        private static int AddThornZones(Scene scene)
        {
            int count = 0;
            Transform parent = null;

            foreach (Tilemap tilemap in FindAll<Tilemap>(scene))
            {
                if (tilemap.name != "Hazards")
                {
                    continue;
                }

                foreach (Vector3Int run in FindHorizontalRuns(tilemap))
                {
                    if (parent == null)
                    {
                        parent = new GameObject("ThornZones").transform;
                    }

                    CreateThornZone(parent, tilemap, run.x, run.y, run.z);
                    count++;
                }
            }

            return count;
        }

        private static void CreateThornZone(Transform parent, Tilemap tilemap, int xStart, int xEnd, int y)
        {
            Vector3 min = tilemap.CellToWorld(new Vector3Int(xStart, y, 0));
            Vector3 max = tilemap.CellToWorld(new Vector3Int(xEnd + 1, y + 1, 0));

            var go = new GameObject("Thorns_DamageZone");
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;

            // Un peu plus petit que les cases : frôler une épine ne blesse pas.
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(
                Mathf.Max(0.1f, max.x - min.x - ThornZoneInset),
                Mathf.Max(0.1f, max.y - min.y - ThornZoneInset));

            ConfigureDamageZone(go, false, ThornDeathType(tilemap.GetTile(new Vector3Int(xStart, y, 0))));
        }

        /// <summary>
        /// Tête ou pieds : on se fie au sens des épines de la case, pas au contact physique. Des épines tournées vers
        /// le bas (plafond) ne peuvent toucher que la tête ; toutes les autres (sol, parois) se prennent en tombant ou
        /// en marchant dedans. Le point de contact ou la vitesse se trompent quand on longe une rangée en sautant.
        /// </summary>
        private static DeathType ThornDeathType(TileBase tile)
        {
            return tile != null && tile.name.Contains("Down") ? DeathType.SpikesHead : DeathType.Spikes;
        }

        private static void ConfigureDamageZone(GameObject go, bool instantKill, DeathType deathType,
            bool playDeathAnimation = true)
        {
            if (!go.TryGetComponent(out DamageZone zone))
            {
                zone = go.AddComponent<DamageZone>();
            }

            var so = new SerializedObject(zone);
            so.FindProperty("_instantKill").boolValue = instantKill;
            so.FindProperty("_damage").floatValue = ThornDamage;
            so.FindProperty("_maxHealthFraction").floatValue = instantKill ? 0f : ThornMaxHealthFraction;
            so.FindProperty("_interval").floatValue = ThornInterval;
            so.FindProperty("_deathType").enumValueIndex = (int)deathType;
            so.FindProperty("_playDeathAnimation").boolValue = playDeathAnimation;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Les champignons de la map (triggers « Mushroom ») font rebondir le joueur.</summary>
        private static int AddBouncers(Scene scene)
        {
            var squashed = AssetDatabase.LoadAssetAtPath<Sprite>(MushroomSquashSpritePath);
            int count = 0;
            foreach (Collider2D collider in FindAll<Collider2D>(scene))
            {
                if (!collider.isTrigger || !collider.name.StartsWith("Mushroom", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!collider.TryGetComponent(out Bouncer bouncer))
                {
                    bouncer = collider.gameObject.AddComponent<Bouncer>();
                }

                var renderer = collider.GetComponent<SpriteRenderer>();
                var so = new SerializedObject(bouncer);
                so.FindProperty("_renderer").objectReferenceValue = renderer;
                so.FindProperty("_idleSprite").objectReferenceValue = renderer != null ? renderer.sprite : null;
                so.FindProperty("_squashedSprite").objectReferenceValue = squashed;
                so.ApplyModifiedPropertiesWithoutUndo();
                count++;
            }

            return count;
        }

        /// <summary>
        /// Trigger mortel sur toute la largeur de la map, juste sous le bas de l'écran le plus bas que la caméra peut
        /// montrer : tomber hors de l'écran tue. Sans limites de caméra, on se cale sous le plus bas des colliders.
        /// </summary>
        private static void AddFallZone(Scene scene, Camera camera)
        {
            float left, right, top;
            if (camera.TryGetComponent(out CameraController2D mapCamera))
            {
                float halfHeight = camera.orthographicSize;
                float halfWidth = halfHeight * TargetAspect;
                left = mapCamera.minX - halfWidth;
                right = mapCamera.maxX + halfWidth;
                top = mapCamera.minY - halfHeight - FallZoneMargin;
            }
            else
            {
                bool any = false;
                var bounds = new Bounds();
                foreach (Collider2D collider in FindAll<Collider2D>(scene))
                {
                    if (collider.isTrigger || !collider.enabled)
                    {
                        continue;
                    }

                    if (any)
                    {
                        bounds.Encapsulate(collider.bounds);
                    }
                    else
                    {
                        bounds = collider.bounds;
                        any = true;
                    }
                }

                if (!any)
                {
                    Debug.LogWarning("[RackAndRun] Ni limites de caméra ni colliders : pas de zone de chute.");
                    return;
                }

                left = bounds.min.x;
                right = bounds.max.x;
                top = bounds.min.y - FallZoneMargin;
            }

            left -= FallZoneSideExtra;
            right += FallZoneSideExtra;

            var go = new GameObject("Fall_KillZone");
            go.transform.position = new Vector3((left + right) * 0.5f, top - FallZoneHeight * 0.5f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(right - left, FallZoneHeight);
            // Chute dans le vide : le joueur est déjà hors de l'écran, pas d'animation, le niveau recommence aussitôt.
            ConfigureDamageZone(go, true, DeathType.Bullet, false);
        }

        /// <summary>
        /// Joueur : le soldat (collider, vie, barre de vie, état de l'arme, tag Player) reçoit le Rigidbody2D,
        /// le PlayerController et le tir placeholder. Son modèle passe sous un enfant « Visual » centré sur le collider,
        /// que le contrôleur retourne et écrase à l'accroupissement.
        /// </summary>
        private static GameObject CreatePlayer(GameObject soldierPrefab, PlaceholderProjectile bulletPrefab,
            Camera camera, int groundLayer, Vector2 feetPosition, SplitScreenLayout layout, WeaponZoneController weaponZone)
        {
            // Copie détachée du prefab : la hiérarchie doit être réorganisée, ce qu'une instance liée interdit.
            GameObject player = UnityEngine.Object.Instantiate(soldierPrefab);
            player.name = "Player";
            player.tag = "Player";
            player.transform.position = feetPosition;

            var box = player.GetComponent<BoxCollider2D>();
            var noFriction = TestSceneBuilder.GetOrCreateNoFrictionMaterial();
            box.sharedMaterial = noFriction;

            var modelParts = new List<Transform>();
            foreach (Transform child in player.transform)
            {
                modelParts.Add(child);
            }

            var visual = new GameObject("Visual").transform;
            visual.SetParent(player.transform, false);
            visual.localPosition = box.offset;
            foreach (Transform part in modelParts)
            {
                part.SetParent(visual, true);
            }

            SetSortingOrder(player);

            var rb = player.AddComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sharedMaterial = noFriction;

            var controller = player.AddComponent<PlayerController>();
            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("_groundLayer").intValue = 1 << groundLayer;
            controllerSo.FindProperty("_visual").objectReferenceValue = visual;
            controllerSo.FindProperty("_moveAction").objectReferenceValue = TestSceneBuilder.FindActionReference("Player", "Move");
            controllerSo.FindProperty("_jumpAction").objectReferenceValue = TestSceneBuilder.FindActionReference("Player", "Jump");
            controllerSo.FindProperty("_crouchAction").objectReferenceValue = TestSceneBuilder.FindActionReference("Player", "Crouch");
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            // Invulnérabilité et clignotement après un dégât.
            var invincibility = new SerializedObject(player.AddComponent<DamageInvincibility>());
            invincibility.FindProperty("_visual").objectReferenceValue = visual;
            invincibility.ApplyModifiedPropertiesWithoutUndo();

            // Animations de course et d'accroupissement, sur le modèle placé sous « Visual ».
            var animatorSo = new SerializedObject(player.AddComponent<SoldierAnimator>());
            animatorSo.FindProperty("_visual").objectReferenceValue = visual;
            animatorSo.ApplyModifiedPropertiesWithoutUndo();

            // Arme en main : celle de la zone d'arme, orientée vers le viseur.
            if (!player.TryGetComponent(out HeldWeaponVisual heldWeapon))
            {
                heldWeapon = player.AddComponent<HeldWeaponVisual>();
            }

            var heldWeaponSo = new SerializedObject(heldWeapon);
            heldWeaponSo.FindProperty("_weaponZone").objectReferenceValue = weaponZone;
            heldWeaponSo.ApplyModifiedPropertiesWithoutUndo();

            // Tir avec l'arme de la zone d'arme : un projectile ne part que si l'arme tire réellement.
            var shooter = player.AddComponent<WeaponShooter>();
            var shooterSo = new SerializedObject(shooter);
            shooterSo.FindProperty("_layout").objectReferenceValue = layout;
            shooterSo.FindProperty("_weaponZone").objectReferenceValue = weaponZone;
            shooterSo.FindProperty("_attackAction").objectReferenceValue = TestSceneBuilder.FindActionReference("Player", "Attack");
            shooterSo.FindProperty("_projectilePrefab").objectReferenceValue = bulletPrefab;
            shooterSo.FindProperty("_standingMuzzleOffset").vector2Value = StandingMuzzleOffset;
            shooterSo.FindProperty("_crouchingMuzzleOffset").vector2Value = CrouchingMuzzleOffset;
            shooterSo.FindProperty("_camera").objectReferenceValue = camera;
            shooterSo.FindProperty("_playerController").objectReferenceValue = controller;
            shooterSo.ApplyModifiedPropertiesWithoutUndo();

            // L'IA ennemie lit l'état de l'arme sur le joueur.
            if (!player.TryGetComponent(out WeaponStatus status))
            {
                status = player.AddComponent<WeaponStatus>();
            }

            var statusSo = new SerializedObject(status);
            statusSo.FindProperty("_weaponZone").objectReferenceValue = weaponZone;
            statusSo.ApplyModifiedPropertiesWithoutUndo();

            // Mort : Animator des animations de mort (éteint tant qu'il vit) et PlayerHealth, qui recharge le niveau.
            PlayerDeathAnimationBuilder.SetupPlayer(player);

            return player;
        }

        /// <summary>
        /// Remplace la caméra libre de la map par la caméra de suivi du joueur, bornée aux mêmes limites.
        /// La map exprime ses limites sur le centre de la caméra, la caméra de suivi sur la zone visible.
        /// </summary>
        private static void SetupCamera(Camera camera, Transform player)
        {
            bool hasLimits = false;
            Vector2 boundsMin = Vector2.zero;
            Vector2 boundsMax = Vector2.zero;

            if (camera.TryGetComponent(out CameraController2D mapCamera))
            {
                float halfHeight = camera.orthographicSize;
                float halfWidth = halfHeight * TargetAspect;
                boundsMin = new Vector2(mapCamera.minX - halfWidth, mapCamera.minY - halfHeight);
                boundsMax = new Vector2(mapCamera.maxX + halfWidth, mapCamera.maxY + halfHeight);
                hasLimits = true;

                // Deux scripts ne peuvent pas piloter la même caméra.
                UnityEngine.Object.DestroyImmediate(mapCamera);
            }

            // Rendu net des personnages 3D : pas d'adoucissement de leurs bords (MSAA), et agrandissement final
            // en Point plutôt qu'en RetroAA, qui fait baver les pixels quand l'image défile.
            camera.allowMSAA = false;
            if (camera.TryGetComponent(out UnityEngine.Rendering.Universal.PixelPerfectCamera pixelPerfect))
            {
                var pixelPerfectSo = new SerializedObject(pixelPerfect);
                SerializedProperty filter = pixelPerfectSo.FindProperty("m_FilterMode");
                filter.enumValueIndex = Array.IndexOf(filter.enumNames, "Point");
                pixelPerfectSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (!camera.TryGetComponent(out PlaceholderCameraFollow follow))
            {
                follow = camera.gameObject.AddComponent<PlaceholderCameraFollow>();
            }

            var so = new SerializedObject(follow);
            so.FindProperty("_target").objectReferenceValue = player;
            so.FindProperty("_verticalOffset").floatValue = CameraVerticalOffset;
            so.FindProperty("_verticalDeadZoneUp").floatValue = CameraDeadZoneUp;
            so.FindProperty("_useBounds").boolValue = hasLimits;
            if (hasLimits)
            {
                so.FindProperty("_boundsMin").vector2Value = boundsMin;
                so.FindProperty("_boundsMax").vector2Value = boundsMax;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static int PlaceEnemies(DemoDefinition demo, List<Tilemap> solidTilemaps, int enemyLayer)
        {
            // Les prefabs d'ennemis absents (nouveaux types) sont créés ; ceux déjà réglés ne sont pas touchés.
            EnemyPrefabBuilder.GenerateMissing();

            var parent = new GameObject("Enemies").transform;
            int count = 0;

            foreach (Spawn spawn in demo.Enemies)
            {
                string path = $"{EnemyFolder}/{spawn.Prefab}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning($"[RackAndRun] Prefab d'ennemi introuvable, ignoré : {path} (menu RackAndRun > Generate Enemy Prefabs).");
                    continue;
                }

                var enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                enemy.transform.position = ResolveGroundPosition(solidTilemaps, new Vector2(spawn.X, spawn.HintY), demo.SourcePath);

                // Layer Enemy sur toute la hiérarchie : c'est lui que touchent les balles du joueur.
                foreach (Transform part in enemy.GetComponentsInChildren<Transform>(true))
                {
                    part.gameObject.layer = enemyLayer;
                }

                SetSortingOrder(enemy);
                count++;
            }

            return count;
        }

        /// <summary>
        /// Met les ennemis de la démo dans chaque cachette vide de ce type (trappes : trous camouflés ; tunnels :
        /// entrées de tunnel). La cachette les crée au lancement, cachés, et les fait sortir quand le joueur approche.
        /// </summary>
        private static int FillHideouts(Scene scene, EnemyHideout.HideMode mode, string[] enemyNames)
        {
            if (enemyNames == null || enemyNames.Length == 0)
            {
                return 0;
            }

            var prefabs = new List<GameObject>();
            foreach (string enemyName in enemyNames)
            {
                string path = $"{EnemyFolder}/{enemyName}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning($"[RackAndRun] Prefab d'ennemi introuvable pour les cachettes : {path}.");
                    continue;
                }

                prefabs.Add(prefab);
            }

            if (prefabs.Count == 0)
            {
                return 0;
            }

            int count = 0;
            foreach (EnemyHideout hideout in FindAll<EnemyHideout>(scene))
            {
                if (hideout.mode != mode || (hideout.enemies != null && hideout.enemies.Length > 0))
                {
                    continue;
                }

                var so = new SerializedObject(hideout);
                SerializedProperty list = so.FindProperty("enemies");
                list.arraySize = prefabs.Count;
                for (int i = 0; i < prefabs.Count; i++)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                count++;
            }

            return count;
        }

        /// <summary>
        /// Checkpoint du milieu du niveau : le checkpoint de la map le plus proche du point demandé devient actif
        /// (totem qui s'allume, coquillage qui s'ouvre). Sans checkpoint assez proche dans la map, un totem est posé au sol.
        /// </summary>
        private static bool AddMiddleCheckpoint(Scene scene, DemoDefinition demo, List<Tilemap> solidTilemaps)
        {
            if (!demo.Checkpoint.HasValue)
            {
                return false;
            }

            Vector2 hint = demo.Checkpoint.Value;
            GameObject chosen = null;
            float best = CheckpointSearchRadius;
            foreach (Transform candidate in FindAll<Transform>(scene))
            {
                if (candidate.name != "Checkpoint")
                {
                    continue;
                }

                float distance = Vector2.Distance(candidate.position, hint);
                if (distance < best)
                {
                    best = distance;
                    chosen = candidate.gameObject;
                }
            }

            if (chosen == null)
            {
                chosen = new GameObject("Checkpoint");
                chosen.transform.position = ResolveGroundPosition(solidTilemaps, hint, demo.SourcePath);
                var art = chosen.AddComponent<SpriteRenderer>();
                art.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(JungleProps + "Totem_Unlit.png");
                art.sortingOrder = 3;
            }

            if (!chosen.TryGetComponent(out Collider2D _))
            {
                var box = chosen.AddComponent<BoxCollider2D>();
                box.size = new Vector2(1f, 2f);
                box.offset = new Vector2(0f, 1f);
            }

            chosen.GetComponent<Collider2D>().isTrigger = true;

            SpriteRenderer renderer = chosen.GetComponentInChildren<SpriteRenderer>();
            bool clam = renderer != null && renderer.sprite != null && renderer.sprite.name.StartsWith("Clam");
            string folder = clam ? WaterProps : JungleProps;
            string stem = clam ? "Clam_Open_" : "Totem_Lit_";

            var checkpoint = new SerializedObject(chosen.AddComponent<Checkpoint>());
            checkpoint.FindProperty("_index").intValue = 1;
            checkpoint.FindProperty("_renderer").objectReferenceValue = renderer;
            SerializedProperty frames = checkpoint.FindProperty("_litFrames");
            frames.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                frames.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}{stem}{i}.png");
            }

            checkpoint.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        /// <summary>
        /// Pose un point sur le terrain : cherche vers le bas, depuis la hauteur indiquée, la première case pleine
        /// dont le dessus est libre. Sans terrain trouvé, la position indiquée est gardée telle quelle.
        /// </summary>
        private static Vector2 ResolveGroundPosition(List<Tilemap> solidTilemaps, Vector2 hint, string mapPath)
        {
            const int maxDepth = 16;
            const float skin = 0.02f;

            foreach (Tilemap tilemap in solidTilemaps)
            {
                Vector3Int cell = tilemap.WorldToCell(new Vector3(hint.x, hint.y + 0.5f, 0f));
                for (int depth = 0; depth < maxDepth; depth++, cell.y--)
                {
                    Vector3Int above = cell + Vector3Int.up;
                    if (tilemap.HasTile(cell) && !tilemap.HasTile(above))
                    {
                        return new Vector2(hint.x, tilemap.CellToWorld(above).y + skin);
                    }
                }
            }

            Debug.LogWarning($"[RackAndRun] {mapPath} : pas de terrain sous ({hint.x}, {hint.y}), position gardée telle quelle.");
            return hint;
        }

        /// <summary>Les personnages sont des meshes 3D : le renderer 2D les trie avec les sprites par sorting order.</summary>
        private static void SetSortingOrder(GameObject character)
        {
            foreach (Renderer renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sortingOrder = CharacterSortingOrder;
            }
        }

        private static Camera FindMainCamera(Scene scene)
        {
            foreach (Camera camera in FindAll<Camera>(scene))
            {
                if (camera.CompareTag("MainCamera"))
                {
                    return camera;
                }
            }

            return null;
        }

        private static List<T> FindAll<T>(Scene scene) where T : Component
        {
            var results = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                results.AddRange(root.GetComponentsInChildren<T>(true));
            }

            return results;
        }
    }
}

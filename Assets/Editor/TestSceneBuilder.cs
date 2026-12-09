using System.IO;
using RackAndRun.CameraSystem;
using RackAndRun.Combat;
using RackAndRun.Enemies;
using RackAndRun.Player;
using RackAndRun.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Génère une scène de test pour le contrôleur du joueur et le tir placeholder :
    /// un grand sol fermé par deux murs, des plateformes one-way, un passage bas (accroupi),
    /// un bloc, des ennemis placeholder et le joueur avec une caméra qui le suit.
    /// Menu : Tools > Créer scène de test.
    ///
    /// La scène est créée dans son propre fichier ; les autres scènes ne sont pas modifiées.
    /// </summary>
    public static class TestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/TestController.unity";
        private const string SquareSpritePath = "Assets/Art/Placeholders/Square.png";
        private const string NoFrictionMaterialPath = "Assets/Settings/Physics/PlayerNoFriction.physicsMaterial2D";
        private const string BulletPrefabPath = "Assets/Prefabs/Placeholders/PlaceholderBullet.prefab";
        private const string EnemyPrefabPath = "Assets/Prefabs/Placeholders/PlaceholderEnemy.prefab";
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";
        private const string GroundLayerName = "Ground";
        private const string EnemyLayerName = "Enemy";

        // Hauteur du dessus du sol principal : sert de référence pour placer le reste.
        private const float GroundTop = -3.5f;

        // Couleurs des placeholders.
        private static readonly Color PlayerColor = new Color(0.25f, 0.55f, 1f);
        private static readonly Color PlatformColor = new Color(1f, 0.6f, 0.15f);
        private static readonly Color GroundColor = new Color(0.25f, 0.45f, 0.2f);
        private static readonly Color SolidBlockColor = new Color(0.35f, 0.35f, 0.4f);
        private static readonly Color EnemyColor = new Color(0.85f, 0.2f, 0.2f);
        private static readonly Color BulletColor = new Color(1f, 0.9f, 0.3f);

        [MenuItem("Tools/Créer scène de test")]
        public static void CreateTestSceneFromMenu()
        {
            Build(confirmWithUser: true);
        }

        /// <summary>Construit la scène. Sans confirmation, écrase la scène existante sans poser de question.</summary>
        public static void Build(bool confirmWithUser)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Créer scène de test", "Quitte le Play mode avant de générer la scène.", "OK");
                return;
            }

            // 1. Proposer de sauvegarder la scène en cours avant d'en ouvrir une autre.
            if (confirmWithUser && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (confirmWithUser && File.Exists(ScenePath) && !EditorUtility.DisplayDialog(
                    "Créer scène de test",
                    $"La scène {ScenePath} existe déjà. La remplacer ?",
                    "Remplacer", "Annuler"))
            {
                return;
            }

            // 2. Layers et assets nécessaires.
            int groundLayer = EnsureLayer(GroundLayerName);
            int enemyLayer = EnsureLayer(EnemyLayerName);
            if (groundLayer < 0 || enemyLayer < 0)
            {
                EditorUtility.DisplayDialog("Créer scène de test",
                    "Pas assez de layers libres pour créer \"Ground\" et \"Enemy\". " +
                    "Libère un User Layer dans Project Settings > Tags and Layers.",
                    "OK");
                return;
            }

            Sprite square = GetOrCreateSquareSprite();
            PhysicsMaterial2D noFriction = GetOrCreateNoFrictionMaterial();
            PlaceholderProjectile bulletPrefab = CreateBulletPrefab(square, groundLayer, enemyLayer);
            GameObject enemyPrefab = CreateEnemyPrefab(square, enemyLayer);

            // 3. Nouvelle scène vide.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera camera = CreateCamera();
            CreateGlobalLight();
            BuildLevel(square, groundLayer);

            GameObject player = CreatePlayer(square, noFriction, groundLayer, bulletPrefab, camera);
            SetupCameraFollow(camera, player.transform);
            PlaceEnemies(enemyPrefab);

            // Viseur « + » rouge à la place du curseur de la souris.
            new GameObject("Crosshair").AddComponent<CrosshairCursor>();

            Selection.activeGameObject = player;

            // 4. Sauvegarde.
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Scène de test créée : {ScenePath}. Lance le Play mode pour tester.");
        }

        // ------------------------------------------------------------------
        // Niveau
        // ------------------------------------------------------------------

        /// <summary>
        /// Map de test d'environ 60 unités de large, de gauche à droite :
        /// départ, plateformes one-way superposées, passage bas, bloc, zone dégagée.
        /// </summary>
        private static void BuildLevel(Sprite square, int groundLayer)
        {
            var level = new GameObject("Level").transform;

            // Sol principal et murs aux extrémités pour ne pas tomber dans le vide.
            CreateBlock(level, "Ground", square, GroundColor, new Vector2(10f, GroundTop - 0.5f), new Vector2(60f, 1f), groundLayer, oneWay: false);
            CreateBlock(level, "WallLeft", square, SolidBlockColor, new Vector2(-20.5f, 2f), new Vector2(1f, 12f), groundLayer, oneWay: false);
            CreateBlock(level, "WallRight", square, SolidBlockColor, new Vector2(40.5f, 2f), new Vector2(1f, 12f), groundLayer, oneWay: false);

            // Plateformes one-way : traversables par le dessous, on en descend avec S.
            CreateBlock(level, "OneWayPlatform", square, PlatformColor, new Vector2(1f, -1.2f), new Vector2(4f, 0.3f), groundLayer, oneWay: true);
            CreateBlock(level, "OneWayPlatformHigh", square, PlatformColor, new Vector2(7f, 1.3f), new Vector2(4f, 0.3f), groundLayer, oneWay: true);

            // Passage bas : 1,2 unité de hauteur libre, on ne passe qu'accroupi (Maj).
            const float tunnelGap = 1.2f;
            CreateBlock(level, "LowCeiling", square, SolidBlockColor, new Vector2(17f, GroundTop + tunnelGap + 0.75f), new Vector2(4f, 1.5f), groundLayer, oneWay: false);

            // Bloc solide sur lequel sauter.
            CreateBlock(level, "Block", square, SolidBlockColor, new Vector2(26f, GroundTop + 0.75f), new Vector2(3f, 1.5f), groundLayer, oneWay: false);
        }

        /// <summary>Ennemis répartis sur la map (sol, plateforme haute, zone dégagée).</summary>
        private static void PlaceEnemies(GameObject enemyPrefab)
        {
            var parent = new GameObject("Enemies").transform;
            const float enemyHalfHeight = 0.7f;

            PlaceEnemy(enemyPrefab, parent, new Vector2(5f, GroundTop + enemyHalfHeight), 2.5f);
            PlaceEnemy(enemyPrefab, parent, new Vector2(7f, 1.45f + enemyHalfHeight), 1.2f);
            PlaceEnemy(enemyPrefab, parent, new Vector2(22f, GroundTop + enemyHalfHeight), 2f);
            PlaceEnemy(enemyPrefab, parent, new Vector2(33f, GroundTop + enemyHalfHeight), 3f);
            PlaceEnemy(enemyPrefab, parent, new Vector2(38f, GroundTop + enemyHalfHeight), 0f); // Cible fixe.
        }

        private static void PlaceEnemy(GameObject prefab, Transform parent, Vector2 position, float patrolDistance)
        {
            var enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            enemy.transform.position = position;

            var so = new SerializedObject(enemy.GetComponent<PlaceholderEnemy>());
            so.FindProperty("_patrolDistance").floatValue = patrolDistance;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------
        // Création des objets
        // ------------------------------------------------------------------

        private static Camera CreateCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(-4f, -1f, -10f);

            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.14f, 0.18f);

            go.AddComponent<AudioListener>();
            return camera;
        }

        private static void SetupCameraFollow(Camera camera, Transform target)
        {
            var follow = camera.gameObject.AddComponent<PlaceholderCameraFollow>();
            var so = new SerializedObject(follow);
            so.FindProperty("_target").objectReferenceValue = target;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Lumière globale 2D pour que les sprites (Sprite-Lit) soient visibles avec le renderer 2D URP.</summary>
        private static void CreateGlobalLight()
        {
            var go = new GameObject("Global Light 2D");
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
        }

        /// <summary>Crée un bloc statique (sol, mur ou plateforme) avec un sprite carré mis à l'échelle.</summary>
        private static void CreateBlock(Transform parent, string name, Sprite sprite, Color color, Vector2 position, Vector2 size, int layer, bool oneWay)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;

            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one; // Le sprite fait 1x1 unité, l'échelle donne la taille finale.

            if (oneWay)
            {
                collider.usedByEffector = true;

                var effector = go.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.surfaceArc = 180f;
                effector.useColliderMask = false; // S'applique à tous les objets.
            }
        }

        /// <summary>
        /// Joueur : racine physique (Rigidbody2D + collider + PlayerController + tir placeholder)
        /// et un enfant « Visual » qui porte le sprite et sera retourné selon la direction.
        /// </summary>
        private static GameObject CreatePlayer(Sprite sprite, PhysicsMaterial2D material, int groundLayer,
            PlaceholderProjectile bulletPrefab, Camera camera)
        {
            var player = new GameObject("Player");
            player.transform.position = new Vector3(-4f, GroundTop + 0.9f, 0f);

            var rb = player.AddComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sharedMaterial = material;

            var collider = player.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.8f, 1.6f);
            collider.sharedMaterial = material;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(player.transform, false);
            visual.transform.localScale = new Vector3(0.8f, 1.6f, 1f);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = PlayerColor;
            renderer.sortingOrder = 10;

            // Petit repère « nez » pour voir le retournement du sprite.
            var nose = new GameObject("FacingMarker");
            nose.transform.SetParent(visual.transform, false);
            nose.transform.localPosition = new Vector3(0.35f, 0.25f, 0f);
            nose.transform.localScale = new Vector3(0.3f, 0.08f, 1f);
            var noseRenderer = nose.AddComponent<SpriteRenderer>();
            noseRenderer.sprite = sprite;
            noseRenderer.color = Color.white;
            noseRenderer.sortingOrder = 11;

            var controller = player.AddComponent<PlayerController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_groundLayer").intValue = 1 << groundLayer;
            so.FindProperty("_visual").objectReferenceValue = visual.transform;
            so.FindProperty("_moveAction").objectReferenceValue = FindActionReference("Player", "Move");
            so.FindProperty("_jumpAction").objectReferenceValue = FindActionReference("Player", "Jump");
            so.FindProperty("_crouchAction").objectReferenceValue = FindActionReference("Player", "Crouch");
            so.ApplyModifiedPropertiesWithoutUndo();

            var shooter = player.AddComponent<PlaceholderShooter>();
            var shooterSo = new SerializedObject(shooter);
            shooterSo.FindProperty("_attackAction").objectReferenceValue = FindActionReference("Player", "Attack");
            shooterSo.FindProperty("_projectilePrefab").objectReferenceValue = bulletPrefab;
            shooterSo.FindProperty("_camera").objectReferenceValue = camera;
            shooterSo.FindProperty("_playerController").objectReferenceValue = controller;
            shooterSo.ApplyModifiedPropertiesWithoutUndo();

            return player;
        }

        // ------------------------------------------------------------------
        // Prefabs placeholder
        // ------------------------------------------------------------------

        /// <summary>Balle : petit rectangle jaune, touche le sol et les ennemis.</summary>
        private static PlaceholderProjectile CreateBulletPrefab(Sprite sprite, int groundLayer, int enemyLayer)
        {
            var go = new GameObject("PlaceholderBullet");
            go.transform.localScale = new Vector3(0.35f, 0.12f, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = BulletColor;
            renderer.sortingOrder = 20;

            var projectile = go.AddComponent<PlaceholderProjectile>();
            var so = new SerializedObject(projectile);
            so.FindProperty("_hitLayers").intValue = (1 << groundLayer) | (1 << enemyLayer);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Rendu pixel art (traceur, flash, étincelles), couleurs par défaut du composant.
            var fx = new SerializedObject(go.AddComponent<RackAndRun.Visuals.BulletFx>());
            fx.FindProperty("_spriteMaterial").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>(EnemyPrefabBuilder.UnlitSpriteMaterialPath);
            fx.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = SaveAsPrefab(go, BulletPrefabPath);
            return prefab.GetComponent<PlaceholderProjectile>();
        }

        /// <summary>Ennemi : rectangle rouge cinématique, collider trigger, 3 PV, réapparaît après sa mort.</summary>
        private static GameObject CreateEnemyPrefab(Sprite sprite, int enemyLayer)
        {
            var go = new GameObject("PlaceholderEnemy") { layer = enemyLayer };
            go.transform.localScale = new Vector3(0.8f, 1.4f, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = EnemyColor;
            renderer.sortingOrder = 5;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;

            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one;
            collider.isTrigger = true; // Ne bloque pas le joueur : c'est une simple cible.

            go.AddComponent<Health>();

            var enemy = go.AddComponent<PlaceholderEnemy>();
            var so = new SerializedObject(enemy);
            so.FindProperty("_renderer").objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAsPrefab(go, EnemyPrefabPath);
        }

        /// <summary>Enregistre (ou remplace) un prefab puis détruit l'objet temporaire.</summary>
        private static GameObject SaveAsPrefab(GameObject go, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);

            // On recharge l'asset depuis le disque : quand un prefab existant est remplacé,
            // l'objet renvoyé par SaveAsPrefabAsset peut ne plus être une référence valide.
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        // ------------------------------------------------------------------
        // Assets et réglages du projet
        // ------------------------------------------------------------------

        /// <summary>Retourne l'index du layer, en le créant dans le premier User Layer libre si besoin.</summary>
        private static int EnsureLayer(string layerName)
        {
            int existing = LayerMask.NameToLayer(layerName);
            if (existing >= 0)
            {
                return existing;
            }

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");

            // Les layers 0 à 7 sont réservés par Unity.
            for (int i = 8; i < layers.arraySize; i++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(layer.stringValue))
                {
                    layer.stringValue = layerName;
                    tagManager.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log($"Layer \"{layerName}\" créé à l'index {i}.");
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Crée (une seule fois) une texture blanche 4x4 importée en sprite de 1 unité.</summary>
        private static Sprite GetOrCreateSquareSprite()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
            if (sprite != null)
            {
                return sprite;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(SquareSpritePath));

            const int size = 4;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, 255);
            }
            texture.SetPixels32(pixels);
            File.WriteAllBytes(SquareSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(SquareSpritePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SquareSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size; // 4 px = 1 unité.
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
        }

        /// <summary>Matériau sans friction : évite que le joueur reste collé contre un mur ou un bord.</summary>
        internal static PhysicsMaterial2D GetOrCreateNoFrictionMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionMaterialPath);
            if (material != null)
            {
                return material;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(NoFrictionMaterialPath));
            material = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(material, NoFrictionMaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }

        /// <summary>Retrouve la référence d'action générée par l'importeur du fichier .inputactions.</summary>
        internal static InputActionReference FindActionReference(string mapName, string actionName)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(InputActionsPath))
            {
                if (asset is InputActionReference reference
                    && reference.action != null
                    && reference.action.name == actionName
                    && reference.action.actionMap != null
                    && reference.action.actionMap.name == mapName)
                {
                    return reference;
                }
            }

            Debug.LogWarning($"Action {mapName}/{actionName} introuvable : le script utilisera les actions du projet.");
            return null;
        }
    }
}

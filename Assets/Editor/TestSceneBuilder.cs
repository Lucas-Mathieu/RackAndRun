using System.IO;
using RackAndRun.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Génère une scène de test minimale pour le contrôleur du joueur :
    /// un sol solide, une plateforme one-way et le joueur.
    /// Menu : Tools > Créer scène de test.
    ///
    /// La scène est créée dans un nouveau fichier ; les scènes existantes ne sont pas modifiées.
    /// </summary>
    public static class TestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/TestController.unity";
        private const string SquareSpritePath = "Assets/Art/Placeholders/Square.png";
        private const string NoFrictionMaterialPath = "Assets/Settings/Physics/PlayerNoFriction.physicsMaterial2D";
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";
        private const string GroundLayerName = "Ground";

        // Couleurs des placeholders.
        private static readonly Color PlayerColor = new Color(0.25f, 0.55f, 1f);
        private static readonly Color PlatformColor = new Color(1f, 0.6f, 0.15f);
        private static readonly Color GroundColor = new Color(0.25f, 0.45f, 0.2f);

        [MenuItem("Tools/Créer scène de test")]
        public static void CreateTestScene()
        {
            // 1. Proposer de sauvegarder la scène en cours avant d'en ouvrir une autre.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog(
                    "Créer scène de test",
                    $"La scène {ScenePath} existe déjà. La remplacer ?",
                    "Remplacer", "Annuler"))
            {
                return;
            }

            // 2. Layer et assets nécessaires.
            int groundLayer = EnsureLayer(GroundLayerName);
            if (groundLayer < 0)
            {
                EditorUtility.DisplayDialog("Créer scène de test",
                    "Aucun layer libre pour créer \"Ground\". Libère un User Layer dans Project Settings > Tags and Layers.",
                    "OK");
                return;
            }

            Sprite square = GetOrCreateSquareSprite();
            PhysicsMaterial2D noFriction = GetOrCreateNoFrictionMaterial();

            // 3. Nouvelle scène vide.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();
            CreateGlobalLight();

            // Sol principal : solide, non traversable avec S.
            CreateBlock("Ground", square, GroundColor, new Vector2(0f, -4f), new Vector2(30f, 1f), groundLayer, oneWay: false);

            // Plateforme one-way : traversable par le dessous, on en descend avec S.
            CreateBlock("OneWayPlatform", square, PlatformColor, new Vector2(1f, -1.2f), new Vector2(4f, 0.3f), groundLayer, oneWay: true);

            GameObject player = CreatePlayer(square, noFriction, groundLayer);
            Selection.activeGameObject = player;

            // 4. Sauvegarde.
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Scène de test créée : {ScenePath}. Lance le Play mode pour tester.");
        }

        // ------------------------------------------------------------------
        // Création des objets
        // ------------------------------------------------------------------

        private static void CreateCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 0f, -10f);

            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.14f, 0.18f);

            go.AddComponent<AudioListener>();
        }

        /// <summary>Lumière globale 2D pour que les sprites (Sprite-Lit) soient visibles avec le renderer 2D URP.</summary>
        private static void CreateGlobalLight()
        {
            var go = new GameObject("Global Light 2D");
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
        }

        /// <summary>Crée un bloc statique (sol ou plateforme) avec un sprite carré mis à l'échelle.</summary>
        private static void CreateBlock(string name, Sprite sprite, Color color, Vector2 position, Vector2 size, int layer, bool oneWay)
        {
            var go = new GameObject(name) { layer = layer };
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
        /// Joueur : racine physique (Rigidbody2D + collider + PlayerController)
        /// et un enfant « Visual » qui porte le sprite et sera retourné selon la direction.
        /// </summary>
        private static GameObject CreatePlayer(Sprite sprite, PhysicsMaterial2D material, int groundLayer)
        {
            var player = new GameObject("Player");
            player.transform.position = new Vector3(-4f, -2.5f, 0f);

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

            // Branche les champs sérialisés privés via SerializedObject.
            var so = new SerializedObject(controller);
            so.FindProperty("_groundLayer").intValue = 1 << groundLayer;
            so.FindProperty("_visual").objectReferenceValue = visual.transform;
            so.FindProperty("_moveAction").objectReferenceValue = FindActionReference("Player", "Move");
            so.FindProperty("_jumpAction").objectReferenceValue = FindActionReference("Player", "Jump");
            so.FindProperty("_crouchAction").objectReferenceValue = FindActionReference("Player", "Crouch");
            so.ApplyModifiedPropertiesWithoutUndo();

            return player;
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
        private static PhysicsMaterial2D GetOrCreateNoFrictionMaterial()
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
        private static InputActionReference FindActionReference(string mapName, string actionName)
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

            Debug.LogWarning($"Action {mapName}/{actionName} introuvable : le PlayerController utilisera les actions du projet.");
            return null;
        }
    }
}

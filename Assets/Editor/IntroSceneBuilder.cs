using System.Collections.Generic;
using RackAndRun.Cinematic;
using RackAndRun.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Construit la scène de la cinématique d'ouverture (Assets/Scenes/Intro.unity), phase A : la soute de l'avion.
    /// Les soldats sont des copies du joueur de la scène source (même modèle en cubes et même style pixel art).
    /// Relancer le menu reconstruit la scène de zéro : les réglages faits à la main dans cette scène sont perdus,
    /// il vaut mieux changer les valeurs ci-dessous ou dans les composants des séquences après reconstruction.
    /// </summary>
    public static class IntroSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Intro.unity";
        // Scène d'où l'on copie le modèle du soldat (l'objet tagué Player et son enfant Visual).
        private const string SourceScene = "Assets/Scenes/Demo_JungleMap.unity";
        private const string ArtFolder = "Assets/Art/Cinematic/";
        private const string FxFolder = "Assets/Art/Characters/Enemies/Sprites/";
        private const string UnlitMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        private const float PixelsPerUnit = 16f;

        // Repères de la soute (Soute.png : 320 × 144 px, posée avec son coin bas gauche à l'origine).
        private const float FloorY = 20f / PixelsPerUnit;          // plancher, 124 px depuis le haut
        private static readonly Vector2 DoorPosition = new Vector2(271f / PixelsPerUnit, FloorY);
        private const float DoorX = 18.1f;                          // seuil de la porte, d'où l'on saute
        private const float FireX = 8.05f;                          // entre les deux banquettes

        // Soldats : abscisse, regarde à gauche, rôle.
        private enum Role { Crew, Jumper, Hero }

        private static readonly (string Name, float X, bool FaceLeft, Role Role)[] Soldiers =
        {
            ("Soldat_1", 1.6f, false, Role.Crew),
            ("Soldat_2", 3.4f, true, Role.Crew),
            ("Soldat_3", 5.2f, false, Role.Jumper),
            ("Joueur", 10.2f, false, Role.Hero),
            ("Soldat_4", 12.4f, true, Role.Jumper),
            ("Soldat_5", 14.6f, false, Role.Jumper),
        };

        [MenuItem("Tools/Rack & Run/Créer la scène Intro (cinématique)")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            ImportSprite(ArtFolder + "Soute.png", SpriteAlignment.BottomLeft);
            ImportSprite(ArtFolder + "Soute_PorteOuverte.png", SpriteAlignment.BottomLeft);
            ImportSprite(ArtFolder + "Portefeuille.png", SpriteAlignment.Center);

            Sprite hold = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Soute.png");
            Sprite openDoor = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Soute_PorteOuverte.png");
            Sprite wallet = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Portefeuille.png");
            Sprite[] fire = LoadFrames(FxFolder + "FireZone_", 4);
            Sprite[] explosion = LoadFrames(FxFolder + "Explosion_", 7);
            var material = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterial);
            if (hold == null || openDoor == null || wallet == null)
            {
                EditorUtility.DisplayDialog("Scène Intro", "Images de la soute introuvables dans " + ArtFolder, "OK");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject template = CopySoldierTemplate(scene);
            if (template == null)
            {
                EditorUtility.DisplayDialog("Scène Intro", "Joueur introuvable dans " + SourceScene + " (objet tagué Player avec un enfant Visual).", "OK");
                return;
            }

            // Caméra : même rendu pixel art que le jeu, mais plein écran (pas de zone de l'arme pendant la cinématique).
            var cameraGo = new GameObject("Camera", typeof(Camera), typeof(AudioListener));
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(7.5f, 4.5f, -10f);
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4.2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(0x1A, 0x14, 0x10, 0xFF);
            var pixelPerfect = cameraGo.AddComponent<PixelPerfectCamera>();
            SetFields(pixelPerfect, so =>
            {
                so.FindProperty("m_AssetsPPU").intValue = 16;
                so.FindProperty("m_RefResolutionX").intValue = 240;
                so.FindProperty("m_RefResolutionY").intValue = 135;
            });
            var cinematicCamera = cameraGo.AddComponent<CinematicCamera>();
            SetFields(cinematicCamera, so =>
            {
                so.FindProperty("_clampX").boolValue = true;
                so.FindProperty("_xLimits").vector2Value = new Vector2(7.5f, 12.5f);
            });

            // Décor.
            SpriteRenderer holdRenderer = CreateSprite("Soute", hold, Vector2.zero, -50, material, null);
            GameObject openDoorGo = CreateSprite("PorteOuverte", openDoor, DoorPosition, -49, material, holdRenderer.transform).gameObject;
            openDoorGo.SetActive(false);

            // Feu, explosion et fumée de l'impact (sprites existants du jeu).
            var effects = new GameObject("Effets_Impact").transform;
            GameObject fireGo = CreateAnimatedSprite("Feu", fire, 0.12f, true, new Vector2(FireX, FloorY), 6, material, effects);
            fireGo.SetActive(false);
            GameObject blastGo = CreateAnimatedSprite("Explosion", explosion, 0.08f, false, new Vector2(FireX, FloorY), 9, material, effects);
            blastGo.SetActive(false);
            Sprite[] smokeSprites = { explosion[4], explosion[5], explosion[6] };
            SmokeEmitter fireSmoke = CreateSmoke("Fumee_Feu", smokeSprites, new Vector2(FireX, FloorY + 0.6f), new Vector2(-0.5f, 1.2f), 3.5f, material, effects);
            SmokeEmitter ceilingSmoke = CreateSmoke("Fumee_Plafond", smokeSprites, new Vector2(11f, 7.6f), new Vector2(-1.2f, -0.05f), 2.5f, material, effects);

            // Soldats.
            var actorsRoot = new GameObject("Soldats").transform;
            CinematicActor hero = null;
            var crew = new List<CinematicActor>();
            var jumpers = new List<CinematicActor>();
            foreach ((string name, float x, bool faceLeft, Role role) in Soldiers)
            {
                CinematicActor actor = CreateActor(template, name, x, faceLeft, role == Role.Hero ? ActorPose.SitLookDown : ActorPose.Sit, actorsRoot);
                switch (role)
                {
                    case Role.Hero: hero = actor; break;
                    case Role.Jumper: jumpers.Add(actor); break;
                    default: crew.Add(actor); break;
                }
            }

            // Les plus proches de la porte sautent en premier.
            jumpers.Sort((a, b) => b.transform.position.x.CompareTo(a.transform.position.x));
            Object.DestroyImmediate(template);

            // Cinématique : contrôleur, surcouche d'écran et séquences.
            var root = new GameObject("Cinematique");
            var overlay = root.AddComponent<CinematicOverlay>();
            var controller = root.AddComponent<CinematicController>();

            var calm = CreateSequence<CalmSequence>("1_Calme", root.transform);
            SetFields(calm, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = cinematicCamera;
                so.FindProperty("_hero").objectReferenceValue = hero;
                so.FindProperty("_cameraStart").vector2Value = new Vector2(7.5f, 4.5f);
                so.FindProperty("_cameraEnd").vector2Value = new Vector2(10.5f, 4.5f);
                so.FindProperty("_closeUp").objectReferenceValue = wallet;
            });

            var impact = CreateSequence<ImpactSequence>("2_Impact", root.transform);
            SetFields(impact, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = cinematicCamera;
                so.FindProperty("_hero").objectReferenceValue = hero;
                SetArray(so.FindProperty("_crew"), crew.ToArray());
                SetArray(so.FindProperty("_jumpers"), jumpers.ToArray());
                so.FindProperty("_openDoor").objectReferenceValue = openDoorGo;
                so.FindProperty("_doorX").floatValue = DoorX;
                so.FindProperty("_blast").objectReferenceValue = blastGo;
                so.FindProperty("_blastDuration").floatValue = explosion.Length * 0.08f;
                SetArray(so.FindProperty("_fires"), new Object[] { fireGo });
                SetArray(so.FindProperty("_smoke"), new Object[] { fireSmoke, ceilingSmoke });
            });

            var jump = CreateSequence<JumpSequence>("3_Saut", root.transform);
            SetFields(jump, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = cinematicCamera;
                so.FindProperty("_hero").objectReferenceValue = hero;
                so.FindProperty("_doorX").floatValue = DoorX;
            });

            SetFields(controller, so =>
            {
                SetArray(so.FindProperty("_sequences"), new Object[] { calm, impact, jump });
                so.FindProperty("_overlay").objectReferenceValue = overlay;
            });

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Intro] Scène construite : " + ScenePath);
        }

        // Copie le visuel du joueur de la scène source dans la scène de destination (inactif, sert de modèle).
        private static GameObject CopySoldierTemplate(Scene destination)
        {
            Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Additive);
            GameObject copy = null;
            foreach (GameObject root in source.GetRootGameObjects())
            {
                if (!root.CompareTag("Player"))
                {
                    continue;
                }

                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    continue;
                }

                SceneManager.SetActiveScene(destination);
                copy = Object.Instantiate(visual.gameObject);
                copy.name = "Visual";
                // Instantiate garde la position monde de l'original : on reprend sa place dans le soldat.
                copy.transform.localPosition = visual.localPosition;
                copy.transform.localRotation = visual.localRotation;
                copy.transform.localScale = visual.localScale;
                SceneManager.MoveGameObjectToScene(copy, destination);
                break;
            }

            EditorSceneManager.CloseScene(source, true);
            if (copy == null)
            {
                return null;
            }

            // Contours générés par PixelArtStyle (recréés sur chaque soldat) et armes : retirés de la copie.
            var outlines = new List<GameObject>();
            foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("_Outline"))
                {
                    outlines.Add(t.gameObject);
                }
            }

            foreach (GameObject outline in outlines)
            {
                Object.DestroyImmediate(outline);
            }

            Transform weaponPivot = FindDeep(copy.transform, "WeaponPivot");
            if (weaponPivot != null)
            {
                foreach (Transform gun in weaponPivot)
                {
                    gun.gameObject.SetActive(false);
                }
            }

            copy.SetActive(false);
            return copy;
        }

        private static CinematicActor CreateActor(GameObject template, string name, float x, bool faceLeft, ActorPose pose, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(x, FloorY, 0f);
            GameObject visual = Object.Instantiate(template, root.transform);
            visual.name = "Visual";
            visual.transform.localPosition = template.transform.localPosition;
            visual.SetActive(true);
            root.AddComponent<PixelArtStyle>();
            var actor = root.AddComponent<CinematicActor>();
            SetFields(actor, so =>
            {
                so.FindProperty("_visual").objectReferenceValue = visual.transform;
                so.FindProperty("_startPose").enumValueIndex = (int)pose;
                so.FindProperty("_faceLeft").boolValue = faceLeft;
            });
            return actor;
        }

        private static T CreateSequence<T>(string name, Transform parent) where T : CinematicSequence
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        private static SpriteRenderer CreateSprite(string name, Sprite sprite, Vector2 position, int order, Material material, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            return renderer;
        }

        private static GameObject CreateAnimatedSprite(string name, Sprite[] frames, float frameDuration, bool loop, Vector2 position, int order, Material material, Transform parent)
        {
            SpriteRenderer renderer = CreateSprite(name, frames[0], position, order, material, parent);
            var player = renderer.gameObject.AddComponent<SpriteSequencePlayer>();
            SetFields(player, so =>
            {
                SetArray(so.FindProperty("_frames"), frames);
                so.FindProperty("_frameDuration").floatValue = frameDuration;
                so.FindProperty("_loop").boolValue = loop;
                so.FindProperty("_randomStart").boolValue = loop;
            });
            return renderer.gameObject;
        }

        private static SmokeEmitter CreateSmoke(string name, Sprite[] sprites, Vector2 position, Vector2 velocity, float rate, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var smoke = go.AddComponent<SmokeEmitter>();
            SetFields(smoke, so =>
            {
                SetArray(so.FindProperty("_sprites"), sprites);
                so.FindProperty("_material").objectReferenceValue = material;
                so.FindProperty("_velocity").vector2Value = velocity;
                // Les images viennent de l'explosion : teintées en gris et allégées pour ne garder que la fumée.
                so.FindProperty("_color").colorValue = new Color(0.42f, 0.40f, 0.38f, 0.55f);
                so.FindProperty("_rate").floatValue = rate;
                so.FindProperty("_scale").vector2Value = new Vector2(0.35f, 1.1f);
                so.FindProperty("_lifetime").floatValue = 2.4f;
            });
            return smoke;
        }

        private static Sprite[] LoadFrames(string prefix, int count)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(prefix + i + ".png");
            }

            return frames;
        }

        // Réglages d'import des images pixel art : 16 px par unité, pixels nets, sans compression.
        private static void ImportSprite(string path, SpriteAlignment alignment)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool changed = importer.textureType != TextureImporterType.Sprite
                           || importer.spriteImportMode != SpriteImportMode.Single
                           || !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit)
                           || importer.filterMode != FilterMode.Point
                           || importer.mipmapEnabled
                           || importer.textureCompression != TextureImporterCompression.Uncompressed
                           || settings.spriteAlignment != (int)alignment
                           || settings.spriteMeshType != SpriteMeshType.FullRect;
            if (!changed)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)alignment;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void SetFields(Object target, System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}

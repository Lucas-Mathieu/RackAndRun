using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RackAndRun.Cutscene.EditorTools
{
    /// <summary>
    /// Construit la scène de la cinématique de fin (Assets/Scenes/EndCutscene.unity) : décor en volumes texturés
    /// avec les tuiles de la mine (arche, tunnel, salle de la porte, salle du trésor), lumières, caméra en perspective
    /// avec flou de profondeur, héros en cubes avec son visage expressif, repères des six plans et metteur en scène.
    /// Reconstruire remplace la scène entière : les réglages faits à la main dans la scène sont perdus.
    /// </summary>
    public static class EndingSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/EndCutscene.unity";
        private const string Root = "Assets/Art/Cutscene/";
        private const string TexDir = Root + "Textures/";
        private const string MatDir = Root + "Materials/";
        private const string HeroMatDir = MatDir + "Hero/";
        private const string DecorArt = "Assets/Underground/Art/";
        private const string SoldierPrefab = "Assets/Art/Characters/Player/Soldier.prefab";
        
        private static readonly Color Gold = new Color(1f, 0.76f, 0.36f);
        // Lanternes et torches : le même jaune chaud que leur halo, pour que le mur qu'elles éclairent soit de la
        // couleur de la flamme qu'on voit.
        private static readonly Color Flame = new Color(1f, 0.74f, 0.38f);

        // Toutes les lampes du décor sont un peu poussées. Plus fort, les murs sont trop éclairés ; et leurs teintes
        // chaudes restent franches : blanchies, elles éclairaient les murs en beige sous une flamme jaune.
        private const float LightBoost = 1.25f;
        private const float WarmToWhite = 0f;

        private static Material _rock, _rockDark, _floor, _brick, _brickFloor, _brickDark, _wood, _metal, _gold, _goldTrim;
        private static Material _treasureGlow, _lava, _coin, _sparkle, _glow, _glowOneSided, _shaft, _shadow;
        private static Mesh _quad;

        [MenuItem("RackAndRun/Cinématique de fin/Reconstruire la scène")]
        private static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Cinématique de fin",
                    "La scène EndCutscene sera entièrement reconstruite : les réglages faits à la main dans la scène seront perdus.",
                    "Reconstruire", "Annuler"))
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Build();
        }

        /// <summary>Reconstruit la scène, l'enregistre et l'ajoute aux Build Settings juste avant les crédits.</summary>
        public static void Build()
        {
            PrepareTextures();
            CreateMaterials();
            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting();

            var decor = new GameObject("Décor").transform;
            BuildMineSide(Group(decor, "Mine (derrière l'arche)"));
            BuildArchWall(Group(decor, "Mur de l'arche"));
            BuildTunnel(Group(decor, "Tunnel"));
            BuildDoorRoom(Group(decor, "Salle de la porte"));
            GoldPile mainPile = BuildTreasureRoom(Group(decor, "Salle du trésor"));

            Camera camera = BuildCamera();
            Volume volume = BuildVolume();
            (EndingHero hero, EndingFace face) = BuildHero();
            var audio = new GameObject("Son").AddComponent<EndingAudio>();
            CoinShower coins = new GameObject("Pluie de pièces").AddComponent<CoinShower>();
            SetObject(coins, "_coinMaterial", _coin);
            Light key = PointLight(null, "Lumière du visage", Vector3.zero, Gold, 1f, 6f);

            var director = new GameObject("Cinématique").AddComponent<EndingCutscene>();
            var so = new SerializedObject(director);
            so.FindProperty("_camera").objectReferenceValue = camera;
            so.FindProperty("_volume").objectReferenceValue = volume;
            so.FindProperty("_hero").objectReferenceValue = hero;
            so.FindProperty("_face").objectReferenceValue = face;
            so.FindProperty("_audio").objectReferenceValue = audio;
            so.FindProperty("_coins").objectReferenceValue = coins;
            so.FindProperty("_keyLight").objectReferenceValue = key;
            BuildShots(so, mainPile);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            // On repart de la scène enregistrée : rien de ce qui a tourné pendant la construction ne reste en mémoire.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[Cinématique] Scène reconstruite : " + ScenePath);
        }

        // ------------------------------------------------------------------
        // Textures et matériaux
        // ------------------------------------------------------------------

        private static void PrepareTextures()
        {
            string[] tiled = { "Ending_Rock", "Ending_RockDark", "Ending_Brick", "Ending_BrickDark", "Ending_Gold", "Ending_Wood" };
            string[] pixel = { "Ending_Coin", "Ending_Sparkle", "Ending_ArchFrame" };
            string[] soft = { "Ending_Glow", "Ending_Shaft" };
            foreach (string n in tiled)
            {
                Import(n, FilterMode.Point, TextureWrapMode.Repeat, true);
            }

            foreach (string n in pixel)
            {
                Import(n, FilterMode.Point, TextureWrapMode.Clamp, false);
            }

            foreach (string n in soft)
            {
                Import(n, FilterMode.Bilinear, TextureWrapMode.Clamp, false);
            }

            // Relief des murs, du sol, du bois et de l'or, tiré du pixel art lui-même.
            GenerateNormalMap("Ending_Rock", 2.5f);
            GenerateNormalMap("Ending_RockDark", 2.5f);
            GenerateNormalMap("Ending_Brick", 2.5f);
            GenerateNormalMap("Ending_BrickDark", 2.5f);
            GenerateNormalMap("Ending_Wood", 2f);
            GenerateNormalMap("Ending_Gold", 2.5f);
        }

        // Normal map tirée de la luminosité du pixel art : les pierres et les briques claires ressortent, les joints
        // sombres se creusent. Avec un filtrage au pixel près, chaque pixel accroche la lumière à sa façon : c'est ce
        // qui donne leur texture aux murs quand une lampe les éclaire. Le fichier n'est réécrit que s'il change.
        private static void GenerateNormalMap(string name, float strength)
        {
            string source = TexDir + name + ".png";
            string target = TexDir + name + "_Normal.png";
            var albedo = new Texture2D(2, 2);
            albedo.LoadImage(File.ReadAllBytes(source));
            int w = albedo.width;
            int h = albedo.height;
            Color32[] pixels = albedo.GetPixels32();
            Object.DestroyImmediate(albedo);

            // Hauteur = luminosité, ramenée entre 0 et 1 pour que les textures sombres aient autant de relief.
            var height = new float[pixels.Length];
            float min = 1f;
            float max = 0f;
            for (int i = 0; i < pixels.Length; i++)
            {
                float l = (0.2126f * pixels[i].r + 0.7152f * pixels[i].g + 0.0722f * pixels[i].b) / 255f;
                height[i] = l;
                min = Mathf.Min(min, l);
                max = Mathf.Max(max, l);
            }

            float range = Mathf.Max(max - min, 0.0001f);
            // La texture se répète : les voisins se prennent de l'autre côté du bord.
            float H(int x, int y) => (height[(y + h) % h * w + (x + w) % w] - min) / range;

            var normals = new Color32[pixels.Length];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Filtre de Sobel ; les lignes de la texture vont du bas vers le haut, comme l'axe v.
                    float dx = H(x + 1, y - 1) + 2f * H(x + 1, y) + H(x + 1, y + 1)
                        - H(x - 1, y - 1) - 2f * H(x - 1, y) - H(x - 1, y + 1);
                    float dy = H(x - 1, y + 1) + 2f * H(x, y + 1) + H(x + 1, y + 1)
                        - H(x - 1, y - 1) - 2f * H(x, y - 1) - H(x + 1, y - 1);
                    Vector3 n = new Vector3(-dx * strength / 8f, -dy * strength / 8f, 1f).normalized;
                    normals[y * w + x] = new Color32((byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f),
                        (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            }

            var map = new Texture2D(w, h, TextureFormat.RGBA32, false);
            map.SetPixels32(normals);
            byte[] png = map.EncodeToPNG();
            Object.DestroyImmediate(map);
            if (!File.Exists(target) || !File.ReadAllBytes(target).SequenceEqual(png))
            {
                File.WriteAllBytes(target, png);
                AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(target);
            importer.textureType = TextureImporterType.NormalMap;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static void Import(string name, FilterMode filter, TextureWrapMode wrap, bool mips)
        {
            string path = TexDir + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                Debug.LogError("[Cinématique] Texture introuvable : " + path);
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.filterMode = filter;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = mips;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + name + ".png");

        private static Texture2D Decor(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(DecorArt + path + ".png");

        private static void CreateMaterials()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(HeroMatDir);
            _rock = Lit("Ending_Rock", Tex("Ending_Rock"), new Color(0.9f, 0.84f, 0.78f), normalMap: Tex("Ending_Rock_Normal"));
            _rockDark = Lit("Ending_RockDark", Tex("Ending_RockDark"), Color.white, normalMap: Tex("Ending_RockDark_Normal"));
            _floor = Lit("Ending_Floor", Tex("Ending_Rock"), new Color(0.62f, 0.56f, 0.5f), normalMap: Tex("Ending_Rock_Normal"));
            _brick = Lit("Ending_Brick", Tex("Ending_Brick"), Color.white, normalMap: Tex("Ending_Brick_Normal"));
            _brickFloor = Lit("Ending_BrickFloor", Tex("Ending_Brick"), new Color(0.66f, 0.58f, 0.5f), normalMap: Tex("Ending_Brick_Normal"));
            _brickDark = Lit("Ending_BrickDark", Tex("Ending_BrickDark"), Color.white, normalMap: Tex("Ending_BrickDark_Normal"));
            _wood = Lit("Ending_Wood", Tex("Ending_Wood"), Color.white, normalMap: Tex("Ending_Wood_Normal"));
            _metal = Lit("Ending_Metal", null, new Color(0.2f, 0.2f, 0.24f));
            _gold = Lit("Ending_Gold", Tex("Ending_Gold"), new Color(1f, 0.95f, 0.85f), emission: new Color(0.42f, 0.27f, 0.06f),
                emissionMap: Tex("Ending_Gold"), specular: new Color(1f, 0.85f, 0.45f), normalMap: Tex("Ending_Gold_Normal"));
            _goldTrim = Lit("Ending_GoldTrim", null, new Color(0.95f, 0.7f, 0.25f), emission: new Color(0.12f, 0.07f, 0.01f),
                specular: new Color(1f, 0.85f, 0.5f));
            _treasureGlow = Lit("Ending_TreasureGlow", Tex("Ending_Gold"), Color.white, emission: new Color(3.2f, 2.3f, 0.9f),
                emissionMap: Tex("Ending_Gold"));
            _lava = Lit("Ending_Lava", null, new Color(1f, 0.4f, 0.1f), emission: new Color(2.4f, 0.75f, 0.12f));
            _coin = Lit("Ending_CoinCard", Tex("Ending_Coin"), Color.white, cutout: true, doubleSided: true,
                emission: new Color(0.35f, 0.24f, 0.06f), emissionMap: Tex("Ending_Coin"));
            _sparkle = Particle("Ending_Sparkle", Tex("Ending_Sparkle"), new Color(3f, 2.6f, 1.6f, 1f), additive: true);
            // Halos et rayons orangés : en s'additionnant, le rouge sature et le vert le rattrape. Plus jaunes, ils
            // finissaient vert-jaune par-dessus les murs chauds.
            _glow = Particle("Ending_Glow", Tex("Ending_Glow"), new Color(1.4f, 0.68f, 0.2f, 0.5f), additive: true);
            _glowOneSided = Particle("Ending_GlowOneSided", Tex("Ending_Glow"), new Color(1.4f, 0.68f, 0.2f, 0.5f), additive: true, oneSided: true);
            _shaft = Particle("Ending_Shaft", Tex("Ending_Shaft"), new Color(1f, 0.58f, 0.2f, 0.14f), additive: true);
            _shadow = Particle("Ending_BlobShadow", Tex("Ending_Glow"), new Color(0f, 0f, 0f, 0.55f), additive: false);
        }

        private static Material LoadOrCreate(string path, string shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = Shader.Find(shader);
            }

            foreach (string keyword in m.shaderKeywords)
            {
                m.DisableKeyword(keyword);
            }

            return m;
        }

        private static Material Lit(string name, Texture texture, Color color, bool cutout = false, bool doubleSided = false,
            Color? emission = null, Texture emissionMap = null, Color? specular = null, string dir = MatDir,
            Texture normalMap = null)
        {
            Material m = LoadOrCreate(dir + name + ".mat", "Universal Render Pipeline/Simple Lit");
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Cull", doubleSided ? 0f : 2f);
            m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            if (cutout)
            {
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                m.SetOverrideTag("RenderType", "Opaque");
                m.renderQueue = -1;
            }

            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.SetTexture("_EmissionMap", emissionMap);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            m.SetTexture("_BumpMap", normalMap);
            if (normalMap != null)
            {
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.DisableKeyword("_NORMALMAP");
            }

            if (specular.HasValue)
            {
                m.EnableKeyword("_SPECULAR_COLOR");
                m.SetFloat("_SpecularHighlights", 1f);
                m.SetColor("_SpecColor", specular.Value);
                m.SetFloat("_Smoothness", 0.55f);
            }
            else
            {
                m.SetFloat("_SpecularHighlights", 0f);
                m.SetFloat("_Smoothness", 0f);
            }

            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Particle(string name, Texture texture, Color color, bool additive, bool oneSided = false)
        {
            Material m = LoadOrCreate(MatDir + name + ".mat", "Universal Render Pipeline/Particles/Unlit");
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", 1f);
            m.SetFloat("_DstBlendAlpha", additive ? 1f : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", oneSided ? 2f : 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // Sprite plat du décor : quad éclairé, découpé selon la transparence, visible des deux côtés.
        private static Material CardMaterial(string name, Texture2D texture, float glow = 0f)
        {
            Color? emission = glow > 0f ? new Color(glow, glow * 0.85f, glow * 0.6f) : (Color?)null;
            return Lit("Card_" + name, texture, Color.white, cutout: true, doubleSided: true, emission: emission,
                emissionMap: glow > 0f ? texture : null);
        }

        // ------------------------------------------------------------------
        // Lumière d'ambiance
        // ------------------------------------------------------------------

        private static void SetupLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            // Ambiance sombre et un peu froide : les zones que les lampes n'atteignent pas restent dans l'ombre
            // (contraste), et le froid des ombres fait ressortir le chaud des flammes et de l'or.
            RenderSettings.ambientLight = new Color(0.05f, 0.055f, 0.08f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.02f;
            RenderSettings.fogColor = new Color(0.025f, 0.03f, 0.05f);
        }

        // ------------------------------------------------------------------
        // Décor
        // ------------------------------------------------------------------

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // Pavé texturé défini par ses deux coins opposés.
        private static GameObject Box(Transform parent, string name, Vector3 min, Vector3 max, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) * 0.5f;
            go.transform.localScale = new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z));
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<PixelBox>().Rebuild();
            return go;
        }

        // Pavé centré, tourné autour de l'axe vertical.
        private static GameObject BoxAt(Transform parent, string name, Vector3 center, Vector3 size, Material material, float yaw = 0f)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<PixelBox>().Rebuild();
            return go;
        }

        // Sprite plat posé par le bas, à 16 px par mètre.
        private static GameObject Card(Transform parent, string name, Texture2D texture, Material material, Vector3 bottom,
            float yaw = 0f, float scale = 1f, bool faceCamera = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            float w = texture.width / 16f * scale;
            float h = texture.height / 16f * scale;
            go.transform.localPosition = bottom + new Vector3(0f, h * 0.5f, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(w, h, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (faceCamera)
            {
                go.AddComponent<FaceCamera>();
            }

            return go;
        }

        private static GameObject Quad(Transform parent, string name, Material material, Vector3 center, Vector3 euler, Vector2 size)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static Light PointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            bool warm = color.r > color.g && color.g > color.b;
            light.color = warm ? Color.Lerp(color, Color.white, WarmToWhite) : color;
            light.intensity = intensity * LightBoost;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        private static void Flicker(Light light, float amount, Renderer flame = null, Texture[] frames = null)
        {
            var flicker = light.gameObject.AddComponent<LightFlicker>();
            var so = new SerializedObject(flicker);
            so.FindProperty("_amount").floatValue = amount;
            if (flame != null && frames != null)
            {
                so.FindProperty("_flameRenderer").objectReferenceValue = flame;
                SerializedProperty list = so.FindProperty("_flameFrames");
                list.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Lantern(Transform parent, Vector3 hook, float yaw)
        {
            Texture2D tex = Decor("Decor/Lantern");
            const float scale = 0.7f;
            GameObject card = Card(parent, "Lanterne", tex, CardMaterial("Lantern", tex, 0.45f), hook - new Vector3(0f, tex.height / 16f * scale, 0f), yaw, scale);
            Light light = PointLight(parent, "Lumière lanterne", hook + new Vector3(0f, -0.95f, 0.3f), Flame, 1.7f, 6f);
            Flicker(light, 0.12f);
            card.name = "Lanterne";
        }

        private static void Torch(Transform parent, Vector3 bottom, float yaw, float intensity = 1.5f)
        {
            Texture2D[] frames = Enumerable.Range(0, 4).Select(i => Decor("Decor/Torch_" + i)).ToArray();
            GameObject card = Card(parent, "Torche", frames[0], CardMaterial("Torch", frames[0], 0.6f), bottom, yaw, 0.8f);
            Light light = PointLight(parent, "Lumière torche", bottom + new Vector3(0f, 1.3f, 0f), Flame, intensity, 6.5f);
            Flicker(light, 0.22f, card.GetComponent<Renderer>(), frames);
        }

        private static void Prop(Transform parent, string file, Vector3 bottom, float yaw = 0f, float glow = 0f, float scale = 1f)
        {
            Texture2D tex = Decor(file);
            string name = Path.GetFileName(file);
            Card(parent, name, tex, CardMaterial(name, tex, glow), bottom, yaw, scale);
        }

        // La mine qu'on vient de quitter, aperçue à travers l'arche : fonds de caverne, lave, wagonnet.
        private static void BuildMineSide(Transform g)
        {
            Box(g, "Sol", new Vector3(-4f, -0.5f, -14f), new Vector3(4f, 0f, -0.6f), _floor);
            Box(g, "Paroi gauche", new Vector3(-4.6f, 0f, -14f), new Vector3(-4f, 6f, -0.6f), _rockDark);
            Box(g, "Paroi droite", new Vector3(4f, 0f, -14f), new Vector3(4.6f, 6f, -0.6f), _rockDark);
            Box(g, "Voûte", new Vector3(-4.6f, 6f, -14f), new Vector3(4.6f, 6.5f, -0.6f), _rockDark);
            Texture2D far = Decor("Background/Far_Cave");
            Texture2D mid = Decor("Background/Mid_Cave");
            Texture2D trestle = Decor("Background/Mid_Trestle");
            Card(g, "Fond lointain", far, CardMaterial("FarCave", far), new Vector3(0f, -2f, -13.5f), 0f, 0.6f, false);
            Card(g, "Fond de caverne", mid, CardMaterial("MidCave", mid), new Vector3(0f, -1.5f, -10f), 0f, 0.5f, false);
            Card(g, "Tréteaux", trestle, CardMaterial("MidTrestle", trestle), new Vector3(0f, -0.4f, -7.5f), 0f, 0.55f, false);
            Box(g, "Lave", new Vector3(-0.4f, -0.05f, -7.2f), new Vector3(2.6f, 0.04f, -5.4f), _lava);
            Light lava = PointLight(g, "Lueur de la lave", new Vector3(1.1f, 0.9f, -6.2f), new Color(1f, 0.45f, 0.15f), 4f, 10f);
            Flicker(lava, 0.15f);
            Prop(g, "Decor/Minecart", new Vector3(-2.2f, 0f, -4.2f));
            Prop(g, "Decor/Barrel", new Vector3(2.4f, 0f, -2.6f));
            Torch(g, new Vector3(-3.2f, 1.2f, -2.2f), 0f, 1.2f);
        }

        // Le mur de l'arche de sortie : l'arche du jeu, évidée, encastrée dans la roche.
        private static void BuildArchWall(Transform g)
        {
            const float half = 0.66f;
            const float top = 2.45f;
            Box(g, "Mur gauche", new Vector3(-2.5f, 0f, -0.6f), new Vector3(-half, 3.4f, 0f), _rock);
            Box(g, "Mur droit", new Vector3(half, 0f, -0.6f), new Vector3(2.5f, 3.4f, 0f), _rock);
            Box(g, "Linteau", new Vector3(-half, top, -0.6f), new Vector3(half, 3.4f, 0f), _rock);
            Box(g, "Sol du passage", new Vector3(-half, -0.5f, -0.6f), new Vector3(half, 0f, 0f), _floor);
            Texture2D arch = Tex("Ending_ArchFrame");
            Material archMat = CardMaterial("ExitArch", arch);
            Card(g, "Arche (côté tunnel)", arch, archMat, new Vector3(0f, 0f, 0.015f), 180f, 1f, false);
            Card(g, "Arche (côté mine)", arch, archMat, new Vector3(0f, 0f, -0.615f), 0f, 1f, false);
        }

        // Le tunnel en tronçons de 4 m (une même paroi ne reçoit que quelques lumières), cadres de bois, rails.
        private static void BuildTunnel(Transform g)
        {
            for (float z = 0f; z < 22f; z += 4f)
            {
                float z1 = Mathf.Min(22f, z + 4f);
                Transform seg = Group(g, $"Tronçon {z:0}-{z1:0} m");
                Box(seg, "Sol", new Vector3(-2.5f, -0.5f, z), new Vector3(2.5f, 0f, z1), _floor);
                Box(seg, "Paroi gauche", new Vector3(-2.5f, 0f, z), new Vector3(-2f, 3.4f, z1), _rock);
                Box(seg, "Paroi droite", new Vector3(2f, 0f, z), new Vector3(2.5f, 3.4f, z1), _rock);
                Box(seg, "Voûte", new Vector3(-2.5f, 3.4f, z), new Vector3(2.5f, 3.9f, z1), _rockDark);
            }

            Transform frames = Group(g, "Cadres de bois");
            foreach (float z in new[] { 2.6f, 7f, 11.4f, 15.8f, 20.2f })
            {
                Box(frames, "Poteau gauche", new Vector3(-1.95f, 0f, z - 0.15f), new Vector3(-1.65f, 3.1f, z + 0.15f), _wood);
                Box(frames, "Poteau droit", new Vector3(1.65f, 0f, z - 0.15f), new Vector3(1.95f, 3.1f, z + 0.15f), _wood);
                Box(frames, "Poutre", new Vector3(-2f, 3.1f, z - 0.17f), new Vector3(2f, 3.42f, z + 0.17f), _wood);
            }

            Transform rails = Group(g, "Rails");
            Box(rails, "Rail gauche", new Vector3(-0.52f, 0.06f, 0.2f), new Vector3(-0.44f, 0.14f, 22f), _metal);
            Box(rails, "Rail droit", new Vector3(0.44f, 0.06f, 0.2f), new Vector3(0.52f, 0.14f, 22f), _metal);
            for (float z = 0.5f; z < 22f; z += 0.75f)
            {
                Box(rails, "Traverse", new Vector3(-0.75f, 0f, z - 0.12f), new Vector3(0.75f, 0.06f, z + 0.12f), _wood);
            }

            Transform props = Group(g, "Accessoires");
            Lantern(props, new Vector3(-1.55f, 2.9f, 7f), 0f);
            Lantern(props, new Vector3(1.55f, 2.9f, 15.8f), 0f);
            Lantern(props, new Vector3(-1.55f, 2.9f, 0.9f), 0f);
            Prop(props, "Decor/Barrel", new Vector3(1.55f, 0f, 4.4f));
            Prop(props, "Decor/PickaxeRocks", new Vector3(-1.45f, 0f, 9.3f));
            Prop(props, "Decor/Crystal_Blue", new Vector3(1.6f, 0f, 12.8f), 0f, 0.5f);
            PointLight(props, "Lueur cristal bleu", new Vector3(1.4f, 0.8f, 12.8f), new Color(0.4f, 0.6f, 1f), 1.1f, 3.5f);
            Prop(props, "Decor/Mushrooms", new Vector3(-1.6f, 0f, 14.4f), 0f, 0.4f);
            Prop(props, "Decor/Bones", new Vector3(1.4f, 0f, 18.6f));
            Prop(props, "Decor/Crystal_Pink", new Vector3(-1.6f, 0f, 19.5f), 0f, 0.5f);
            PointLight(props, "Lueur cristal rose", new Vector3(-1.4f, 0.8f, 19.5f), new Color(1f, 0.45f, 0.75f), 1f, 3.5f);
            Texture2D stalactite = Decor("Decor/Stalactite");
            Material stalactiteMat = CardMaterial("Stalactite", stalactite);
            foreach (Vector3 p in new[] { new Vector3(0.9f, 3.4f, 5f), new Vector3(-0.6f, 3.4f, 9.6f), new Vector3(0.4f, 3.4f, 13.5f), new Vector3(-1.1f, 3.4f, 17.6f) })
            {
                Card(props, "Stalactite", stalactite, stalactiteMat, p - new Vector3(0f, stalactite.height / 16f, 0f));
            }
        }

        // La salle au bout du tunnel ; dans son mur gauche, la porte géante grande ouverte sur le trésor.
        private static void BuildDoorRoom(Transform g)
        {
            Box(g, "Sol", new Vector3(-3.5f, -0.5f, 22f), new Vector3(4.5f, 0f, 27.5f), _floor);
            Box(g, "Sol (fond)", new Vector3(-3.5f, -0.5f, 27.5f), new Vector3(4.5f, 0f, 33f), _floor);
            Box(g, "Mur d'entrée gauche", new Vector3(-3.5f, 0f, 22f), new Vector3(-2f, 5.5f, 22.5f), _rock);
            Box(g, "Mur d'entrée droit", new Vector3(2f, 0f, 22f), new Vector3(5f, 5.5f, 22.5f), _rock);
            Box(g, "Mur d'entrée haut", new Vector3(-2f, 3.4f, 22f), new Vector3(2f, 5.5f, 22.5f), _rock);
            Box(g, "Mur du fond", new Vector3(-3.5f, 0f, 33f), new Vector3(5f, 5.5f, 33.5f), _rock);
            Box(g, "Mur droit", new Vector3(4.5f, 0f, 22.5f), new Vector3(5f, 5.5f, 33f), _rock);
            Box(g, "Voûte", new Vector3(-3.5f, 5.5f, 22f), new Vector3(5f, 6f, 27.5f), _rockDark);
            Box(g, "Voûte (fond)", new Vector3(-3.5f, 5.5f, 27.5f), new Vector3(5f, 6f, 33.5f), _rockDark);

            // Mur partagé avec la salle du trésor, percé de la porte (z 25 à 30, 4,6 m de haut).
            Box(g, "Mur de la porte (sud)", new Vector3(-4.1f, 0f, 18f), new Vector3(-3.5f, 9f, 25f), _brick);
            Box(g, "Mur de la porte (nord)", new Vector3(-4.1f, 0f, 30f), new Vector3(-3.5f, 9f, 37f), _brick);
            Box(g, "Mur de la porte (haut)", new Vector3(-4.1f, 4.6f, 25f), new Vector3(-3.5f, 9f, 30f), _brick);

            Transform frame = Group(g, "Encadrement");
            Box(frame, "Pilier sud", new Vector3(-4.35f, 0f, 24.35f), new Vector3(-3.25f, 4.95f, 25f), _brick);
            Box(frame, "Pilier nord", new Vector3(-4.35f, 0f, 30f), new Vector3(-3.25f, 4.95f, 30.65f), _brick);
            Box(frame, "Linteau", new Vector3(-4.35f, 4.55f, 24.35f), new Vector3(-3.25f, 5.25f, 30.65f), _brick);
            Box(frame, "Seuil", new Vector3(-4.35f, 0f, 25f), new Vector3(-3.25f, 0.015f, 30f), _brickFloor);

            Transform leaves = Group(g, "Battants");
            Leaf(leaves, "Battant sud", new Vector3(-4.15f, 0f, 25.05f), -160f);
            Leaf(leaves, "Battant nord", new Vector3(-4.15f, 0f, 29.95f), -50f);

            // La lumière d'or qui déborde de la porte : halo, rayons et reflet sur le sol de la salle.
            Transform glow = Group(g, "Lumière de la porte");
            PointLight(glow, "Reflet d'or", new Vector3(-2.4f, 1.6f, 27.5f), Gold, 1.6f, 7f);
            Quad(glow, "Halo", _glow, new Vector3(-3.4f, 2.2f, 27.5f), new Vector3(0f, 90f, 0f), new Vector2(7f, 6f));
            // Rayons obliques dans l'embrasure, vus de face depuis la salle.
            float[] tilts = { 14f, -8f, 10f, -13f };
            for (int i = 0; i < tilts.Length; i++)
            {
                float z = 25.8f + i * 1.15f;
                Quad(glow, "Rayon", _shaft, new Vector3(-3.0f, 2.35f, z), new Vector3(0f, 90f, tilts[i]), new Vector2(0.75f, 4.6f));
            }

            // Au bout du tunnel, la lueur qu'il aperçoit de loin (à gauche, vers la porte).
            PointLight(glow, "Lueur au bout du tunnel", new Vector3(-1.1f, 1.6f, 22.8f), Gold, 2.4f, 6f);
            // Visible seulement depuis le tunnel (face avant tournée vers lui).
            Quad(glow, "Halo du tunnel", _glowOneSided, new Vector3(-1.0f, 1.7f, 22.6f), Vector3.zero, new Vector2(4.2f, 3.6f));

            Dust(glow, new Vector3(-1.8f, 2f, 27.5f), new Vector3(4.5f, 3.6f, 5f));
            Torch(g, new Vector3(4.35f, 1.1f, 25.2f), 0f, 0.8f);
        }

        // Battant de porte en planches cerclées de fer, pivoté sur ses gonds.
        // Ouvert vers la salle du trésor : l'angle oriente le battant depuis ses gonds (−90° = perpendiculaire au mur).
        private static void Leaf(Transform parent, string name, Vector3 hinge, float yaw)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = hinge;
            pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            const float sign = 1f;
            const float width = 2.45f;
            BoxAt(pivot, "Planches", new Vector3(0f, 2.25f, sign * width * 0.5f), new Vector3(0.2f, 4.5f, width), _wood);
            foreach (float y in new[] { 0.7f, 2.25f, 3.8f })
            {
                BoxAt(pivot, "Ferrure", new Vector3(0f, y, sign * width * 0.5f), new Vector3(0.26f, 0.14f, width + 0.02f), _metal);
            }

            BoxAt(pivot, "Anneau", new Vector3(0.16f, 2f, sign * (width - 0.35f)), new Vector3(0.06f, 0.3f, 0.3f), _metal);
        }

        // Poussière dorée qui flotte dans la lumière (des taches floues au premier plan du gros plan).
        private static void Dust(Transform parent, Vector3 center, Vector3 size)
        {
            var go = new GameObject("Poussière d'or");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new Color(1f, 0.85f, 0.5f, 0.9f);
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.002f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 22f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.35f;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _glow;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            // Pas de Play() ici : la poussière démarre seule en jeu (playOnAwake). La lancer dans l'éditeur fait
            // tourner sa simulation, ce qui a fait planter Unity à l'entrée en Play mode.
        }

        // La salle du trésor : montagnes de pièces, coffre ouvert qui brille au centre, piliers et torches.
        private static GoldPile BuildTreasureRoom(Transform g)
        {
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    float x0 = -18f + i * 4.65f;
                    float z0 = 18f + j * 6.33f;
                    Box(g, "Sol", new Vector3(x0, -0.5f, z0), new Vector3(x0 + 4.65f, 0f, z0 + 6.34f), _brickFloor);
                }
            }

            Box(g, "Mur du fond", new Vector3(-19f, 0f, 17.5f), new Vector3(-18f, 9f, 37.5f), _brick);
            Box(g, "Mur sud", new Vector3(-18f, 0f, 17.5f), new Vector3(-4.1f, 9f, 18f), _brick);
            Box(g, "Mur nord", new Vector3(-18f, 0f, 37f), new Vector3(-4.1f, 9f, 37.5f), _brick);
            Box(g, "Voûte", new Vector3(-19f, 9f, 17.5f), new Vector3(-3.5f, 9.5f, 27.5f), _rockDark);
            Box(g, "Voûte (nord)", new Vector3(-19f, 9f, 27.5f), new Vector3(-3.5f, 9.5f, 37.5f), _rockDark);

            Transform pillars = Group(g, "Piliers");
            foreach (Vector2 p in new[] { new Vector2(-6.2f, 19.6f), new Vector2(-6.2f, 35.4f), new Vector2(-16.2f, 19.6f), new Vector2(-16.2f, 35.4f) })
            {
                Box(pillars, "Pilier", new Vector3(p.x - 0.6f, 0f, p.y - 0.6f), new Vector3(p.x + 0.6f, 9f, p.y + 0.6f), _brick);
                float side = p.y < 27.5f ? 0.75f : -0.75f;
                Torch(pillars, new Vector3(p.x, 1.6f, p.y + side), 0f, 1.1f);
            }

            Transform piles = Group(g, "Tas d'or");
            GoldPile main = Pile(piles, "Montagne d'or", new Vector3(-11f, 0f, 27.5f), 6f, 6.8f, 2.1f, 1);
            Pile(piles, "Tas nord-est", new Vector3(-6.4f, 0f, 33.4f), 2.6f, 2.4f, 1.1f, 2);
            Pile(piles, "Tas sud-est", new Vector3(-6.8f, 0f, 21.6f), 2.8f, 2.5f, 1.2f, 3);
            Pile(piles, "Tas nord-ouest", new Vector3(-15.4f, 0f, 33.4f), 3.2f, 3f, 1.9f, 4);
            Pile(piles, "Tas sud-ouest", new Vector3(-15.4f, 0f, 21.6f), 3f, 3f, 1.7f, 5);
            Pile(piles, "Tas du fond", new Vector3(-17.2f, 0f, 27.5f), 2.6f, 4.2f, 2.8f, 6);

            BuildChest(Group(g, "Coffre"), main);

            Transform scattered = Group(g, "Pièces éparses");
            var random = new System.Random(42);
            for (int i = 0; i < 70; i++)
            {
                float x = -17f + (float)random.NextDouble() * 12.5f;
                float z = 19f + (float)random.NextDouble() * 17f;
                var spot = new Vector3(x, 0f, z);
                float y = GoldPile.SurfaceAt(spot, 0f) + 0.01f;
                Quad(scattered, "Pièce", _coin, new Vector3(x, y, z), new Vector3(90f, (float)random.NextDouble() * 360f, 0f), new Vector2(0.22f, 0.22f));
            }

            Transform decor = Group(g, "Accessoires");
            Prop(decor, "Decor/Crystal_Blue", new Vector3(-15.6f, GoldPile.SurfaceAt(new Vector3(-15.6f, 0f, 33.2f), 0f) - 0.2f, 33.2f), 0f, 0.5f);
            Prop(decor, "Decor/Crystal_Pink", new Vector3(-6.2f, GoldPile.SurfaceAt(new Vector3(-6.2f, 0f, 33.2f), 0f) - 0.2f, 33.2f), 0f, 0.5f);
            Prop(decor, "Decor/Bones", new Vector3(-8.4f, 0f, 35.6f));
            Prop(decor, "Decor/Chain", new Vector3(-8f, 7f, 24f), 0f, 0f, 1.5f);
            Prop(decor, "Decor/Chain", new Vector3(-13.6f, 6.6f, 31.6f), 0f, 0f, 1.5f);

            PointLight(g, "Lumière de la salle", new Vector3(-9f, 6f, 27.5f), new Color(1f, 0.82f, 0.55f), 9f, 18f);
            PointLight(g, "Lumière près de la porte", new Vector3(-5.6f, 2.8f, 26.5f), Gold, 4f, 9f);
            return main;
        }

        private static GoldPile Pile(Transform parent, string name, Vector3 position, float rx, float rz, float height, int seed)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.GetComponent<MeshRenderer>().sharedMaterial = _gold;
            var pile = go.AddComponent<GoldPile>();
            var so = new SerializedObject(pile);
            so.FindProperty("_radiusX").floatValue = rx;
            so.FindProperty("_radiusZ").floatValue = rz;
            so.FindProperty("_height").floatValue = height;
            so.FindProperty("_seed").intValue = seed;
            so.FindProperty("_sparkleMaterial").objectReferenceValue = _sparkle;
            so.FindProperty("_sparkles").intValue = Mathf.RoundToInt(rx * rz * 0.9f);
            so.ApplyModifiedPropertiesWithoutUndo();
            // Recalcul avec les nouvelles dimensions.
            pile.enabled = false;
            pile.enabled = true;
            return pile;
        }

        // Grand coffre ouvert posé sur la montagne d'or, face à la porte ; il éclaire toute la salle.
        private static void BuildChest(Transform g, GoldPile pile)
        {
            var spot = new Vector3(-13.3f, 0f, 27.5f);
            g.localPosition = new Vector3(spot.x, pile.HeightAt(spot) - 0.18f, spot.z);
            BoxAt(g, "Caisse", new Vector3(0f, 0.38f, 0f), new Vector3(0.95f, 0.76f, 1.5f), _wood);
            BoxAt(g, "Cerclage bas", new Vector3(0f, 0.08f, 0f), new Vector3(0.99f, 0.1f, 1.54f), _goldTrim);
            BoxAt(g, "Cerclage haut", new Vector3(0f, 0.7f, 0f), new Vector3(0.99f, 0.1f, 1.54f), _goldTrim);
            BoxAt(g, "Coin avant gauche", new Vector3(0.46f, 0.38f, 0.72f), new Vector3(0.06f, 0.76f, 0.1f), _goldTrim);
            BoxAt(g, "Coin avant droit", new Vector3(0.46f, 0.38f, -0.72f), new Vector3(0.06f, 0.76f, 0.1f), _goldTrim);
            BoxAt(g, "Serrure", new Vector3(0.49f, 0.6f, 0f), new Vector3(0.05f, 0.22f, 0.18f), _goldTrim);
            BoxAt(g, "Trésor", new Vector3(0f, 0.8f, 0f), new Vector3(0.85f, 0.14f, 1.4f), _treasureGlow);

            var lid = new GameObject("Couvercle").transform;
            lid.SetParent(g, false);
            lid.localPosition = new Vector3(-0.475f, 0.76f, 0f);
            lid.localRotation = Quaternion.Euler(0f, 0f, 108f);
            BoxAt(lid, "Planches", new Vector3(0.475f, 0.14f, 0f), new Vector3(0.95f, 0.28f, 1.5f), _wood);
            BoxAt(lid, "Cerclage", new Vector3(0.475f, 0.14f, 0f), new Vector3(0.12f, 0.3f, 1.54f), _goldTrim);
            BoxAt(lid, "Bord", new Vector3(0.9f, 0.14f, 0f), new Vector3(0.1f, 0.3f, 1.54f), _goldTrim);

            Light light = PointLight(g, "Lumière du trésor", new Vector3(0.7f, 1.5f, 0f), Gold, 9f, 22f);
            Flicker(light, 0.06f);
            GameObject halo = Quad(g, "Halo", _glow, new Vector3(0.2f, 1.2f, 0f), Vector3.zero, new Vector2(3.4f, 3.4f));
            halo.AddComponent<FaceCamera>();
            GameObject shaft = Quad(g, "Rayon", _shaft, new Vector3(0f, 3.2f, 0f), Vector3.zero, new Vector2(1.6f, 5.5f));
            shaft.AddComponent<FaceCamera>();
        }

        // ------------------------------------------------------------------
        // Caméra, post-traitement
        // ------------------------------------------------------------------

        private static Camera BuildCamera()
        {
            var go = new GameObject("Caméra") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.orthographic = false;
            camera.fieldOfView = 45f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 150f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            go.AddComponent<AudioListener>();
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.SetRenderer(RendererIndex("Renderer3D"));
            return camera;
        }

        private static int RendererIndex(string rendererName)
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                var so = new SerializedObject(asset);
                SerializedProperty list = so.FindProperty("m_RendererDataList");
                for (int i = 0; i < list.arraySize; i++)
                {
                    Object data = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (data != null && data.name == rendererName)
                    {
                        return i;
                    }
                }
            }

            Debug.LogWarning("[Cinématique] Renderer « " + rendererName + " » introuvable : renderer par défaut.");
            return -1;
        }

        private static Volume BuildVolume()
        {
            // Le profil est réutilisé (même GUID d'une reconstruction à l'autre) ; seuls ses effets sont refaits.
            string path = Root + "EndingVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            else
            {
                foreach (VolumeComponent old in profile.components.ToArray())
                {
                    profile.components.Remove(old);
                    Object.DestroyImmediate(old, true);
                }
            }

            var dof = Add<DepthOfField>(profile);
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(4f);
            dof.aperture.Override(5.6f);
            dof.focalLength.Override(50f);
            dof.bladeCount.Override(6);

            var bloom = Add<Bloom>(profile);
            // Halo réservé aux vraies sources de lumière : un bloom trop large voile toute l'image.
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.4f);
            bloom.scatter.Override(0.45f);
            bloom.tint.Override(Color.white);

            var tonemapping = Add<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.45f);

            // Pas de grain pendant la cinématique : il voile les murs et le héros. Il ne monte qu'à l'image figée.
            var grain = Add<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0f);
            grain.response.Override(0.8f);

            var color = Add<ColorAdjustments>(profile);
            // Pas de split toning : ses ombres bleutées posaient un voile gris-blanc sur toute l'image.
            color.postExposure.Override(0.3f);
            color.contrast.Override(22f);
            color.saturation.Override(10f);
            color.colorFilter.Override(Color.white);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("Post-traitement");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            return volume;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ------------------------------------------------------------------
        // Héros
        // ------------------------------------------------------------------

        private static (EndingHero, EndingFace) BuildHero()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefab);
            // Une figurine, pas un joueur : on recopie seulement les cubes (ni contrôleur, ni vie, ni contour 2D).
            GameObject go = CloneCubes(prefab.transform, null);
            go.name = "Héros";

            // Cubes éclairés : chaque matériau plat du soldat reçoit une copie qui réagit aux lumières.
            var copies = new Dictionary<Material, Material>();
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null)
                    {
                        continue;
                    }

                    if (!copies.TryGetValue(mats[i], out Material lit))
                    {
                        Color c = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : mats[i].color;
                        Texture tex = mats[i].HasProperty("_BaseMap") ? mats[i].GetTexture("_BaseMap") : null;
                        lit = Lit("Hero_" + mats[i].name, tex, c, dir: HeroMatDir);
                        copies[mats[i]] = lit;
                    }

                    mats[i] = lit;
                }

                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            Transform head = Find(go.transform, "Head");
            // Place pour les sourcils sous le casque : yeux un peu plus bas, casque un peu plus haut.
            foreach (string part in new[] { "Eye_R", "Eye_L" })
            {
                Find(head, part).localPosition += new Vector3(0f, -0.013f, 0f);
            }

            foreach (string part in new[] { "Helmet", "HelmetTop", "HelmetBand" })
            {
                Find(head, part).localPosition += new Vector3(0f, 0.022f, 0f);
            }

            Material hair = copies.Values.FirstOrDefault(m => m.name == "Hero_Hair") ?? _metal;
            Material mouth = Lit("Ending_Mouth", null, new Color(0.32f, 0.12f, 0.09f), dir: HeroMatDir);
            Material tear = Lit("Ending_Tear", null, new Color(0.6f, 0.85f, 1f), emission: new Color(0.25f, 0.4f, 0.55f), dir: HeroMatDir);
            Material shine = Lit("Ending_EyeShine", null, Color.white, emission: new Color(0.7f, 0.7f, 0.7f), dir: HeroMatDir);
            FacePart(head, "Brow_R", new Vector3(0.172f, 0.240f, -0.140f), new Vector3(0.03f, 0.02f, 0.09f), hair);
            FacePart(head, "Brow_L", new Vector3(0.172f, 0.240f, 0.140f), new Vector3(0.03f, 0.02f, 0.09f), hair);
            FacePart(head, "Shine_R", new Vector3(0.188f, 0.207f, -0.163f), new Vector3(0.006f, 0.012f, 0.014f), shine);
            FacePart(head, "Shine_L", new Vector3(0.188f, 0.207f, 0.135f), new Vector3(0.006f, 0.012f, 0.014f), shine);
            FacePart(head, "Mouth", new Vector3(0.172f, 0.088f, 0f), new Vector3(0.03f, 0.02f, 0.08f), mouth);
            FacePart(head, "Mouth_R", new Vector3(0.172f, 0.094f, -0.052f), new Vector3(0.03f, 0.018f, 0.026f), mouth);
            FacePart(head, "Mouth_L", new Vector3(0.172f, 0.094f, 0.052f), new Vector3(0.03f, 0.018f, 0.026f), mouth);
            FacePart(head, "Tear_R", new Vector3(0.181f, 0.172f, -0.132f), new Vector3(0.016f, 0.026f, 0.02f), tear);

            // L'arme passe dans la main droite, tenue basse ; chaque arme est décalée pour que sa poignée tombe dans la paume.
            Transform pivot = Find(go.transform, "WeaponPivot");
            Transform hand = Find(go.transform, "Hand_R");
            pivot.SetParent(hand, false);
            pivot.localPosition = new Vector3(0.01f, -0.08f, -0.02f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, -62f);
            Find(pivot, "Gun_M16").localPosition = new Vector3(-0.125f, 0.078f, 0f);
            Find(pivot, "Gun_G17").localPosition = new Vector3(-0.359f, 0.07f, 0f);
            Find(pivot, "Gun_M590").localPosition = new Vector3(-0.12f, 0.02f, 0f);

            var shadow = Quad(go.transform, "Ombre", _shadow, Vector3.up * 0.02f, new Vector3(90f, 0f, 0f), Vector2.one);
            var hero = go.AddComponent<EndingHero>();
            SetObject(hero, "_blobShadow", shadow.transform);
            var face = go.AddComponent<EndingFace>();
            return (hero, face);
        }

        private static GameObject CloneCubes(Transform source, Transform parent)
        {
            var go = new GameObject(source.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = source.localPosition;
            go.transform.localRotation = source.localRotation;
            go.transform.localScale = source.localScale;
            go.SetActive(source.gameObject.activeSelf);
            var filter = source.GetComponent<MeshFilter>();
            var renderer = source.GetComponent<MeshRenderer>();
            if (filter != null && renderer != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }

            foreach (Transform child in source)
            {
                if (!child.name.EndsWith("_Outline"))
                {
                    CloneCubes(child, go.transform);
                }
            }

            return go;
        }

        private static void FacePart(Transform head, string name, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(head, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            throw new System.InvalidOperationException("[Cinématique] Pièce du soldat introuvable : " + name);
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------
        // Repères des plans
        // ------------------------------------------------------------------

        private static void BuildShots(SerializedObject director, GoldPile pile)
        {
            var marks = new GameObject("Repères").transform;
            SerializedProperty shots = director.FindProperty("_shots");
            shots.arraySize = 6;

            Shot(shots, 0, marks, "Plan 1 — contrechamp sur l'arche", 10.5f, 42f, 2.8f, 50f, 0f,
                new Vector3(0.55f, 0.95f, 5.6f), new Vector3(0f, 1.45f, 1.2f),
                new Vector3(0.5f, 0.95f, 5.3f), new Vector3(0f, 1.5f, 2.6f),
                ("Départ", new Vector3(0.1f, 0f, 0.7f)), ("Arrêt", new Vector3(0f, 0f, 1.8f)), ("Arrivée", new Vector3(-0.05f, 0f, 4.0f)));

            Shot(shots, 1, marks, "Plan 2 — de dos vers la lumière", 10f, 40f, 5.6f, 35f, 0f,
                new Vector3(1.25f, 1.75f, 3.6f), new Vector3(-0.3f, 1.2f, 12f),
                new Vector3(1.1f, 1.7f, 4.5f), new Vector3(-0.6f, 1.2f, 14f),
                ("Départ", new Vector3(0.2f, 0f, 6.4f)), ("Arrêt", new Vector3(0.05f, 0f, 8.2f)), ("Arrivée", new Vector3(-0.3f, 0f, 12f)));

            Shot(shots, 2, marks, "Plan 3 — la porte du trésor", 9f, 55f, 8f, 30f, 0f,
                new Vector3(3.7f, 1.5f, 28.3f), new Vector3(-3.6f, 2.3f, 27.4f),
                new Vector3(3.5f, 1.5f, 28.1f), new Vector3(-3.6f, 2.3f, 27.4f),
                ("Départ", new Vector3(0.3f, 0f, 24.4f)), ("Devant la porte", new Vector3(-0.4f, 0f, 27.3f)), ("Porte", new Vector3(-3.6f, 0f, 27.5f)));

            Shot(shots, 3, marks, "Plan 4 — le visage", 5.5f, 32f, 2f, 85f, 0f,
                new Vector3(-1.6f, 1.48f, 27.02f), new Vector3(-0.45f, 1.47f, 27.3f),
                new Vector3(-1.48f, 1.5f, 27.06f), new Vector3(-0.45f, 1.49f, 27.3f),
                ("Héros", new Vector3(-0.4f, 0f, 27.3f)), ("Regard", new Vector3(-3.6f, 0f, 27.5f)));

            Shot(shots, 4, marks, "Plan 5 — le plongeon", 4.5f, 50f, 5f, 28f, 0.3f,
                new Vector3(-7.3f, 2.6f, 20.4f), new Vector3(-6.0f, 1.1f, 27.5f),
                new Vector3(-7.6f, 2.6f, 20.6f), new Vector3(-7.7f, 1.0f, 27.5f),
                ("Départ", new Vector3(-1.8f, 0f, 27.5f)), ("Appel", new Vector3(-4.7f, 0f, 27.5f)), ("Chute", new Vector3(-7.7f, 0f, 27.5f)));

            var lying = new Vector3(-10.2f, 0f, 27.2f);
            float s = pile.HeightAt(lying);
            Shot(shots, 5, marks, "Plan 6 — dans l'or", 2.8f, 42f, 4f, 50f, 0f,
                new Vector3(-8.7f, s + 2.3f, 26.2f), new Vector3(-10.4f, s + 0.2f, 27.3f),
                new Vector3(-8.85f, s + 2.2f, 26.35f), new Vector3(-10.4f, s + 0.2f, 27.3f),
                ("Allongé", lying), ("Tête", new Vector3(-11.2f, 0f, 27.6f)));
        }

        private static void Shot(SerializedProperty shots, int index, Transform marks, string name, float duration, float fov,
            float aperture, float focal, float follow, Vector3 camStart, Vector3 lookStart, Vector3 camEnd, Vector3 lookEnd,
            params (string Name, Vector3 Position)[] heroMarks)
        {
            Transform group = Group(marks, name);
            SerializedProperty shot = shots.GetArrayElementAtIndex(index);
            shot.FindPropertyRelative("Name").stringValue = name;
            shot.FindPropertyRelative("Duration").floatValue = duration;
            shot.FindPropertyRelative("FieldOfView").floatValue = fov;
            shot.FindPropertyRelative("Aperture").floatValue = aperture;
            shot.FindPropertyRelative("FocalLength").floatValue = focal;
            shot.FindPropertyRelative("FollowHero").floatValue = follow;
            shot.FindPropertyRelative("CameraStart").objectReferenceValue = CameraMark(group, "Caméra début", camStart, lookStart);
            shot.FindPropertyRelative("CameraEnd").objectReferenceValue = CameraMark(group, "Caméra fin", camEnd, lookEnd);
            SerializedProperty list = shot.FindPropertyRelative("Marks");
            list.arraySize = heroMarks.Length;
            for (int i = 0; i < heroMarks.Length; i++)
            {
                var mark = new GameObject("Héros — " + heroMarks[i].Name).transform;
                mark.SetParent(group, false);
                mark.position = heroMarks[i].Position;
                list.GetArrayElementAtIndex(i).objectReferenceValue = mark;
            }
        }

        private static Transform CameraMark(Transform parent, string name, Vector3 position, Vector3 lookAt)
        {
            var mark = new GameObject(name).transform;
            mark.SetParent(parent, false);
            mark.position = position;
            mark.rotation = Quaternion.LookRotation(lookAt - position);
            return mark;
        }

        // ------------------------------------------------------------------
        // Build Settings
        // ------------------------------------------------------------------

        private static void AddToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
            {
                return;
            }

            int credits = scenes.FindIndex(s => s.path.EndsWith("/Credits.unity"));
            var entry = new EditorBuildSettingsScene(ScenePath, true);
            if (credits >= 0)
            {
                scenes.Insert(credits, entry);
            }
            else
            {
                scenes.Add(entry);
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}

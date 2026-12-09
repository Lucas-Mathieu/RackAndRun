using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using RackAndRun.Player;
using RackAndRun.UI;
using RackAndRun.Weapon;
using RackRun.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Construit la scène de test de l'écran divisé (Assets/Scenes/TestSplitScreen.unity) :
    /// zone de jeu à gauche (croquis placeholder) et zone de l'arme encadrée à droite, avec les armes existantes.
    /// La scène est générée une première fois automatiquement si elle n'existe pas, sans toucher à la scène ouverte,
    /// puis à la demande via Tools/Rack &amp; Run/Build Split Screen Scene. Quand la mise en page du générateur change
    /// (BuilderVersion), l'éditeur propose une fois de régénérer la scène existante.
    /// </summary>
    [InitializeOnLoad]
    public static class SplitScreenSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/TestSplitScreen.unity";
        const string WeaponPrefabDir = "Assets/Weapons/Prefabs";
        const string BallisticsDir = "Assets/Settings/Ballistics";
        const string BackgroundSpritePath = "Assets/Art/Placeholders/GameZone_Sketch.png";
        const string PlayerSpritePath = "Assets/Art/Placeholders/Player_Sketch.png";
        const string UrpAssetPath = "Assets/Settings/UniversalRP.asset";
        const string UnlitSpriteMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        const string AutoBuildSessionKey = "RackAndRun.SplitScreenSceneBuilder.AutoBuildTried";
        // Une demande par version du générateur et par session : « Plus tard » ne masque pas la mise à jour suivante
        const string UpgradeSessionKey = "RackAndRun.SplitScreenSceneBuilder.UpgradeAsked.v";

        // À incrémenter quand le contenu généré change : les scènes produites par une version antérieure sont à régénérer
        const int BuilderVersion = 9;

        // Mise en page par défaut (cible 1920x1080) : proportions du croquis, environ deux tiers / un tiers
        const float WeaponZoneFraction = 0.36f;
        const float GameOrthoSize = 5f;
        const float TargetAspect = 16f / 9f;

        // Le croquis fait 848 px de haut pour 10 unités (hauteur de la caméra de jeu)
        const float SketchPixelsPerUnit = 84.8f;
        static readonly Vector2 PlayerOffsetPx = new Vector2(22f, 165f);   // coin bas gauche du bonhomme dans le croquis
        static readonly Vector2 MuzzleOffsetPx = new Vector2(239f, 136f);  // bouche du canon dans le sprite du bonhomme

        // Le plateau d'arme est isolé loin du niveau : la caméra de jeu ne le voit jamais et réciproquement
        static readonly Vector3 WeaponStagePosition = new Vector3(0f, -100f, 0f);

        struct WeaponDef
        {
            public string Prefab, ShortName;
            public Vector2 FocusCenter, FocusSize;

            // Profil balistique créé pour l'arme s'il n'existe pas encore (valeurs de départ, réglables ensuite sur l'asset)
            public int Projectiles;
            public float SpreadAngle, Damage, SpeedVariation;
        }

        // Partie cadrée de chaque arme (voir WeaponZoneSlot), en mètres dans le repère du prefab : X le long du canon, Y en hauteur.
        // Valeurs mesurées sur les modèles. L'arme est cadrée sur la largeur : c'est elle qui fixe la taille à l'écran.
        static readonly WeaponDef[] Weapons =
        {
            // Carcasse du M16 : de la course du levier d'armement (arrière) à la chambre et au début du garde-main,
            // poignée de transport entière (dégagée sous le bandeau d'incident), et la place du chargeur sous le puits
            new WeaponDef { Prefab = "M16A3", ShortName = "M16A3", FocusCenter = new Vector2(-0.080f, -0.060f), FocusSize = new Vector2(0.35f, 0.47f),
                Projectiles = 1, SpreadAngle = 1.5f, Damage = 1f },
            new WeaponDef { Prefab = "M16A2", ShortName = "M16A2", FocusCenter = new Vector2(-0.080f, -0.060f), FocusSize = new Vector2(0.35f, 0.47f),
                Projectiles = 1, SpreadAngle = 1.5f, Damage = 1f },
            // Glock entier, centré plus bas vers le milieu de la fenêtre (il va de -124 mm à +15 mm en Y, -92 à +109 mm en Z),
            // tout en gardant la place sous la crosse pour le chargeur sorti et le chargeur de rechange.
            new WeaponDef { Prefab = "Glock17", ShortName = "Glock 17", FocusCenter = new Vector2(0.005f, -0.070f), FocusSize = new Vector2(0.30f, 0.40f),
                Projectiles = 1, SpreadAngle = 3f, Damage = 1f },
            // M590 : boîtier (détente, sûreté, verrou, portière) et les deux tiers de la pompe, entière une fois tirée en arrière.
            // Les cartouches libres attendent sous l'arrière du boîtier
            new WeaponDef { Prefab = "M590", ShortName = "M590A1", FocusCenter = new Vector2(0.0275f, -0.03f), FocusSize = new Vector2(0.445f, 0.34f),
                // Chevrotine : gerbe de plombs qui s'ouvre avec la distance
                Projectiles = 8, SpreadAngle = 14f, Damage = 0.75f, SpeedVariation = 0.12f },
        };

        static SplitScreenSceneBuilder()
        {
            if (Application.isBatchMode) return;
            if (File.Exists(ScenePath))
            {
                if (SessionState.GetBool(UpgradeSessionKey + BuilderVersion, false)) return;
                EditorApplication.delayCall += TryProposeUpgrade;
                return;
            }
            if (SessionState.GetBool(AutoBuildSessionKey, false)) return;
            EditorApplication.delayCall += TryAutoBuild;
        }

        static void TryAutoBuild()
        {
            if (File.Exists(ScenePath)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                RetryAfterPlayMode(TryAutoBuild);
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
                BuildAdditiveAndClose();
                Debug.Log($"[RackAndRun] Scène d'écran divisé créée : {ScenePath}. Ouvre-la puis lance le Play mode.");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Debug.LogWarning("[RackAndRun] Création automatique de la scène d'écran divisé impossible. " +
                                 "Lance-la à la main : Tools > Rack & Run > Build Split Screen Scene.");
            }
        }

        /// <summary>La scène existe mais vient d'une ancienne version du générateur : propose une fois de la régénérer.</summary>
        static void TryProposeUpgrade()
        {
            if (!File.Exists(ScenePath)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                RetryAfterPlayMode(TryProposeUpgrade);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryProposeUpgrade;
                return;
            }

            int sceneVersion = ReadSceneBuilderVersion();
            if (sceneVersion < 0 || sceneVersion >= BuilderVersion) return;

            SessionState.SetBool(UpgradeSessionKey + BuilderVersion, true);
            if (!EditorUtility.DisplayDialog("Rack & Run",
                    $"{ScenePath} a été générée avec une ancienne mise en page (version {sceneVersion}, actuelle {BuilderVersion}).\n\n" +
                    "La régénérer ? Son contenu est écrasé, réglages faits dans l'Inspector compris.",
                    "Régénérer", "Plus tard"))
            {
                Debug.Log("[RackAndRun] Scène d'écran divisé non régénérée. Pour le faire plus tard : Tools > Rack & Run > Build Split Screen Scene.");
                return;
            }

            try
            {
                if (IsTargetSceneLoaded())
                {
                    // La scène est ouverte : on la reconstruit sur place (les autres scènes modifiées sont proposées à l'enregistrement)
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                    BuildSingle();
                }
                else
                {
                    BuildAdditiveAndClose();
                }
                Debug.Log($"[RackAndRun] Scène d'écran divisé régénérée : {ScenePath}");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Debug.LogWarning("[RackAndRun] Régénération de la scène d'écran divisé impossible. " +
                                 "Lance-la à la main : Tools > Rack & Run > Build Split Screen Scene.");
            }
        }

        /// <summary>
        /// Version du générateur inscrite dans le fichier de scène, lue sans l'ouvrir.
        /// 0 = scène d'avant le marquage, -1 = illisible (sérialisation binaire) : on ne propose alors rien.
        /// </summary>
        static int ReadSceneBuilderVersion()
        {
            try
            {
                string text = File.ReadAllText(ScenePath);
                if (!text.StartsWith("%YAML", StringComparison.Ordinal)) return -1;
                Match match = Regex.Match(text, @"_sceneBuilderVersion:\s*(\d+)");
                return match.Success ? int.Parse(match.Groups[1].Value) : 0;
            }
            catch (IOException)
            {
                return -1;
            }
        }

        /// <summary>En Play mode on ne touche à aucune scène : l'action est relancée au retour en mode édition.</summary>
        static void RetryAfterPlayMode(EditorApplication.CallbackFunction action)
        {
            void OnStateChanged(PlayModeStateChange state)
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                EditorApplication.playModeStateChanged -= OnStateChanged;
                EditorApplication.delayCall += action;
            }
            EditorApplication.playModeStateChanged += OnStateChanged;
        }

        static bool IsTargetSceneLoaded()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.Equals(SceneManager.GetSceneAt(i).path, ScenePath, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        [MenuItem("Tools/Rack & Run/Build Split Screen Scene")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Rack & Run", "Quitte le Play mode avant de reconstruire la scène.", "OK");
                return;
            }
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rack & Run",
                    $"{ScenePath} existe déjà.\nLa reconstruire écrase son contenu (réglages faits dans l'Inspector compris).",
                    "Reconstruire", "Annuler"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            BuildSingle();
            Debug.Log($"[RackAndRun] Scène d'écran divisé reconstruite : {ScenePath}");
        }

        /// <summary>Remplace les scènes ouvertes par la scène reconstruite, qui reste ouverte.</summary>
        static void BuildSingle()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Populate();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Construit la scène à côté de celle qui est ouverte, l'enregistre et la referme : rien n'est perdu dans l'éditeur.</summary>
        static void BuildAdditiveAndClose()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                Populate();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        // ------------------------------------------------------------------ Contenu de la scène (dans la scène active)

        static void Populate()
        {
            var spriteMaterial = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterialPath);
            if (!spriteMaterial)
                Debug.LogWarning($"[RackAndRun] Matériau introuvable : {UnlitSpriteMaterialPath}. Les sprites placeholder gardent le matériau par défaut.");

            // --- Écran divisé : découpage, zone d'arme, HUD, caméra et plateau de l'arme
            Camera gameCam = CreateGameCamera();
            AddWeaponZone(gameCam, WeaponStagePosition, null, out SplitScreenLayout layout, out WeaponZoneController zone);
            Edit(layout, so => Prop(so, "_sceneBuilderVersion").intValue = BuilderVersion);

            // --- Zone de jeu : croquis placeholder
            SplitScreenShooter shooter = CreateGameZonePlaceholder(spriteMaterial);
            Edit(shooter, so =>
            {
                Prop(so, "_layout").objectReferenceValue = layout;
                Prop(so, "_weaponZone").objectReferenceValue = zone;
            });
        }

        /// <summary>
        /// Ajoute à la scène active l'écran divisé autour d'une caméra de jeu existante : découpage de l'écran,
        /// zone de l'arme à droite avec son HUD, sa caméra 3D et son plateau (éclairage studio + armes).
        /// <paramref name="stagePosition"/> : où poser le plateau, loin du niveau pour que la caméra de jeu ne le voie jamais.
        /// <paramref name="startWeaponPrefab"/> : nom du prefab de l'arme présentée au départ (null = la première).
        /// </summary>
        internal static void AddWeaponZone(Camera gameCam, Vector3 stagePosition, string startWeaponPrefab,
            out SplitScreenLayout layout, out WeaponZoneController zone)
        {
            int renderer3D = Find3DRendererIndex();

            var root = new GameObject("SplitScreen");
            var newLayout = root.AddComponent<SplitScreenLayout>();
            var hud = root.AddComponent<WeaponZoneHud>();
            var newZone = root.AddComponent<WeaponZoneController>();

            Camera weaponCam = CreateWeaponCamera(renderer3D);

            // Plateau d'arme : éclairage studio + armes
            var stage = new GameObject("WeaponStage").transform;
            stage.position = stagePosition;
            CreateStudioLighting(stage);
            var slots = CreateWeapons(stage);
            if (slots.Count == 0)
                throw new InvalidOperationException($"Aucun prefab d'arme trouvé dans {WeaponPrefabDir}. Lance d'abord Tools > Rack & Run > Rebuild Weapons & Scene.");

            int startIndex = Mathf.Max(0, slots.FindIndex(slot => slot.def.Prefab == startWeaponPrefab));
            if (startWeaponPrefab != null && slots[startIndex].def.Prefab != startWeaponPrefab)
                Debug.LogWarning($"[RackAndRun] Arme de départ introuvable : {startWeaponPrefab}. {slots[startIndex].def.Prefab} utilisée à la place.");

            // Une seule arme visible : celle de départ reste active pour l'aperçu, le contrôleur gère la suite en jeu
            for (int i = 0; i < slots.Count; i++)
                slots[i].weapon.gameObject.SetActive(i == startIndex);

            // Aperçu en mode édition : la caméra regarde le flanc droit de l'arme de départ (recadrée précisément en Play mode)
            Vector2 previewCenter = slots[startIndex].def.FocusCenter;
            weaponCam.transform.SetPositionAndRotation(
                stagePosition + new Vector3(previewCenter.x, previewCenter.y, -1.15f), Quaternion.identity);

            // Un PixelPerfectCamera impose un rendu plein écran : la zone de jeu passe alors par une texture à sa taille,
            // et sa résolution de référence est rétrécie d'autant en largeur pour garder le même zoom qu'en plein écran.
            bool pixelPerfect = gameCam.TryGetComponent(out PixelPerfectCamera pixelPerfectCamera);
            if (pixelPerfect)
            {
                int width = Mathf.FloorToInt(pixelPerfectCamera.refResolutionX * (1f - WeaponZoneFraction) / 2f) * 2 - 2;
                pixelPerfectCamera.refResolutionX = Mathf.Max(2, width);
                EditorUtility.SetDirty(pixelPerfectCamera);
            }

            Edit(newLayout, so =>
            {
                Prop(so, "_gameViewThroughTexture").boolValue = pixelPerfect;
                Prop(so, "_weaponZoneFraction").floatValue = WeaponZoneFraction;
                Prop(so, "_gameCamera").objectReferenceValue = gameCam;
                Prop(so, "_weaponCamera").objectReferenceValue = weaponCam;
            });
            Edit(hud, so => Prop(so, "_layout").objectReferenceValue = newLayout);
            Edit(newZone, so =>
            {
                Prop(so, "_layout").objectReferenceValue = newLayout;
                Prop(so, "_hud").objectReferenceValue = hud;
                Prop(so, "_startWeaponIndex").intValue = startIndex;
                var list = Prop(so, "_weapons");
                list.arraySize = slots.Count;
                for (int i = 0; i < slots.Count; i++)
                {
                    var element = list.GetArrayElementAtIndex(i);
                    Rel(element, "_weapon").objectReferenceValue = slots[i].weapon;
                    Rel(element, "_shortName").stringValue = slots[i].def.ShortName;
                    Rel(element, "_focusCenter").vector2Value = slots[i].def.FocusCenter;
                    Rel(element, "_focusSize").vector2Value = slots[i].def.FocusSize;
                    Rel(element, "_ballistics").objectReferenceValue = GetOrCreateBallistics(slots[i].def);
                }
            });

            // Même ambiance lumineuse que la vitrine : l'acier sombre et le polymère restent lisibles
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.76f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.54f, 0.59f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.35f, 0.39f);

            layout = newLayout;
            zone = newZone;
        }

        /// <summary>Profil balistique de l'arme. Un profil déjà présent est gardé tel quel : ses réglages ne sont pas écrasés.</summary>
        static WeaponBallisticsProfile GetOrCreateBallistics(WeaponDef def)
        {
            string path = $"{BallisticsDir}/{def.Prefab}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<WeaponBallisticsProfile>(path);
            if (profile) return profile;

            if (!AssetDatabase.IsValidFolder(BallisticsDir))
            {
                Directory.CreateDirectory(BallisticsDir);
                AssetDatabase.Refresh();
            }

            profile = ScriptableObject.CreateInstance<WeaponBallisticsProfile>();
            Edit(profile, so =>
            {
                Prop(so, "_projectilesPerShot").intValue = Mathf.Max(1, def.Projectiles);
                Prop(so, "_spreadAngle").floatValue = def.SpreadAngle;
                Prop(so, "_damagePerProjectile").floatValue = def.Damage;
                Prop(so, "_speedVariation").floatValue = def.SpeedVariation;
            });
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        static Camera CreateGameCamera()
        {
            var go = new GameObject("Game Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 0f, -10f);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = GameOrthoSize;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.white;
            cam.depth = 0f;
            cam.rect = new Rect(0f, 0f, 1f - WeaponZoneFraction, 1f);
            go.AddComponent<AudioListener>();
            cam.GetUniversalAdditionalCameraData(); // renderer par défaut du pipeline : le renderer 2D
            return cam;
        }

        static Camera CreateWeaponCamera(int renderer3DIndex)
        {
            var go = new GameObject("Weapon Camera");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 24f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.82f, 0.82f, 0.83f, 1f);
            cam.depth = 1f;
            cam.allowMSAA = true;
            cam.allowHDR = true;
            cam.rect = new Rect(1f - WeaponZoneFraction, 0f, WeaponZoneFraction, 1f);

            var data = cam.GetUniversalAdditionalCameraData();
            data.SetRenderer(renderer3DIndex);
            data.renderShadows = true;
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;
            return cam;
        }

        static void CreateStudioLighting(Transform stage)
        {
            var lightRoot = new GameObject("Lighting").transform;
            lightRoot.SetParent(stage, false);

            void AddDirLight(string name, Vector3 euler, Color color, float intensity, LightShadows shadows)
            {
                var go = new GameObject(name);
                go.transform.SetParent(lightRoot, false);
                go.transform.rotation = Quaternion.Euler(euler);
                var l = go.AddComponent<Light>();
                l.type = LightType.Directional;
                l.color = color;
                l.intensity = intensity;
                l.shadows = shadows;
            }

            // Éclairage trois points de la vitrine
            AddDirLight("Key Light", new Vector3(38f, 32f, 0f), new Color(1.0f, 0.98f, 0.95f), 1.6f, LightShadows.Soft);
            AddDirLight("Fill Light", new Vector3(18f, -135f, 0f), new Color(0.78f, 0.85f, 1.0f), 0.65f, LightShadows.None);
            AddDirLight("Rim Light", new Vector3(-25f, 175f, 0f), new Color(0.92f, 0.95f, 1.0f), 0.45f, LightShadows.None);
        }

        static List<(RackRunWeapon weapon, WeaponDef def)> CreateWeapons(Transform stage)
        {
            var slots = new List<(RackRunWeapon, WeaponDef)>();
            // Flanc droit face à la caméra, bouche du canon vers la droite de l'écran (comme sur le croquis)
            Quaternion rightSideToCamera = Quaternion.Euler(0f, 90f, 0f);

            foreach (var def in Weapons)
            {
                string path = $"{WeaponPrefabDir}/{def.Prefab}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab)
                {
                    Debug.LogWarning($"[RackAndRun] Prefab d'arme introuvable, ignoré : {path}");
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                instance.name = def.Prefab;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = rightSideToCamera;

                var weapon = instance.GetComponent<RackRunWeapon>();
                if (!weapon)
                {
                    Debug.LogWarning($"[RackAndRun] {path} n'a pas de composant RackRunWeapon, ignoré.");
                    UnityEngine.Object.DestroyImmediate(instance);
                    continue;
                }

                // Une seule arme visible : la première reste active pour l'aperçu, le contrôleur gère la suite en jeu
                instance.SetActive(slots.Count == 0);
                slots.Add((weapon, def));
            }
            return slots;
        }

        static SplitScreenShooter CreateGameZonePlaceholder(Material spriteMaterial)
        {
            Sprite background = ImportSketchSprite(BackgroundSpritePath);
            Sprite player = ImportSketchSprite(PlayerSpritePath);

            // Le bord gauche du croquis est calé sur le bord gauche de la zone de jeu (le sol part du bord de l'écran)
            float gameZoneWidth = GameOrthoSize * 2f * TargetAspect * (1f - WeaponZoneFraction);
            var root = new GameObject("GameZone_Placeholder").transform;
            root.position = new Vector3(-gameZoneWidth * 0.5f, -GameOrthoSize, 0f);

            var bgGo = new GameObject("Background_Sketch");
            bgGo.transform.SetParent(root, false);
            var bgRenderer = bgGo.AddComponent<SpriteRenderer>();
            bgRenderer.sprite = background;
            bgRenderer.sortingOrder = 0;
            if (spriteMaterial) bgRenderer.sharedMaterial = spriteMaterial;

            var playerGo = new GameObject("Player_Placeholder");
            playerGo.transform.SetParent(root, false);
            playerGo.transform.localPosition = PlayerOffsetPx / SketchPixelsPerUnit;
            var playerRenderer = playerGo.AddComponent<SpriteRenderer>();
            playerRenderer.sprite = player;
            playerRenderer.sortingOrder = 1;
            if (spriteMaterial) playerRenderer.sharedMaterial = spriteMaterial;

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(playerGo.transform, false);
            muzzle.localPosition = MuzzleOffsetPx / SketchPixelsPerUnit;

            LineRenderer tracer = CreateLine("Tracer", playerGo.transform, spriteMaterial, new Color(1.0f, 0.62f, 0.10f, 0.95f), 0.06f, 3);

            var shooter = playerGo.AddComponent<SplitScreenShooter>();
            Edit(shooter, so =>
            {
                Prop(so, "_muzzle").objectReferenceValue = muzzle;
                Prop(so, "_tracer").objectReferenceValue = tracer;
            });
            return shooter;
        }

        static LineRenderer CreateLine(string name, Transform parent, Material material, Color color, float width, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, Vector3.zero);
            line.SetPosition(1, Vector3.right);
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = color;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = sortingOrder;
            if (material) line.sharedMaterial = material;
            line.enabled = false;
            return line;
        }

        static Sprite ImportSketchSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer)
                throw new FileNotFoundException($"Image placeholder introuvable : {path}");

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = SketchPixelsPerUnit;
            settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.alphaIsTransparency = true;
            settings.mipmapEnabled = false;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite)
                throw new InvalidOperationException($"Import du sprite impossible : {path}");
            return sprite;
        }

        /// <summary>Indice du renderer 3D (UniversalRendererData) dans l'asset URP, ajouté par l'import des armes.</summary>
        static int Find3DRendererIndex()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urp)
            {
                var list = new SerializedObject(urp).FindProperty("m_RendererDataList");
                if (list != null)
                {
                    for (int i = 0; i < list.arraySize; i++)
                        if (list.GetArrayElementAtIndex(i).objectReferenceValue is UniversalRendererData)
                            return i;
                }
            }
            throw new InvalidOperationException(
                $"Aucun renderer 3D dans {UrpAssetPath}. Lance d'abord Tools > Rack & Run > Rebuild Weapons & Scene (il ajoute Renderer3D).");
        }

        static void Edit(UnityEngine.Object target, Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static SerializedProperty Rel(SerializedProperty parent, string name)
        {
            var prop = parent.FindPropertyRelative(name);
            if (prop == null)
                throw new InvalidOperationException($"Champ sérialisé introuvable : {parent.propertyPath}.{name}");
            return prop;
        }

        static SerializedProperty Prop(SerializedObject so, string name)
        {
            var prop = so.FindProperty(name);
            if (prop == null)
                throw new InvalidOperationException($"Champ sérialisé introuvable : {so.targetObject.GetType().Name}.{name}");
            return prop;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using RackRun.Weapons;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RackRun.EditorTools
{
    /// <summary>
    /// Imports M16A3 (ambi), M16A2 (ambi), Glock 17, and Mossberg 590A1 into Rack &amp; Run with working URP materials,
    /// populated magazines &amp; cartridges/shells (zero accessories), generated AnimationClips + AnimatorControllers,
    /// and populates Assets/Scenes/TestINeedMoreBoolets.unity.
    /// Runs automatically once on first compile, and can be re-run anytime via Tools/Rack &amp; Run/Rebuild Weapons &amp; Scene.
    /// </summary>
    [InitializeOnLoad]
    public static class RackRunWeaponSetup
    {
        const string SentinelPath = "ProjectSettings/RackRunWeaponsSetup_v4.done";
        const string WeaponsRoot = "Assets/Weapons";
        const string MatDir = WeaponsRoot + "/Materials";
        const string PrefabDir = WeaponsRoot + "/Prefabs";
        const string AnimDir = WeaponsRoot + "/Animations";
        const string ScenePath = "Assets/Scenes/TestINeedMoreBoolets.unity";

        static RackRunWeaponSetup()
        {
            if (!File.Exists(SentinelPath))
            {
                EditorApplication.delayCall += () =>
                {
                    if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                    if (File.Exists(SentinelPath)) return;
                    try
                    {
                        RunAll();
                        File.WriteAllText(SentinelPath, DateTime.UtcNow.ToString("O"));
                    }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex);
                    }
                };
            }
        }

        [MenuItem("Tools/Rack & Run/Rebuild Weapons & Scene")]
        public static void RunAll()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(AnimDir);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextures();
            ConfigureModels();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            int renderer3DIndex = Ensure3DRenderer();

            var mats = CreateMaterials();

            var m16a3Prefab = BuildM16("M16A3", false, mats["M_M16A3"], mats["M_M16_AmbiSelector"], out var m16MagPrefab, out var m16RoundPrefab);
            var m16a2Prefab = BuildM16("M16A2", true, mats["M_M16A2"], mats["M_M16_AmbiSelector"], out _, out _);
            var g17Prefab = BuildGlock17(mats["M_Glock17"], out var g17MagPrefab, out var g17RoundPrefab);
            var m590Prefab = BuildM590(mats["M_M590"], out var m590ShellPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            PopulateScene(renderer3DIndex, m16a3Prefab, m16a2Prefab, g17Prefab, m590Prefab,
                m16MagPrefab, m16RoundPrefab, g17MagPrefab, g17RoundPrefab, m590ShellPrefab);

            Debug.Log("[RackRun] Weapons, materials, mags, bullets, animations, and TestINeedMoreBoolets scene built successfully!");
        }

        // ========================================================================= 1. TEXTURE & MODEL IMPORTERS
        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { WeaponsRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!ti) continue;

                string name = Path.GetFileNameWithoutExtension(path);
                bool isNormal = name.EndsWith("_Normal");
                bool isLinear = name.EndsWith("_MetallicSmoothness") || name.EndsWith("_Occlusion");
                int maxSize = name.Contains("AmbiSelector") ? 1024 : 4096;

                bool changed = false;
                var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != wantType) { ti.textureType = wantType; changed = true; }
                bool wantSrgb = !isNormal && !isLinear;
                if (ti.sRGBTexture != wantSrgb) { ti.sRGBTexture = wantSrgb; changed = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
                if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; changed = true; }
                int wantAniso = (isNormal || isLinear) ? 2 : 4;
                if (ti.anisoLevel != wantAniso) { ti.anisoLevel = wantAniso; changed = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; changed = true; }

                var st = ti.GetPlatformTextureSettings("Standalone");
                var wantFmt = isNormal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
                if (!st.overridden || st.maxTextureSize != maxSize || st.format != wantFmt)
                {
                    ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    {
                        name = "Standalone",
                        overridden = true,
                        maxTextureSize = maxSize,
                        format = wantFmt,
                        compressionQuality = 100
                    });
                    changed = true;
                }

                if (changed) ti.SaveAndReimport();
            }
        }

        static void ConfigureModels()
        {
            string[] fbxs =
            {
                WeaponsRoot + "/M16A3/M16A3.fbx",
                WeaponsRoot + "/M16A2/M16A2.fbx",
                WeaponsRoot + "/Glock17/Glock17.fbx",
                WeaponsRoot + "/Mossberg590/M590.fbx",
            };
            foreach (var path in fbxs)
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!mi) { Debug.LogError("[RackRun] Missing FBX: " + path); continue; }
                mi.globalScale = 1f;
                mi.useFileScale = true;
                mi.importAnimation = false;
                mi.importBlendShapes = true;
                mi.importCameras = false;
                mi.importLights = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.Import;
                mi.meshCompression = ModelImporterMeshCompression.Off;
                mi.isReadable = true; // required for Lockwork vertex-deformed coil & torsion springs!
                mi.optimizeMeshVertices = true;
                mi.optimizeMeshPolygons = true;
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.SaveAndReimport();
            }
        }

        // ========================================================================= 2. URP 3D RENDERER & MATERIALS
        static int Ensure3DRenderer()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
            if (!urp) return 0;

            var so = new SerializedObject(urp);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null) return 0;

            for (int i = 0; i < list.arraySize; i++)
            {
                var obj = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (obj is UniversalRendererData) return i;
            }

            const string r3dPath = "Assets/Settings/Renderer3D.asset";
            var r3d = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(r3dPath);
            if (!r3d)
            {
                r3d = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(r3d, r3dPath);
                EditorUtility.SetDirty(r3d);
            }

            int idx = list.arraySize;
            list.InsertArrayElementAtIndex(idx);
            list.GetArrayElementAtIndex(idx).objectReferenceValue = r3d;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            AssetDatabase.SaveAssets();
            Debug.Log($"[RackRun] Added UniversalRendererData (Renderer3D.asset) at UniversalRP renderer index {idx} (Renderer2D kept at 0).");
            return idx;
        }

        static Dictionary<string, Material> CreateMaterials()
        {
            var sh = Shader.Find("RackRun/WeaponLit");
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (!sh) throw new InvalidOperationException("Shader RackRun/WeaponLit not found");

            Material MakeMat(string matName, string texDir, string stem)
            {
                string path = $"{MatDir}/{matName}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
                else m.shader = sh;

                var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{stem}_BaseMap.png");
                var msTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{stem}_MetallicSmoothness.png");
                var aoTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{stem}_Occlusion.png");
                var nrmTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{stem}_Normal.png");

                m.SetTexture("_BaseMap", baseTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_MetallicGlossMap", msTex);
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Smoothness", 1f);
                m.SetTexture("_OcclusionMap", aoTex);
                m.SetFloat("_OcclusionStrength", 1f);
                m.SetTexture("_BumpMap", nrmTex);
                m.SetFloat("_BumpScale", 1f);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }

            return new Dictionary<string, Material>
            {
                ["M_M16A3"] = MakeMat("M_M16A3", WeaponsRoot + "/M16A3/textures", "M16A3"),
                ["M_M16A2"] = MakeMat("M_M16A2", WeaponsRoot + "/M16A2/textures", "M16A2"),
                ["M_M16_AmbiSelector"] = MakeMat("M_M16_AmbiSelector", WeaponsRoot + "/M16A3/textures", "M16_AmbiSelector"),
                ["M_Glock17"] = MakeMat("M_Glock17", WeaponsRoot + "/Glock17/textures", "Glock17"),
                ["M_M590"] = MakeMat("M_M590", WeaponsRoot + "/Mossberg590/textures", "M590"),
            };
        }

        // ========================================================================= 3. HELPERS (HIERARCHY, JSON, CLIPS)
        static GameObject InstantiateFbx(string fbxPath, string name, Material defaultMat, Dictionary<string, Material> overrides = null)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (!src) throw new InvalidOperationException("Cannot load FBX: " + fbxPath);
            var go = (GameObject)UnityEngine.Object.Instantiate(src);
            go.name = name;
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (overrides != null && overrides.TryGetValue(r.gameObject.name, out var om))
                    r.sharedMaterial = om;
                else
                    r.sharedMaterial = defaultMat;
            }
            return go;
        }

        static Transform FindPart(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static void Reparent(Transform root, Transform parent, params string[] childNames)
        {
            if (!parent) return;
            foreach (var n in childNames)
            {
                var c = FindPart(root, n);
                if (c && c != parent) c.SetParent(parent, true);
            }
        }

        static Transform CreatePivot(Transform root, string pivotName, Vector3 localPosInRoot, params string[] childNames)
        {
            var pivotGo = new GameObject(pivotName);
            var pt = pivotGo.transform;
            pt.SetParent(root, false);
            pt.localPosition = localPosInRoot;
            pt.localRotation = Quaternion.identity;
            pt.localScale = Vector3.one;
            Reparent(root, pt, childNames);
            return pt;
        }

        static string RelPath(Transform root, Transform target)
        {
            var parts = new List<string>();
            var cur = target;
            while (cur && cur != root)
            {
                parts.Add(cur.name);
                cur = cur.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        struct RoundPose { public Vector3 Pos; public Quaternion Rot; }

        static List<RoundPose> ParseMagLoadTable(string jsonAssetPath)
        {
            var list = new List<RoundPose>();
            if (!File.Exists(jsonAssetPath)) return list;
            string txt = File.ReadAllText(jsonAssetPath);
            var rx = new Regex(
                @"""pos""\s*:\s*\[\s*([-0-9.eE+]+)\s*,\s*([-0-9.eE+]+)\s*,\s*([-0-9.eE+]+)\s*\]\s*,\s*""rot_xyzw""\s*:\s*\[\s*([-0-9.eE+]+)\s*,\s*([-0-9.eE+]+)\s*,\s*([-0-9.eE+]+)\s*,\s*([-0-9.eE+]+)\s*\]",
                RegexOptions.Singleline);
            foreach (Match m in rx.Matches(txt))
            {
                float F(int i) => float.Parse(m.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture);
                list.Add(new RoundPose
                {
                    Pos = new Vector3(F(1), F(2), F(3)),
                    Rot = new Quaternion(F(4), F(5), F(6), F(7))
                });
            }
            return list;
        }

        static AnimationClip MakeClip(string path, bool loop = false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip)
            {
                clip = new AnimationClip { frameRate = 60f };
                AssetDatabase.CreateAsset(clip, path);
            }
            else
            {
                clip.ClearCurves();
                clip.frameRate = 60f;
            }
            var s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            return clip;
        }

        static void AddPosCurve(AnimationClip clip, Transform root, Transform t, params (float time, Vector3 offset)[] keys)
        {
            if (!t) return;
            string rp = RelPath(root, t);
            Vector3 p0 = t.localPosition;
            var cx = new AnimationCurve();
            var cy = new AnimationCurve();
            var cz = new AnimationCurve();
            foreach (var (time, off) in keys)
            {
                Vector3 p = p0 + off;
                cx.AddKey(time, p.x);
                cy.AddKey(time, p.y);
                cz.AddKey(time, p.z);
            }
            clip.SetCurve(rp, typeof(Transform), "localPosition.x", cx);
            clip.SetCurve(rp, typeof(Transform), "localPosition.y", cy);
            clip.SetCurve(rp, typeof(Transform), "localPosition.z", cz);
        }

        static void AddRotCurve(AnimationClip clip, Transform root, Transform t, Vector3 axis, params (float time, float deg)[] keys)
        {
            if (!t) return;
            string rp = RelPath(root, t);
            Quaternion r0 = t.localRotation;
            var cx = new AnimationCurve();
            var cy = new AnimationCurve();
            var cz = new AnimationCurve();
            var cw = new AnimationCurve();
            foreach (var (time, deg) in keys)
            {
                Quaternion q = Quaternion.AngleAxis(deg, axis) * r0;
                cx.AddKey(time, q.x);
                cy.AddKey(time, q.y);
                cz.AddKey(time, q.z);
                cw.AddKey(time, q.w);
            }
            clip.SetCurve(rp, typeof(Transform), "localRotation.x", cx);
            clip.SetCurve(rp, typeof(Transform), "localRotation.y", cy);
            clip.SetCurve(rp, typeof(Transform), "localRotation.z", cz);
            clip.SetCurve(rp, typeof(Transform), "localRotation.w", cw);
        }

        static AnimatorController BuildController(string path, AnimationClip idle, params (string name, AnimationClip clip, bool returnToIdle)[] states)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path))
                AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ctrl.layers[0].stateMachine;
            var idleState = sm.AddState("Idle");
            idleState.motion = idle;
            sm.defaultState = idleState;

            foreach (var (name, clip, ret) in states)
            {
                clip.EnsureQuaternionContinuity();
                EditorUtility.SetDirty(clip);
                var st = sm.AddState(name);
                st.motion = clip;
                if (ret)
                {
                    var tr = st.AddTransition(idleState);
                    tr.hasExitTime = true;
                    tr.exitTime = 1f;
                    tr.duration = 0.04f;
                }
            }
            idle.EnsureQuaternionContinuity();
            EditorUtility.SetDirty(idle);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static GameObject SavePrefab(GameObject go, string path)
        {
            var pf = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return pf;
        }

        // ========================================================================= 4. M16A3 & M16A2 (WITH AMBI SELECTOR)
        static GameObject BuildM16(string weaponName, bool isA2, Material rifleMat, Material ambiMat, out GameObject magPrefab, out GameObject roundPrefab)
        {
            string dir = $"{WeaponsRoot}/{weaponName}";
            var go = InstantiateFbx($"{dir}/{weaponName}.fbx", weaponName, rifleMat,
                new Dictionary<string, Material> { ["Selector"] = ambiMat });
            var root = go.transform;

            // Remove any stray optic parts just in case (guaranteed 0 accessories)
            var toDestroy = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Optic_") || t.name.Contains("ACOG")) toDestroy.Add(t.gameObject);
            foreach (var d in toDestroy) UnityEngine.Object.DestroyImmediate(d);

            // Reparent sub-assemblies
            var carrier = FindPart(root, "BoltCarrier");
            Reparent(root, carrier, "CarrierKey", "CarrierKeyScrew_0", "CarrierKeyScrew_1", "FiringPinRetainingPin", "FiringPin");

            var bolt = FindPart(root, "Bolt");
            Reparent(root, bolt, "CamPin", "Extractor", "ExtractorPin", "ExtractorSpring", "ExtractorSpringInsert",
                "Ejector", "EjectorSpring", "EjectorPin", "BoltRing_0", "BoltRing_1", "BoltRing_2");

            var buffer = FindPart(root, "Buffer");
            Reparent(root, buffer, "BufferBumper", "BufferPin", "BufferSpacer",
                "BufferWeight_1", "BufferWeight_2", "BufferWeight_3", "BufferWeight_4", "BufferWeight_5",
                "BufferDisc_1", "BufferDisc_2", "BufferDisc_3", "BufferDisc_4", "BufferDisc_5");

            var ch = FindPart(root, "ChargingHandle");
            Reparent(root, ch, "ChargingHandleLatch", "ChargingHandleLatchPin", "ChargingHandleLatchSpring");

            var coverPivot = CreatePivot(root, "PortCoverPivot", new Vector3(0.016711f, -0.006825f, 0f),
                "PortCover", "PortCoverLatch", "PortCoverLatchPin", "PortCoverLatchSpring");

            var hammer = FindPart(root, isA2 ? "Hammer_A2" : "Hammer");
            Reparent(root, hammer, isA2 ? "HammerPinRetainer_A2" : "HammerPinRetainer");

            var trigger = FindPart(root, isA2 ? "Trigger_A2" : "Trigger");
            if (isA2) Reparent(root, trigger, "DisconnectorSemi_A2", "DisconnectorBurst_A2", "DisconnectorSpringSemi_A2", "DisconnectorSpringBurst_A2");
            else Reparent(root, trigger, "Disconnector", "DisconnectorSpring");

            var selector = FindPart(root, "Selector");
            var boltCatch = FindPart(root, "BoltCatch");
            var magBtn = FindPart(root, "MagCatchButton");
            var magCatch = FindPart(root, "MagCatch");
            var fp = FindPart(root, "FiringPin");
            var chLatch = FindPart(root, "ChargingHandleLatch");
            var mag = FindPart(root, "Magazine");
            var cart = FindPart(root, "Cartridge");

            // Populate 30 loaded 5.56mm rounds inside Magazine using magazine_load_table_unity.json
            // and move MagazineFollower + MagazineSpring to the 30-round loaded position (RigData.M16A3.g.cs)
            // Note: MagazineFollower's pivot is at the curved mag's center of curvature (~290 mm ahead of Magazine),
            // so the rigid motion about Magazine's origin is localPosition = q * fp + t, localRotation = q * fr.
            Reparent(root, mag, "MagazineFollower", "MagazineFloorplate", "MagazineSpring");
            var magFollower = FindPart(root, "MagazineFollower");
            var q30 = new Quaternion(-0.143493f, 0f, 0f, 0.989651f);
            var t30 = new Vector3(0f, -0.142369f, 0.021840f);
            if (magFollower)
            {
                magFollower.localPosition = q30 * magFollower.localPosition + t30;
                magFollower.localRotation = q30 * magFollower.localRotation;
            }
            var magSpring = FindPart(root, "MagazineSpring");
            if (magSpring)
            {
                var mf = magSpring.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh && mf.sharedMesh.bounds.size.y > 1e-4f)
                {
                    float sBottom = mf.sharedMesh.bounds.min.y;
                    Vector3 sp = magSpring.localPosition;
                    Vector3 sc = magSpring.localScale;
                    float bottom = sp.y + sBottom * sc.y + 0.008f; // stay strictly above the slanted floorplate
                    float k = 0.16f;
                    sc.y *= k;
                    magSpring.localScale = sc;
                    magSpring.localRotation = Quaternion.Euler(-15f, 0f, 0f);
                    magSpring.localPosition = new Vector3(sp.x, bottom - sBottom * sc.y, sp.z + 0.004f);
                }
                var smr = magSpring.GetComponent<SkinnedMeshRenderer>();
                if (smr && smr.sharedMesh)
                {
                    int idx = smr.sharedMesh.GetBlendShapeIndex("Full");
                    if (idx >= 0) smr.SetBlendShapeWeight(idx, 100f);
                }
            }
            if (mag && cart)
            {
                var roundsHolder = new GameObject("LoadedRounds").transform;
                roundsHolder.SetParent(mag, false);
                var poses = ParseMagLoadTable($"{dir}/magazine_load_table_unity.json");
                for (int i = 0; i < poses.Count; i++)
                {
                    var rCopy = UnityEngine.Object.Instantiate(cart.gameObject, roundsHolder);
                    rCopy.name = $"Round_556_{i:D2}";
                    rCopy.transform.localPosition = poses[i].Pos;
                    rCopy.transform.localRotation = poses[i].Rot;
                    rCopy.transform.localScale = Vector3.one;
                }
            }

            // Build standalone M16 magazine & 5.56mm round prefabs (once, from M16A3)
            magPrefab = null;
            roundPrefab = null;
            if (!isA2 && mag && cart)
            {
                var magGo = UnityEngine.Object.Instantiate(mag.gameObject);
                magGo.name = "M16_Magazine_Loaded";
                magGo.transform.position = Vector3.zero;
                magGo.transform.rotation = Quaternion.identity;
                magPrefab = SavePrefab(magGo, $"{PrefabDir}/M16_Magazine_Loaded.prefab");

                var rndGo = UnityEngine.Object.Instantiate(cart.gameObject);
                rndGo.name = "M16_Round_556";
                rndGo.transform.position = Vector3.zero;
                rndGo.transform.rotation = Quaternion.identity;
                roundPrefab = SavePrefab(rndGo, $"{PrefabDir}/M16_Round_556.prefab");
            }

            // ---- Generate AnimationClips
            string ad = $"{AnimDir}/{weaponName}";
            float hamFire = isA2 ? 51.5f : 54.25f;
            float hamBack = isA2 ? -35.25f : -32.75f;
            float trigStop = isA2 ? 10.8f : 9.4f;
            Vector3 back = Vector3.back;

            var idle = MakeClip($"{ad}/Idle.anim", true);
            AddPosCurve(idle, root, carrier, (0f, Vector3.zero), (0.5f, Vector3.zero));
            AddRotCurve(idle, root, selector, Vector3.right, (0f, 0f), (0.5f, 0f));

            // Fire_Cycle: trigger pull -> hammer strikes -> bolt unlocks & carrier recoils -> port cover opens -> returns to battery
            var fire = MakeClip($"{ad}/Fire_Cycle.anim", false);
            AddRotCurve(fire, root, trigger, Vector3.right, (0f, 0f), (0.04f, trigStop), (0.14f, trigStop), (0.20f, 0f));
            AddRotCurve(fire, root, hammer, Vector3.right, (0f, 0f), (0.045f, 0f), (0.06f, hamFire), (0.095f, hamBack), (0.15f, 0f));
            AddPosCurve(fire, root, fp, (0f, Vector3.zero), (0.055f, Vector3.zero), (0.062f, Vector3.forward * 0.0028f), (0.075f, Vector3.zero));
            AddPosCurve(fire, root, carrier, (0f, Vector3.zero), (0.065f, Vector3.zero), (0.115f, back * 0.09622f), (0.185f, Vector3.zero));
            AddPosCurve(fire, root, buffer, (0f, Vector3.zero), (0.065f, Vector3.zero), (0.115f, back * 0.09622f), (0.185f, Vector3.zero));
            AddPosCurve(fire, root, bolt, (0f, Vector3.zero), (0.072f, Vector3.zero), (0.115f, back * 0.088f), (0.178f, Vector3.zero), (0.185f, Vector3.zero));
            AddRotCurve(fire, root, bolt, Vector3.back, (0f, 0f), (0.065f, 0f), (0.074f, 22.5f), (0.176f, 22.5f), (0.185f, 0f));
            AddRotCurve(fire, root, coverPivot, Vector3.back, (0f, 0f), (0.075f, 0f), (0.135f, 184.5f), (0.20f, 184.5f));

            // Charge: latch opens, charging handle drags carrier/bolt/buffer back and returns
            var charge = MakeClip($"{ad}/Charge.anim", false);
            AddRotCurve(charge, root, chLatch, Vector3.down, (0f, 0f), (0.08f, 8f), (0.52f, 8f), (0.58f, 0f));
            AddPosCurve(charge, root, ch, (0f, Vector3.zero), (0.08f, Vector3.zero), (0.34f, back * 0.10494f), (0.42f, back * 0.10494f), (0.56f, Vector3.zero));
            AddPosCurve(charge, root, carrier, (0f, Vector3.zero), (0.10f, Vector3.zero), (0.34f, back * 0.09622f), (0.42f, back * 0.09622f), (0.54f, Vector3.zero));
            AddPosCurve(charge, root, buffer, (0f, Vector3.zero), (0.10f, Vector3.zero), (0.34f, back * 0.09622f), (0.42f, back * 0.09622f), (0.54f, Vector3.zero));
            AddPosCurve(charge, root, bolt, (0f, Vector3.zero), (0.13f, Vector3.zero), (0.34f, back * 0.088f), (0.42f, back * 0.088f), (0.52f, Vector3.zero), (0.54f, Vector3.zero));
            AddRotCurve(charge, root, bolt, Vector3.back, (0f, 0f), (0.10f, 0f), (0.13f, 22.5f), (0.52f, 22.5f), (0.54f, 0f));
            AddRotCurve(charge, root, coverPivot, Vector3.back, (0f, 0f), (0.14f, 0f), (0.24f, 184.5f), (0.58f, 184.5f));

            // Mag_Out & Mag_In
            var magOut = MakeClip($"{ad}/Mag_Out.anim", false);
            AddPosCurve(magOut, root, magBtn, (0f, Vector3.zero), (0.08f, Vector3.left * 0.003f), (0.22f, Vector3.left * 0.003f), (0.30f, Vector3.zero));
            AddPosCurve(magOut, root, magCatch, (0f, Vector3.zero), (0.08f, Vector3.left * 0.003f), (0.22f, Vector3.left * 0.003f), (0.30f, Vector3.zero));
            AddPosCurve(magOut, root, mag, (0f, Vector3.zero), (0.08f, Vector3.zero), (0.36f, Vector3.down * 0.145f));

            var magIn = MakeClip($"{ad}/Mag_In.anim", false);
            AddPosCurve(magIn, root, mag, (0f, Vector3.down * 0.145f), (0.28f, Vector3.zero));
            AddPosCurve(magIn, root, magCatch, (0f, Vector3.zero), (0.22f, Vector3.left * 0.002f), (0.28f, Vector3.zero));

            // Bolt_HoldOpen
            var holdOpen = MakeClip($"{ad}/Bolt_HoldOpen.anim", false);
            AddPosCurve(holdOpen, root, carrier, (0f, Vector3.zero), (0.12f, back * 0.09622f), (0.22f, back * 0.084f));
            AddPosCurve(holdOpen, root, buffer, (0f, Vector3.zero), (0.12f, back * 0.09622f), (0.22f, back * 0.084f));
            AddPosCurve(holdOpen, root, bolt, (0f, Vector3.zero), (0.12f, back * 0.088f), (0.22f, back * 0.076f));
            AddRotCurve(holdOpen, root, bolt, Vector3.back, (0f, 0f), (0.04f, 22.5f), (0.22f, 22.5f));
            AddRotCurve(holdOpen, root, boltCatch, Vector3.back, (0f, 0f), (0.12f, -9.3f), (0.22f, -9.3f));
            AddRotCurve(holdOpen, root, coverPivot, Vector3.back, (0f, 0f), (0.10f, 184.5f), (0.22f, 184.5f));

            // Ambi Selector positions (SAFE +90, SEMI 0, AUTO/BURST -90)
            var selSafe = MakeClip($"{ad}/Selector_Safe.anim", false);
            AddRotCurve(selSafe, root, selector, Vector3.right, (0f, 0f), (0.12f, 90f));
            var selSemi = MakeClip($"{ad}/Selector_Semi.anim", false);
            AddRotCurve(selSemi, root, selector, Vector3.right, (0f, 90f), (0.12f, 0f));
            string thirdName = isA2 ? "Selector_Burst" : "Selector_Auto";
            var selThird = MakeClip($"{ad}/{thirdName}.anim", false);
            AddRotCurve(selThird, root, selector, Vector3.right, (0f, 0f), (0.12f, -90f));

            var ctrl = BuildController($"{ad}/{weaponName}.controller", idle,
                ("Fire_Cycle", fire, true),
                ("Charge", charge, true),
                ("Mag_Out", magOut, false),
                ("Mag_In", magIn, true),
                ("Bolt_HoldOpen", holdOpen, false),
                ("Selector_Safe", selSafe, false),
                ("Selector_Semi", selSemi, false),
                (thirdName, selThird, false));

            var anim = go.GetComponent<Animator>();
            if (!anim) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;

            var interactive = go.AddComponent<M16InteractiveWeapon>();
            interactive.IsA2 = isA2;
            interactive.WeaponDisplayName = isA2 ? "M16A2 (Ambi Selector)" : "M16A3 (Ambi Selector)";
            interactive.HotkeySlot = isA2 ? 2 : 1;

            return SavePrefab(go, $"{PrefabDir}/{weaponName}.prefab");
        }

        // ========================================================================= 5. GLOCK 17
        static GameObject BuildGlock17(Material mat, out GameObject magPrefab, out GameObject roundPrefab)
        {
            const string weaponName = "Glock17";
            string dir = $"{WeaponsRoot}/{weaponName}";
            var go = InstantiateFbx($"{dir}/{weaponName}.fbx", weaponName, mat);
            var root = go.transform;

            var slide = FindPart(root, "Slide");
            Reparent(root, slide, "SlideCoverPlate", "FrontSight", "FrontSightScrew", "RearSight",
                "ChannelLiner", "SpacerSleeve", "Extractor", "ExtractorDepressorPlunger", "EDPSpring",
                "SpringLoadedBearing", "FiringPin", "FiringPinSpring", "SpringCupLeft", "SpringCupRight",
                "FiringPinSafety", "FiringPinSafetySpring");

            var barrel = FindPart(root, "Barrel");
            var trigger = FindPart(root, "Trigger");
            var trigSafety = FindPart(root, "TriggerSafety");
            Reparent(root, trigger, "TriggerSafety");

            var slideStop = FindPart(root, "SlideStopLever");
            var magCatch = FindPart(root, "MagCatch");
            var magTube = FindPart(root, "MagTube");
            Reparent(root, magTube, "MagFollower", "MagFloorPlate", "MagInsert", "MagSpring");

            // Group chambered 9mm round (Case + Primer + Bullet) with its CASE HEAD at local Z = 0
            // (In Glock17.fbx the chambered round's case head sits at Z = -4.12 mm per G17Rig.Fx.HeadRest;
            // magazine_load_table_unity.json positions rounds by their case head, so shifting the pivot to Z = -0.00412
            // keeps the chambered round in its exact chamber seat AND aligns all 17 magazine rounds cleanly inside MagTube!)
            var chamberRound = CreatePivot(root, "ChamberRound_9mm", new Vector3(0f, 0f, -0.00412f), "Case", "Primer", "Bullet");

            // Move MagFollower down to the 17-round loaded battery position (-93.702 mm along MagAxis, G17Box.TravelBattery[17])
            // and compress MagSpring's "Full" shape key so the orange follower doesn't poke into the slide gap or clip the rounds!
            Vector3 magAxisUp = new Vector3(0f, 0.95424f, 0.29904f).normalized;
            var g17Follower = FindPart(root, "MagFollower");
            if (g17Follower)
                g17Follower.localPosition += magAxisUp * (-0.093702f);
            var g17Spring = FindPart(root, "MagSpring");
            if (g17Spring)
            {
                var smr = g17Spring.GetComponent<SkinnedMeshRenderer>();
                if (smr && smr.sharedMesh)
                {
                    int idx = smr.sharedMesh.GetBlendShapeIndex("Full");
                    if (idx >= 0) smr.SetBlendShapeWeight(idx, 100f);
                }
            }

            // Populate 17 loaded 9mm rounds inside MagTube using magazine_load_table_unity.json
            if (magTube && chamberRound)
            {
                var roundsHolder = new GameObject("LoadedRounds").transform;
                roundsHolder.SetParent(magTube, false);
                var poses = ParseMagLoadTable($"{dir}/magazine_load_table_unity.json");
                for (int i = 0; i < poses.Count; i++)
                {
                    var rCopy = UnityEngine.Object.Instantiate(chamberRound.gameObject, roundsHolder);
                    rCopy.name = $"Round_9mm_{i:D2}";
                    rCopy.transform.localPosition = poses[i].Pos;
                    rCopy.transform.localRotation = poses[i].Rot;
                    rCopy.transform.localScale = Vector3.one;
                }
            }

            // Standalone Glock 17 mag & 9mm round prefabs
            magPrefab = null;
            roundPrefab = null;
            if (magTube && chamberRound)
            {
                var magGo = UnityEngine.Object.Instantiate(magTube.gameObject);
                magGo.name = "Glock17_Magazine_Loaded";
                magGo.transform.position = Vector3.zero;
                magGo.transform.rotation = Quaternion.identity;
                magPrefab = SavePrefab(magGo, $"{PrefabDir}/Glock17_Magazine_Loaded.prefab");

                var rndGo = UnityEngine.Object.Instantiate(chamberRound.gameObject);
                rndGo.name = "Glock17_Round_9mm";
                rndGo.transform.position = Vector3.zero;
                rndGo.transform.rotation = Quaternion.identity;
                roundPrefab = SavePrefab(rndGo, $"{PrefabDir}/Glock17_Round_9mm.prefab");
            }

            // ---- Generate AnimationClips
            string ad = $"{AnimDir}/{weaponName}";
            Vector3 back = Vector3.back;
            // G17 grip mag well axis (out = downward-rearward along 17.4 deg grip lean)
            Vector3 magOutDir = new Vector3(0f, -0.95424f, -0.29904f).normalized;

            var idle = MakeClip($"{ad}/Idle.anim", true);
            AddPosCurve(idle, root, slide, (0f, Vector3.zero), (0.5f, Vector3.zero));

            // Fire_Cycle: trigger safety + trigger pull -> slide recoils 46mm + barrel tilts down 4.5 deg -> returns to battery
            var fire = MakeClip($"{ad}/Fire_Cycle.anim", false);
            AddRotCurve(fire, root, trigSafety, Vector3.right, (0f, 0f), (0.025f, 13f), (0.12f, 13f), (0.17f, 0f));
            AddRotCurve(fire, root, trigger, Vector3.right, (0f, 0f), (0.05f, 27.37f), (0.12f, 27.37f), (0.18f, 0f));
            AddPosCurve(fire, root, slide, (0f, Vector3.zero), (0.055f, Vector3.zero), (0.095f, back * 0.046f), (0.165f, Vector3.zero));
            AddPosCurve(fire, root, barrel, (0f, Vector3.zero), (0.055f, Vector3.zero), (0.072f, new Vector3(0f, -0.0028f, -0.0042f)),
                (0.148f, new Vector3(0f, -0.0028f, -0.0042f)), (0.165f, Vector3.zero));
            AddRotCurve(fire, root, barrel, Vector3.right, (0f, 0f), (0.055f, 0f), (0.072f, 4.5f), (0.148f, 4.5f), (0.165f, 0f));

            // Rack_Slide
            var rack = MakeClip($"{ad}/Rack_Slide.anim", false);
            AddPosCurve(rack, root, slide, (0f, Vector3.zero), (0.24f, back * 0.046f), (0.32f, back * 0.046f), (0.44f, Vector3.zero));
            AddPosCurve(rack, root, barrel, (0f, Vector3.zero), (0.06f, new Vector3(0f, -0.0028f, -0.0042f)),
                (0.38f, new Vector3(0f, -0.0028f, -0.0042f)), (0.44f, Vector3.zero));
            AddRotCurve(rack, root, barrel, Vector3.right, (0f, 0f), (0.06f, 4.5f), (0.38f, 4.5f), (0.44f, 0f));

            // Mag_Out & Mag_In
            var magOut = MakeClip($"{ad}/Mag_Out.anim", false);
            AddPosCurve(magOut, root, magCatch, (0f, Vector3.zero), (0.06f, Vector3.right * 0.0022f), (0.18f, Vector3.right * 0.0022f), (0.25f, Vector3.zero));
            AddPosCurve(magOut, root, magTube, (0f, Vector3.zero), (0.06f, Vector3.zero), (0.32f, magOutDir * 0.135f));

            var magIn = MakeClip($"{ad}/Mag_In.anim", false);
            AddPosCurve(magIn, root, magTube, (0f, magOutDir * 0.135f), (0.26f, Vector3.zero));

            // Slide_HoldOpen
            var holdOpen = MakeClip($"{ad}/Slide_HoldOpen.anim", false);
            AddPosCurve(holdOpen, root, slide, (0f, Vector3.zero), (0.12f, back * 0.046f), (0.20f, back * 0.0386f));
            AddPosCurve(holdOpen, root, barrel, (0f, Vector3.zero), (0.05f, new Vector3(0f, -0.0028f, -0.0042f)), (0.20f, new Vector3(0f, -0.0028f, -0.0042f)));
            AddRotCurve(holdOpen, root, barrel, Vector3.right, (0f, 0f), (0.05f, 4.5f), (0.20f, 4.5f));
            AddRotCurve(holdOpen, root, slideStop, Vector3.right, (0f, 0f), (0.12f, 2.77f), (0.20f, 2.77f));

            var ctrl = BuildController($"{ad}/{weaponName}.controller", idle,
                ("Fire_Cycle", fire, true),
                ("Rack_Slide", rack, true),
                ("Mag_Out", magOut, false),
                ("Mag_In", magIn, true),
                ("Slide_HoldOpen", holdOpen, false));

            var anim = go.GetComponent<Animator>();
            if (!anim) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;

            var interactive = go.AddComponent<G17InteractiveWeapon>();
            interactive.WeaponDisplayName = "Glock 17 Gen 5";
            interactive.HotkeySlot = 3;

            return SavePrefab(go, $"{PrefabDir}/{weaponName}.prefab");
        }

        // ========================================================================= 6. MOSSBERG 590A1
        static GameObject BuildM590(Material mat, out GameObject shellPrefab)
        {
            const string weaponName = "M590";
            string dir = $"{WeaponsRoot}/Mossberg590";
            var go = InstantiateFbx($"{dir}/{weaponName}.fbx", weaponName, mat);
            var root = go.transform;

            var actionSlide = FindPart(root, "ActionSlide");
            Reparent(root, actionSlide, "Forend", "ActionSlideNut", "AntiRattleSpring", "BoltSlide");

            var bolt = FindPart(root, "Bolt");
            var boltLock = FindPart(root, "BoltLock");
            var fp = FindPart(root, "FiringPin");
            Reparent(root, bolt, "BoltLockPin", "BoltLock", "FiringPin", "FiringPinCollar", "FiringPinSpring",
                "FiringPinRetPin", "ExtractorRH", "ExtractorLH", "ExtractorPinRH", "ExtractorPinLH",
                "ExtractorSpringRH", "ExtractorSpringLH");

            var safety = FindPart(root, "SafetyButton");
            Reparent(root, safety, "SafetyDetentPlate", "SafetyScrew", "SafetyBlock");

            var hammer = FindPart(root, "Hammer");
            var trigger = FindPart(root, "Trigger");
            var lockLever = FindPart(root, "ActionLockLever");
            var elevator = FindPart(root, "Elevator");
            var magTube = FindPart(root, "MagazineTube");

            // Group chambered 12ga shell (Shell_0_Head + Shell_0_Hull) under ChamberShell_12ga
            var chamberShell = CreatePivot(root, "ChamberShell_12ga", Vector3.zero, "Shell_0_Head", "Shell_0_Hull");

            // Populate 7 loaded 12ga 00 buckshot shells inside the magazine tube (Pitch = 64.7 mm, TubeHead Y = -0.028, Z = -0.0158, rim at -0.016)
            if (magTube && chamberShell)
            {
                var tubeHolder = new GameObject("TubeShells").transform;
                tubeHolder.SetParent(root, false);
                const float pitch = 0.0647f;
                for (int i = 0; i < 7; i++)
                {
                    var sCopy = UnityEngine.Object.Instantiate(chamberShell.gameObject, tubeHolder);
                    sCopy.name = $"Shell_12ga_{i:D2}";
                    sCopy.transform.localPosition = new Vector3(0f, -0.028f, 0.0002f + pitch * i);
                    sCopy.transform.localRotation = Quaternion.identity;
                    sCopy.transform.localScale = Vector3.one;
                }
            }

            // Standalone 12ga shell prefab
            shellPrefab = null;
            if (chamberShell)
            {
                var shGo = UnityEngine.Object.Instantiate(chamberShell.gameObject);
                shGo.name = "M590_Shell_12ga";
                shGo.transform.position = Vector3.zero;
                shGo.transform.rotation = Quaternion.identity;
                shellPrefab = SavePrefab(shGo, $"{PrefabDir}/M590_Shell_12ga.prefab");
            }

            // Add an animated loading shell (hidden at rest, pops into loading port during Load_Shell)
            Transform loadShell = null;
            if (chamberShell)
            {
                var lsGo = UnityEngine.Object.Instantiate(chamberShell.gameObject, root);
                lsGo.name = "LoadingShell_12ga";
                lsGo.transform.localPosition = new Vector3(0f, -0.095f, -0.075f);
                lsGo.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                loadShell = lsGo.transform;
                loadShell.localScale = Vector3.zero; // hidden in Idle, shown during Load_Shell
            }

            // ---- Generate AnimationClips
            string ad = $"{AnimDir}/{weaponName}";
            Vector3 back = Vector3.back;
            // M590 tang safety travel: 7.5 mm forward up 11.5 deg channel
            Vector3 toFire = new Vector3(0f, 0.19937f, 0.97992f) * 0.0075f;

            var idle = MakeClip($"{ad}/Idle.anim", true);
            AddPosCurve(idle, root, actionSlide, (0f, Vector3.zero), (0.5f, Vector3.zero));
            AddRotCurve(idle, root, hammer, Vector3.right, (0f, 26.25f), (0.5f, 26.25f));

            // Fire_Shot: trigger pulls -> hammer falls 26.25 -> 90 deg -> firing pin strikes 1.5 mm
            var fire = MakeClip($"{ad}/Fire_Shot.anim", false);
            AddRotCurve(fire, root, trigger, Vector3.right, (0f, 0f), (0.05f, 8.75f), (0.16f, 8.75f), (0.22f, 0f));
            AddRotCurve(fire, root, hammer, Vector3.right, (0f, 26.25f), (0.05f, 26.25f), (0.07f, 90f), (0.22f, 90f));
            AddPosCurve(fire, root, fp, (0f, Vector3.zero), (0.065f, Vector3.zero), (0.073f, Vector3.forward * 0.0015f), (0.095f, Vector3.zero));

            // Pump_Cycle: action lock trips -> fore-end & action slide back 92 mm -> bolt lock tilts 8 deg & bolt back 80 mm -> elevator swings 13.6 deg -> pushes forward
            var pump = MakeClip($"{ad}/Pump_Cycle.anim", false);
            AddRotCurve(pump, root, lockLever, Vector3.right, (0f, 0f), (0.05f, 4f), (0.14f, 4f), (0.20f, 0f));
            AddPosCurve(pump, root, actionSlide, (0f, Vector3.zero), (0.04f, Vector3.zero), (0.26f, back * 0.092f), (0.34f, back * 0.092f), (0.58f, Vector3.zero));
            AddPosCurve(pump, root, bolt, (0f, Vector3.zero), (0.08f, Vector3.zero), (0.26f, back * 0.080f), (0.34f, back * 0.080f), (0.54f, Vector3.zero), (0.58f, Vector3.zero));
            AddRotCurve(pump, root, boltLock, Vector3.right, (0f, 0f), (0.04f, 0f), (0.08f, 8f), (0.54f, 8f), (0.58f, 0f));
            AddRotCurve(pump, root, elevator, Vector3.right, (0f, 0f), (0.20f, 0f), (0.32f, 13.6f), (0.46f, 13.6f), (0.56f, 0f));
            AddRotCurve(pump, root, hammer, Vector3.right, (0f, 90f), (0.14f, 90f), (0.26f, 23f), (0.38f, 26.25f), (0.58f, 26.25f));

            // Safety_Fire & Safety_Safe
            var safFire = MakeClip($"{ad}/Safety_Fire.anim", false);
            AddPosCurve(safFire, root, safety, (0f, Vector3.zero), (0.12f, toFire));
            var safSafe = MakeClip($"{ad}/Safety_Safe.anim", false);
            AddPosCurve(safSafe, root, safety, (0f, toFire), (0.12f, Vector3.zero));

            // Load_Shell: elevator lifts slightly, shell slides up through loading port into magazine tube
            var load = MakeClip($"{ad}/Load_Shell.anim", false);
            AddRotCurve(load, root, elevator, Vector3.right, (0f, 0f), (0.14f, 10f), (0.36f, 10f), (0.48f, 0f));
            if (loadShell)
            {
                string lrp = RelPath(root, loadShell);
                var sx = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.02f, 1f), new Keyframe(0.42f, 1f), new Keyframe(0.46f, 0f));
                load.SetCurve(lrp, typeof(Transform), "localScale.x", sx);
                load.SetCurve(lrp, typeof(Transform), "localScale.y", sx);
                load.SetCurve(lrp, typeof(Transform), "localScale.z", sx);
                AddPosCurve(load, root, loadShell,
                    (0f, Vector3.zero),
                    (0.16f, new Vector3(0f, 0.055f, 0.025f)),
                    (0.38f, new Vector3(0f, 0.067f, 0.080f)),
                    (0.48f, new Vector3(0f, 0.067f, 0.080f)));
                AddRotCurve(load, root, loadShell, Vector3.right, (0f, 0f), (0.18f, 22f), (0.48f, 22f));
            }

            var ctrl = BuildController($"{ad}/{weaponName}.controller", idle,
                ("Fire_Shot", fire, true),
                ("Pump_Cycle", pump, true),
                ("Safety_Fire", safFire, false),
                ("Safety_Safe", safSafe, false),
                ("Load_Shell", load, true));

            var anim = go.GetComponent<Animator>();
            if (!anim) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;

            var interactive = go.AddComponent<M590InteractiveWeapon>();
            interactive.WeaponDisplayName = "Mossberg 590A1";
            interactive.HotkeySlot = 4;

            return SavePrefab(go, $"{PrefabDir}/{weaponName}.prefab");
        }

        // ========================================================================= 7. POPULATE SCENE TestINeedMoreBoolets.unity
        static void PopulateScene(
            int renderer3DIndex,
            GameObject m16a3Prefab, GameObject m16a2Prefab, GameObject g17Prefab, GameObject m590Prefab,
            GameObject m16MagPrefab, GameObject m16RoundPrefab, GameObject g17MagPrefab, GameObject g17RoundPrefab,
            GameObject m590ShellPrefab)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Remove old generated showcase root if re-running
            foreach (var rootObj in scene.GetRootGameObjects())
            {
                if (rootObj.name == "RackRun_Weapons" || rootObj.name == "RackRun_Lighting")
                    UnityEngine.Object.DestroyImmediate(rootObj);
            }

            // Configure Main Camera for crisp 3D URP PBR view (using Renderer3D index!)
            var cam = Camera.main;
            if (!cam) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (!cam)
            {
                var cgo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }
            cam.orthographic = false;
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.84f, 0.87f, 0.90f, 1f);
            cam.transform.position = new Vector3(0.0f, 0.02f, -1.85f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.0f, 0f) - cam.transform.position, Vector3.up);

            var uacd = cam.GetComponent<UniversalAdditionalCameraData>();
            if (!uacd) uacd = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            uacd.SetRenderer(renderer3DIndex);
            uacd.renderShadows = true;
            uacd.renderPostProcessing = true;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            uacd.antialiasingQuality = AntialiasingQuality.High;
            uacd.dithering = true;

            // Attach 100% mouse-only 2D/orbit weapon interactor to Main Camera
            var interactor = cam.GetComponent<WeaponMouseInteractor>();
            if (!interactor) cam.gameObject.AddComponent<WeaponMouseInteractor>();

            // Studio 3-point lighting for PBR steel/polymer/brass readability
            var lightRoot = new GameObject("RackRun_Lighting").transform;
            void AddDirLight(string name, Vector3 euler, Color color, float intensity, LightShadows shadows)
            {
                var lgo = new GameObject(name);
                lgo.transform.SetParent(lightRoot, false);
                lgo.transform.rotation = Quaternion.Euler(euler);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Directional;
                l.color = color;
                l.intensity = intensity;
                l.shadows = shadows;
            }
            AddDirLight("Key Light", new Vector3(38f, 32f, 0f), new Color(1.0f, 0.98f, 0.95f), 1.6f, LightShadows.Soft);
            AddDirLight("Fill Light", new Vector3(18f, -135f, 0f), new Color(0.78f, 0.85f, 1.0f), 0.65f, LightShadows.None);
            AddDirLight("Rim Light", new Vector3(-25f, 175f, 0f), new Color(0.92f, 0.95f, 1.0f), 0.45f, LightShadows.None);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.76f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.54f, 0.59f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.35f, 0.39f);

            // Spawn weapons & spare mags/bullets cleanly in a 2x2 showcase facing right-side toward camera (Y = +90 deg)
            var showcase = new GameObject("RackRun_Weapons").transform;
            Quaternion rightFaceCam = Quaternion.Euler(0f, 90f, 0f);

            GameObject Place(GameObject pf, string name, Vector3 pos, Quaternion rot)
            {
                if (!pf) return null;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, showcase);
                inst.name = name;
                inst.transform.position = pos;
                inst.transform.rotation = rot;
                return inst;
            }

            // Top-left: M16A3 (with Ambi Selector) + spare loaded 30-rd mag + 3x 5.56mm rounds
            Place(m16a3Prefab, "M16A3", new Vector3(-0.58f, 0.24f, 0f), rightFaceCam);
            Place(m16MagPrefab, "M16A3_SpareMag_Loaded", new Vector3(-0.78f, 0.04f, -0.02f), rightFaceCam);
            for (int i = 0; i < 3; i++)
                Place(m16RoundPrefab, $"M16A3_Round_556_{i + 1}", new Vector3(-0.62f + i * 0.022f, 0.01f, -0.02f), Quaternion.Euler(-90f, 0f, 0f));

            // Top-right: M16A2 (with Ambi Selector) + spare loaded 30-rd mag + 3x 5.56mm rounds
            Place(m16a2Prefab, "M16A2", new Vector3(0.56f, 0.24f, 0f), rightFaceCam);
            Place(m16MagPrefab, "M16A2_SpareMag_Loaded", new Vector3(0.36f, 0.04f, -0.02f), rightFaceCam);
            for (int i = 0; i < 3; i++)
                Place(m16RoundPrefab, $"M16A2_Round_556_{i + 1}", new Vector3(0.52f + i * 0.022f, 0.01f, -0.02f), Quaternion.Euler(-90f, 0f, 0f));

            // Bottom-left: Glock 17 Gen 5 + spare loaded 17-rd mag + 3x 9mm rounds
            Place(g17Prefab, "Glock17", new Vector3(-0.55f, -0.22f, 0f), rightFaceCam);
            Place(g17MagPrefab, "Glock17_SpareMag_Loaded", new Vector3(-0.36f, -0.34f, -0.02f), rightFaceCam);
            for (int i = 0; i < 3; i++)
                Place(g17RoundPrefab, $"Glock17_Round_9mm_{i + 1}", new Vector3(-0.26f + i * 0.018f, -0.34f, -0.02f), Quaternion.Euler(-90f, 0f, 0f));

            // Bottom-right: Mossberg 590A1 + 4x 12ga buckshot shells
            Place(m590Prefab, "M590", new Vector3(0.42f, -0.24f, 0f), rightFaceCam);
            for (int i = 0; i < 4; i++)
                Place(m590ShellPrefab, $"M590_Shell_12ga_{i + 1}", new Vector3(0.18f + i * 0.032f, -0.40f, -0.02f), Quaternion.Euler(-90f, 0f, 0f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}

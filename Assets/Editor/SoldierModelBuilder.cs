using System.IO;
using RackAndRun.Combat;
using RackAndRun.UI;
using RackAndRun.Visuals;
using RackAndRun.Weapon;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Génère le prefab du soldat à partir de simples cubes colorés.
    /// Les cotes viennent de la planche « Vues de modélisation » : elles sont saisies en pixels du dessin
    /// (x = vers l'avant, y = vers le bas, z = latéral, négatif = côté droit du personnage),
    /// puis converties en unités Unity. Le personnage regarde vers +X, pieds posés sur y = 0.
    /// Chaque articulation est un objet vide placé sur son pivot, pour pouvoir animer les membres par rotation.
    /// </summary>
    public static class SoldierModelBuilder
    {
        private const string OutputFolder = "Assets/Art/Characters/Player";
        private const string MaterialFolder = OutputFolder + "/Materials";
        private const string PrefabPath = OutputFolder + "/Soldier.prefab";
        private const string ShaderName = "Universal Render Pipeline/Unlit";

        // Repères du dessin : axe vertical du corps et ligne du sol, en pixels.
        private const float OriginX = 165f;
        private const float FloorY = 640f;

        // Le dessin fait 630 px de haut, le personnage 1,8 unité dans le jeu.
        private const float PixelToUnit = 1.8f / 630f;

        private static Mesh _cubeMesh;

        [MenuItem("RackAndRun/Generate Soldier Model")]
        public static void Generate()
        {
            bool prefabExists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            if (prefabExists && !Application.isBatchMode)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Régénérer le soldat",
                    "Le prefab Soldier existe déjà. Le régénérer écrase les modifications faites à la main.",
                    "Régénérer",
                    "Annuler");
                if (!overwrite)
                {
                    return;
                }
            }

            Build();
        }

        /// <summary>Génère le prefab sans demander de confirmation.</summary>
        public static void Build()
        {
            EnsureFolder(MaterialFolder);
            _cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            var root = new GameObject("Soldier");
            try
            {
                BuildBody(root.transform);
                AddPlayerComponents(root);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log($"Soldat généré : {PrefabPath}");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Ce que les ennemis attendent de leur cible : tag Player, collision, vie, état de l'arme.
        private static void AddPlayerComponents(GameObject root)
        {
            root.tag = "Player";

            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.5f, 1.8f);
            box.offset = new Vector2(0f, 0.9f);

            var health = new SerializedObject(root.AddComponent<Health>());
            health.FindProperty("_maxHealth").floatValue = 10f;
            health.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<WeaponStatus>();
            root.AddComponent<PlayerHealthUI>();
            root.AddComponent<PixelArtStyle>();
            root.AddComponent<HeldWeaponVisual>();
        }

        private static void BuildBody(Transform root)
        {
            // Palette du héros pixel art du niveau (JungleArtGenerator.PlayerFrame) : chemise verte, pantalon beige,
            // chapeau et ceinture bruns, écharpe rouge. Le beige et le brun le détachent des buissons verts.
            Material uniformLight = GetMaterial("UniformLight", "5FA54A");
            Material uniformMid = GetMaterial("UniformMid", "3F7F3B");
            Material vestMid = GetMaterial("VestMid", "2B5A2A");
            Material webLight = GetMaterial("WebLight", "B07A44");
            Material webMid = GetMaterial("WebMid", "4A2E1A");
            Material skinLight = GetMaterial("SkinLight", "E2A877");
            Material skinMid = GetMaterial("SkinMid", "B97E55");
            Material skinDark = GetMaterial("SkinDark", "94694A");
            Material hair = GetMaterial("Hair", "4A2E1A");
            Material eye = GetMaterial("Eye", "1A1410");
            Material helmetLight = GetMaterial("HelmetLight", "B07A44");
            Material helmetMid = GetMaterial("HelmetMid", "8A5A32");
            Material helmetBand = GetMaterial("HelmetBand", "4A2E1A");
            Material accent = GetMaterial("Accent", "D0483B");
            Material accentDark = GetMaterial("AccentDark", "9E3329");
            Material metal = GetMaterial("Metal", "4F4A44");

            // Bassin et ceinturon.
            Transform hips = AddBone(root, "Hips", 165f, 400f, 0f);
            AddBox(hips, "Pelvis", uniformMid, 108f, 220f, 372f, 406f, -74f, 74f);
            AddBox(hips, "Belt", webMid, 102f, 226f, 346f, 372f, -78f, 78f);
            AddBox(hips, "Pouch_R", webLight, 194f, 234f, 338f, 390f, -68f, -30f);
            AddBox(hips, "Pouch_L", webLight, 194f, 234f, 338f, 390f, 30f, 68f);
            AddBox(hips, "ButtPack", webMid, 72f, 108f, 338f, 394f, -38f, 38f);
            AddBox(hips, "Canteen", vestMid, 116f, 152f, 352f, 404f, -94f, -76f);
            AddBox(hips, "CanteenCap", metal, 126f, 140f, 344f, 352f, -90f, -80f);

            // Buste, gilet et foulard.
            Transform torso = AddBone(hips, "Torso", 165f, 346f, 0f);
            AddBox(torso, "Vest", vestMid, 104f, 224f, 210f, 346f, -76f, 76f);
            AddBox(torso, "Strap_Front_R", webMid, 224f, 228f, 212f, 346f, -44f, -28f);
            AddBox(torso, "Strap_Front_L", webMid, 224f, 228f, 212f, 346f, 28f, 44f);
            AddBox(torso, "Strap_Back_R", webMid, 100f, 104f, 212f, 346f, -44f, -28f);
            AddBox(torso, "Strap_Back_L", webMid, 100f, 104f, 212f, 346f, 28f, 44f);
            AddBox(torso, "Bandana", accent, 124f, 208f, 192f, 226f, -54f, 54f);
            AddBox(torso, "BandanaKnot", accentDark, 96f, 126f, 202f, 236f, -10f, 10f);

            // Tête et casque.
            Transform head = AddBone(torso, "Head", 165f, 200f, 0f);
            AddBox(head, "Neck", skinDark, 140f, 188f, 180f, 210f, -24f, 24f);
            AddBox(head, "Skull", skinLight, 110f, 228f, 100f, 190f, -62f, 62f);
            AddBox(head, "Hair", hair, 106f, 140f, 100f, 162f, -64f, 64f);
            AddBox(head, "Nose", skinMid, 228f, 242f, 128f, 152f, -9f, 9f);
            AddBox(head, "Eye_R", eye, 204f, 230f, 119f, 132f, -64f, -40f);
            AddBox(head, "Eye_L", eye, 204f, 230f, 119f, 132f, 40f, 64f);
            AddBox(head, "Ear_R", skinMid, 148f, 168f, 120f, 150f, -70f, -62f);
            AddBox(head, "Ear_L", skinMid, 148f, 168f, 120f, 150f, 62f, 70f);
            AddBox(head, "Helmet", helmetMid, 88f, 252f, 58f, 116f, -80f, 80f);
            AddBox(head, "HelmetTop", helmetLight, 112f, 228f, 14f, 58f, -58f, 58f);
            AddBox(head, "HelmetBand", helmetBand, 86f, 254f, 88f, 102f, -82f, 82f);

            BuildArm(torso, true);
            BuildArm(torso, false);
            BuildLeg(hips, true);
            BuildLeg(hips, false);
            BuildWeapons(torso);
        }

        // Les trois armes du jeu, en cubes, sous un pivot placé à l'épaule côté caméra. HeldWeaponVisual montre
        // celle de la zone d'arme et oriente le pivot vers le viseur. Cotes en pixels du jeu (16 par unité),
        // canon vers +x, origine sur le pivot : le bout du canon tombe à ~0,6 unité, là où partent les balles.
        private static void BuildWeapons(Transform torso)
        {
            // Devant le bras côté caméra (sa face avant est à z = -121) : la main ne cache pas l'arme.
            Transform pivot = AddBone(torso, "WeaponPivot", 165f, 230f, -126f);
            const string Black = "1A1410", Dark = "2A211D", Metal = "4F4A44", Wood = "6E4526", WoodDark = "3E2614";

            var m16 = new GameObject("Gun_M16").transform;
            m16.SetParent(pivot, false);
            GunBox(m16, "Stock", "Gun_Black", Black, -3, 1, -1, 1.5f);
            GunBox(m16, "Receiver", "Gun_Dark", Dark, 1, 6, -0.5f, 1.5f);
            GunBox(m16, "CarryHandle", "Gun_Dark", Dark, 2, 5, 1.5f, 2.5f);
            GunBox(m16, "Handguard", "Gun_Black", Black, 6, 9, -0.25f, 1.25f);
            GunBox(m16, "FrontSight", "Gun_Dark", Dark, 8, 9, 1.25f, 2.5f);
            GunBox(m16, "Barrel", "Gun_Metal", Metal, 9, 11, 0.25f, 0.75f);
            GunBox(m16, "Magazine", "Gun_Dark", Dark, 3, 5, -3, -0.5f);
            GunBox(m16, "Grip", "Gun_Black", Black, 1.5f, 2.5f, -2, -0.5f);

            var g17 = new GameObject("Gun_G17").transform;
            g17.SetParent(pivot, false);
            GunBox(g17, "Slide", "Gun_Metal", Metal, 5, 10, 0.5f, 1.5f);
            GunBox(g17, "Frame", "Gun_Dark", Dark, 5, 9, -0.25f, 0.5f);
            GunBox(g17, "Grip", "Gun_Dark", Dark, 5, 6.5f, -2, -0.25f);
            GunBox(g17, "TriggerGuard", "Gun_Black", Black, 6.5f, 7.5f, -1, -0.25f);

            var m590 = new GameObject("Gun_M590").transform;
            m590.SetParent(pivot, false);
            GunBox(m590, "Stock", "Gun_Wood", Wood, -3, 1, -1, 1);
            GunBox(m590, "Receiver", "Gun_Dark", Dark, 1, 5, -0.5f, 1.25f);
            GunBox(m590, "Barrel", "Gun_Metal", Metal, 5, 11, 0.5f, 1);
            GunBox(m590, "Tube", "Gun_Dark", Dark, 5, 10, -0.25f, 0.4f);
            GunBox(m590, "Pump", "Gun_WoodDark", WoodDark, 6, 9, -0.6f, 0.6f);

            g17.gameObject.SetActive(false);
            m590.gameObject.SetActive(false);
        }

        // Pavé d'arme en pixels du jeu, relatif au pivot, épais d'un pixel.
        private static void GunBox(Transform parent, string name, string material, string hex, float x0, float x1, float y0, float y1)
        {
            const float px = 1f / 16f;
            var box = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            box.GetComponent<MeshFilter>().sharedMesh = _cubeMesh;
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(material, hex);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f) * px;
            box.transform.localScale = new Vector3(x1 - x0, y1 - y0, 1f) * px;
        }

        // Le côté droit est celui que voit la caméra : il prend les tons clairs, le côté gauche les tons sombres,
        // pour que les deux bras et les deux jambes restent distincts en vue de profil.
        private static void BuildArm(Transform torso, bool right)
        {
            float side = right ? -1f : 1f;
            string suffix = right ? "_R" : "_L";
            Material sleeve = right ? GetMaterial("UniformMid", "3F7F3B") : GetMaterial("UniformDark", "2B5A2A");
            Material cuff = right ? GetMaterial("UniformLight", "5FA54A") : GetMaterial("UniformMid", "3F7F3B");
            Material skin = right ? GetMaterial("SkinLight", "E2A877") : GetMaterial("SkinMid", "B97E55");

            Transform upperArm = AddBone(torso, "UpperArm" + suffix, 165f, 230f, side * 97f);
            AddBox(upperArm, "Sleeve", sleeve, 138f, 192f, 222f, 302f, side * 76f, side * 118f);
            AddBox(upperArm, "Cuff", cuff, 134f, 196f, 294f, 316f, side * 73f, side * 121f);

            Transform forearm = AddBone(upperArm, "Forearm" + suffix, 166f, 312f, side * 97f);
            AddBox(forearm, "Forearm", skin, 146f, 190f, 312f, 380f, side * 79f, side * 115f);

            Transform hand = AddBone(forearm, "Hand" + suffix, 170f, 380f, side * 97f);
            AddBox(hand, "Hand", skin, 144f, 200f, 378f, 430f, side * 77f, side * 119f);
        }

        private static void BuildLeg(Transform hips, bool right)
        {
            float side = right ? -1f : 1f;
            string suffix = right ? "_R" : "_L";
            Material trousers = right ? GetMaterial("TrousersLight", "B38B5C") : GetMaterial("TrousersDark", "8A6A44");
            Material pocket = right ? GetMaterial("TrousersDark", "8A6A44") : GetMaterial("TrousersLight", "B38B5C");
            Material flap = right ? GetMaterial("TrousersHi", "C9A06A") : GetMaterial("TrousersLight", "B38B5C");
            Material bootNylon = GetMaterial("BootNylon", "5A3A26");
            Material bootUpper = GetMaterial("BootUpper", "3A2418");
            Material bootSole = GetMaterial("BootSole", "1E120C");

            Transform thigh = AddBone(hips, "Thigh" + suffix, 167f, 404f, side * 40f);
            AddBox(thigh, "Thigh", trousers, 120f, 212f, 400f, 476f, side * 5f, side * 76f);
            AddBox(thigh, "Pocket", pocket, 146f, 198f, 430f, 482f, side * 76f, side * 82f);
            AddBox(thigh, "PocketFlap", flap, 144f, 200f, 426f, 442f, side * 76f, side * 84f);

            Transform shin = AddBone(thigh, "Shin" + suffix, 168f, 476f, side * 40f);
            AddBox(shin, "Shin", trousers, 128f, 206f, 476f, 548f, side * 7f, side * 74f);

            Transform foot = AddBone(shin, "Foot" + suffix, 168f, 556f, side * 40f);
            AddBox(foot, "Ankle", bootNylon, 132f, 208f, 548f, 600f, side * 9f, side * 72f);
            AddBox(foot, "Boot", bootUpper, 126f, 258f, 596f, 630f, side * 5f, side * 76f);
            AddBox(foot, "Sole", bootSole, 124f, 260f, 630f, 640f, side * 4f, side * 77f);
        }

        private static Transform AddBone(Transform parent, string name, float x, float y, float z)
        {
            var bone = new GameObject(name);
            bone.transform.SetParent(parent, false);
            bone.transform.position = ToWorld(x, y, z);
            return bone.transform;
        }

        private static void AddBox(Transform parent, string name, Material material,
            float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var box = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            box.GetComponent<MeshFilter>().sharedMesh = _cubeMesh;

            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            box.transform.SetParent(parent, false);
            box.transform.position = ToWorld((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            box.transform.localScale = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)) * PixelToUnit;
        }

        // Pixels du dessin vers unités Unity : l'axe y du dessin descend, celui d'Unity monte.
        private static Vector3 ToWorld(float x, float y, float z)
        {
            return new Vector3(x - OriginX, FloorY - y, z) * PixelToUnit;
        }

        private static Material GetMaterial(string name, string hex)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find(ShaderName);
                if (shader == null)
                {
                    Debug.LogError($"Shader introuvable : {ShaderName}");
                    shader = Shader.Find("Sprites/Default");
                }

                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (ColorUtility.TryParseHtmlString("#" + hex, out Color color))
            {
                material.color = color;
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

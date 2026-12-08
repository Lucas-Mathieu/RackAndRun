using System.IO;
using RackAndRun.Combat;
using RackAndRun.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Génère les prefabs des ennemis (infanterie, cafard) et de leur projectile, en cubes comme le soldat.
    /// Les réglages de gameplay posés ici ne sont que des valeurs de départ : ils s'ajustent ensuite dans l'Inspector.
    /// </summary>
    public static class EnemyPrefabBuilder
    {
        private const string OutputFolder = "Assets/Art/Characters/Enemies";
        private const string MaterialFolder = OutputFolder + "/Materials";

        [MenuItem("RackAndRun/Generate Enemy Prefabs")]
        public static void Generate()
        {
            bool alreadyGenerated = File.Exists(OutputFolder + "/Infantry.prefab");
            if (alreadyGenerated && !Application.isBatchMode && !EditorUtility.DisplayDialog(
                    "Régénérer les ennemis",
                    "Les prefabs existent déjà. Les régénérer écrase les réglages faits dans l'Inspector.",
                    "Régénérer",
                    "Annuler"))
            {
                return;
            }

            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();

            Projectile bullet = BuildBullet();
            BuildInfantry(bullet);
            BuildCafard();

            AssetDatabase.SaveAssets();
            Debug.Log($"Ennemis générés dans {OutputFolder}");
        }

        private static Projectile BuildBullet()
        {
            var root = new GameObject("EnemyBullet");
            root.AddComponent<Rigidbody2D>().gravityScale = 0f;
            CircleCollider2D trigger = root.AddComponent<CircleCollider2D>();
            trigger.radius = 0.08f;
            trigger.isTrigger = true;
            root.AddComponent<Projectile>();
            AddBox(root.transform, "Tracer", "Bullet", "F2C94C", Vector3.zero, new Vector3(0.3f, 0.08f, 0.08f));

            return Save(root).GetComponent<Projectile>();
        }

        private static void BuildInfantry(Projectile bullet)
        {
            GameObject root = NewEnemy("Infantry", new Vector2(0.4f, 1.8f), out Transform model);
            AddBox(model, "Legs", "InfantryTrousers", "4A4636", new Vector3(0f, 0.4f, 0f), new Vector3(0.3f, 0.8f, 0.4f));
            AddBox(model, "Torso", "InfantryUniform", "B8A46A", new Vector3(0f, 1.1f, 0f), new Vector3(0.36f, 0.6f, 0.5f));
            AddBox(model, "Head", "InfantrySkin", "D9A679", new Vector3(0.02f, 1.55f, 0f), new Vector3(0.3f, 0.3f, 0.34f));
            AddBox(model, "Hat", "InfantryHat", "8C7A45", new Vector3(0.02f, 1.74f, 0f), new Vector3(0.5f, 0.1f, 0.5f));
            AddBox(model, "Rifle", "InfantryRifle", "2B2B2B", new Vector3(0.45f, 1.1f, -0.28f), new Vector3(0.8f, 0.08f, 0.06f));

            var enemy = new SerializedObject(root.GetComponent<Enemy>());
            enemy.FindProperty("_attackRange").floatValue = 7f;
            enemy.FindProperty("_moveSpeed").floatValue = 2f;
            enemy.FindProperty("_attackCooldown").floatValue = 1.5f;
            enemy.FindProperty("_projectilePrefab").objectReferenceValue = bullet;
            enemy.FindProperty("_muzzleOffset").vector2Value = new Vector2(0.9f, 1.1f);
            enemy.FindProperty("_model").objectReferenceValue = model;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            SetMaxHealth(root, 3f);

            Save(root);
        }

        private static void BuildCafard()
        {
            GameObject root = NewEnemy("Cafard", new Vector2(0.7f, 0.75f), out Transform model);
            AddBox(model, "Legs", "CafardLegs", "2A1A10", new Vector3(0f, 0.12f, 0f), new Vector3(0.5f, 0.24f, 0.6f));
            AddBox(model, "Body", "CafardShell", "5A3A22", new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.4f, 0.5f));
            AddBox(model, "Head", "CafardHead", "3B2416", new Vector3(0.35f, 0.6f, 0f), new Vector3(0.25f, 0.25f, 0.3f));

            var enemy = new SerializedObject(root.GetComponent<Enemy>());
            enemy.FindProperty("_attackRange").floatValue = 0.9f;
            enemy.FindProperty("_moveSpeed").floatValue = 3.5f;
            enemy.FindProperty("_attackCooldown").floatValue = 0.8f;
            enemy.FindProperty("_rushWhenPlayerBusy").boolValue = true;
            enemy.FindProperty("_model").objectReferenceValue = model;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            SetMaxHealth(root, 2f);

            Save(root);
        }

        // Racine physique (corps, collision, vie, IA) + enfant « Model » qui porte les cubes, pivot aux pieds.
        private static GameObject NewEnemy(string name, Vector2 colliderSize, out Transform model)
        {
            var root = new GameObject(name);
            root.AddComponent<Rigidbody2D>().freezeRotation = true;
            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = colliderSize;
            box.offset = new Vector2(0f, colliderSize.y * 0.5f);
            root.AddComponent<Health>();
            root.AddComponent<Enemy>();

            model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            return root;
        }

        private static void SetMaxHealth(GameObject root, float value)
        {
            var health = new SerializedObject(root.GetComponent<Health>());
            health.FindProperty("_maxHealth").floatValue = value;
            health.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Save(GameObject root)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{OutputFolder}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddBox(Transform parent, string name, string materialName, string hex, Vector3 center, Vector3 size)
        {
            var box = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            box.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(materialName, hex);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
        }

        private static Material GetMaterial(string name, string hex)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}

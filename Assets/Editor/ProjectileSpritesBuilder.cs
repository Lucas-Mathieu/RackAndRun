using System.Collections.Generic;
using System.Linq;
using RackAndRun.Combat;
using RackAndRun.Visuals;
using UnityEditor;
using UnityEngine;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Menu « Tools/Rack &amp; Run/Appliquer les sprites des projectiles » : remplace les cubes provisoires de la grenade,
    /// de son explosion et des jets du frelon (feu, glu, et leurs zones au sol) par les sprites pixel art de
    /// <see cref="SpriteFolder"/>. Règle aussi l'import des images (16 px par unité, filtre Point, sans compression).
    /// Les collisions, dégâts et durées de jeu des prefabs ne changent pas.
    /// </summary>
    public static class ProjectileSpritesBuilder
    {
        private const string PrefabFolder = "Assets/Art/Characters/Enemies";
        private const string SpriteFolder = PrefabFolder + "/Sprites";
        private const string SpriteMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        private const float PixelsPerUnit = 16f;
        private const int SortingOrder = 7;
        private const string VisualName = "Sprite";

        /// <summary>Réglages d'un prefab : images, point d'ancrage, cadence et boucle.</summary>
        private struct Entry
        {
            public string Prefab;
            public string Frames;
            public Vector2 Pivot;
            public float FrameDuration;
            public bool Loop;
            public bool RandomStart;
        }

        private static readonly Entry[] Entries =
        {
            // Projectiles : pivot au centre, comme leur collider circulaire. Ils tournent en vol (Rigidbody2D).
            new Entry { Prefab = "Grenade", Frames = "Grenade", Pivot = new Vector2(0.5f, 0.5f), FrameDuration = 1f, Loop = true },
            new Entry { Prefab = "FireBomb", Frames = "FireBomb", Pivot = new Vector2(0.5f, 0.5f), FrameDuration = 0.1f, Loop = true, RandomStart = true },
            new Entry { Prefab = "GlueBomb", Frames = "GlueBomb", Pivot = new Vector2(0.5f, 0.5f), FrameDuration = 1f, Loop = true },
            // Explosion : la boule de feu juste au-dessus du point d'impact, la base de la colonne au ras du sol. Jouée une fois.
            new Entry { Prefab = "Explosion", Frames = "Explosion", Pivot = new Vector2(0.5f, 0.24f), FrameDuration = 0.08f, Loop = false },
            // Zones : posées au sol (pivot en bas, le pixel du bas un peu enfoncé dans le sol).
            new Entry { Prefab = "FireZone", Frames = "FireZone", Pivot = new Vector2(0.5f, 1f / 20f), FrameDuration = 0.12f, Loop = true, RandomStart = true },
            new Entry { Prefab = "GlueZone", Frames = "GlueZone", Pivot = new Vector2(0.5f, 1f / 10f), FrameDuration = 0.3f, Loop = true, RandomStart = true },
        };

        [MenuItem("Tools/Rack & Run/Appliquer les sprites des projectiles")]
        public static void Apply()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
            foreach (Entry entry in Entries)
            {
                Sprite[] frames = ImportFrames(entry.Frames, entry.Pivot);
                if (frames.Length == 0)
                {
                    Debug.LogError($"[RackAndRun] Aucune image « {entry.Frames}_N.png » dans {SpriteFolder}.");
                    continue;
                }

                ApplyToPrefab(entry, frames, material);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[RackAndRun] Sprites des projectiles appliqués.");
        }

        // Règle l'import de chaque image (Sprite, 16 px/u, Point, sans compression ni mipmap) puis les charge dans l'ordre.
        private static Sprite[] ImportFrames(string name, Vector2 pivot)
        {
            var sprites = new List<Sprite>();
            for (int i = 0; ; i++)
            {
                string path = $"{SpriteFolder}/{name}_{i}.png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    break;
                }

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.textureType = TextureImporterType.Sprite;
                settings.spriteMode = (int)SpriteImportMode.Single;
                settings.spritePixelsPerUnit = PixelsPerUnit;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.filterMode = FilterMode.Point;
                settings.mipmapEnabled = false;
                settings.alphaIsTransparency = true;
                settings.wrapMode = TextureWrapMode.Clamp;
                importer.SetTextureSettings(settings);
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();

                sprites.Add(AssetDatabase.LoadAssetAtPath<Sprite>(path));
            }

            return sprites.Where(s => s != null).ToArray();
        }

        private static void ApplyToPrefab(Entry entry, Sprite[] frames, Material material)
        {
            string path = $"{PrefabFolder}/{entry.Prefab}.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // Les anciens cubes (et un ancien sprite si l'outil a déjà tourné) disparaissent.
                foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                {
                    if (child.name == VisualName || child.GetComponent<MeshRenderer>() != null)
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                var visual = new GameObject(VisualName);
                visual.transform.SetParent(root.transform, false);

                var renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sortingOrder = SortingOrder;
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }

                var animator = new SerializedObject(visual.AddComponent<SpriteSequencePlayer>());
                SerializedProperty list = animator.FindProperty("_frames");
                list.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                }

                animator.FindProperty("_frameDuration").floatValue = entry.FrameDuration;
                animator.FindProperty("_loop").boolValue = entry.Loop;
                animator.FindProperty("_randomStart").boolValue = entry.RandomStart;
                animator.ApplyModifiedPropertiesWithoutUndo();

                // Explosion : les images font déjà grossir la boule de feu ; l'effet vit le temps de l'animation.
                if (root.TryGetComponent(out TimedEffect effect))
                {
                    var so = new SerializedObject(effect);
                    so.FindProperty("_duration").floatValue = frames.Length * entry.FrameDuration;
                    so.FindProperty("_startScale").floatValue = 1f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}

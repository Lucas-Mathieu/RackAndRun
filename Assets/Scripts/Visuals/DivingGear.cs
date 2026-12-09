using System.Collections.Generic;
using RackAndRun.Enemies;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Équipe tous les ennemis de la scène d'un masque de plongée et d'un tuba, en cubes. À poser une fois dans
    /// une scène de niveau aquatique : les ennemis des autres niveaux n'en ont pas. Purement visuel.
    /// </summary>
    /// <remarks>
    /// Les pièces sont ajoutées sous l'os « Head » de chaque ennemi, aux deux côtés de la tête car les ennemis
    /// se retournent par un demi-tour (voir EnemyPrefabBuilder.Models). Cotes en pixels du jeu (16 par unité),
    /// dans le repère des modèles d'EnemyPrefabBuilder.Models.
    /// </remarks>
    public class DivingGear : MonoBehaviour
    {
        private const float Px = 1f / 16f;
        private const string GearName = "DivingGear";

        [Tooltip("Intervalle de recherche des ennemis apparus en cours de partie (s).")]
        [SerializeField, Min(0.1f)] private float _scanInterval = 0.5f;
        [SerializeField] private Color _frameColor = new Color32(0x2A, 0x21, 0x1D, 0xFF);
        [SerializeField] private Color _glassColor = new Color32(0x3A, 0x9B, 0xA3, 0xFF);
        [SerializeField] private Color _tubeColor = new Color32(0xF2, 0x8A, 0x3A, 0xFF);
        [SerializeField] private Color _tipColor = new Color32(0xFF, 0xE0, 0x7A, 0xFF);

        // Masque et tuba d'un type d'ennemi, en pixels absolus du modèle. Pivot = position de l'os « Head ».
        private struct Layout
        {
            public Vector3 HeadPivot;
            public Vector4 Mask;      // x0, x1, y0, y1 du cadre du masque (devant les yeux)
            public float MaskZ;       // demi-largeur du masque
            public Vector4 Tube;      // x0, x1, y0, y1 du tube, sur le côté de la tête
            public float TubeZ;       // distance du tube au centre de la tête
            public float MouthX;      // bout avant de l'embout, vers la bouche
            public float MouthY;      // bas de l'embout
        }

        private static readonly Layout Infantry = new Layout
        {
            HeadPivot = new Vector3(0, 23, 0), Mask = new Vector4(2, 5, 25, 28), MaskZ = 3.3f,
            Tube = new Vector4(0, 1, 25, 34), TubeZ = 3.2f, MouthX = 3.5f, MouthY = 24
        };

        private static readonly Layout Heavy = new Layout
        {
            HeadPivot = new Vector3(0, 29, 0), Mask = new Vector4(2, 5, 31, 34), MaskZ = 3.8f,
            Tube = new Vector4(-1, 0, 31, 41), TubeZ = 3.8f, MouthX = 3.5f, MouthY = 30
        };

        private static readonly Layout Cafard = new Layout
        {
            HeadPivot = new Vector3(7, 6, 0), Mask = new Vector4(8.5f, 11, 4.5f, 7.5f), MaskZ = 2.9f,
            Tube = new Vector4(7, 8, 6, 13), TubeZ = 2.5f, MouthX = 10, MouthY = 3.5f
        };

        private static readonly Layout Hornet = new Layout
        {
            HeadPivot = new Vector3(3, 1, 0), Mask = new Vector4(5.5f, 8, 0.5f, 3.5f), MaskZ = 2.9f,
            Tube = new Vector4(3, 4, 2, 8), TubeZ = 2.5f, MouthX = 6.5f, MouthY = -0.8f
        };

        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
        private Mesh _cube;
        private float _nextScan;

        private void Update()
        {
            if (Time.time < _nextScan)
            {
                return;
            }

            _nextScan = Time.time + _scanInterval;
            foreach (EnemyBase enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                Equip(enemy.transform);
            }
        }

        private void OnDestroy()
        {
            foreach (Material material in _materials.Values)
            {
                Destroy(material);
            }
        }

        private void Equip(Transform enemy)
        {
            Transform head = FindDeep(enemy, "Head", true);
            if (head == null || head.Find(GearName) != null)
            {
                return;
            }

            Layout layout = FindDeep(enemy, "Wing_R", false) != null ? Hornet
                : FindDeep(enemy, "Leg0_R", false) != null ? Cafard
                : FindDeep(head, "Helmet", false) != null ? Heavy
                : Infantry;

            // Même calque et ordre d'affichage que le reste de l'ennemi.
            Renderer reference = head.GetComponentInChildren<Renderer>();
            var gear = new GameObject(GearName).transform;
            gear.SetParent(head, false);

            Vector4 m = layout.Mask;
            Box(gear, layout, "Mask", _frameColor, m.x, m.y, m.z, m.w, -layout.MaskZ, layout.MaskZ, reference);
            // Vitre : avant du masque, entourée d'un pixel de cadre en haut et en bas.
            Box(gear, layout, "Glass", _glassColor, m.y - 1.4f, m.y + 0.1f, m.z + 0.6f, m.w - 0.6f,
                -layout.MaskZ - 0.1f, layout.MaskZ + 0.1f, reference);

            Vector4 t = layout.Tube;
            foreach (float side in new[] { -1f, 1f })
            {
                float z = layout.TubeZ * side;
                string suffix = side < 0 ? "_R" : "_L";
                Box(gear, layout, "Tube" + suffix, _tubeColor, t.x, t.y, t.z, t.w, z - 0.25f * side, z + 0.25f * side, reference);
                Box(gear, layout, "Tip" + suffix, _tipColor, t.x - 0.2f, t.y + 0.2f, t.w - 0.5f, t.w + 0.5f,
                    z - 0.3f * side, z + 0.3f * side, reference);
                Box(gear, layout, "Mouthpiece" + suffix, _tubeColor, t.y, layout.MouthX, layout.MouthY, layout.MouthY + 0.8f,
                    z - 0.15f * side, z + 0.15f * side, reference);
            }

            // Le contour pixel art de l'ennemi est recalculé pour englober le nouvel équipement.
            if (enemy.TryGetComponent(out PixelArtStyle style) && style.enabled)
            {
                style.enabled = false;
                style.enabled = true;
            }
        }

        private void Box(Transform parent, Layout layout, string name, Color color,
            float x0, float x1, float y0, float y1, float z0, float z1, Renderer reference)
        {
            if (_cube == null)
            {
                _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            }

            var box = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            box.GetComponent<MeshFilter>().sharedMesh = _cube;
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (reference != null)
            {
                renderer.sortingLayerID = reference.sortingLayerID;
                renderer.sortingOrder = reference.sortingOrder;
            }

            var center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = (center - layout.HeadPivot) * Px;
            box.transform.localScale = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)) * Px;
        }

        private Material MaterialFor(Color color)
        {
            if (!_materials.TryGetValue(color, out Material material))
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = color, name = "DivingGear" };
                _materials[color] = material;
            }

            return material;
        }

        // Os « Head » : le premier objet de ce nom qui a des enfants (le cube de tête du cafard s'appelle aussi « Head »).
        private static Transform FindDeep(Transform root, string name, bool mustHaveChildren)
        {
            if (root.name == name && (!mustHaveChildren || root.childCount > 0))
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name, mustHaveChildren);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}

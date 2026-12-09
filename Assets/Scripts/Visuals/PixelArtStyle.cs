using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Contour pixel art autour de la silhouette d'un personnage en cubes, comme le contour des sprites du décor.
    /// Purement visuel, à poser sur la racine du personnage ; ne touche ni aux matériaux ni aux pièces.
    /// </summary>
    /// <remarks>
    /// Chaque pièce reçoit une copie un peu plus grande, aplatie sur un plan juste derrière le personnage :
    /// les pièces la recouvrent partout sauf sur le bord extérieur, ce qui donne un contour continu
    /// de la silhouette entière, sans trait parasite à l'intérieur.
    /// </remarks>
    [ExecuteAlways]
    public class PixelArtStyle : MonoBehaviour
    {
        // Plan des contours, derrière les faces visibles des pièces mais devant le décor (z = 0).
        private const float OutlinePlaneOffset = -0.02f;

        [Tooltip("Densité de pixels du décor : l'épaisseur du contour se compte dans ces pixels.")]
        [SerializeField] private float _pixelsPerUnit = 16f;
        [Tooltip("Couleur du contour, reprise du contour des sprites du niveau.")]
        [SerializeField] private Color _outlineColor = new Color32(0x1A, 0x14, 0x10, 0xFF);
        [SerializeField, Min(0f)] private float _outlinePixels = 1f;

        private static Material _outlineMaterial;

        private readonly List<(MeshRenderer Part, MeshRenderer Outline)> _outlines = new List<(MeshRenderer, MeshRenderer)>();
        private readonly List<SnappedChild> _snapped = new List<SnappedChild>();
        private bool _dirty;

        // Enfant visuel recalé sur la grille ; on retient ce qu'on a écrit pour ne pas cumuler les décalages.
        private class SnappedChild
        {
            public Transform Transform;
            public Vector3 LastWritten;
            public Vector3 LastOffset;
        }

        private void OnEnable()
        {
            Apply();
        }

        private void OnDisable()
        {
            Clear();
        }

        // Unity interdit de créer ou détruire des objets dans OnValidate : on réapplique à la frame suivante.
        private void OnValidate()
        {
            _dirty = true;
        }

        private void Update()
        {
            if (_dirty)
            {
                _dirty = false;
                Apply();
            }
        }

        private void LateUpdate()
        {
            if (Application.isPlaying)
            {
                SnapToPixelGrid();
            }

            // Les pièces bougent (animations, demi-tour des ennemis) : on garde les contours sur leur plan à chaque frame.
            float planeZ = transform.position.z + OutlinePlaneOffset;
            foreach ((MeshRenderer part, MeshRenderer outline) in _outlines)
            {
                if (part == null || outline == null)
                {
                    continue;
                }

                // Une pièce passée derrière le plan (côté opposé à la caméra) est cachée par le décor :
                // son contour la ferait réapparaître en silhouette sombre.
                outline.enabled = part.enabled && part.gameObject.activeInHierarchy && part.bounds.min.z <= planeZ;

                Vector3 position = outline.transform.position;
                position.z = planeZ;
                outline.transform.position = position;
            }
        }

        /// <summary>
        /// La caméra du jeu rend à 16 px par unité. Un personnage placé entre deux pixels voit ses pièces fines
        /// (sangles, contour) gagner ou perdre un pixel d'une frame à l'autre : on cale le visuel sur la grille.
        /// Seul le visuel bouge, jamais la racine physique.
        /// </summary>
        private void SnapToPixelGrid()
        {
            if (_snapped.Count == 0)
            {
                foreach (Transform child in transform)
                {
                    if (child.GetComponentInChildren<MeshRenderer>(true) != null)
                    {
                        _snapped.Add(new SnappedChild { Transform = child, LastWritten = child.localPosition });
                    }
                }
            }

            foreach (SnappedChild child in _snapped)
            {
                // Si un autre script a replacé l'enfant (accroupissement), sa position est la nouvelle base.
                Vector3 current = child.Transform.localPosition;
                Vector3 basePosition = current == child.LastWritten ? current - child.LastOffset : current;

                // C'est la position de l'enfant qu'on cale, pas celle de la racine : son décalage local n'est pas
                // forcément un nombre entier de pixels.
                Vector3 world = transform.TransformPoint(basePosition);
                world.x = Mathf.Round(world.x * _pixelsPerUnit) / _pixelsPerUnit;
                world.y = Mathf.Round(world.y * _pixelsPerUnit) / _pixelsPerUnit;
                Vector3 snapped = transform.InverseTransformPoint(world);
                snapped.z = basePosition.z;

                child.LastWritten = snapped;
                child.LastOffset = snapped - basePosition;
                child.Transform.localPosition = snapped;
            }
        }

        private void RestoreSnappedChildren()
        {
            foreach (SnappedChild child in _snapped)
            {
                if (child.Transform != null && child.Transform.localPosition == child.LastWritten)
                {
                    child.Transform.localPosition -= child.LastOffset;
                }
            }

            _snapped.Clear();
        }

        private void Clear()
        {
            RestoreSnappedChildren();

            foreach (MeshRenderer renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (IsOutline(renderer))
                {
                    DestroySafe(renderer.gameObject);
                }
            }

            _outlines.Clear();
        }

        private void Apply()
        {
            // Les contours ne sont pas sauvegardés mais survivent à un rechargement des scripts : on repart de zéro.
            Clear();
            if (_outlinePixels <= 0f)
            {
                return;
            }

            Material material = OutlineMaterial();
            material.color = _outlineColor;

            Vector3 rootScale = Abs(transform.lossyScale);
            float thickness = _outlinePixels / _pixelsPerUnit;

            // En jeu, Destroy est différé : les anciens contours sont encore là, on les écarte.
            var parts = new List<MeshRenderer>(GetComponentsInChildren<MeshRenderer>(true));
            parts.RemoveAll(IsOutline);
            foreach (MeshRenderer part in parts)
            {
                Vector3 size = Divide(Abs(part.transform.lossyScale), rootScale);
                _outlines.Add((part, CreateOutline(part, size, thickness, material)));
            }

            LateUpdate();
        }

        private static MeshRenderer CreateOutline(MeshRenderer part, Vector3 size, float thickness, Material material)
        {
            var outline = new GameObject(part.name + "_Outline", typeof(MeshFilter), typeof(MeshRenderer))
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            outline.GetComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;

            var renderer = outline.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // Le renderer 2D trie d'abord par calque et ordre : le contour doit être rangé avec sa pièce.
            renderer.sortingLayerID = part.sortingLayerID;
            renderer.sortingOrder = part.sortingOrder;

            outline.transform.SetParent(part.transform, false);
            outline.transform.localScale = new Vector3(
                1f + 2f * thickness / size.x,
                1f + 2f * thickness / size.y,
                0.001f / size.z);
            return renderer;
        }

        private static bool IsOutline(Renderer renderer) => (renderer.gameObject.hideFlags & HideFlags.DontSave) != 0;

        private static Material OutlineMaterial()
        {
            if (_outlineMaterial != null)
            {
                return _outlineMaterial;
            }

            _outlineMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                name = "PixelArtOutline",
                hideFlags = HideFlags.HideAndDontSave
            };
            _outlineMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            return _outlineMaterial;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

        private static void DestroySafe(Object target)
        {
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}

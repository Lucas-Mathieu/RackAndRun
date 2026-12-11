using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Pavé du décor de la cinématique (mur, sol, poutre…) dont la texture pixel art garde la densité du jeu, 16 px
    /// par mètre, quelle que soit sa taille : les UV suivent la position et l'échelle de l'objet au lieu d'étirer la
    /// texture sur chaque face. Deux pavés alignés se raccordent donc sans couture. La taille se règle avec l'échelle.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PixelBox : MonoBehaviour
    {
        [Tooltip("Densité du décor du jeu, en pixels par mètre.")]
        [SerializeField, Min(1f)] private float _pixelsPerUnit = 16f;
        [Tooltip("Largeur de la texture, en pixels (elle se répète au-delà).")]
        [SerializeField, Min(1)] private int _texturePixels = 64;
        [Tooltip("Décalage de la texture, en pixels.")]
        [SerializeField] private Vector2 _offsetPixels;

        // Faces du cube unité : normale et axe vertical de la texture (l'axe horizontal s'en déduit).
        private static readonly Vector3[] Normals =
        {
            Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down,
        };

        private static readonly Vector3[] Ups =
        {
            Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.forward, Vector3.forward,
        };

        private Mesh _mesh;
        private Matrix4x4 _builtMatrix;

        private void OnEnable()
        {
            Rebuild();
        }

        private void OnValidate()
        {
            _builtMatrix = Matrix4x4.zero;
        }

        private void Update()
        {
            // Dans l'éditeur, le pavé se recalcule dès qu'on le déplace ou l'étire ; en jeu le décor ne bouge pas.
            if (!Application.isPlaying && transform.localToWorldMatrix != _builtMatrix)
            {
                Rebuild();
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_mesh);
                }
                else
                {
                    DestroyImmediate(_mesh);
                }
            }
        }

        /// <summary>Recalcule le maillage et ses UV d'après la position et l'échelle actuelles.</summary>
        public void Rebuild()
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "PixelBox", hideFlags = HideFlags.DontSave };
            }

            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            // Tangentes : sans elles, le relief des normal maps partirait dans tous les sens.
            var tangents = new Vector4[24];
            var triangles = new int[36];
            float k = _pixelsPerUnit / _texturePixels;
            Vector2 offset = _offsetPixels / _texturePixels;

            for (int f = 0; f < 6; f++)
            {
                Vector3 n = Normals[f];
                Vector3 v = Ups[f];
                Vector3 u = Vector3.Cross(n, v);
                // Axes de la face dans le monde : la texture se cale sur des mètres réels, pas sur le cube unité.
                Vector3 uWorld = transform.TransformDirection(u).normalized;
                Vector3 vWorld = transform.TransformDirection(v).normalized;
                int b = f * 4;
                for (int c = 0; c < 4; c++)
                {
                    float su = c < 2 ? -0.5f : 0.5f;
                    float sv = c == 1 || c == 2 ? 0.5f : -0.5f;
                    Vector3 local = n * 0.5f + u * su + v * sv;
                    Vector3 world = transform.TransformPoint(local);
                    vertices[b + c] = local;
                    normals[b + c] = n;
                    uvs[b + c] = new Vector2(Vector3.Dot(world, uWorld), Vector3.Dot(world, vWorld)) * k + offset;
                    // L'axe u de la texture ; le signe -1 fait pointer la bitangente (normale × tangente) vers v.
                    tangents[b + c] = new Vector4(u.x, u.y, u.z, -1f);
                }

                int t = f * 6;
                triangles[t] = b;
                triangles[t + 1] = b + 1;
                triangles[t + 2] = b + 2;
                triangles[t + 3] = b;
                triangles[t + 4] = b + 2;
                triangles[t + 5] = b + 3;
            }

            _mesh.Clear();
            _mesh.vertices = vertices;
            _mesh.normals = normals;
            _mesh.uv = uvs;
            _mesh.tangents = tangents;
            _mesh.triangles = triangles;
            _mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _builtMatrix = transform.localToWorldMatrix;
        }
    }
}

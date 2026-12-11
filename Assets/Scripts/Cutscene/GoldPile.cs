using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Montagne de pièces d'or de la salle du trésor : un tas bosselé généré à partir de son rayon et de sa hauteur,
    /// texturé vu du dessus à 16 px par mètre, avec des étincelles qui scintillent à sa surface en jeu.
    /// <see cref="HeightAt"/> donne la hauteur du tas en un point, pour y poser le héros, le coffre ou les pièces.
    /// Le tas ne doit être ni tourné ni mis à l'échelle : sa taille se règle avec ses rayons et sa hauteur.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GoldPile : MonoBehaviour
    {
        /// <summary>Tous les tas actifs, pour trouver la surface sous un point.</summary>
        public static readonly List<GoldPile> All = new List<GoldPile>();

        [Header("Forme")]
        [SerializeField, Min(0.1f)] private float _radiusX = 4f;
        [SerializeField, Min(0.1f)] private float _radiusZ = 4f;
        [SerializeField, Min(0.05f)] private float _height = 2f;
        [Tooltip("Amplitude des bosses, en mètres.")]
        [SerializeField, Min(0f)] private float _lumps = 0.18f;
        [SerializeField] private int _seed = 1;
        [SerializeField, Range(8, 40)] private int _rings = 20;
        [SerializeField, Range(12, 96)] private int _segments = 56;

        [Header("Texture")]
        [SerializeField, Min(1f)] private float _pixelsPerUnit = 16f;
        [SerializeField, Min(1)] private int _texturePixels = 64;

        [Header("Étincelles (en jeu)")]
        [SerializeField, Min(0)] private int _sparkles = 18;
        [SerializeField] private Material _sparkleMaterial;
        [SerializeField, Min(0.01f)] private float _sparkleSize = 0.28f;

        private Mesh _mesh;
        private Vector3 _builtPosition = new Vector3(float.NaN, 0f, 0f);
        private readonly List<Sparkle> _sparkleList = new List<Sparkle>();

        private class Sparkle
        {
            public Transform Transform;
            public float Phase;
            public float Speed;
            public Vector2 Spot;
        }

        public float RadiusX => _radiusX;
        public float RadiusZ => _radiusZ;
        public float Height => _height;

        private void OnEnable()
        {
            All.Add(this);
            Rebuild();
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        private void OnValidate()
        {
            _builtPosition = new Vector3(float.NaN, 0f, 0f);
        }

        private void Start()
        {
            if (Application.isPlaying)
            {
                SpawnSparkles();
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                if (transform.position != _builtPosition)
                {
                    Rebuild();
                }

                return;
            }

            Camera cam = Camera.main;
            foreach (Sparkle s in _sparkleList)
            {
                // Scintillement bref : l'étincelle n'apparaît qu'au sommet de son cycle, puis change de place.
                float cycle = Time.time * s.Speed + s.Phase;
                float wave = Mathf.Max(0f, Mathf.Sin(cycle * Mathf.PI * 2f));
                float size = Mathf.Pow(wave, 6f) * _sparkleSize;
                if (size <= 0.001f && Mathf.Repeat(cycle, 1f) > 0.55f)
                {
                    s.Spot = RandomSpot();
                }

                Vector3 surface = SurfacePoint(s.Spot) + Vector3.up * 0.06f;
                s.Transform.position = surface;
                s.Transform.localScale = Vector3.one * size;
                if (cam != null)
                {
                    s.Transform.rotation = cam.transform.rotation;
                }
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

        /// <summary>Hauteur du tas sous ce point du monde (sa base hors du tas).</summary>
        public float HeightAt(Vector3 world)
        {
            Vector3 local = world - transform.position;
            return transform.position.y + LocalHeight(local.x, local.z);
        }

        /// <summary>Le point du monde est-il au-dessus du tas ?</summary>
        public bool Covers(Vector3 world)
        {
            Vector3 local = world - transform.position;
            float r = Mathf.Sqrt(Sq(local.x / _radiusX) + Sq(local.z / _radiusZ));
            return r < 1f;
        }

        /// <summary>Hauteur de la surface d'or la plus haute sous ce point, ou <paramref name="fallback"/> hors des tas.</summary>
        public static float SurfaceAt(Vector3 world, float fallback)
        {
            float best = fallback;
            foreach (GoldPile pile in All)
            {
                if (pile.Covers(world))
                {
                    best = Mathf.Max(best, pile.HeightAt(world));
                }
            }

            return best;
        }

        private float LocalHeight(float x, float z)
        {
            float r = Mathf.Sqrt(Sq(x / _radiusX) + Sq(z / _radiusZ));
            if (r >= 1f)
            {
                return 0f;
            }

            float body = _height * Mathf.Pow(1f - r * r, 1.25f);
            Vector3 world = transform.position + new Vector3(x, 0f, z);
            float n = Mathf.PerlinNoise(_seed * 13.1f + world.x * 0.85f, _seed * 7.7f + world.z * 0.85f) - 0.5f;
            float fine = Mathf.PerlinNoise(_seed * 3.3f + world.x * 2.6f, _seed * 5.9f + world.z * 2.6f) - 0.5f;
            float fade = 1f - r * r * r;
            return body + (n * 2f * _lumps + fine * _lumps * 0.5f) * fade;
        }

        private void Rebuild()
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "GoldPile", hideFlags = HideFlags.DontSave };
            }

            int rings = _rings;
            int segs = _segments;
            // Centre, anneaux, puis une jupe sous le sol pour ne jamais voir le bord du tas flotter.
            int count = 1 + (rings + 1) * segs;
            var vertices = new Vector3[count];
            var uvs = new Vector2[count];
            float k = _pixelsPerUnit / _texturePixels;

            vertices[0] = new Vector3(0f, LocalHeight(0f, 0f), 0f);
            for (int i = 1; i <= rings + 1; i++)
            {
                float r = i <= rings ? (float)i / rings : 1.04f;
                for (int j = 0; j < segs; j++)
                {
                    float a = j * Mathf.PI * 2f / segs;
                    float x = Mathf.Cos(a) * _radiusX * r;
                    float z = Mathf.Sin(a) * _radiusZ * r;
                    float y = i <= rings ? LocalHeight(x, z) : -0.15f;
                    vertices[1 + (i - 1) * segs + j] = new Vector3(x, y, z);
                }
            }

            Vector3 origin = transform.position;
            for (int v = 0; v < count; v++)
            {
                Vector3 w = origin + vertices[v];
                uvs[v] = new Vector2(w.x, w.z) * k;
            }

            var triangles = new List<int>(segs * 3 + rings * segs * 6);
            for (int j = 0; j < segs; j++)
            {
                int a = 1 + j;
                int b = 1 + (j + 1) % segs;
                triangles.Add(0);
                triangles.Add(b);
                triangles.Add(a);
            }

            for (int i = 1; i <= rings; i++)
            {
                int inner = 1 + (i - 1) * segs;
                int outer = 1 + i * segs;
                for (int j = 0; j < segs; j++)
                {
                    int j2 = (j + 1) % segs;
                    triangles.Add(inner + j);
                    triangles.Add(inner + j2);
                    triangles.Add(outer + j2);
                    triangles.Add(inner + j);
                    triangles.Add(outer + j2);
                    triangles.Add(outer + j);
                }
            }

            _mesh.Clear();
            _mesh.vertices = vertices;
            _mesh.uv = uvs;
            _mesh.SetTriangles(triangles, 0);
            _mesh.RecalculateNormals();
            _mesh.RecalculateTangents();
            _mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _builtPosition = transform.position;
        }

        private void SpawnSparkles()
        {
            if (_sparkleMaterial == null || _sparkles <= 0)
            {
                return;
            }

            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var random = new System.Random(_seed * 31 + 5);
            for (int i = 0; i < _sparkles; i++)
            {
                var go = new GameObject("Etincelle");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _sparkleMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _sparkleList.Add(new Sparkle
                {
                    Transform = go.transform,
                    Phase = (float)random.NextDouble(),
                    Speed = 0.35f + (float)random.NextDouble() * 0.5f,
                    Spot = RandomSpot(),
                });
            }
        }

        private Vector2 RandomSpot()
        {
            float a = Random.value * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Random.value) * 0.85f;
            return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }

        private Vector3 SurfacePoint(Vector2 spot)
        {
            float x = spot.x * _radiusX;
            float z = spot.y * _radiusZ;
            return transform.position + new Vector3(x, LocalHeight(x, z), z);
        }

        private static float Sq(float v) => v * v;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
        }
    }
}

using System.Collections;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Sac de parachute de la cinématique, construit en cubes comme le modèle du soldat (pas d'image à dessiner).
    /// Il pend d'abord au râtelier, contre la paroi de la soute ; un soldat l'attrape et il se fixe sur son dos.
    /// </summary>
    public class ParachutePack : MonoBehaviour
    {
        [Header("Forme (m)")]
        [SerializeField] private Vector2 _bagSize = new Vector2(0.42f, 0.74f);
        [SerializeField, Min(0.01f)] private float _depth = 0.3f;
        [Tooltip("Longueur de la sangle qui pend au-dessus du sac, au râtelier.")]
        [SerializeField, Min(0f)] private float _hookLength = 0.25f;

        [Header("Couleurs")]
        [SerializeField] private Color _bagColor = new Color32(0x5E, 0x5C, 0x33, 0xFF);
        [SerializeField] private Color _flapColor = new Color32(0x44, 0x42, 0x24, 0xFF);
        [SerializeField] private Color _strapColor = new Color32(0x2A, 0x22, 0x18, 0xFF);

        [Header("Rendu")]
        [Tooltip("Ordre de rendu au râtelier (derrière les soldats, qui sont à 7).")]
        [SerializeField] private int _sortingOrder = 5;
        [Tooltip("Position du sac sur le dos, dans le repère du torse (x négatif = dans le dos).")]
        [SerializeField] private Vector3 _backOffset = new Vector3(-0.35f, 0.16f, 0f);
        [Tooltip("Ordre de rendu une fois sur le dos (juste derrière le soldat).")]
        [SerializeField] private int _wornSortingOrder = 6;
        [SerializeField, Min(0f)] private float _attachDuration = 0.3f;

        /// <summary>
        /// Le sac quitte le râtelier pour le dos de l'acteur, avec les réglages de l'Inspector.
        /// instant : directement sur le dos, sans trajet (soldat qui commence la scène équipé).
        /// </summary>
        public IEnumerator AttachTo(CinematicActor actor, bool instant = false)
        {
            if (actor == null || actor.Torso == null)
            {
                yield break;
            }

            yield return AttachTo(actor.Torso, _backOffset, instant ? 0f : _attachDuration, _wornSortingOrder);
        }

        private Transform _art;
        private GameObject _hook;
        private Material[] _materials;

        private void Awake()
        {
            Build();
        }

        private void OnDestroy()
        {
            if (_materials == null)
            {
                return;
            }

            foreach (Material material in _materials)
            {
                Destroy(material);
            }
        }

        /// <summary>
        /// Le sac quitte le râtelier et vient se poser sur le dos du soldat (parenté au torse), en douceur.
        /// localOffset est exprimé dans le repère du torse (x négatif = dans le dos, quel que soit le sens du soldat).
        /// </summary>
        public IEnumerator AttachTo(Transform torso, Vector3 localOffset, float duration, int sortingOrder)
        {
            if (_hook != null)
            {
                _hook.SetActive(false);
            }

            SetSortingOrder(sortingOrder);
            Vector3 start = transform.position;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                transform.position = Vector3.Lerp(start, torso.TransformPoint(localOffset), k);
                yield return null;
            }

            transform.SetParent(torso, true);
            transform.localPosition = localOffset;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        public void SetSortingOrder(int order)
        {
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                renderer.sortingOrder = order;
            }
        }

        private void Build()
        {
            _art = new GameObject("Sac").transform;
            _art.SetParent(transform, false);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            _materials = new[] { CreateMaterial(shader, _bagColor), CreateMaterial(shader, _flapColor), CreateMaterial(shader, _strapColor) };

            // Pivot au centre du sac.
            AddCube("Corps", Vector3.zero, new Vector3(_bagSize.x, _bagSize.y, _depth), _materials[0]);
            AddCube("Rabat", new Vector3(0f, _bagSize.y * 0.36f, -0.01f), new Vector3(_bagSize.x * 1.08f, _bagSize.y * 0.28f, _depth * 1.05f), _materials[1]);
            AddCube("Sangle", new Vector3(0f, -_bagSize.y * 0.12f, -0.02f), new Vector3(_bagSize.x * 1.1f, 0.06f, _depth * 1.1f), _materials[2]);
            AddCube("Poignee", new Vector3(_bagSize.x * 0.32f, -_bagSize.y * 0.36f, -0.03f), new Vector3(0.08f, 0.1f, _depth * 1.1f), _materials[2]);
            _hook = AddCube("Attache", new Vector3(0f, (_bagSize.y + _hookLength) * 0.5f, 0.01f), new Vector3(0.05f, _hookLength, 0.05f), _materials[2]);
            SetSortingOrder(_sortingOrder);
        }

        private GameObject AddCube(string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Destroy(cube.GetComponent<Collider>());
            cube.transform.SetParent(_art, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = size;
            var renderer = cube.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return cube;
        }

        private static Material CreateMaterial(Shader shader, Color color)
        {
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.color = color;
            return material;
        }
    }
}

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

        [Header("Respiration")]
        [Tooltip("Temps entre deux respirations d'un ennemi (s), tiré au hasard entre ces deux valeurs.")]
        [SerializeField] private Vector2 _breathInterval = new Vector2(1.2f, 2.4f);
        [Tooltip("Nombre de bulles par expiration, tiré au hasard entre ces deux valeurs.")]
        [SerializeField] private Vector2Int _bubblesPerBreath = new Vector2Int(2, 4);
        [Tooltip("Écart entre deux bulles d'une même expiration (s) : assez pour qu'elles ne se touchent pas.")]
        [SerializeField, Min(0.01f)] private float _bubbleSpacing = 0.22f;
        [SerializeField, Min(0f)] private float _bubbleRiseSpeed = 1.6f;
        [SerializeField, Min(0.1f)] private float _bubbleLifetime = 1.4f;
        [Tooltip("Oscillation latérale des bulles en montant (unités).")]
        [SerializeField, Min(0f)] private float _bubbleWobble = 0.08f;
        [SerializeField] private Color _bubbleColor = new Color32(0xC4, 0xF2, 0xE6, 0xFF);

        private const float PixelsPerUnit = 16f;
        private const int MaxBubbles = 96;

        // Ennemi équipé : ses deux bouts de tuba (un de chaque côté) et le rythme de sa respiration.
        private class Diver
        {
            public Transform TipR, TipL;
            public Renderer Reference;
            public float NextBreath;
            public int Pending;
            public float NextBubble;
        }

        private struct Bubble
        {
            public SpriteRenderer Renderer;
            public Vector2 Origin;
            public float Born;
            public float Phase;
        }

        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
        private readonly List<Diver> _divers = new List<Diver>();
        private readonly List<Bubble> _bubbles = new List<Bubble>();
        private readonly Stack<SpriteRenderer> _freeBubbles = new Stack<SpriteRenderer>();
        private Sprite _smallBubble, _bigBubble;
        private Material _bubbleMaterial;
        private Mesh _cube;
        private float _nextScan;

        private void Update()
        {
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + _scanInterval;
                foreach (EnemyBase enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
                {
                    Equip(enemy.transform);
                }
            }

            Breathe();
            MoveBubbles();
        }

        private void OnDestroy()
        {
            foreach (Material material in _materials.Values)
            {
                Destroy(material);
            }

            if (_bubbleMaterial != null)
            {
                Destroy(_bubbleMaterial);
            }
        }

        // Chaque ennemi expire par bouffées : quelques bulles rapprochées, puis une pause.
        private void Breathe()
        {
            for (int i = _divers.Count - 1; i >= 0; i--)
            {
                Diver diver = _divers[i];
                if (diver.TipR == null || diver.TipL == null)
                {
                    _divers.RemoveAt(i);
                    continue;
                }

                if (diver.Pending == 0 && Time.time >= diver.NextBreath)
                {
                    diver.Pending = Random.Range(_bubblesPerBreath.x, _bubblesPerBreath.y + 1);
                    diver.NextBubble = Time.time;
                    diver.NextBreath = Time.time + Random.Range(_breathInterval.x, _breathInterval.y);
                }

                if (diver.Pending > 0 && Time.time >= diver.NextBubble)
                {
                    // Le bout de tuba côté caméra (z le plus petit) : l'autre est caché derrière la tête.
                    Transform tip = diver.TipR.position.z <= diver.TipL.position.z ? diver.TipR : diver.TipL;
                    // Un pixel de décalage au hasard : les bulles d'une bouffée ne s'empilent pas en colonne.
                    Vector3 offset = new Vector3(Random.Range(-1, 2), 0.5f, 0f) / PixelsPerUnit;
                    SpawnBubble(tip.position + offset, diver.Reference);
                    diver.Pending--;
                    diver.NextBubble = Time.time + _bubbleSpacing;
                }
            }
        }

        private void SpawnBubble(Vector3 position, Renderer reference)
        {
            if (_bubbles.Count >= MaxBubbles)
            {
                return;
            }

            SpriteRenderer renderer = _freeBubbles.Count > 0 ? _freeBubbles.Pop() : CreateBubbleRenderer();
            renderer.sprite = Random.value < 0.4f ? BigBubble() : SmallBubble();
            if (reference != null)
            {
                renderer.sortingLayerID = reference.sortingLayerID;
                renderer.sortingOrder = reference.sortingOrder;
            }

            renderer.transform.position = position;
            renderer.gameObject.SetActive(true);
            _bubbles.Add(new Bubble { Renderer = renderer, Origin = position, Born = Time.time, Phase = Random.value * 6.28f });
        }

        private void MoveBubbles()
        {
            for (int i = _bubbles.Count - 1; i >= 0; i--)
            {
                Bubble bubble = _bubbles[i];
                float age = Time.time - bubble.Born;
                if (age >= _bubbleLifetime)
                {
                    bubble.Renderer.gameObject.SetActive(false);
                    _freeBubbles.Push(bubble.Renderer);
                    _bubbles.RemoveAt(i);
                    continue;
                }

                // Montée en zigzag, calée sur la grille de pixels comme le reste du décor.
                float x = bubble.Origin.x + Mathf.Sin(bubble.Phase + age * 6f) * _bubbleWobble;
                float y = bubble.Origin.y + age * _bubbleRiseSpeed;
                bubble.Renderer.transform.position = new Vector3(
                    Mathf.Round(x * PixelsPerUnit) / PixelsPerUnit,
                    Mathf.Round(y * PixelsPerUnit) / PixelsPerUnit,
                    bubble.Renderer.transform.position.z);
            }
        }

        private SpriteRenderer CreateBubbleRenderer()
        {
            if (_bubbleMaterial == null)
            {
                // Non éclairé : les bulles restent claires même sous la lumière bleutée du fond.
                _bubbleMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            }

            var go = new GameObject("Bubble");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = _bubbleMaterial;
            return renderer;
        }

        // Petite bulle de 2 pixels, grosse bulle en anneau de 4 pixels avec un reflet.
        private Sprite SmallBubble() => _smallBubble != null ? _smallBubble : _smallBubble = MakeBubble(new[] { "##", "##" });

        private Sprite BigBubble() => _bigBubble != null ? _bigBubble : _bigBubble = MakeBubble(new[] { ".##.", "#w.#", "#..#", ".##." });

        private Sprite MakeBubble(string[] rows)
        {
            int size = rows.Length;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    char c = rows[size - 1 - y][x];
                    pixels[y * size + x] = c == '#' ? _bubbleColor : c == 'w' ? Color.white : new Color32(0, 0, 0, 0);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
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

            // Respiration décalée d'un ennemi à l'autre, pour que les bulles ne partent pas toutes ensemble.
            _divers.Add(new Diver
            {
                TipR = gear.Find("Tip_R"),
                TipL = gear.Find("Tip_L"),
                Reference = reference,
                NextBreath = Time.time + Random.Range(0f, _breathInterval.y)
            });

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

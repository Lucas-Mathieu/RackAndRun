using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Habillage pixel art d'une balle, purement visuel : flamme de bouche au départ, traçante en vol,
    /// gerbe d'étincelles à l'impact. À poser sur n'importe quel prefab de balle ; ne touche pas au gameplay.
    /// </summary>
    /// <remarks>
    /// La flamme et les étincelles sont des objets indépendants qui se détruisent seuls : ils survivent à la balle.
    /// Impact ou fin de vie : la balle ne le dit pas, on compare son âge au champ privé <c>_lifetime</c> de son script
    /// de projectile (lu une fois par réflexion). Sans ce champ, toute destruction en jeu affiche un impact.
    /// </remarks>
    public class BulletFx : MonoBehaviour
    {
        [Header("Palette (variante joueur / ennemi)")]
        [SerializeField] private Color _core = new Color32(0xFF, 0xE0, 0x7A, 0xFF);
        [SerializeField] private Color _flame = new Color32(0xF2, 0x8A, 0x3A, 0xFF);
        [SerializeField] private Color _ember = new Color32(0xD0, 0x48, 0x3B, 0xFF);
        [SerializeField] private Color _dark = new Color32(0x9E, 0x33, 0x29, 0xFF);

        [Header("Affichage")]
        [Tooltip("Même ordre que les personnages : devant le terrain, derrière le premier plan.")]
        [SerializeField] private int _sortingOrder = 7;
        [Tooltip("Optionnel. Vide : matériau de sprite par défaut. Conseillé : Sprite-Unlit-Default, pour que les lumières 2D n'assombrissent pas les flammes.")]
        [SerializeField] private Material _spriteMaterial;
        [Tooltip("Cache les renderers existants de la balle (rectangle ou cube placeholder).")]
        [SerializeField] private bool _hideOriginalVisual = true;

        [Header("Flamme de bouche")]
        [SerializeField, Min(0f)] private float _flashDuration = 0.08f;
        [Tooltip("Décalage de la flamme le long du tir, en pixels (négatif : vers l'arme).")]
        [SerializeField] private float _flashOffsetPixels;

        [Header("Traçante")]
        [SerializeField, Min(2)] private int _tracerLengthPixels = 6;

        [Header("Impact")]
        [SerializeField, Min(0)] private int _sparkCount = 5;
        [SerializeField, Min(0.01f)] private float _sparkDuration = 0.15f;
        [Tooltip("Vitesse des étincelles (unités/s).")]
        [SerializeField, Min(0f)] private float _sparkSpeed = 5f;
        [Tooltip("Ouverture de la gerbe autour de la normale de la surface touchée (degrés).")]
        [SerializeField, Range(0f, 180f)] private float _sparkSpread = 70f;
        [SerializeField] private float _sparkGravity = 20f;

        // Évite d'empiler une flamme par plomb du fusil à pompe.
        private static int _lastFlashFrame = -1;
        private static Vector2 _lastFlashPosition;
        private static bool _quitting;
        private static readonly Dictionary<Type, FieldInfo> LifetimeFields = new Dictionary<Type, FieldInfo>();
        private static readonly List<MonoBehaviour> Components = new List<MonoBehaviour>(4);

        private PixelSprites.Set _sprites;
        private Vector3 _spawnPosition;
        private float _spawnTime;
        private float _lifetime = -1f;
        private Vector3 _lastPosition;
        private float _lastStep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Rechargement du domaine désactivé : les statiques survivent d'une session de jeu à l'autre.
            _quitting = false;
            _lastFlashFrame = -1;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        private static void OnQuitting() => _quitting = true;

        private void Awake()
        {
            _sprites = PixelSprites.Get(_core, _flame, _ember, _dark, _tracerLengthPixels);
            _spawnPosition = transform.position;
            _lastPosition = _spawnPosition;
            _spawnTime = Time.time;
            _lifetime = ReadLifetime();

            if (_hideOriginalVisual)
            {
                foreach (Renderer original in GetComponentsInChildren<Renderer>())
                {
                    original.enabled = false;
                }
            }

            CreateTracer();
        }

        // Start : le tireur a appelé Launch, la balle est orientée dans le sens du tir.
        private void Start()
        {
            if (_flashDuration <= 0f)
            {
                return;
            }

            Vector2 direction = transform.right;
            Vector2 position = (Vector2)_spawnPosition + direction * (_flashOffsetPixels / PixelSprites.PixelsPerUnit);
            if (_lastFlashFrame == Time.frameCount && (position - _lastFlashPosition).sqrMagnitude < 0.04f)
            {
                return;
            }

            _lastFlashFrame = Time.frameCount;
            _lastFlashPosition = position;
            PixelFxParticle.Spawn(_sprites.Flash, _flashDuration, position, _spawnPosition.z, Angle(direction),
                Vector2.zero, 0f, _sortingOrder, _spriteMaterial);
        }

        private void LateUpdate()
        {
            Vector3 position = transform.position;
            _lastStep = Vector3.Distance(position, _lastPosition);
            _lastPosition = position;
        }

        private void OnDestroy()
        {
            // Déchargement de scène ou fin du jeu : pas d'impact, et ne rien créer pendant le nettoyage.
            if (_quitting || !Application.isPlaying || !gameObject.scene.isLoaded || _sparkCount <= 0)
            {
                return;
            }

            // Fin de vie (marge de deux frames pour les arrondis du compteur de la balle) : pas d'impact.
            if (_lifetime > 0f && Time.time - _spawnTime >= _lifetime - 2f * Time.deltaTime)
            {
                return;
            }

            Vector2 direction = transform.right;
            Vector2 position = transform.position;
            Vector2 normal = -direction;

            // La balle s'arrête avant l'obstacle (raycast) ou dedans (trigger) : on cherche le point touché juste devant.
            float probe = Mathf.Max(_lastStep, 1f / PixelSprites.PixelsPerUnit) * 1.5f;
            RaycastHit2D hit = Physics2D.Raycast(position, direction, probe);
            if (hit.collider != null)
            {
                position = hit.point;
                if (hit.normal.sqrMagnitude > 0.01f)
                {
                    normal = hit.normal;
                }
            }

            float baseAngle = Angle(normal);
            for (int i = 0; i < _sparkCount; i++)
            {
                float angle = (baseAngle + UnityEngine.Random.Range(-_sparkSpread, _sparkSpread) * 0.5f) * Mathf.Deg2Rad;
                Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (_sparkSpeed * UnityEngine.Random.Range(0.5f, 1f));
                PixelFxParticle.Spawn(_sprites.Spark, _sparkDuration, position, transform.position.z, 0f,
                    velocity, _sparkGravity, _sortingOrder, _spriteMaterial);
            }
        }

        private void CreateTracer()
        {
            var tracer = new GameObject("PixelTracer");
            tracer.transform.SetParent(transform, false);

            // Annule l'échelle non uniforme du placeholder (0.35 x 0.12) : le traçant garde ses pixels carrés.
            Vector3 scale = transform.lossyScale;
            tracer.transform.localScale = new Vector3(SafeInverse(scale.x), SafeInverse(scale.y), 1f);

            var renderer = tracer.AddComponent<SpriteRenderer>();
            if (_spriteMaterial != null)
            {
                renderer.sharedMaterial = _spriteMaterial;
            }

            renderer.sortingOrder = _sortingOrder;
            renderer.sprite = _sprites.Tracer;
        }

        /// <summary>Durée de vie déclarée par le script de projectile de la balle, -1 si aucun n'en expose.</summary>
        private float ReadLifetime()
        {
            GetComponents(Components);
            foreach (MonoBehaviour component in Components)
            {
                if (component == null || component == this)
                {
                    continue;
                }

                Type type = component.GetType();
                if (!LifetimeFields.TryGetValue(type, out FieldInfo field))
                {
                    field = type.GetField("_lifetime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    if (field != null && field.FieldType != typeof(float))
                    {
                        field = null;
                    }

                    LifetimeFields[type] = field;
                }

                if (field != null)
                {
                    return (float)field.GetValue(component);
                }
            }

            return -1f;
        }

        private static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        private static float SafeInverse(float value) => Mathf.Abs(value) > 0.0001f ? 1f / value : 1f;
    }

    /// <summary>Effet éphémère (flamme, étincelle) : défile ses images, avance au pixel près, se détruit seul.</summary>
    [AddComponentMenu("")]
    internal sealed class PixelFxParticle : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Sprite[] _frames;
        private float _duration;
        private float _age;
        private Vector2 _position;
        private float _z;
        private Vector2 _velocity;
        private float _gravity;

        public static void Spawn(Sprite[] frames, float duration, Vector2 position, float z, float angle,
            Vector2 velocity, float gravity, int sortingOrder, Material material)
        {
            var go = new GameObject("PixelFx");
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            var renderer = go.AddComponent<SpriteRenderer>();
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            renderer.sortingOrder = sortingOrder;
            renderer.sprite = frames[0];

            var particle = go.AddComponent<PixelFxParticle>();
            particle._renderer = renderer;
            particle._frames = frames;
            particle._duration = duration;
            particle._position = position;
            particle._z = z;
            particle._velocity = velocity;
            particle._gravity = gravity;
            particle.Place();
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= _duration)
            {
                Destroy(gameObject);
                return;
            }

            _velocity.y -= _gravity * Time.deltaTime;
            _position += _velocity * Time.deltaTime;

            // Images par pas entiers, jamais de fondu.
            int frame = Mathf.Min((int)(_age / _duration * _frames.Length), _frames.Length - 1);
            _renderer.sprite = _frames[frame];
            Place();
        }

        /// <summary>Position calée sur la grille de 16 px du décor.</summary>
        private void Place()
        {
            const float ppu = PixelSprites.PixelsPerUnit;
            transform.position = new Vector3(Mathf.Round(_position.x * ppu) / ppu, Mathf.Round(_position.y * ppu) / ppu, _z);
        }
    }
}

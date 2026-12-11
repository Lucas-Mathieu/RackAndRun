using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Pool réutilisable de débris pixel art (douilles, cartouches non tirées et chargeurs tombés) avec gravité,
    /// rebond sur le sol 2D et disparition progressive. Aucune allocation en cours de partie.
    /// </summary>
    public sealed class WeaponDebrisPool : MonoBehaviour
    {
        [SerializeField] private LayerMask _groundLayer = ~0;
        [SerializeField, Min(4)] private int _maxActiveItems = 48;
        [SerializeField, Min(1f)] private float _gravity = 22f;
        [SerializeField, Range(0f, 0.9f)] private float _bounceRestitution = 0.35f;
        [SerializeField, Range(0f, 1f)] private float _groundFriction = 0.65f;
        [SerializeField, Min(0.2f)] private float _caseLifetime = 2.4f;
        [SerializeField, Min(0.2f)] private float _magazineLifetime = 3.2f;
        [SerializeField, Min(0.05f)] private float _fadeDuration = 0.45f;
        [SerializeField] private int _sortingOrder = 7;

        private struct DebrisItem
        {
            public SpriteRenderer Renderer;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Angle;
            public float AngularVelocity;
            public float Z;
            public float Age;
            public float Lifetime;
            public float HalfHeight;
            public bool Settled;
        }

        private readonly List<DebrisItem> _active = new List<DebrisItem>(48);
        private readonly Stack<SpriteRenderer> _free = new Stack<SpriteRenderer>(48);
        private readonly RaycastHit2D[] _hitBuffer = new RaycastHit2D[4];
        private Transform _container;
        private Material _spriteMaterial;

        public void ConfigureGroundLayer(LayerMask groundLayer)
        {
            if (groundLayer.value != 0)
            {
                _groundLayer = groundLayer;
            }
        }

        public void SetSortingOrder(int sortingOrder)
        {
            _sortingOrder = sortingOrder;
        }

        public void SpawnCase(Sprite sprite, Vector3 worldPos, Vector2 velocity, float startAngle, float spinDegPerSec)
        {
            Spawn(sprite, worldPos, velocity, startAngle, spinDegPerSec, _caseLifetime, 1f / WeaponPixelSprites.PixelsPerUnit);
        }

        public void SpawnMagazine(Sprite sprite, Vector3 worldPos, Vector2 velocity, float startAngle, float spinDegPerSec)
        {
            Spawn(sprite, worldPos, velocity, startAngle, spinDegPerSec, _magazineLifetime, 2f / WeaponPixelSprites.PixelsPerUnit);
        }

        private void Spawn(Sprite sprite, Vector3 worldPos, Vector2 velocity, float startAngle, float spinDegPerSec, float lifetime, float halfHeight)
        {
            if (sprite == null) return;

            SpriteRenderer renderer;
            if (_active.Count >= _maxActiveItems)
            {
                // Recycle l'élément le plus ancien si le pool est saturé (tir soutenu).
                renderer = _active[0].Renderer;
                _active.RemoveAt(0);
            }
            else
            {
                renderer = _free.Count > 0 ? _free.Pop() : CreateRenderer();
            }

            renderer.sprite = sprite;
            renderer.color = Color.white;
            renderer.sortingOrder = _sortingOrder;
            renderer.gameObject.SetActive(true);

            var item = new DebrisItem
            {
                Renderer = renderer,
                Position = worldPos,
                Velocity = velocity,
                Angle = startAngle,
                AngularVelocity = spinDegPerSec,
                Z = worldPos.z,
                Age = 0f,
                Lifetime = Mathf.Max(0.1f, lifetime),
                HalfHeight = halfHeight,
                Settled = false
            };

            ApplyTransform(item);
            _active.Add(item);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _active.Count == 0) return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                DebrisItem item = _active[i];
                item.Age += dt;
                if (item.Age >= item.Lifetime)
                {
                    ReturnToPool(item.Renderer);
                    _active.RemoveAt(i);
                    continue;
                }

                if (!item.Settled)
                {
                    StepPhysics(ref item, dt);
                }

                float remaining = item.Lifetime - item.Age;
                if (remaining < _fadeDuration)
                {
                    Color c = Color.white;
                    c.a = Mathf.Clamp01(remaining / _fadeDuration);
                    item.Renderer.color = c;
                }

                ApplyTransform(item);
                _active[i] = item;
            }
        }

        private void StepPhysics(ref DebrisItem item, float dt)
        {
            item.Velocity.y -= _gravity * dt;
            Vector2 delta = item.Velocity * dt;
            float dist = delta.magnitude;

            if (dist > 0.0001f && item.Velocity.y <= 0f)
            {
                ContactFilter2D filter = new ContactFilter2D
                {
                    useLayerMask = true,
                    layerMask = _groundLayer,
                    useTriggers = false
                };
                int count = Physics2D.Raycast(item.Position, delta / dist, filter, _hitBuffer, dist + item.HalfHeight);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit2D hit = _hitBuffer[i];
                    if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;

                    item.Position = hit.point + hit.normal * item.HalfHeight;
                    if (Mathf.Abs(item.Velocity.y) < 1.1f)
                    {
                        item.Velocity = Vector2.zero;
                        item.AngularVelocity = 0f;
                        // Pose à plat sur le sol (0° ou 180°).
                        item.Angle = Mathf.Round(item.Angle / 180f) * 180f;
                        item.Settled = true;
                        return;
                    }

                    item.Velocity.y = -item.Velocity.y * _bounceRestitution;
                    item.Velocity.x *= _groundFriction;
                    item.AngularVelocity *= -0.55f;
                    item.Angle += item.AngularVelocity * dt;
                    return;
                }
            }

            item.Position += delta;
            item.Angle += item.AngularVelocity * dt;
        }

        private void ApplyTransform(in DebrisItem item)
        {
            const float ppu = WeaponPixelSprites.PixelsPerUnit;
            Transform t = item.Renderer.transform;
            t.position = new Vector3(
                Mathf.Round(item.Position.x * ppu) / ppu,
                Mathf.Round(item.Position.y * ppu) / ppu,
                item.Z);
            t.rotation = Quaternion.Euler(0f, 0f, item.Angle);
        }

        private SpriteRenderer CreateRenderer()
        {
            if (_container == null)
            {
                var root = new GameObject("WeaponDebrisPool");
                _container = root.transform;
            }

            if (_spriteMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null) _spriteMaterial = new Material(shader) { name = "WeaponDebris" };
            }

            var go = new GameObject("Debris");
            go.transform.SetParent(_container, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            if (_spriteMaterial != null) renderer.sharedMaterial = _spriteMaterial;
            return renderer;
        }

        private void ReturnToPool(SpriteRenderer renderer)
        {
            if (renderer == null) return;
            renderer.gameObject.SetActive(false);
            _free.Push(renderer);
        }

        private void OnDestroy()
        {
            if (_container != null) Destroy(_container.gameObject);
            if (_spriteMaterial != null) Destroy(_spriteMaterial);
            _active.Clear();
            _free.Clear();
        }
    }
}

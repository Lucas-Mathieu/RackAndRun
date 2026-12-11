using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Pièces d'or projetées par le plongeon du héros ou qui retombent en pluie autour de lui. Chaque pièce est un
    /// petit sprite qui tourne sur elle-même, rebondit sur l'or (voir <see cref="GoldPile"/>) puis s'y enfonce.
    /// Suit le temps du jeu : l'image figée de la fin les fige aussi.
    /// </summary>
    public sealed class CoinShower : MonoBehaviour
    {
        [SerializeField] private Material _coinMaterial;
        [SerializeField, Min(0.01f)] private float _coinSize = 0.16f;
        [SerializeField, Range(10, 400)] private int _maxCoins = 160;
        [Tooltip("Hauteur du sol hors des tas d'or.")]
        [SerializeField] private float _floorY;
        [SerializeField, Min(0f)] private float _gravity = 8.5f;

        private readonly List<Coin> _coins = new List<Coin>();
        private readonly Queue<Coin> _free = new Queue<Coin>();
        private float _rainRate;
        private float _rainUntil;
        private float _rainCarry;
        private Vector3 _rainCenter;
        private float _rainRadius;
        private float _rainHeight;

        private class Coin
        {
            public Transform Transform;
            public Vector3 Velocity;
            public float Angle;
            public float Spin;
            public float Roll;
            public float Rest;
            public bool Active;
        }

        /// <summary>Gerbe de pièces depuis ce point, dans un cône autour de <paramref name="direction"/>.</summary>
        public void Burst(Vector3 position, Vector3 direction, int count, float speed, float spreadDegrees)
        {
            direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 axis = Vector3.Cross(direction, Random.onUnitSphere).normalized;
                Vector3 dir = Quaternion.AngleAxis(Random.Range(0f, spreadDegrees), axis) * direction;
                Spawn(position + Random.insideUnitSphere * 0.25f, dir * speed * Random.Range(0.55f, 1.1f));
            }
        }

        /// <summary>Pluie de pièces qui tombent autour de ce point pendant <paramref name="seconds"/>.</summary>
        public void Rain(Vector3 center, float radius, float height, float perSecond, float seconds)
        {
            _rainCenter = center;
            _rainRadius = radius;
            _rainHeight = height;
            _rainRate = perSecond;
            _rainUntil = Time.time + seconds;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (Time.time < _rainUntil)
            {
                _rainCarry += _rainRate * dt;
                while (_rainCarry >= 1f)
                {
                    _rainCarry -= 1f;
                    Vector2 d = Random.insideUnitCircle * _rainRadius;
                    Vector3 from = _rainCenter + new Vector3(d.x, _rainHeight * Random.Range(0.7f, 1f), d.y);
                    Spawn(from, new Vector3(0f, -Random.Range(0.5f, 1.5f), 0f));
                }
            }

            Camera cam = Camera.main;
            Quaternion facing = cam != null ? cam.transform.rotation : Quaternion.identity;
            foreach (Coin coin in _coins)
            {
                if (!coin.Active)
                {
                    continue;
                }

                Transform t = coin.Transform;
                Vector3 p = t.position;
                float ground = GoldPile.SurfaceAt(p, _floorY) + _coinSize * 0.3f;
                if (coin.Rest > 0f)
                {
                    // Posée : elle s'enfonce dans l'or et rapetisse avant d'être recyclée.
                    coin.Rest += dt;
                    p.y -= dt * 0.05f;
                    float shrink = Mathf.Clamp01(1f - (coin.Rest - 0.8f) / 0.5f);
                    t.position = p;
                    t.localScale = new Vector3(_coinSize * 0.9f, _coinSize * 0.35f, 1f) * shrink;
                    t.rotation = facing * Quaternion.Euler(0f, 0f, coin.Roll);
                    if (shrink <= 0f)
                    {
                        Recycle(coin);
                    }

                    continue;
                }

                coin.Velocity.y -= _gravity * dt;
                p += coin.Velocity * dt;
                coin.Angle += coin.Spin * dt;
                if (p.y < ground && coin.Velocity.y < 0f)
                {
                    p.y = ground;
                    if (coin.Velocity.y < -1.6f)
                    {
                        coin.Velocity = new Vector3(coin.Velocity.x * 0.45f, -coin.Velocity.y * 0.3f, coin.Velocity.z * 0.45f);
                        coin.Spin *= 0.6f;
                    }
                    else
                    {
                        coin.Rest = 0.0001f;
                    }
                }

                t.position = p;
                // Pièce qui tourne : vue de face elle est ronde, vue de profil c'est un trait.
                float face = Mathf.Abs(Mathf.Cos(coin.Angle));
                t.localScale = new Vector3(_coinSize * (0.18f + 0.82f * face), _coinSize, 1f);
                t.rotation = facing * Quaternion.Euler(0f, 0f, coin.Roll);
            }
        }

        private void Spawn(Vector3 position, Vector3 velocity)
        {
            Coin coin = Take();
            if (coin == null)
            {
                return;
            }

            coin.Active = true;
            coin.Rest = 0f;
            coin.Velocity = velocity;
            coin.Angle = Random.value * Mathf.PI;
            coin.Spin = Random.Range(6f, 16f) * (Random.value < 0.5f ? -1f : 1f);
            coin.Roll = Random.Range(-25f, 25f);
            coin.Transform.position = position;
            coin.Transform.gameObject.SetActive(true);
        }

        private Coin Take()
        {
            if (_free.Count > 0)
            {
                return _free.Dequeue();
            }

            if (_coins.Count >= _maxCoins || _coinMaterial == null)
            {
                return null;
            }

            var go = new GameObject("Pièce");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _coinMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var coin = new Coin { Transform = go.transform };
            _coins.Add(coin);
            return coin;
        }

        private void Recycle(Coin coin)
        {
            coin.Active = false;
            coin.Transform.gameObject.SetActive(false);
            _free.Enqueue(coin);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Panache de fumée : des bouffées (sprites existants) naissent au point d'émission, montent, dérivent,
    /// grossissent et s'effacent. Démarre éteint ; Emit(true) l'allume.
    /// </summary>
    public class SmokeEmitter : MonoBehaviour
    {
        [Tooltip("Images des bouffées, tirées au hasard.")]
        [SerializeField] private Sprite[] _sprites = new Sprite[0];
        [SerializeField] private Material _material;
        [SerializeField] private int _sortingOrder = 10;
        [SerializeField] private bool _emitOnStart;

        [Header("Bouffées")]
        [Tooltip("Bouffées par seconde.")]
        [SerializeField, Min(0.1f)] private float _rate = 6f;
        [SerializeField, Min(0.1f)] private float _lifetime = 2.2f;
        [Tooltip("Vitesse de départ (unités/s).")]
        [SerializeField] private Vector2 _velocity = new Vector2(-0.6f, 1.1f);
        [Tooltip("Écart aléatoire sur la vitesse.")]
        [SerializeField] private Vector2 _velocityJitter = new Vector2(0.4f, 0.3f);
        [SerializeField] private Vector2 _scale = new Vector2(0.5f, 1.6f);
        [SerializeField] private Color _color = new Color(1f, 1f, 1f, 0.85f);
        [Tooltip("Rayon de la zone d'émission (unités).")]
        [SerializeField, Min(0f)] private float _radius = 0.2f;

        private class Puff
        {
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public float Age;
        }

        private readonly List<Puff> _puffs = new List<Puff>();
        private readonly Stack<SpriteRenderer> _pool = new Stack<SpriteRenderer>();
        private bool _emitting;
        private float _accumulator;

        private void Start()
        {
            _emitting = _emitOnStart;
        }

        public void Emit(bool on)
        {
            _emitting = on;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_emitting && _sprites.Length > 0)
            {
                _accumulator += dt * _rate;
                while (_accumulator >= 1f)
                {
                    _accumulator -= 1f;
                    Spawn();
                }
            }

            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                Puff puff = _puffs[i];
                puff.Age += dt;
                float k = puff.Age / _lifetime;
                if (k >= 1f)
                {
                    puff.Renderer.gameObject.SetActive(false);
                    _pool.Push(puff.Renderer);
                    _puffs.RemoveAt(i);
                    continue;
                }

                Transform t = puff.Renderer.transform;
                t.position += (Vector3)(puff.Velocity * dt);
                t.localScale = Vector3.one * Mathf.Lerp(_scale.x, _scale.y, k);
                Color c = _color;
                c.a *= k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f;
                puff.Renderer.color = c;
            }
        }

        private void Spawn()
        {
            SpriteRenderer renderer = _pool.Count > 0 ? _pool.Pop() : CreateRenderer();
            renderer.gameObject.SetActive(true);
            renderer.sprite = _sprites[Random.Range(0, _sprites.Length)];
            renderer.flipX = Random.value < 0.5f;
            renderer.transform.position = transform.position + (Vector3)(Random.insideUnitCircle * _radius);
            renderer.transform.localScale = Vector3.one * _scale.x;
            var velocity = new Vector2(
                _velocity.x + Random.Range(-_velocityJitter.x, _velocityJitter.x),
                _velocity.y + Random.Range(-_velocityJitter.y, _velocityJitter.y));
            _puffs.Add(new Puff { Renderer = renderer, Velocity = velocity, Age = 0f });
        }

        private SpriteRenderer CreateRenderer()
        {
            var go = new GameObject("Puff");
            go.transform.SetParent(transform, true);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = _sortingOrder;
            if (_material != null)
            {
                renderer.sharedMaterial = _material;
            }

            return renderer;
        }
    }
}

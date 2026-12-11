using System.Collections;
using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Visuals;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Tirs du sol pendant la phase B : des balles traçantes montent du bas de l'écran vers les parachutistes. Les tirs
    /// au hasard les manquent de peu ; une rafale ciblée (<see cref="Burst"/>) touche son parachutiste, qui est abattu.
    /// Les traçantes et les étincelles sont celles des armes du jeu (<see cref="PixelSprites"/>).
    /// </summary>
    public class GroundFire : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [Tooltip("Parachutistes visés par les tirs au hasard.")]
        [SerializeField] private Paratrooper[] _targets = new Paratrooper[0];
        [SerializeField] private int _sortingOrder = 9;
        [SerializeField] private Material _material;

        [Header("Tirs au hasard")]
        [Tooltip("Traçantes par seconde quand le feu est ouvert.")]
        [SerializeField, Min(0f)] private float _rate = 4f;
        [Tooltip("Écart des tirs qui manquent (m, autour de la cible).")]
        [SerializeField, Min(0f)] private float _missSpread = 2.5f;
        [Tooltip("Part des tirs qui visent le ciel au hasard plutôt qu'un parachutiste.")]
        [SerializeField, Range(0f, 1f)] private float _skyShots = 0.4f;

        [Header("Balles")]
        [SerializeField, Min(1f)] private float _speed = 30f;
        [SerializeField, Min(2)] private int _tracerLength = 7;
        [SerializeField] private Color _core = new Color32(0xFF, 0xE0, 0x7A, 0xFF);
        [SerializeField] private Color _flame = new Color32(0xF2, 0x8A, 0x3A, 0xFF);
        [SerializeField] private Color _ember = new Color32(0xD0, 0x48, 0x3B, 0xFF);
        [SerializeField] private Color _dark = new Color32(0x9E, 0x33, 0x29, 0xFF);

        [Header("Sons (GameSfx, vide = aucun)")]
        [SerializeField] private string _shotSound = "heavy_mg_shot";
        [SerializeField, Range(0f, 1f)] private float _shotVolume = 0.35f;
        [SerializeField] private string _whizSound = "bullet_whiz";
        [SerializeField] private string _hitSound = "bullet_hit_flesh";

        private class Bullet
        {
            public SpriteRenderer Renderer;
            public Vector3 Velocity;
            public Paratrooper Target;
            public float HitAtY;
        }

        private readonly List<Bullet> _bullets = new List<Bullet>();
        private readonly Stack<SpriteRenderer> _pool = new Stack<SpriteRenderer>();
        private PixelSprites.Set _sprites;
        private bool _firing;
        private float _accumulator;

        /// <summary>Ouvre ou cesse le feu au hasard.</summary>
        public void SetFiring(bool on)
        {
            _firing = on;
        }

        private void Awake()
        {
            if (_camera == null)
            {
                _camera = Camera.main;
            }

            _sprites = PixelSprites.Get(_core, _flame, _ember, _dark, _tracerLength);
        }

        /// <summary>Rafale ciblée : count traçantes vers le parachutiste ; la première qui arrive l'abat.</summary>
        public IEnumerator Burst(Paratrooper target, int count, float interval)
        {
            for (int i = 0; i < count && target != null; i++)
            {
                Fire(target.Target + (Vector3)Random.insideUnitCircle * 0.25f, target);
                yield return new WaitForSeconds(interval);
            }
        }

        private void Update()
        {
            if (_sprites == null || _sprites.Tracer == null)
            {
                _sprites = PixelSprites.Get(_core, _flame, _ember, _dark, _tracerLength);
            }

            if (_firing && _rate > 0f)
            {
                _accumulator += Time.deltaTime * _rate;
                while (_accumulator >= 1f)
                {
                    _accumulator -= 1f;
                    FireRandom();
                }
            }

            float top = ViewTop() + 1f;
            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                Bullet bullet = _bullets[i];
                Transform t = bullet.Renderer.transform;
                t.position += bullet.Velocity * Time.deltaTime;
                if (bullet.Target != null && t.position.y >= bullet.HitAtY)
                {
                    HitTarget(bullet.Target, t.position);
                    bullet.Target = null;
                    Release(i);
                    continue;
                }

                if (t.position.y > top)
                {
                    Release(i);
                }
            }
        }

        private void FireRandom()
        {
            Paratrooper target = PickTarget();
            Vector3 aim;
            if (target == null || Random.value < _skyShots)
            {
                Bounds view = ViewBounds();
                aim = new Vector3(Random.Range(view.min.x, view.max.x), Random.Range(view.center.y, view.max.y), 0f);
            }
            else
            {
                // Tir manqué : il passe tout près.
                Vector2 miss = Random.insideUnitCircle.normalized * Random.Range(0.8f, _missSpread);
                aim = target.Target + (Vector3)miss;
            }

            Fire(aim, null);
        }

        private Paratrooper PickTarget()
        {
            Bounds view = ViewBounds();
            for (int tries = 0; tries < 4 && _targets.Length > 0; tries++)
            {
                Paratrooper p = _targets[Random.Range(0, _targets.Length)];
                if (p != null && p.isActiveAndEnabled && view.Contains(new Vector3(p.Target.x, p.Target.y, view.center.z)))
                {
                    return p;
                }
            }

            return null;
        }

        private void Fire(Vector3 aim, Paratrooper target)
        {
            Bounds view = ViewBounds();
            // Le tireur est sous l'écran, un peu sur le côté : les balles montent en oblique.
            var from = new Vector3(aim.x + Random.Range(-6f, 6f), view.min.y - 1.5f, -1f);
            Vector3 direction = (new Vector3(aim.x, aim.y, -1f) - from).normalized;
            SpriteRenderer renderer = _pool.Count > 0 ? _pool.Pop() : CreateRenderer();
            renderer.gameObject.SetActive(true);
            renderer.sprite = _sprites.Tracer;
            renderer.transform.position = from;
            renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            _bullets.Add(new Bullet { Renderer = renderer, Velocity = direction * _speed, Target = target, HitAtY = aim.y });
            Play(_shotSound, _shotVolume);
            if (target == null && Random.value < 0.25f)
            {
                Play(_whizSound, 0.5f);
            }
        }

        private void HitTarget(Paratrooper target, Vector3 at)
        {
            Play(_hitSound, 0.8f);
            StartCoroutine(Sparks(at));
            target.Hit();
        }

        private IEnumerator Sparks(Vector3 at)
        {
            if (_sprites.Spark == null || _sprites.Spark.Length == 0)
            {
                yield break;
            }

            SpriteRenderer renderer = _pool.Count > 0 ? _pool.Pop() : CreateRenderer();
            renderer.gameObject.SetActive(true);
            renderer.transform.SetPositionAndRotation(at, Quaternion.identity);
            renderer.transform.localScale = Vector3.one * 2f;
            foreach (Sprite frame in _sprites.Spark)
            {
                renderer.sprite = frame;
                yield return new WaitForSeconds(0.06f);
            }

            renderer.transform.localScale = Vector3.one;
            renderer.gameObject.SetActive(false);
            _pool.Push(renderer);
        }

        private void Release(int index)
        {
            SpriteRenderer renderer = _bullets[index].Renderer;
            renderer.gameObject.SetActive(false);
            _pool.Push(renderer);
            _bullets.RemoveAt(index);
        }

        private SpriteRenderer CreateRenderer()
        {
            var go = new GameObject("Tracante");
            go.transform.SetParent(transform, true);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = _sortingOrder;
            if (_material != null)
            {
                renderer.sharedMaterial = _material;
            }

            return renderer;
        }

        private Bounds ViewBounds()
        {
            if (_camera == null)
            {
                return new Bounds(transform.position, new Vector3(15f, 8.4f, 1f));
            }

            float h = _camera.orthographicSize * 2f;
            return new Bounds(_camera.transform.position, new Vector3(h * _camera.aspect, h, 100f));
        }

        private float ViewTop() => ViewBounds().max.y;

        private static void Play(string sound, float volume)
        {
            if (!string.IsNullOrEmpty(sound))
            {
                GameSfx.Play(sound, null, volume);
            }
        }
    }
}

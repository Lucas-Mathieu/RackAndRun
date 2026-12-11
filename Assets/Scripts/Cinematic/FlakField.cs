using System.Collections;
using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Tirs de DCA pendant la phase B : des obus éclatent au hasard dans le ciel, en boules de fumée sombre au cœur de
    /// feu (les images d'explosion du jeu, assombries). Chaque éclatement proche secoue la caméra.
    /// </summary>
    public class FlakField : MonoBehaviour
    {
        [SerializeField] private CinematicCamera _camera;
        [SerializeField] private Sprite[] _frames = new Sprite[0];
        [SerializeField, Min(0.01f)] private float _frameDuration = 0.07f;
        [SerializeField] private Material _material;
        [SerializeField] private int _sortingOrder = -42;
        [Tooltip("Teinte des éclatements (assombrit les images d'explosion pour en faire de la fumée de DCA).")]
        [SerializeField] private Color _tint = new Color(0.62f, 0.56f, 0.5f, 1f);

        [Header("Cadence")]
        [Tooltip("Temps entre deux éclatements (s), tiré entre ces deux valeurs.")]
        [SerializeField] private Vector2 _interval = new Vector2(0.5f, 1.3f);
        [Tooltip("Zone des éclatements, autour de la caméra (m).")]
        [SerializeField] private Vector2 _area = new Vector2(14f, 8f);
        [Tooltip("Taille des éclatements, tirée entre ces deux valeurs.")]
        [SerializeField] private Vector2 _scale = new Vector2(0.5f, 1f);

        [Header("Effets")]
        [SerializeField, Min(0f)] private float _shake = 0.12f;
        [SerializeField] private string _sound = "explosion_grenade";
        [SerializeField, Range(0f, 1f)] private float _volume = 0.45f;

        private bool _active;
        private float _next;

        public void SetActive(bool on)
        {
            _active = on;
            _next = 0f;
        }

        private void Update()
        {
            if (!_active || _frames.Length == 0)
            {
                return;
            }

            _next -= Time.deltaTime;
            if (_next <= 0f)
            {
                _next = Random.Range(_interval.x, _interval.y);
                StartCoroutine(Burst());
            }
        }

        private IEnumerator Burst()
        {
            Vector3 center = _camera != null ? (Vector3)_camera.Position : transform.position;
            var position = new Vector3(
                center.x + Random.Range(-_area.x, _area.x) * 0.5f,
                center.y + Random.Range(-_area.y * 0.15f, _area.y * 0.5f),
                0f);
            float scale = Random.Range(_scale.x, _scale.y);
            var go = new GameObject("Eclat_DCA");
            go.transform.SetParent(transform, true);
            go.transform.position = position;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = _sortingOrder;
            renderer.color = _tint;
            if (_material != null)
            {
                renderer.sharedMaterial = _material;
            }

            if (_camera != null)
            {
                _camera.Shake(_shake * scale, 0.35f);
            }

            if (!string.IsNullOrEmpty(_sound))
            {
                GameSfx.Play(_sound, null, _volume * scale);
            }

            foreach (Sprite frame in _frames)
            {
                renderer.sprite = frame;
                yield return new WaitForSeconds(_frameDuration);
            }

            Destroy(go);
        }
    }
}

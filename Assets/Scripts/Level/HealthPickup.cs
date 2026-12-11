using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Kit de soin posé par le level design (pas de régénération) : rend des points de vie au joueur qui le touche,
    /// puis disparaît après un petit effet de croix vertes qui montent. Le visuel flotte sur la grille de pixels.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class HealthPickup : MonoBehaviour
    {
        [Tooltip("Points de vie rendus (1 cœur = 2 PV).")]
        [SerializeField, Min(0f)] private float _amount = 4f;
        [Tooltip("Ramassé même si le joueur a toute sa vie (sinon le kit reste en place).")]
        [SerializeField] private bool _pickupWhenFull = false;

        [Header("Visuel")]
        [Tooltip("Enfant qui porte le sprite : c'est lui qui flotte, le trigger reste fixe.")]
        [SerializeField] private Transform _visual;
        [SerializeField] private SpriteRenderer _renderer;
        [Tooltip("Pixels par unité : le flottement et l'effet avancent par pixels entiers.")]
        [SerializeField, Min(1f)] private float _pixelsPerUnit = 16f;
        [Tooltip("Amplitude du flottement (pixels).")]
        [SerializeField, Min(0f)] private float _bobPixels = 1f;
        [Tooltip("Durée d'un aller-retour du flottement (s).")]
        [SerializeField, Min(0.01f)] private float _bobPeriod = 1.2f;

        [Header("Effet de ramassage")]
        [SerializeField] private Sprite _sparkSprite;
        [Tooltip("Position de départ des croix, par rapport au kit.")]
        [SerializeField] private Vector2[] _sparkOffsets = { new Vector2(-0.5f, 0.5f), new Vector2(-0.125f, 0.8125f), new Vector2(0.25f, 0.625f) };
        [SerializeField, Min(0f)] private float _sparkRiseSpeed = 1.5f;
        [SerializeField, Min(0.01f)] private float _effectDuration = 0.6f;
        [Tooltip("Les croix clignotent pendant cette dernière part de l'effet (0 à 1).")]
        [SerializeField, Range(0f, 1f)] private float _blinkFraction = 0.4f;

        [Header("Sons")]
        [Tooltip("Son de GameSfx au ramassage. Le son de la vie qui remonte est joué par PlayerSfx.")]
        [SerializeField] private string _pickupSound = "medkit_pickup";

        private Collider2D _collider;
        private ContactFilter2D _filter;
        private readonly List<Collider2D> _hits = new List<Collider2D>(8);
        private Vector3 _visualStart;
        private float _bobPhase;
        private float _effectTime = -1f;
        private readonly List<Transform> _sparks = new List<Transform>();

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
            _renderer = GetComponentInChildren<SpriteRenderer>();
            if (_renderer != null)
            {
                _visual = _renderer.transform;
            }
        }

        private void Awake()
        {
            _collider = GetComponent<Collider2D>();
            _filter = ContactFilter2D.noFilter;
            _filter.useTriggers = false;

            if (_visual != null)
            {
                _visualStart = _visual.localPosition;
            }

            // Kits voisins désynchronisés.
            _bobPhase = Mathf.Repeat(transform.position.x * 0.37f, 1f);
        }

        private void Update()
        {
            if (_effectTime >= 0f)
            {
                UpdateEffect();
                return;
            }

            if (_visual != null)
            {
                float wave = Mathf.Sin((Time.time / _bobPeriod + _bobPhase) * 2f * Mathf.PI);
                _visual.localPosition = _visualStart + Vector3.up * (Mathf.Round(wave * _bobPixels) / _pixelsPerUnit);
            }
        }

        private void FixedUpdate()
        {
            // Comme Bouncer : on cherche nous-mêmes le joueur, sans dépendre des callbacks de trigger.
            if (_effectTime >= 0f || _collider == null || !_collider.enabled)
            {
                return;
            }

            Bounds bounds = _collider.bounds;
            int count = Physics2D.OverlapBox(bounds.center, bounds.size, 0f, _filter, _hits);
            for (int i = 0; i < count; i++)
            {
                if (TryPickup(_hits[i]))
                {
                    break;
                }
            }
        }

        private bool TryPickup(Collider2D other)
        {
            if (other == _collider || other.isTrigger)
            {
                return false;
            }

            var player = other.GetComponentInParent<PlayerController>();
            if (player == null)
            {
                return false;
            }

            var health = player.GetComponent<Health>();
            if (health == null || health.IsDead || (!_pickupWhenFull && health.Current >= health.Max))
            {
                return false;
            }

            health.Heal(_amount);
            GameSfx.Play(_pickupSound, transform.position);
            StartEffect();
            return true;
        }

        private void StartEffect()
        {
            _effectTime = 0f;
            _collider.enabled = false;
            if (_renderer != null)
            {
                _renderer.enabled = false;
            }

            if (_sparkSprite == null)
            {
                return;
            }

            foreach (Vector2 offset in _sparkOffsets)
            {
                var spark = new GameObject("HealSpark").AddComponent<SpriteRenderer>();
                spark.sprite = _sparkSprite;
                if (_renderer != null)
                {
                    spark.sortingLayerID = _renderer.sortingLayerID;
                    spark.sortingOrder = _renderer.sortingOrder + 1;
                }

                spark.transform.SetParent(transform, false);
                spark.transform.localPosition = offset;
                _sparks.Add(spark.transform);
            }
        }

        private void UpdateEffect()
        {
            _effectTime += Time.deltaTime;
            if (_effectTime >= _effectDuration)
            {
                Destroy(gameObject);
                return;
            }

            float t = _effectTime / _effectDuration;
            float rise = Mathf.Round(_effectTime * _sparkRiseSpeed * _pixelsPerUnit) / _pixelsPerUnit;
            // Clignotement à ~15 Hz sur la fin.
            bool visible = t < 1f - _blinkFraction || Mathf.FloorToInt(_effectTime * 15f) % 2 == 0;
            for (int i = 0; i < _sparks.Count; i++)
            {
                _sparks[i].localPosition = (Vector3)_sparkOffsets[i] + Vector3.up * rise;
                _sparks[i].gameObject.SetActive(visible);
            }
        }
    }
}

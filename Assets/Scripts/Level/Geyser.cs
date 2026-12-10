using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Geyser : colonne d'eau qui porte le joueur jusqu'à son sommet, en continu ou par intermittence.
    /// La zone de poussée est le BoxCollider2D (trigger) de l'objet : changer « Height » dans l'Inspector
    /// met à jour la zone et la colonne d'eau visible.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Geyser : MonoBehaviour
    {
        [Tooltip("Hauteur de la colonne d'eau, depuis la bouche du geyser (m).")]
        [SerializeField, Min(1f)] private float _height = 10f;
        [Tooltip("Hauteur au-dessus du sommet de la colonne atteinte par les pieds en sortant du jet (m).")]
        [SerializeField, Min(0f)] private float _overshoot = 1.5f;

        [Header("Intermittence (0 en pause = jet continu)")]
        [SerializeField, Min(0.1f)] private float _onDuration = 2f;
        [SerializeField, Min(0f)] private float _offDuration = 0f;
        [Tooltip("Décalage dans le cycle (s), pour que deux geysers voisins ne soient pas synchronisés.")]
        [SerializeField, Min(0f)] private float _phase = 0f;

        [Header("Visuel")]
        [Tooltip("Rendu de la colonne d'eau, masqué pendant la pause.")]
        [SerializeField] private SpriteRenderer _jet;

        [Header("Sons")]
        [Tooltip("Le jet se déclenche (geyser intermittent).")]
        [SerializeField] private string _startSound = "geyser_start";
        [Tooltip("Boucle tant que le jet est actif.")]
        [SerializeField] private string _loopSound = "geyser_loop";
        [Tooltip("Le jet s'arrête (geyser intermittent).")]
        [SerializeField] private string _stopSound = "geyser_stop";
        [Tooltip("Le joueur entre dans le jet et s'envole.")]
        [SerializeField] private string _launchSound = "geyser_launch";

        private GameSfxLoop _loop;
        private bool _wasActive;
        private bool _wasLifting;
        private bool _lifting;

        private BoxCollider2D _zone;
        private ContactFilter2D _filter;
        private readonly List<Collider2D> _hits = new List<Collider2D>(8);

        public bool IsActive
        {
            get
            {
                if (_offDuration <= 0f)
                {
                    return true;
                }

                float t = Mathf.Repeat(Time.time + _phase, _onDuration + _offDuration);
                return t < _onDuration;
            }
        }

        private void Reset()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
            ApplyHeight();
        }

        private void OnValidate()
        {
            ApplyHeight();
        }

        private void ApplyHeight()
        {
            var zone = GetComponent<BoxCollider2D>();
            if (zone != null)
            {
                zone.isTrigger = true;
                zone.size = new Vector2(zone.size.x, _height);
                zone.offset = new Vector2(0f, _height * 0.5f);
            }

#if UNITY_EDITOR
            // Unity interdit de redimensionner un sprite pendant OnValidate : on le fait juste après.
            UnityEditor.EditorApplication.delayCall += ResizeJet;
#else
            ResizeJet();
#endif
        }

        /// <summary>Cale la colonne d'eau visible sur la hauteur réglée. Le sprite doit être en rendu « Tiled ».</summary>
        public void ResizeJet()
        {
            if (this == null || _jet == null || _jet.drawMode == SpriteDrawMode.Simple)
            {
                return;
            }

            float h = Mathf.Max(0.1f, _height - _jet.transform.localPosition.y);
            if (!Mathf.Approximately(_jet.size.y, h))
            {
                _jet.size = new Vector2(_jet.size.x, h);
            }
        }

        private void OnDrawGizmos()
        {
            // colonne de poussée et point le plus haut atteint, visibles dans la vue Scene
            Vector3 b = transform.position;
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.8f);
            Gizmos.DrawWireCube(b + Vector3.up * (_height * 0.5f), new Vector3(1.2f, _height, 0f));
            Gizmos.DrawLine(b + new Vector3(-1f, _height + _overshoot, 0f), b + new Vector3(1f, _height + _overshoot, 0f));
        }

        private void Awake()
        {
            _zone = GetComponent<BoxCollider2D>();
            _filter = ContactFilter2D.noFilter;
            _filter.useTriggers = false;
        }

        private void Start()
        {
            _wasActive = IsActive;
            _loop = GameSfxLoop.Attach(gameObject, _loopSound, 1f, _wasActive);
        }

        private void Update()
        {
            bool active = IsActive;
            if (_jet != null)
            {
                _jet.enabled = active;
            }

            if (active != _wasActive)
            {
                _wasActive = active;
                GameSfx.Play(active ? _startSound : _stopSound, transform.position);
                if (_loop != null)
                {
                    _loop.On = active;
                }
            }
        }

        private void FixedUpdate()
        {
            if (_zone == null || !_zone.enabled || !IsActive)
            {
                return;
            }

            // Comme le Bouncer : on cherche nous-mêmes ce qui est dans la colonne (pas de callbacks de trigger).
            Bounds bounds = _zone.bounds;
            int count = Physics2D.OverlapBox(bounds.center, bounds.size, 0f, _filter, _hits);
            _lifting = false;
            for (int i = 0; i < count; i++)
            {
                Lift(_hits[i], bounds.max.y);
            }

            if (_lifting && !_wasLifting)
            {
                GameSfx.Play(_launchSound, transform.position);
            }

            _wasLifting = _lifting;
        }

        private void Lift(Collider2D other, float top)
        {
            if (other == _zone || other.isTrigger)
            {
                return;
            }

            var player = other.GetComponentInParent<PlayerController>();
            if (player == null)
            {
                return;
            }

            var health = player.GetComponent<Health>();
            if (health != null && health.IsDead)
            {
                return;
            }

            // Vitesse recalculée à chaque pas (trajectoire d'un rebond qui culmine à top + overshoot) :
            // le joueur ralentit en approchant du sommet et sort du jet en douceur, avec tout son contrôle aérien.
            float height = top + _overshoot - other.bounds.min.y;
            if (height > 0f)
            {
                _lifting = true;
                player.Bounce(height);
            }
        }
    }
}

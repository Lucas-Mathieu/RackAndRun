using System.Collections.Generic;
using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Geyser : colonne d'eau qui porte le joueur jusqu'à son sommet tant qu'il reste dedans.
    /// Peut cracher en continu ou par intermittence (le jet disparaît pendant la pause).
    /// La zone de poussée est le BoxCollider2D (trigger) de l'objet, du pied de la colonne à son sommet :
    /// changer « Height » dans l'Inspector met à jour la zone ET la colonne d'eau visible.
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

        /// <summary>Cale la zone de poussée et la colonne visible sur la hauteur réglée.</summary>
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

        /// <summary>Colonne d'eau visible de la hauteur réglée (rendu « Tiled »).</summary>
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

        private void Update()
        {
            if (_jet != null)
            {
                _jet.enabled = IsActive;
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
            for (int i = 0; i < count; i++)
            {
                Lift(_hits[i], bounds.max.y);
            }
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
                player.Bounce(height);
            }
        }
    }
}

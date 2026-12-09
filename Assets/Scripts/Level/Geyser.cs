using System.Collections.Generic;
using RackAndRun.Combat;
using RackAndRun.Player;
using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Geyser : colonne d'eau qui porte le joueur jusqu'à son sommet tant qu'il reste dedans.
    /// Peut cracher en continu ou par intermittence (le jet disparaît pendant la pause).
    /// La zone de poussée est le BoxCollider2D (trigger) de l'objet, du pied de la colonne à son sommet.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Geyser : MonoBehaviour
    {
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

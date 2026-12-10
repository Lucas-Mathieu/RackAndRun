using System.Collections.Generic;
using RackAndRun.Combat;
using UnityEngine;

namespace RackAndRun.Player
{
    /// <summary>
    /// Après un dégât, le joueur est invulnérable un court instant et son modèle clignote.
    /// Évite qu'une rafale ou plusieurs ennemis au contact vident la barre de vie d'un coup.
    /// Les zones mortelles (chute, eau) tuent quand même : elles passent par <see cref="Health.Kill"/>.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class DamageInvincibility : MonoBehaviour
    {
        [Tooltip("Durée de l'invulnérabilité après un dégât (s).")]
        [SerializeField, Min(0f)] private float _duration = 1f;
        [Tooltip("Durée d'un état du clignotement, visible puis caché (s).")]
        [SerializeField, Min(0.01f)] private float _blinkInterval = 0.07f;
        [Tooltip("Objet qui porte le modèle du personnage. Vide = tous les renderers du joueur.")]
        [SerializeField] private Transform _visual;

        private readonly List<Renderer> _renderers = new List<Renderer>();
        private Health _health;
        private float _blinkUntil;

        private void Awake()
        {
            _health = GetComponent<Health>();
            (_visual != null ? _visual : transform).GetComponentsInChildren(true, _renderers);
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
            SetVisible(true);
        }

        private void OnDamaged(float amount)
        {
            if (_health.IsDead || _duration <= 0f)
            {
                return;
            }

            _health.SetInvulnerable(_duration);
            _blinkUntil = Time.time + _duration;
        }

        private void OnDied()
        {
            _blinkUntil = 0f;
            SetVisible(true);
        }

        private void Update()
        {
            if (_blinkUntil <= 0f)
            {
                return;
            }

            // Temps arrêté (pause) : on montre le soldat plutôt que de le figer dans une phase cachée.
            if (Time.deltaTime <= 0f)
            {
                SetVisible(true);
                return;
            }

            if (Time.time >= _blinkUntil)
            {
                _blinkUntil = 0f;
                SetVisible(true);
                return;
            }

            SetVisible(Mathf.FloorToInt((_blinkUntil - Time.time) / _blinkInterval) % 2 == 0);
        }

        private void SetVisible(bool visible)
        {
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].enabled = visible;
                }
            }
        }
    }
}

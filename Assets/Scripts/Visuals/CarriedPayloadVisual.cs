using RackAndRun.Combat;
using RackAndRun.Enemies;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Charge suspendue sous le frelon : affiche le sprite de ce qu'il va lancer (boule de résine en feu ou goutte de
    /// miel), repris du prefab du projectile. Elle disparaît au lancer et réapparaît après un court délai.
    /// À placer sur un enfant du nœud « Payload » du modèle, que EnemyAnimator fait balancer.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CarriedPayloadVisual : MonoBehaviour
    {
        [Tooltip("Frelon qui porte la charge. Vide = cherché dans les parents.")]
        [SerializeField] private FlyingSupport _support;
        [Tooltip("Temps sans charge après un lancer, le temps d'en « reprendre » une (s).")]
        [SerializeField, Min(0f)] private float _reappearDelay = 0.8f;

        private SpriteRenderer _renderer;
        private Sprite[] _frames;
        private float _frameDuration = 0.1f;
        private LobbedProjectile _shown;
        private float _hiddenUntil;
        private float _time;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (_support == null)
            {
                _support = GetComponentInParent<FlyingSupport>();
            }
        }

        private void OnEnable()
        {
            if (_support != null)
            {
                _support.Thrown += OnThrown;
            }
        }

        private void OnDisable()
        {
            if (_support != null)
            {
                _support.Thrown -= OnThrown;
            }
        }

        private void OnThrown()
        {
            _hiddenUntil = Time.time + _reappearDelay;
        }

        private void LateUpdate()
        {
            LobbedProjectile next = _support != null ? _support.NextPayload : null;
            if (next != _shown)
            {
                _shown = next;
                ReadFrames(next);
            }

            bool visible = _frames != null && _frames.Length > 0 && Time.time >= _hiddenUntil;
            _renderer.enabled = visible;
            if (!visible)
            {
                return;
            }

            _time += Time.deltaTime;
            _renderer.sprite = _frames[Mathf.FloorToInt(_time / _frameDuration) % _frames.Length];
        }

        // Images du projectile : celles de son SpriteSequencePlayer, sinon le sprite de son SpriteRenderer.
        private void ReadFrames(LobbedProjectile projectile)
        {
            _frames = null;
            if (projectile == null)
            {
                return;
            }

            var player = projectile.GetComponentInChildren<SpriteSequencePlayer>(true);
            if (player != null && player.Frames.Length > 0)
            {
                _frames = player.Frames;
                _frameDuration = player.FrameDuration;
                return;
            }

            var sprite = projectile.GetComponentInChildren<SpriteRenderer>(true);
            if (sprite != null && sprite.sprite != null)
            {
                _frames = new[] { sprite.sprite };
            }
        }
    }
}

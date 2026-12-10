using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>Projectile en ligne droite. Blesse tout ce qui a un Health et n'est pas du camp du tireur.</summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float _speed = 12f;
        [SerializeField] private float _lifetime = 3f;
        [Tooltip("Animation de mort du joueur si ce projectile le tue (projeté dans le sens du tir).")]
        [SerializeField] private DeathType _deathType = DeathType.Bullet;

        [Header("Sons")]
        [Tooltip("Tir de l'arme, joué au départ (vide : c'est le tireur qui le joue).")]
        [SerializeField] private string _fireSound = "";
        [Tooltip("Impact sur un corps.")]
        [SerializeField] private string _hitBodySound = "bullet_hit_flesh";
        [Tooltip("Impact sur le décor (roche, terre).")]
        [SerializeField] private string _hitWallSound = "bullet_hit_wall";
        [Tooltip("Impact sur du bois (plateformes, planches, rondins).")]
        [SerializeField] private string _hitWoodSound = "bullet_hit_wood";
        [Tooltip("Impact sur du métal.")]
        [SerializeField] private string _hitMetalSound = "bullet_hit_metal";
        [Tooltip("Sifflement quand la balle frôle le joueur sans le toucher.")]
        [SerializeField] private string _whizSound = "bullet_whiz";
        [Tooltip("Distance au joueur en dessous de laquelle la balle siffle (m).")]
        [SerializeField, Min(0f)] private float _whizDistance = 1.3f;

        private static Transform _player;
        private bool _whizzed;

        private float _damage;
        private string _ownerTag;

        /// <summary>Lue par les tireurs pour anticiper le déplacement de leur cible.</summary>
        public float Speed => _speed;

        public void Launch(Vector2 direction, float damage, GameObject owner)
        {
            _damage = damage;
            _ownerTag = owner.tag;
            transform.right = direction;
            GetComponent<Rigidbody2D>().linearVelocity = direction.normalized * _speed;
            Destroy(gameObject, _lifetime);
            GameSfx.Play(_fireSound, transform.position);
        }

        private void Update()
        {
            if (_whizzed || string.IsNullOrEmpty(_whizSound) || CompareTag("Player") || _ownerTag == "Player")
            {
                return;
            }

            if (_player == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player == null)
                {
                    _whizzed = true;
                    return;
                }

                _player = player.transform;
            }

            // Centre du corps : un peu au-dessus des pieds.
            Vector2 body = (Vector2)_player.position + Vector2.up * 0.9f;
            if (((Vector2)transform.position - body).sqrMagnitude <= _whizDistance * _whizDistance)
            {
                _whizzed = true;
                GameSfx.Play(_whizSound, transform.position);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.isTrigger)
            {
                return;
            }

            Health health = other.GetComponentInParent<Health>();
            if (health != null)
            {
                // Même tag que le tireur : même camp, le projectile traverse.
                if (health.CompareTag(_ownerTag))
                {
                    return;
                }

                // Origine du coup : un peu en arrière sur la trajectoire, côté tireur.
                Vector2 source = (Vector2)transform.position - (Vector2)transform.right;
                health.TakeDamage(_damage, _deathType, true, source);
                GameSfx.Play(_hitBodySound, transform.position);
            }
            else
            {
                GameSfx.Play(SurfaceSound(other), transform.position);
            }

            Destroy(gameObject);
        }

        /// <summary>Son d'impact selon la matière du décor touché (d'après le nom de l'objet).</summary>
        private string SurfaceSound(Collider2D other)
        {
            string name = other.name.ToLowerInvariant();
            if (name.Contains("metal") || name.Contains("rail") || name.Contains("iron") || name.Contains("wagon")
                || name.Contains("cart"))
            {
                return _hitMetalSound;
            }

            if (name.Contains("wood") || name.Contains("plank") || name.Contains("log") || name.Contains("bridge")
                || name.Contains("crate") || name.Contains("bois") || name.Contains("planche") || name.Contains("pont")
                || other.GetComponent<PlatformEffector2D>() != null)
            {
                return _hitWoodSound;
            }

            return _hitWallSound;
        }
    }
}

using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>Projectile en ligne droite. Blesse tout ce qui a un Health et n'est pas du camp du tireur.</summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float _speed = 12f;
        [SerializeField] private float _lifetime = 3f;

        private float _damage;
        private string _ownerTag;

        /// <summary>Vitesse de vol, lue par les tireurs pour anticiper le déplacement de leur cible.</summary>
        public float Speed => _speed;

        public void Launch(Vector2 direction, float damage, GameObject owner)
        {
            _damage = damage;
            _ownerTag = owner.tag;
            transform.right = direction;
            GetComponent<Rigidbody2D>().linearVelocity = direction.normalized * _speed;
            Destroy(gameObject, _lifetime);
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
                // Même tag que le tireur = même camp : le projectile traverse.
                if (health.CompareTag(_ownerTag))
                {
                    return;
                }

                health.TakeDamage(_damage);
            }

            Destroy(gameObject);
        }
    }
}

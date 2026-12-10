using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Level
{
    /// <summary>
    /// Point de reprise : quand le joueur le touche, il devient le point de départ de ses prochaines vies.
    /// Il s'allume (totem de la jungle, coquillage qui s'ouvre…) et le reste.
    /// Pivot au ras du sol : le joueur y réapparaît, pieds posés.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Ordre dans le niveau : un checkpoint ne remplace que ceux d'indice plus petit (pas de retour en arrière).")]
        [SerializeField, Min(0)] private int _index = 1;
        [Tooltip("Où réapparaît le joueur, par rapport au pivot.")]
        [SerializeField] private Vector2 _respawnOffset = new Vector2(0f, 0.05f);
        [Tooltip("Rendu à changer quand le checkpoint s'allume. Vide = premier SpriteRenderer trouvé.")]
        [SerializeField] private SpriteRenderer _renderer;
        [Tooltip("Images du checkpoint allumé, jouées en boucle. Vide = le sprite ne change pas.")]
        [SerializeField] private Sprite[] _litFrames;
        [SerializeField, Min(0.1f)] private float _litFrameRate = 4f;

        [Header("Sons")]
        [Tooltip("Le checkpoint s'allume (totem, coquillage…).")]
        [SerializeField] private string _litSound = "checkpoint_totem";

        private bool _lit;

        public int Index => _index;

        public Vector3 RespawnPosition => transform.position + (Vector3)_respawnOffset;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (_renderer == null)
            {
                _renderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_lit || !IsPlayer(other))
            {
                return;
            }

            LevelSession session = LevelSession.Current;
            if (session != null && session.ReachCheckpoint(this))
            {
                GameSfx.Play(_litSound, transform.position);
                SetLit(true);
            }
        }

        public void SetLit(bool lit)
        {
            _lit = lit;
            if (_lit && _renderer != null && _litFrames != null && _litFrames.Length > 0)
            {
                _renderer.sprite = _litFrames[0];
            }
        }

        private void Update()
        {
            if (!_lit || _renderer == null || _litFrames == null || _litFrames.Length < 2)
            {
                return;
            }

            int frame = Mathf.FloorToInt(Time.time * _litFrameRate) % _litFrames.Length;
            _renderer.sprite = _litFrames[frame];
        }

        private static bool IsPlayer(Collider2D other)
        {
            if (other.CompareTag("Player"))
            {
                return true;
            }

            Rigidbody2D body = other.attachedRigidbody;
            return body != null && body.CompareTag("Player");
        }
    }
}

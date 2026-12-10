using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Joue une suite d'images sur le SpriteRenderer de l'objet (explosion, flammes, flaque de glu…).
    /// Contrairement au SpriteFrameAnimator du décor (boucle seule), peut aussi jouer une seule fois.
    /// En boucle ou une seule fois : sans boucle, la dernière image reste affichée jusqu'à la destruction de l'objet.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteSequencePlayer : MonoBehaviour
    {
        [SerializeField] private Sprite[] _frames = new Sprite[0];
        [Tooltip("Durée d'affichage d'une image (s), en temps de jeu : l'animation s'arrête avec la pause.")]
        [SerializeField, Min(0.01f)] private float _frameDuration = 0.1f;
        [SerializeField] private bool _loop = true;
        [Tooltip("Démarre la boucle sur une image au hasard, pour que deux objets identiques ne battent pas en même temps.")]
        [SerializeField] private bool _randomStart;

        private SpriteRenderer _renderer;
        private float _time;

        /// <summary>Images jouées, dans l'ordre.</summary>
        public Sprite[] Frames => _frames;

        /// <summary>Durée d'affichage d'une image (s).</summary>
        public float FrameDuration => _frameDuration;

        /// <summary>Durée d'un passage complet (s).</summary>
        public float Duration => _frames.Length * _frameDuration;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (_randomStart && _loop && _frames.Length > 0)
            {
                _time = Random.Range(0, _frames.Length) * _frameDuration;
            }

            Show();
        }

        private void Update()
        {
            _time += Time.deltaTime;
            Show();
        }

        private void Show()
        {
            if (_frames.Length == 0)
            {
                return;
            }

            int index = Mathf.FloorToInt(_time / _frameDuration);
            index = _loop ? index % _frames.Length : Mathf.Min(index, _frames.Length - 1);
            _renderer.sprite = _frames[index];
        }
    }
}

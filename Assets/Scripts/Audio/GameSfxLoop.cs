using RackAndRun.Settings;
using UnityEngine;

namespace RackAndRun.Audio
{
    /// <summary>
    /// Son en boucle porté par un objet du niveau (cascade, lave, frelon, zone de feu…) : il suit l'objet dans le champ
    /// stéréo et s'atténue hors de l'écran, comme <see cref="GameSfx.Play"/>. <see cref="On"/> l'allume ou l'éteint en
    /// fondu. Coupé par la pause du jeu.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameSfxLoop : MonoBehaviour
    {
        [Tooltip("Nom du son dans Resources/GameSfx (sans numéro de prise).")]
        [SerializeField] private string _sound;
        [Tooltip("Volume de cette boucle, multiplié par le mixage du son et le volume des effets.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;
        [Tooltip("Durée du fondu à l'allumage et à l'extinction (s).")]
        [SerializeField, Min(0f)] private float _fade = 0.25f;
        [Tooltip("Joue dès le lancement.")]
        [SerializeField] private bool _playOnStart = true;

        private AudioSource _source;
        private Renderer _renderer;
        private float _level;
        private bool _on;

        /// <summary>Allume ou éteint la boucle (en fondu).</summary>
        public bool On
        {
            get => _on;
            set => _on = value;
        }

        /// <summary>Volume propre à cette boucle (0 à 1), en plus du mixage.</summary>
        public float Volume
        {
            get => _volume;
            set => _volume = Mathf.Clamp01(value);
        }

        /// <summary>Ajoute (ou retrouve) la boucle d'un objet.</summary>
        public static GameSfxLoop Attach(GameObject target, string sound, float volume = 1f, bool on = true)
        {
            if (target == null || string.IsNullOrEmpty(sound))
            {
                return null;
            }

            GameSfxLoop loop = target.GetComponent<GameSfxLoop>();
            if (loop == null)
            {
                loop = target.AddComponent<GameSfxLoop>();
            }

            loop._sound = sound;
            loop._volume = volume;
            loop._playOnStart = on;
            loop._on = on;
            if (loop._source != null)
            {
                loop.Restart();
            }

            return loop;
        }

        private void Start()
        {
            // Objet étendu (rivière de 150 m, cascade) : le son vient de sa partie la plus proche de la caméra.
            _renderer = GetComponent<Renderer>();
            _on = _on || _playOnStart;
            Restart();
        }

        private void Restart()
        {
            AudioClip clip = GameSfx.Pick(_sound);
            if (clip == null)
            {
                enabled = false;
                return;
            }

            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = true;
                _source.spatialBlend = 0f;
            }

            _source.clip = clip;
            _source.volume = 0f;
            // Départ au hasard dans la boucle : deux cascades identiques ne sonnent pas à l'unisson.
            _source.time = Random.Range(0f, clip.length * 0.9f);
            _source.Play();
            enabled = true;
        }

        private void Update()
        {
            if (_source == null)
            {
                return;
            }

            float step = _fade > 0f ? Time.unscaledDeltaTime / _fade : 1f;
            _level = Mathf.MoveTowards(_level, _on ? 1f : 0f, step);

            GameSfx.Spatialize(SourcePosition(), out float spatial, out float pan);
            _source.panStereo = pan;
            _source.volume = _level * spatial * _volume * GameSfx.MixVolume(_sound) * GameSettings.SfxVolume;
        }

        private Vector2 SourcePosition()
        {
            Camera cam = Camera.main;
            if (_renderer == null || cam == null)
            {
                return transform.position;
            }

            Vector3 camera = cam.transform.position;
            camera.z = _renderer.bounds.center.z;
            return _renderer.bounds.ClosestPoint(camera);
        }
    }
}

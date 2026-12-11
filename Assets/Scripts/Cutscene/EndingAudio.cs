using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Settings;
using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Son de la cinématique de fin : ambiances en boucle qui se croisent d'un lieu à l'autre et bruitages ponctuels
    /// avec un écho de galerie. Les sons viennent de Resources/GameSfx comme ceux du jeu, avec le même mixage et le
    /// volume des effets des options. Un son pas encore livré est remplacé par le premier de ses remplaçants qui existe,
    /// sans avertissement.
    /// </summary>
    public sealed class EndingAudio : MonoBehaviour
    {
        private const string Folder = "GameSfx/";

        [SerializeField, Range(1, 8)] private int _voices = 5;
        [Tooltip("Écho appliqué aux bruitages (pas, chute de l'arme…).")]
        [SerializeField] private AudioReverbPreset _reverb = AudioReverbPreset.StoneCorridor;

        private readonly List<AudioSource> _oneShots = new List<AudioSource>();
        private readonly List<float> _oneShotVolumes = new List<float>();
        private readonly Dictionary<string, Loop> _loops = new Dictionary<string, Loop>();
        private static readonly Dictionary<string, bool> Exists = new Dictionary<string, bool>();
        private int _next;
        private float _master = 1f;
        private float _masterTarget = 1f;
        private float _masterSpeed = 1f;

        private class Loop
        {
            public AudioSource Source;
            public string Sound;
            public float Volume;
            public float Target;
            public float Speed;
        }

        private void Awake()
        {
            for (int i = 0; i < _voices; i++)
            {
                var go = new GameObject("Voix " + (i + 1));
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                go.AddComponent<AudioReverbFilter>().reverbPreset = _reverb;
                _oneShots.Add(source);
                _oneShotVolumes.Add(0f);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _master = Mathf.MoveTowards(_master, _masterTarget, _masterSpeed * dt);
            foreach (Loop loop in _loops.Values)
            {
                loop.Volume = Mathf.MoveTowards(loop.Volume, loop.Target, loop.Speed * dt);
                loop.Source.volume = loop.Volume * GameSfx.MixVolume(loop.Sound) * GameSettings.SfxVolume * _master;
            }

            for (int i = 0; i < _oneShots.Count; i++)
            {
                _oneShots[i].volume = _oneShotVolumes[i] * _master;
            }
        }

        /// <summary>Joue un bruitage (ou le premier remplaçant qui existe).</summary>
        public void Play(string sound, float volume = 1f, float pitch = 1f, params string[] fallbacks)
        {
            string name = Resolve(sound, fallbacks);
            if (name == null)
            {
                return;
            }

            AudioClip clip = GameSfx.Pick(name);
            if (clip == null)
            {
                return;
            }

            AudioSource source = _oneShots[_next];
            float v = Mathf.Clamp01(volume * GameSfx.MixVolume(name) * GameSettings.SfxVolume);
            _oneShotVolumes[_next] = v;
            _next = (_next + 1) % _oneShots.Count;
            source.Stop();
            source.clip = clip;
            source.pitch = pitch * (1f + Random.Range(-0.03f, 0.03f));
            source.volume = v * _master;
            source.Play();
        }

        /// <summary>Lance (ou règle) une ambiance en boucle, qui monte ou descend vers ce volume.</summary>
        public void SetLoop(string sound, float volume, float fadeSeconds, params string[] fallbacks)
        {
            string name = Resolve(sound, fallbacks);
            if (name == null)
            {
                return;
            }

            if (!_loops.TryGetValue(sound, out Loop loop))
            {
                if (volume <= 0f)
                {
                    return;
                }

                AudioClip clip = GameSfx.Pick(name);
                if (clip == null)
                {
                    return;
                }

                var go = new GameObject("Ambiance " + sound);
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.time = Random.Range(0f, clip.length * 0.5f);
                source.Play();
                loop = new Loop { Source = source, Sound = name };
                _loops[sound] = loop;
            }

            loop.Target = volume;
            loop.Speed = fadeSeconds > 0f ? Mathf.Max(0.01f, Mathf.Abs(volume - loop.Volume) / fadeSeconds) : 1000f;
        }

        /// <summary>Baisse tout le son jusqu'au silence (fin de la cinématique).</summary>
        public void FadeOutAll(float seconds)
        {
            _masterTarget = 0f;
            _masterSpeed = seconds > 0f ? 1f / seconds : 1000f;
        }

        private static string Resolve(string sound, string[] fallbacks)
        {
            if (Has(sound))
            {
                return sound;
            }

            if (fallbacks != null)
            {
                foreach (string other in fallbacks)
                {
                    if (Has(other))
                    {
                        return other;
                    }
                }
            }

            return null;
        }

        // Comme GameSfx.Has, mais sans avertir quand un son de la cinématique n'a pas encore été livré.
        private static bool Has(string sound)
        {
            if (string.IsNullOrEmpty(sound))
            {
                return false;
            }

            if (!Exists.TryGetValue(sound, out bool found))
            {
                found = Resources.Load<AudioClip>(Folder + sound + "_1") != null || Resources.Load<AudioClip>(Folder + sound) != null;
                Exists[sound] = found;
            }

            return found;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Exists.Clear();
        }
    }
}

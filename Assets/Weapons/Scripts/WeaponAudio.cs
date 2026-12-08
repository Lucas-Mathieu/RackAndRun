using UnityEngine;

namespace RackRun.Weapons
{
    /// <summary>
    /// Procedural crisp mechanical &amp; ballistic audio synthesizer for Rack &amp; Run weapons.
    /// Zero external WAV files required — generates gunshot reports (5.56, 9mm, 12ga), metallic bolt/slide clacks,
    /// dry-fire hammer clicks, selector detents, magazine clicks, and shell-load clicks on first use.
    /// </summary>
    public static class WeaponAudio
    {
        public enum SoundId
        {
            Shot556,
            Shot9mm,
            Shot12ga,
            DryClick,
            BoltRear,
            BoltHome,
            SelectorDetent,
            MagClick,
            RoundClick,
            CoverSnap
        }

        static AudioClip[] _clips;
        static AudioSource _src;

        static void EnsureInit()
        {
            if (_clips == null)
            {
                _clips = new AudioClip[10];
                _clips[(int)SoundId.Shot556]        = MakeShot("Shot556",  0.32f, 260f, 1800f, 14f, 0.90f);
                _clips[(int)SoundId.Shot9mm]        = MakeShot("Shot9mm",  0.24f, 340f, 2400f, 18f, 0.85f);
                _clips[(int)SoundId.Shot12ga]       = MakeShot("Shot12ga", 0.44f, 145f, 1200f, 9.5f, 1.00f);
                _clips[(int)SoundId.DryClick]       = MakeClick("DryClick", 0.045f, 2900f, 1250f, 90f, 0.75f);
                _clips[(int)SoundId.BoltRear]       = MakeClick("BoltRear", 0.075f, 1650f, 640f,  55f, 0.65f);
                _clips[(int)SoundId.BoltHome]       = MakeClick("BoltHome", 0.090f, 1180f, 420f,  42f, 0.80f);
                _clips[(int)SoundId.SelectorDetent] = MakeClick("Detent",   0.032f, 3600f, 1900f, 140f, 0.55f);
                _clips[(int)SoundId.MagClick]       = MakeClick("MagClick", 0.060f, 1850f, 820f,  68f, 0.65f);
                _clips[(int)SoundId.RoundClick]     = MakeClick("RoundClk", 0.042f, 2400f, 1050f, 110f, 0.55f);
                _clips[(int)SoundId.CoverSnap]      = MakeClick("CoverSnp", 0.055f, 2700f, 1400f, 85f, 0.50f);
            }

            if (!_src)
            {
                var go = new GameObject("RackRun_WeaponAudio");
                Object.DontDestroyOnLoad(go);
                _src = go.AddComponent<AudioSource>();
                _src.spatialBlend = 0f;
                _src.playOnAwake = false;
            }
        }

        public static void Play(SoundId id, float volume = 0.7f, float pitchJitter = 0.06f)
        {
            if (!Application.isPlaying) return;
            EnsureInit();
            var clip = _clips[(int)id];
            if (!clip || !_src) return;
            _src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _src.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        static AudioClip MakeShot(string name, float dur, float lowHz, float crackHz, float decay, float gain)
        {
            const int sr = 44100;
            int n = Mathf.CeilToInt(sr * dur);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.76f + white * 0.24f;
                float envBoom = Mathf.Exp(-t * decay);
                float envCrack = Mathf.Exp(-t * decay * 3.8f);
                float sub = Mathf.Sin(2f * Mathf.PI * lowHz * t * Mathf.Exp(-t * 5f)) * Mathf.Exp(-t * decay * 1.4f);
                float crack = Mathf.Sin(2f * Mathf.PI * crackHz * t) * envCrack * 0.25f;
                float s = (lp * envBoom * 0.85f + white * envCrack * 0.75f + sub * 0.65f + crack) * gain;
                data[i] = Mathf.Clamp((float)System.Math.Tanh(s * 1.4f), -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeClick(string name, float dur, float hiHz, float bodyHz, float decay, float gain)
        {
            const int sr = 44100;
            int n = Mathf.CeilToInt(sr * dur);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode() + 31);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float env = Mathf.Exp(-t * decay);
                float envSharp = Mathf.Exp(-t * decay * 2.5f);
                float ring = Mathf.Sin(2f * Mathf.PI * hiHz * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * bodyHz * t) * 0.55f;
                float s = (ring * env + white * envSharp * 0.55f) * gain;
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

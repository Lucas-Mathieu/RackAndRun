using System;
using System.Collections.Generic;
using UnityEngine;

namespace RackRun.Weapons
{
    /// <summary>Les bruits d'une arme, repris de Lockwork (Lockwork.Sfx.Id) : tir, manipulations, chargeur, cartouches.</summary>
    public enum WeaponSfxId
    {
        Shot,
        CarrierRear,   // pièce principale (porte-culasse, glissière, pompe) en butée arrière
        CarrierHome,   // pièce principale revenue en batterie
        Dry,           // percussion à vide / clic sec
        Detent,        // petit cran (levier, verrou)
        MagIn,
        MagOut,
        Feed,          // cartouche arrachée au chargeur / au tube
        Case,          // douille éjectée
        RoundClick,    // cartouche poussée à la main (tube, lèvres du chargeur)
        Selector,
        SeatSheet,     // tôle emboutie en butée (volet de fenêtre d'éjection)
        SeatSmall,     // petite pièce en place (poignée d'armement, poussoir)
        Seat,          // acier usiné sur acier (culasse prise par l'arrêtoir)
        HammerCock,    // chien pris par la gâchette
        TriggerReset,  // détente revenue sur sa gâchette après un tir
    }

    /// <summary>Remplace les prises d'un son par des clips glissés dans l'Inspector.</summary>
    [Serializable]
    public struct WeaponSoundOverride
    {
        public WeaponSfxId Sound;
        [Tooltip("Une ou plusieurs prises : une au hasard à chaque fois, jamais deux fois la même d'affilée.")]
        public AudioClip[] Clips;
    }

    /// <summary>Réglages sonores d'une arme (Inspector de l'arme).</summary>
    [Serializable]
    public struct WeaponSoundSettings
    {
        [Tooltip("Volume général de l'arme.")]
        [Range(0f, 1f)] public float MasterVolume;
        [Tooltip("Volume du coup de feu.")]
        [Range(0f, 1f)] public float ShotVolume;
        [Tooltip("Volume de la queue de réverbération sous chaque tir, relatif au coup de feu.")]
        [Range(0f, 1f)] public float ShotTailVolume;
        [Tooltip("Volume des bruits mécaniques (culasse, chargeur, leviers, cartouches).")]
        [Range(0f, 1f)] public float MechanicsVolume;
        [Tooltip("Volume maximal du frottement de la culasse tirée à la main (boucle acier sur acier + ressort).")]
        [Range(0f, 1f)] public float RailsVolume;
        [Tooltip("Variation aléatoire de hauteur de chaque son (±).")]
        [Range(0f, 0.2f)] public float PitchJitter;
        [Tooltip("Vitesse (m/s) de la pièce principale à laquelle sa butée arrière sonne à plein volume. 0 : valeur propre à l'arme.")]
        [Min(0f)] public float RearLoudSpeed;
        [Tooltip("Vitesse (m/s) de la pièce principale à laquelle son retour en batterie sonne à plein volume. 0 : valeur propre à l'arme.")]
        [Min(0f)] public float HomeLoudSpeed;
        [Tooltip("Clips personnalisés : remplacent les sons Lockwork pour les identifiants listés.")]
        public WeaponSoundOverride[] Overrides;

        public static WeaponSoundSettings Default => new WeaponSoundSettings
        {
            MasterVolume = 1f,
            ShotVolume = 0.85f,
            ShotTailVolume = 0.45f,
            MechanicsVolume = 1f,
            RailsVolume = 0.6f,
            PitchJitter = 0.03f,
            RearLoudSpeed = 0f,
            HomeLoudSpeed = 0f,
            Overrides = null
        };
    }

    /// <summary>
    /// Lecteur des sons d'armes, porté de Lockwork (Lockwork.Sfx). Les clips viennent de Resources/Sfx
    /// (Assets/Weapons/Audio/Resources/Sfx), modélisés physiquement par l'outil make_sfx.py de Lockwork : plusieurs prises
    /// par son (« stem_1 », « stem_2 »…), jamais la même deux fois de suite. Chaque arme peut remplacer un son par ses
    /// propres prises (« g17_shot », « m590_pump_back »…). Les tirs ont leurs propres sources pour qu'une rafale ne coupe pas
    /// la réverbération du tir précédent. Tout est en 2D : la zone de l'arme est un panneau fixe, pas un objet du niveau.
    /// </summary>
    public static class WeaponSfx
    {
        const string Folder = "Sfx/";

        /// <summary>Le son générique de chaque identifiant (racine du fichier) et ce qui le remplace s'il manque.</summary>
        static readonly Dictionary<WeaponSfxId, (string stem, WeaponSfxId back)> Generic = new Dictionary<WeaponSfxId, (string, WeaponSfxId)>
        {
            { WeaponSfxId.Shot,         ("shot",          WeaponSfxId.Shot) },
            { WeaponSfxId.CarrierRear,  ("carrier_rear",  WeaponSfxId.CarrierRear) },
            { WeaponSfxId.CarrierHome,  ("carrier_home",  WeaponSfxId.CarrierHome) },
            { WeaponSfxId.Dry,          ("hammer_dry",    WeaponSfxId.Dry) },
            { WeaponSfxId.Detent,       ("detent",        WeaponSfxId.Detent) },
            { WeaponSfxId.MagIn,        ("mag_in",        WeaponSfxId.MagIn) },
            { WeaponSfxId.MagOut,       ("mag_out",       WeaponSfxId.MagOut) },
            { WeaponSfxId.Feed,         ("round_feed",    WeaponSfxId.Feed) },
            { WeaponSfxId.Case,         ("case_ping",     WeaponSfxId.Case) },
            { WeaponSfxId.RoundClick,   ("round_click",   WeaponSfxId.Detent) },
            { WeaponSfxId.Selector,     ("selector",      WeaponSfxId.Detent) },
            { WeaponSfxId.SeatSheet,    ("seat_sheet",    WeaponSfxId.Seat) },
            { WeaponSfxId.SeatSmall,    ("seat_small",    WeaponSfxId.Detent) },
            { WeaponSfxId.Seat,         ("seat_steel",    WeaponSfxId.CarrierHome) },
            { WeaponSfxId.HammerCock,   ("hammer_cock",   WeaponSfxId.Detent) },
            { WeaponSfxId.TriggerReset, ("trigger_reset", WeaponSfxId.Detent) },
        };

        static readonly Dictionary<string, AudioClip[]> _takes = new Dictionary<string, AudioClip[]>(StringComparer.Ordinal);
        static readonly Dictionary<AudioClip[], int> _lastTake = new Dictionary<AudioClip[], int>();
        static AudioSource[] _pool, _shots, _tails;
        static int _next, _nextShot, _nextTail;
        static AudioSource _rails, _spring;
        static AudioLowPassFilter _railsLp;
        static AudioClip _tailClip;
        static float _railsVol, _springVol;
        static object _loopOwner;

        public static string GenericStem(WeaponSfxId id) => Generic.TryGetValue(id, out var g) ? g.stem : null;

        /// <summary>Les prises d'un son par la racine de son nom (« mag_in » : mag_in_1, mag_in_2…), chargées une fois.</summary>
        public static AudioClip[] Takes(string stem)
        {
            if (string.IsNullOrEmpty(stem)) return null;
            if (_takes.TryGetValue(stem, out var t)) return t;
            var list = new List<AudioClip>();
            for (int k = 1; k <= 8; k++)
            {
                var c = Resources.Load<AudioClip>(Folder + stem + "_" + k);
                if (!c) break;
                list.Add(c);
            }
            // Un son à une seule prise n'a pas de numéro
            if (list.Count == 0)
            {
                var one = Resources.Load<AudioClip>(Folder + stem);
                if (one) list.Add(one);
            }
            t = list.Count > 0 ? list.ToArray() : null;
            _takes[stem] = t;
            return t;
        }

        /// <summary>Les prises génériques d'un son, ou à défaut celles du son qui le remplace.</summary>
        public static AudioClip[] GenericTakes(WeaponSfxId id)
        {
            for (int guard = 0; guard < 4; guard++)
            {
                if (!Generic.TryGetValue(id, out var g)) return null;
                var t = Takes(g.stem);
                if (t != null || g.back == id) return t;
                id = g.back;
            }
            return null;
        }

        /// <summary>Une prise au hasard, jamais la même que la précédente du même jeu.</summary>
        public static AudioClip Pick(AudioClip[] takes)
        {
            if (takes == null || takes.Length == 0) return null;
            if (takes.Length == 1) return takes[0];
            int k = UnityEngine.Random.Range(0, takes.Length);
            if (_lastTake.TryGetValue(takes, out int last) && k == last) k = (k + 1) % takes.Length;
            _lastTake[takes] = k;
            return takes[k];
        }

        static void EnsureSources()
        {
            if (_pool != null && _pool[0]) return;
            var root = new GameObject("RackRun_WeaponSfx");
            UnityEngine.Object.DontDestroyOnLoad(root);
            AudioSource Make(string n)
            {
                var o = new GameObject(n);
                o.transform.SetParent(root.transform, false);
                var a = o.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                return a;
            }
            _pool = new AudioSource[16];
            for (int i = 0; i < _pool.Length; i++) _pool[i] = Make("s" + i);
            // Les tirs ont leurs sources : à dix coups par seconde avec cinq autres bruits chacun, une réserve partagée
            // reprenait la source d'un tir dont la pièce résonnait encore
            _shots = new AudioSource[5];
            for (int i = 0; i < _shots.Length; i++) _shots[i] = Make("shot" + i);
            _tails = new AudioSource[3];
            for (int i = 0; i < _tails.Length; i++) _tails[i] = Make("tail" + i);
            _tailClip = Resources.Load<AudioClip>(Folder + "shot_tail");

            _rails = Make("rails");
            _rails.loop = true;
            _rails.clip = Resources.Load<AudioClip>(Folder + "slide_loop");
            _rails.volume = 0f;
            _railsLp = _rails.gameObject.AddComponent<AudioLowPassFilter>();
            _railsLp.cutoffFrequency = 4000f;
            _spring = Make("spring");
            _spring.loop = true;
            _spring.clip = Resources.Load<AudioClip>(Folder + "spring_loop");
            _spring.volume = 0f;
            _railsVol = _springVol = 0f;
        }

        /// <summary>Joue un clip. <paramref name="shot"/> : sur les sources réservées aux tirs, avec la queue de la pièce sous lui.</summary>
        public static void Play(AudioClip clip, float volume, float pitchJitter, bool shot = false, float tailVolume = 0f)
        {
            if (!clip || volume <= 0.0001f || !Application.isPlaying) return;
            EnsureSources();
            AudioSource a;
            if (shot) { a = _shots[_nextShot]; _nextShot = (_nextShot + 1) % _shots.Length; }
            else { a = _pool[_next]; _next = (_next + 1) % _pool.Length; }
            a.clip = clip;
            a.volume = Mathf.Clamp01(volume) * RackAndRun.Settings.GameSettings.SfxVolume;
            a.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            a.Play();

            if (shot && _tailClip && tailVolume > 0.0001f)
            {
                var tl = _tails[_nextTail];
                _nextTail = (_nextTail + 1) % _tails.Length;
                tl.clip = _tailClip;
                tl.volume = Mathf.Clamp01(tailVolume) * RackAndRun.Settings.GameSettings.SfxVolume;
                tl.pitch = 1f;
                tl.Play();
            }
        }

        /// <summary>
        /// Acier glissant sur acier : la pièce principale tirée à la main, à chaque image, selon sa vitesse (m/s). Le volume suit
        /// la racine de la vitesse pour qu'un geste lent s'entende, la vitesse ouvre le son (passe-bas de 1,8 à 12 kHz) sans
        /// presque changer sa hauteur, et le ressort récupérateur frotte dessous, plus fort à mesure qu'il se comprime
        /// (<paramref name="shut"/> : 0 en batterie, 1 en butée arrière). Une seule arme tient la boucle à la fois.
        /// </summary>
        public static void Rails(object owner, float speed, float shut, float maxVolume)
        {
            if (!Application.isPlaying) return;
            float want = speed < 0.006f ? 0f : Mathf.Min(maxVolume, (0.09f + 0.42f * Mathf.Sqrt(speed)) * maxVolume / 0.6f);
            if (want <= 0f && _loopOwner != owner) return;
            if (want > 0f) _loopOwner = owner;
            EnsureSources();
            if (!_rails.clip) return;

            float dt = Time.unscaledDeltaTime;
            _railsVol = Mathf.MoveTowards(_railsVol, want, dt * (want > _railsVol ? 7f : 3.5f));
            if (_railsVol < 0.004f) { if (_rails.isPlaying) _rails.Pause(); }
            else
            {
                _rails.volume = _railsVol * RackAndRun.Settings.GameSettings.SfxVolume;
                _rails.pitch = 0.92f + 0.2f * Mathf.Clamp01(speed / 1.2f);
                _railsLp.cutoffFrequency = Mathf.Lerp(1800f, 12000f, Mathf.Clamp01(speed / 0.9f));
                if (!_rails.isPlaying) _rails.Play();
            }

            if (!_spring.clip) return;
            float wantS = want * (0.3f + 0.7f * Mathf.Clamp01(shut)) * 0.75f;
            _springVol = Mathf.MoveTowards(_springVol, wantS, dt * (wantS > _springVol ? 7f : 3.5f));
            if (_springVol < 0.004f) { if (_spring.isPlaying) _spring.Pause(); return; }
            _spring.volume = _springVol * RackAndRun.Settings.GameSettings.SfxVolume;
            _spring.pitch = 0.97f + 0.06f * Mathf.Clamp01(shut);
            if (!_spring.isPlaying) _spring.Play();
        }

        /// <summary>Coupe la boucle de frottement si elle appartient à <paramref name="owner"/> (arme désactivée).</summary>
        public static void StopRails(object owner)
        {
            if (_loopOwner != owner) return;
            _loopOwner = null;
            _railsVol = _springVol = 0f;
            if (_rails) _rails.Stop();
            if (_spring) _spring.Stop();
        }
    }

    /// <summary>
    /// La voix d'une arme : pour chaque son, ses clips de l'Inspector, sinon ses propres prises Lockwork (« g17_shot »),
    /// sinon les prises génériques.
    /// </summary>
    public sealed class WeaponVoice
    {
        readonly Dictionary<WeaponSfxId, AudioClip[]> _resolved = new Dictionary<WeaponSfxId, AudioClip[]>();
        readonly HashSet<WeaponSfxId> _warned = new HashSet<WeaponSfxId>();

        public WeaponVoice(WeaponSoundSettings settings, IReadOnlyDictionary<WeaponSfxId, string> weaponStems)
        {
            if (settings.Overrides != null)
                foreach (var o in settings.Overrides)
                    if (o.Clips != null && o.Clips.Length > 0)
                    {
                        var clips = Array.FindAll(o.Clips, c => c);
                        if (clips.Length > 0) _resolved[o.Sound] = clips;
                    }

            if (weaponStems != null)
                foreach (var kv in weaponStems)
                {
                    if (_resolved.ContainsKey(kv.Key)) continue;
                    var t = WeaponSfx.Takes(kv.Value);
                    if (t != null) _resolved[kv.Key] = t;
                }
        }

        public AudioClip Pick(WeaponSfxId id)
        {
            if (!_resolved.TryGetValue(id, out var takes))
            {
                takes = WeaponSfx.GenericTakes(id);
                _resolved[id] = takes;
            }
            if (takes == null && _warned.Add(id))
                Debug.LogWarning($"[WeaponSfx] Aucun clip pour {id} (Resources/{WeaponSfx.GenericStem(id)}).");
            return WeaponSfx.Pick(takes);
        }
    }
}

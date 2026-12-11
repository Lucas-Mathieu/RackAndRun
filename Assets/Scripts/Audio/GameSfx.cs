using System;
using System.Collections;
using System.Collections.Generic;
using RackAndRun.Settings;
using UnityEngine;

namespace RackAndRun.Audio
{
    /// <summary>
    /// Lecteur des effets sonores du jeu (hors armes, qui ont <c>WeaponSfx</c>). Les sons sont dans
    /// <c>Assets/Audio/Resources/GameSfx</c>, un fichier par son (« bounce_mushroom ») ou plusieurs prises numérotées
    /// (« player_step_1 », « player_step_2 »…) : une prise au hasard à chaque fois, jamais deux fois la même de suite.
    /// <para>
    /// Les sons du niveau sont en 2D, placés dans le champ stéréo selon leur position à l'écran et atténués hors de
    /// l'écran. Les sons de l'interface ignorent la pause (le menu pause coupe le reste avec AudioListener.pause).
    /// Tous suivent le réglage « Volume effets » (<see cref="GameSettings.SfxVolume"/>).
    /// </para>
    /// </summary>
    public static class GameSfx
    {
        public const string Folder = "GameSfx/";

        /// <summary>Distance hors de l'écran (unités) au-delà de laquelle un son du niveau n'est plus entendu.</summary>
        public const float OffscreenFade = 8f;

        /// <summary>
        /// Volume de base de chaque son : le mixage du jeu. Chaque valeur amène le son à un volume perçu cible (LUFS,
        /// mesuré sur le fichier) choisi sous le coup de feu de l'arme du joueur (≈ -13 LUFS), qui reste le son le plus fort :
        /// explosion ≈ -16, morts du joueur ≈ -19, tirs ennemis ≈ -22, voix ennemies ≈ -25, impacts ≈ -28, pas ≈ -32,
        /// interface ≈ -27 à -33, fonds d'ambiance ≈ -31 à -37. Un son absent de la table est à 1.
        /// </summary>
        static readonly Dictionary<string, float> Mix = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            // interface
            { "ui_move", 0.77f }, { "ui_confirm", 0.47f }, { "ui_back", 0.76f }, { "ui_denied", 0.28f },
            { "ui_option_cycle", 0.55f }, { "ui_slider_tick", 0.59f }, { "ui_toggle", 0.81f },
            { "ui_rebind_wait", 0.28f }, { "ui_rebind_done", 0.12f }, { "ui_dialog_open", 0.41f },
            { "ui_pause_open", 0.28f }, { "ui_pause_close", 0.28f }, { "ui_start_game", 1f }, { "ui_transition", 0.42f },
            // joueur
            { "player_step", 0.37f }, { "player_step_wood", 0.31f }, { "player_jump", 0.38f }, { "player_land", 0.43f },
            { "player_crouch", 0.26f }, { "player_drop_through", 0.31f }, { "player_water_enter", 0.45f },
            { "player_water_exit", 0.25f }, { "player_swim_loop", 0.47f }, { "player_slowed", 0.29f },
            { "player_hurt", 1f }, { "player_heart_lost", 0.6f }, { "player_invincible_end", 0.12f },
            { "player_life_lost", 0.38f }, { "game_over", 0.78f }, { "player_death_spikes", 1f },
            { "player_death_spikes_head", 1f }, { "player_death_explosion", 0.64f }, { "player_death_bullet", 1f },
            { "player_death_drown", 0.37f }, { "player_death_cafard", 1f }, { "player_death_lava", 0.7f },
            { "medkit_pickup", 0.93f }, { "player_heal", 0.24f }, { "player_heal_full", 0.27f },
            // balles, grenades et zones
            { "bullet_hit_wall", 0.79f }, { "bullet_hit_wood", 0.44f }, { "bullet_hit_metal", 0.37f },
            { "bullet_hit_flesh", 0.79f }, { "bullet_hit_bug", 0.43f }, { "bullet_whiz", 0.65f },
            { "grenade_throw", 0.45f }, { "grenade_warning", 0.58f }, { "explosion_grenade", 1f },
            { "grenade_bounce", 0.47f }, { "pot_shatter", 0.58f }, { "fire_ignite", 0.32f },
            { "fire_zone_loop", 0.65f }, { "glue_splat", 0.36f }, { "glue_zone_loop", 0.6f }, { "hazard_fade", 0.14f },
            // ennemis
            { "enemy_alert", 0.32f }, { "enemy_hurt", 0.23f }, { "enemy_death", 0.29f }, { "enemy_body_fall", 0.37f },
            { "enemy_step", 0.24f }, { "enemy_rifle_shot", 1f }, { "heavy_windup", 0.52f }, { "heavy_mg_shot", 1f },
            { "heavy_grenade_windup", 0.94f }, { "heavy_step", 0.44f }, { "heavy_death", 0.3f },
            { "cafard_scuttle_loop", 0.53f }, { "cafard_windup", 0.22f }, { "cafard_lunge", 0.48f },
            { "cafard_hurt", 0.39f }, { "cafard_death", 0.96f }, { "hornet_buzz_loop", 0.44f },
            { "hornet_windup", 0.38f }, { "hornet_drop", 1f }, { "hornet_death", 0.51f }, { "ambusher_rise", 0.41f },
            { "ambusher_shot", 1f }, { "ambusher_duck", 0.47f }, { "trapdoor_rattle", 0.44f },
            { "trapdoor_open", 0.72f }, { "trapdoor_close", 0.67f }, { "tunnel_emerge", 0.77f },
            // niveaux
            { "bounce_mushroom", 0.43f }, { "bounce_jellyfish", 1f }, { "geyser_start", 0.49f },
            { "geyser_loop", 0.54f }, { "geyser_stop", 0.2f }, { "geyser_launch", 0.23f },
            { "floating_platform_loop", 0.27f }, { "checkpoint_totem", 0.43f }, { "checkpoint_clam", 0.49f },
            { "checkpoint_popup", 0.4f }, { "level_exit_prompt", 0.19f }, { "level_complete", 0.61f },
            { "thorns_hit", 0.31f }, { "crumble_log", 0.58f },
            // ambiances
            { "amb_jungle", 0.57f }, { "amb_surface", 0.89f }, { "amb_underwater", 0.6f }, { "amb_bubbles", 0.71f },
            { "amb_cave", 0.73f }, { "amb_mine_shaft", 0.5f }, { "amb_waterfall", 0.78f }, { "amb_river", 0.48f },
            { "amb_lava", 0.61f }, { "amb_torch", 0.3f }, { "amb_lantern", 0.47f }, { "amb_crystals", 0.14f },
            { "amb_embers", 0.73f }, { "drip", 0.26f }, { "wood_creak", 0.15f },
        };

        static readonly Dictionary<string, AudioClip[]> Takes = new Dictionary<string, AudioClip[]>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> LastTake = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>(StringComparer.Ordinal);
        static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.Ordinal);

        static AudioSource[] _world, _ui;
        static int _nextWorld, _nextUi;
        static Runner _runner;
        static Camera _camera;

        /// <summary>
        /// Remet tout à zéro au lancement. Le projet entre en Play sans recharger les scripts (Disable Domain Reload) :
        /// sans ça, l'état d'une partie précédente survit, alors que l'horloge du jeu repart de zéro — un son joué
        /// à 120 s restait bloqué par l'anti-doublon jusqu'à 120 s dans la partie suivante.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Played = null;
            Takes.Clear();
            LastTake.Clear();
            LastPlayed.Clear();
            Missing.Clear();
            _world = null;
            _ui = null;
            _nextWorld = 0;
            _nextUi = 0;
            _runner = null;
            _camera = null;
            LastUiFrame = -1;
            LastUiTime = float.NegativeInfinity;
        }

        /// <summary>Un son vient d'être lancé (nom du son). Pour les tests et le débogage.</summary>
        public static event Action<string> Played;

        /// <summary>Image (Time.frameCount) du dernier son d'interface joué.</summary>
        public static int LastUiFrame { get; private set; } = -1;

        /// <summary>Heure (temps réel) du dernier son d'interface joué.</summary>
        public static float LastUiTime { get; private set; } = float.NegativeInfinity;

        /// <summary>
        /// Son d'interface générique (clic, déplacement, transition) : joué seulement si aucun son d'interface plus précis
        /// n'a déjà été joué dans cette image (un clic sur « Jouer » fait « ui_start_game », pas aussi « ui_confirm »).
        /// </summary>
        public static void PlayUiIfQuiet(string sound, float volume = 1f)
        {
            if (LastUiFrame != Time.frameCount)
            {
                PlayUi(sound, volume);
            }
        }

        /// <summary>Volume de mixage d'un son (table <see cref="Mix"/>).</summary>
        public static float MixVolume(string sound) => sound != null && Mix.TryGetValue(sound, out float v) ? v : 1f;

        /// <summary>Le son existe-t-il dans Resources/GameSfx ?</summary>
        public static bool Has(string sound) => GetTakes(sound).Length > 0;

        /// <summary>Son du niveau, entendu depuis <paramref name="position"/> (ou au centre si null).</summary>
        public static void Play(string sound, Vector2? position = null, float volume = 1f, float pitchJitter = 0.04f)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (string.IsNullOrEmpty(sound) || TooSoon(sound))
            {
                return;
            }

            float spatial = 1f, pan = 0f;
            if (position.HasValue && !Spatialize(position.Value, out spatial, out pan))
            {
                return;
            }

            AudioClip clip = Pick(sound);
            if (clip == null)
            {
                return;
            }

            EnsureSources();
            AudioSource a = _world[_nextWorld];
            _nextWorld = (_nextWorld + 1) % _world.Length;
            a.Stop();
            a.clip = clip;
            a.volume = Mathf.Clamp01(volume * spatial * MixVolume(sound) * GameSettings.SfxVolume);
            a.panStereo = pan;
            a.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            a.Play();
            Played?.Invoke(sound);
        }

        /// <summary>Comme <see cref="Play"/>, après un délai (secondes de jeu).</summary>
        public static void PlayDelayed(string sound, Vector2? position, float delay, float volume = 1f)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (string.IsNullOrEmpty(sound))
            {
                return;
            }

            EnsureSources();
            _runner.StartCoroutine(DelayRoutine(sound, position, delay, volume));
        }

        /// <summary>Son de l'interface : centré, sans variation de hauteur, entendu même pendant la pause.</summary>
        public static void PlayUi(string sound, float volume = 1f)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (string.IsNullOrEmpty(sound) || TooSoon(sound))
            {
                return;
            }

            AudioClip clip = Pick(sound);
            if (clip == null)
            {
                return;
            }

            LastUiFrame = Time.frameCount;
            LastUiTime = Time.unscaledTime;
            EnsureSources();
            AudioSource a = _ui[_nextUi];
            _nextUi = (_nextUi + 1) % _ui.Length;
            a.Stop();
            a.clip = clip;
            a.volume = Mathf.Clamp01(volume * MixVolume(sound) * GameSettings.SfxVolume);
            a.Play();
            Played?.Invoke(sound);
        }

        /// <summary>Une prise au hasard du son (jamais la même deux fois de suite), ou null s'il n'existe pas.</summary>
        public static AudioClip Pick(string sound)
        {
            AudioClip[] takes = GetTakes(sound);
            if (takes.Length == 0)
            {
                return null;
            }

            if (takes.Length == 1)
            {
                return takes[0];
            }

            LastTake.TryGetValue(sound, out int last);
            int k = UnityEngine.Random.Range(0, takes.Length - 1);
            if (k >= last)
            {
                k++;
            }

            LastTake[sound] = k;
            return takes[k];
        }

        /// <summary>
        /// Volume (0 à 1) et place dans le champ stéréo (-1 à 1) d'un son placé dans le niveau, vu par la caméra de jeu.
        /// Faux s'il est trop loin pour être entendu.
        /// </summary>
        public static bool Spatialize(Vector2 position, out float volume, out float pan)
        {
            volume = 1f;
            pan = 0f;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            if (_camera == null || !_camera.orthographic)
            {
                return true;
            }

            Vector2 offset = position - (Vector2)_camera.transform.position;
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect;
            float outside = Mathf.Max(Mathf.Abs(offset.x) - halfWidth, Mathf.Abs(offset.y) - halfHeight, 0f);
            volume = 1f - Mathf.Clamp01(outside / OffscreenFade);
            pan = Mathf.Clamp(offset.x / Mathf.Max(0.01f, halfWidth), -1f, 1f) * 0.6f;
            return volume > 0.001f;
        }

        static IEnumerator DelayRoutine(string sound, Vector2? position, float delay, float volume)
        {
            yield return new WaitForSeconds(delay);
            Play(sound, position, volume);
        }

        /// <summary>Un même son relancé dans la même fraction de seconde (dix impacts d'une décharge) ne s'empile pas.</summary>
        static bool TooSoon(string sound)
        {
            float now = Time.unscaledTime;
            // Écart négatif : l'horloge est repartie de zéro depuis (nouvelle partie), ce n'est pas un doublon.
            if (LastPlayed.TryGetValue(sound, out float t) && now - t >= 0f && now - t < 0.04f)
            {
                return true;
            }

            LastPlayed[sound] = now;
            return false;
        }

        static AudioClip[] GetTakes(string sound)
        {
            if (string.IsNullOrEmpty(sound))
            {
                return Array.Empty<AudioClip>();
            }

            if (Takes.TryGetValue(sound, out AudioClip[] cached))
            {
                return cached;
            }

            var list = new List<AudioClip>();
            for (int k = 1; k <= 16; k++)
            {
                AudioClip c = Resources.Load<AudioClip>(Folder + sound + "_" + k);
                if (c == null)
                {
                    break;
                }

                list.Add(c);
            }

            if (list.Count == 0)
            {
                AudioClip one = Resources.Load<AudioClip>(Folder + sound);
                if (one != null)
                {
                    list.Add(one);
                }
            }

            if (list.Count == 0 && Missing.Add(sound))
            {
                Debug.LogWarning($"[GameSfx] Son introuvable : Resources/{Folder}{sound}");
            }

            AudioClip[] takes = list.ToArray();
            Takes[sound] = takes;
            return takes;
        }

        static void EnsureSources()
        {
            if (_runner != null && _world != null && _ui != null)
            {
                return;
            }

            if (!Application.isPlaying)
            {
                throw new InvalidOperationException("GameSfx ne joue qu'en jeu.");
            }

            var root = new GameObject("GameSfx");
            UnityEngine.Object.DontDestroyOnLoad(root);
            _runner = root.AddComponent<Runner>();

            AudioSource Make(bool ui)
            {
                var a = root.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                a.ignoreListenerPause = ui;
                return a;
            }

            _world = new AudioSource[24];
            for (int i = 0; i < _world.Length; i++)
            {
                _world[i] = Make(false);
            }

            _ui = new AudioSource[6];
            for (int i = 0; i < _ui.Length; i++)
            {
                _ui[i] = Make(true);
            }
        }

        /// <summary>Porte les coroutines des sons différés ; survit aux changements de scène.</summary>
        sealed class Runner : MonoBehaviour
        {
        }
    }
}

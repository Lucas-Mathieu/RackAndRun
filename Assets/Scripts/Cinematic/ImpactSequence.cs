using System.Collections;
using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Phase A, milieu : l'avion est touché. Éclair, secousse, alarme rouge clignotante, feu et fumée dans la soute.
    /// Les militaires se lèvent, s'agrippent ou paniquent ; la porte s'ouvre et certains sautent. Le joueur range la
    /// photo dans sa poche.
    /// </summary>
    public class ImpactSequence : CinematicSequence
    {
        [SerializeField] private CinematicCamera _camera;
        [SerializeField] private CinematicActor _hero;
        [Tooltip("Militaires qui restent dans la soute : ils s'agrippent ou paniquent, en alternance.")]
        [SerializeField] private CinematicActor[] _crew = new CinematicActor[0];
        [Tooltip("Militaires qui courent jusqu'à la porte et sautent, dans l'ordre.")]
        [SerializeField] private CinematicActor[] _jumpers = new CinematicActor[0];

        [Header("Soute")]
        [Tooltip("Porte ouverte (activée quand la porte s'ouvre).")]
        [SerializeField] private GameObject _openDoor;
        [Tooltip("Abscisse du seuil de la porte, d'où l'on saute.")]
        [SerializeField] private float _doorX = 17.8f;
        [Tooltip("Explosion jouée une fois à l'impact (activée, puis désactivée après la durée).")]
        [SerializeField] private GameObject _blast;
        [SerializeField, Min(0f)] private float _blastDuration = 0.6f;
        [Tooltip("Feu et fumée activés à l'impact.")]
        [SerializeField] private GameObject[] _fires = new GameObject[0];
        [SerializeField] private SmokeEmitter[] _smoke = new SmokeEmitter[0];

        [Header("Impact")]
        [SerializeField] private Color _flashColor = new Color(1f, 0.95f, 0.8f, 0.9f);
        [SerializeField, Min(0f)] private float _flashDuration = 0.5f;
        [SerializeField, Min(0f)] private float _shakeAmplitude = 0.4f;
        [SerializeField, Min(0f)] private float _shakeDuration = 1.2f;
        [Tooltip("Tremblement continu de l'avion touché (unités).")]
        [SerializeField, Min(0f)] private float _rumble = 0.05f;
        [Tooltip("Seconde secousse, plus faible, pendant l'évacuation (s après l'impact).")]
        [SerializeField, Min(0f)] private float _aftershockDelay = 2.4f;

        [Header("Déroulé (s)")]
        [SerializeField, Min(0f)] private float _reactionDelay = 0.35f;
        [SerializeField, Min(0f)] private float _pocketDelay = 0.9f;
        [SerializeField, Min(0f)] private float _doorDelay = 1.3f;
        [Tooltip("Écart entre deux militaires qui sautent.")]
        [SerializeField, Min(0f)] private float _jumperInterval = 0.7f;
        [Tooltip("Vitesse de course des militaires vers la porte (multiplie la marche).")]
        [SerializeField, Min(0.1f)] private float _runMultiplier = 1.8f;
        [SerializeField] private Vector2 _jumpVelocity = new Vector2(4f, 3.5f);
        [SerializeField, Min(0f)] private float _jumpGravity = 14f;
        [Tooltip("Temps du saut avant que le militaire disparaisse hors de l'avion.")]
        [SerializeField, Min(0.1f)] private float _jumpDuration = 0.9f;
        [Tooltip("Attente en fin de séquence, après le dernier saut.")]
        [SerializeField, Min(0f)] private float _endHold = 0.6f;

        [Header("Sons (GameSfx, vide = aucun)")]
        [SerializeField] private string _impactSound = "explosion_grenade";
        [SerializeField] private string _fireSound = "fire_ignite";
        [SerializeField] private string _doorSound = "trapdoor_open";
        [SerializeField] private string _jumpSound = "player_jump";
        [Tooltip("Sirène d'alarme : aucun son de ce type dans le projet pour l'instant.")]
        [SerializeField] private string _alarmSound = "";

        public override IEnumerator Play(CinematicController controller)
        {
            CinematicOverlay overlay = controller.Overlay;
            PlaySound(_impactSound);
            if (overlay != null)
            {
                overlay.Flash(_flashColor, _flashDuration);
                overlay.SetAlarm(true);
            }

            if (_camera != null)
            {
                _camera.Shake(_shakeAmplitude, _shakeDuration);
                _camera.SetRumble(_rumble);
            }

            if (_blast != null)
            {
                _blast.SetActive(true);
                StartCoroutine(HideAfter(_blast, _blastDuration));
            }

            foreach (GameObject fire in _fires)
            {
                if (fire != null)
                {
                    fire.SetActive(true);
                }
            }

            foreach (SmokeEmitter smoke in _smoke)
            {
                if (smoke != null)
                {
                    smoke.Emit(true);
                }
            }

            PlaySound(_fireSound);
            PlaySound(_alarmSound);
            JoltAll(1f);

            yield return Wait(_reactionDelay);
            for (int i = 0; i < _crew.Length; i++)
            {
                if (_crew[i] != null)
                {
                    _crew[i].SetPose(i % 2 == 0 ? ActorPose.Brace : ActorPose.Panic);
                }
            }

            foreach (CinematicActor jumper in _jumpers)
            {
                if (jumper != null)
                {
                    jumper.SetPose(ActorPose.Brace);
                }
            }

            if (_hero != null)
            {
                _hero.SetPose(ActorPose.Stand);
            }

            yield return Wait(_pocketDelay);
            if (_hero != null)
            {
                _hero.SetPose(ActorPose.PocketItem);
            }

            yield return Wait(Mathf.Max(0f, _doorDelay - _pocketDelay));
            if (_openDoor != null)
            {
                _openDoor.SetActive(true);
            }

            PlaySound(_doorSound);
            if (_hero != null)
            {
                _hero.SetPose(ActorPose.Brace);
            }

            float elapsed = _reactionDelay + _doorDelay;
            bool aftershock = false;
            int running = 0;
            foreach (CinematicActor jumper in _jumpers)
            {
                if (jumper == null)
                {
                    continue;
                }

                running++;
                StartCoroutine(RunAndJump(jumper, () => running--));
                yield return Wait(_jumperInterval);
                elapsed += _jumperInterval;
                if (!aftershock && elapsed >= _aftershockDelay)
                {
                    aftershock = true;
                    Aftershock();
                }
            }

            while (running > 0)
            {
                yield return null;
            }

            if (!aftershock)
            {
                Aftershock();
            }

            yield return Wait(_endHold);
        }

        private IEnumerator RunAndJump(CinematicActor jumper, System.Action done)
        {
            yield return jumper.WalkTo(_doorX, ActorPose.Jump, _runMultiplier);
            PlaySound(_jumpSound);
            yield return jumper.JumpOut(_jumpVelocity, _jumpGravity, _jumpDuration, true);
            done();
        }

        private static IEnumerator HideAfter(GameObject target, float delay)
        {
            yield return Wait(delay);
            target.SetActive(false);
        }

        private void Aftershock()
        {
            if (_camera != null)
            {
                _camera.Shake(_shakeAmplitude * 0.5f, _shakeDuration * 0.6f);
            }

            JoltAll(0.6f);
        }

        private void JoltAll(float strength)
        {
            if (_hero != null)
            {
                _hero.Jolt(strength);
            }

            foreach (CinematicActor actor in _crew)
            {
                if (actor != null)
                {
                    actor.Jolt(strength);
                }
            }

            foreach (CinematicActor actor in _jumpers)
            {
                if (actor != null && actor.isActiveAndEnabled)
                {
                    actor.Jolt(strength);
                }
            }
        }

        private static void PlaySound(string sound)
        {
            if (!string.IsNullOrEmpty(sound))
            {
                GameSfx.Play(sound);
            }
        }
    }
}

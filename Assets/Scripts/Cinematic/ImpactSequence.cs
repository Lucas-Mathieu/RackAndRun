using System.Collections;
using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Phase A, milieu : l'avion est touché. Éclair, secousse, alarme rouge clignotante, feu et fumée dans la soute.
    /// Les militaires se lèvent, s'agrippent ou paniquent ; la porte s'ouvre, certains attrapent leur parachute et
    /// sautent par la porte. D'autres explosions secouent l'avion et le feu gagne la soute. Le joueur range la photo
    /// dans sa poche.
    /// </summary>
    public class ImpactSequence : CinematicSequence
    {
        /// <summary>Explosion secondaire : une nouvelle déflagration qui allume d'autres foyers.</summary>
        [System.Serializable]
        public struct SecondaryBlast
        {
            [Tooltip("Délai après l'impact (s).")]
            [Min(0f)] public float Delay;
            [Tooltip("Explosion jouée une fois (activée, puis désactivée après Duration).")]
            public GameObject Blast;
            [Min(0f)] public float Duration;
            [Tooltip("Foyers allumés par cette explosion.")]
            public GameObject[] Fires;
            [Tooltip("Force de la secousse, en part de la secousse de l'impact.")]
            [Range(0f, 1f)] public float Strength;
        }

        [SerializeField] private CinematicCamera _camera;
        [SerializeField] private CinematicActor _hero;
        [Tooltip("Militaires qui restent dans la soute : ils s'agrippent ou paniquent, en alternance.")]
        [SerializeField] private CinematicActor[] _crew = new CinematicActor[0];
        [Tooltip("Militaires qui courent jusqu'à la porte et sautent, dans l'ordre.")]
        [SerializeField] private CinematicActor[] _jumpers = new CinematicActor[0];
        [Tooltip("Sac de parachute de chaque militaire qui saute (même ordre que Jumpers), accroché au-dessus de sa place.")]
        [SerializeField] private ParachutePack[] _jumperPacks = new ParachutePack[0];

        [Header("Soute")]
        [Tooltip("Porte ouverte (activée quand la porte s'ouvre).")]
        [SerializeField] private GameObject _openDoor;
        [Tooltip("Abscisse où les militaires s'arrêtent devant la porte avant de sauter.")]
        [SerializeField] private float _doorX = 17.8f;
        [Tooltip("Position de la caméra quand la porte s'ouvre, pour la voir en entier pendant les sauts.")]
        [SerializeField] private Vector2 _doorCameraPosition = new Vector2(12.5f, 4.5f);
        [SerializeField, Min(0f)] private float _doorCameraPan = 0.9f;
        [Tooltip("Saut par la porte (le militaire passe dans l'ouverture et tombe sous le seuil).")]
        [SerializeField] private DoorExit _doorExit = DoorExit.Default;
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
        [Tooltip("Explosions qui suivent l'impact, pendant l'évacuation.")]
        [SerializeField] private SecondaryBlast[] _secondaryBlasts = new SecondaryBlast[0];
        [Tooltip("Éclair des explosions secondaires (l'alpha est multiplié par leur force).")]
        [SerializeField] private Color _secondaryFlashColor = new Color(1f, 0.6f, 0.25f, 0.6f);

        [Header("Déroulé (s)")]
        [SerializeField, Min(0f)] private float _reactionDelay = 0.35f;
        [SerializeField, Min(0f)] private float _pocketDelay = 0.9f;
        [SerializeField, Min(0f)] private float _doorDelay = 1.3f;
        [Tooltip("Écart entre deux militaires qui sautent.")]
        [SerializeField, Min(0f)] private float _jumperInterval = 0.7f;
        [Tooltip("Temps passé à décrocher le sac avant de le passer sur le dos.")]
        [SerializeField, Min(0f)] private float _grabDelay = 0.3f;
        [Tooltip("Vitesse de course des militaires vers la porte (multiplie la marche).")]
        [SerializeField, Min(0.1f)] private float _runMultiplier = 1.8f;
        [Tooltip("Attente en fin de séquence, après le dernier saut.")]
        [SerializeField, Min(0f)] private float _endHold = 0.6f;

        [Header("Sons (GameSfx, vide = aucun)")]
        [SerializeField] private string _impactSound = "explosion_grenade";
        [SerializeField] private string _fireSound = "fire_ignite";
        [SerializeField] private string _doorSound = "trapdoor_open";
        [SerializeField] private string _jumpSound = "player_jump";
        [SerializeField] private string _grabSound = "player_crouch";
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
            foreach (SecondaryBlast blast in _secondaryBlasts)
            {
                StartCoroutine(PlaySecondaryBlast(blast, overlay));
            }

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
            if (_camera != null)
            {
                StartCoroutine(_camera.PanTo(_doorCameraPosition, _doorCameraPan));
            }

            if (_hero != null)
            {
                _hero.SetPose(ActorPose.Brace);
            }

            int running = 0;
            for (int i = 0; i < _jumpers.Length; i++)
            {
                CinematicActor jumper = _jumpers[i];
                if (jumper == null)
                {
                    continue;
                }

                ParachutePack pack = i < _jumperPacks.Length ? _jumperPacks[i] : null;
                running++;
                StartCoroutine(RunAndJump(jumper, pack, () => running--));
                yield return Wait(_jumperInterval);
            }

            while (running > 0)
            {
                yield return null;
            }

            yield return Wait(_endHold);
        }

        // Le militaire décroche son sac au-dessus de sa place, le passe sur son dos, court à la porte et saute.
        private IEnumerator RunAndJump(CinematicActor jumper, ParachutePack pack, System.Action done)
        {
            if (pack != null)
            {
                jumper.SetPose(ActorPose.ReachUp);
                yield return Wait(_grabDelay);
                PlaySound(_grabSound);
                yield return pack.AttachTo(jumper);
            }

            yield return jumper.WalkTo(_doorX, ActorPose.Jump, _runMultiplier);
            PlaySound(_jumpSound);
            yield return jumper.ExitThroughDoor(_doorExit);
            done();
        }

        private IEnumerator PlaySecondaryBlast(SecondaryBlast blast, CinematicOverlay overlay)
        {
            yield return Wait(blast.Delay);
            PlaySound(_impactSound);
            if (blast.Blast != null)
            {
                blast.Blast.SetActive(true);
                StartCoroutine(HideAfter(blast.Blast, blast.Duration));
            }

            if (blast.Fires != null)
            {
                foreach (GameObject fire in blast.Fires)
                {
                    if (fire != null)
                    {
                        fire.SetActive(true);
                    }
                }
            }

            if (overlay != null)
            {
                Color flash = _secondaryFlashColor;
                flash.a *= blast.Strength;
                overlay.Flash(flash, _flashDuration * 0.6f);
            }

            if (_camera != null)
            {
                _camera.Shake(_shakeAmplitude * blast.Strength, _shakeDuration * 0.6f);
            }

            JoltAll(blast.Strength);
        }

        private static IEnumerator HideAfter(GameObject target, float delay)
        {
            yield return Wait(delay);
            target.SetActive(false);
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

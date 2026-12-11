using System.Collections;
using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Phase A, fin : le joueur décroche son parachute, le passe sur son dos, court jusqu'à la porte et saute par
    /// l'ouverture. La caméra le suit, puis l'image passe au noir (la suite, la chute, est la phase B).
    /// </summary>
    public class JumpSequence : CinematicSequence
    {
        [SerializeField] private CinematicCamera _camera;
        [SerializeField] private CinematicActor _hero;

        [Header("Parachute")]
        [Tooltip("Sac de parachute accroché au-dessus de la place du joueur.")]
        [SerializeField] private ParachutePack _parachutePack;
        [Tooltip("Temps passé à décrocher le sac avant de le passer sur le dos.")]
        [SerializeField, Min(0f)] private float _grabDuration = 0.45f;
        [Tooltip("Attente une fois le sac sur le dos, avant de courir.")]
        [SerializeField, Min(0f)] private float _afterGrab = 0.3f;

        [Header("Saut")]
        [Tooltip("Abscisse où le joueur arrive devant la porte avant de sauter.")]
        [SerializeField] private float _doorX = 17.8f;
        [Tooltip("Saut par la porte (le joueur passe dans l'ouverture et tombe sous le seuil).")]
        [SerializeField] private DoorExit _doorExit = DoorExit.Default;
        [SerializeField, Min(0.1f)] private float _runMultiplier = 1.6f;
        [Tooltip("Décalage de la caméra par rapport au joueur pendant la course.")]
        [SerializeField] private Vector2 _followOffset = new Vector2(1.5f, 1.2f);
        [Tooltip("Fondu au noir après le saut (s).")]
        [SerializeField, Min(0f)] private float _fadeOutDuration = 0.8f;

        [Header("Sons (GameSfx, vide = aucun)")]
        [SerializeField] private string _grabSound = "player_crouch";
        [SerializeField] private string _jumpSound = "player_jump";

        public override IEnumerator Play(CinematicController controller)
        {
            if (_hero == null)
            {
                yield break;
            }

            _hero.SetPose(ActorPose.ReachUp);
            yield return Wait(_grabDuration);
            if (!string.IsNullOrEmpty(_grabSound))
            {
                GameSfx.Play(_grabSound);
            }

            if (_parachutePack != null)
            {
                yield return _parachutePack.AttachTo(_hero);
            }

            _hero.SetPose(ActorPose.Stand);
            yield return Wait(_afterGrab);
            if (_camera != null)
            {
                _camera.Follow(_hero.transform, _followOffset);
            }

            yield return _hero.WalkTo(_doorX, ActorPose.Jump, _runMultiplier);
            if (!string.IsNullOrEmpty(_jumpSound))
            {
                GameSfx.Play(_jumpSound);
            }

            if (controller.Overlay != null)
            {
                StartCoroutine(controller.Overlay.Fade(1f, _fadeOutDuration, Color.black));
            }

            DoorExit exit = _doorExit;
            exit.HideAtEnd = false;
            yield return _hero.ExitThroughDoor(exit);
            if (_camera != null)
            {
                _camera.SetRumble(0f);
            }

            if (controller.Overlay != null)
            {
                controller.Overlay.SetAlarm(false);
                controller.Overlay.SetFade(1f);
            }
        }
    }
}

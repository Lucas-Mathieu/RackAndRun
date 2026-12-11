using System.Collections;
using RackAndRun.Audio;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Phase A, fin : le joueur attrape son parachute, court jusqu'à la porte et saute. La caméra le suit, puis
    /// l'image passe au noir (la suite, la chute, est la phase B).
    /// </summary>
    public class JumpSequence : CinematicSequence
    {
        [SerializeField] private CinematicCamera _camera;
        [SerializeField] private CinematicActor _hero;

        [Header("Parachute")]
        [Tooltip("Sac de parachute affiché sur le dos du joueur quand il l'attrape. Vide : pas encore d'image (phase B).")]
        [SerializeField] private GameObject _parachutePack;
        [SerializeField, Min(0f)] private float _grabDuration = 0.9f;

        [Header("Saut")]
        [Tooltip("Abscisse du seuil de la porte, d'où l'on saute.")]
        [SerializeField] private float _doorX = 17.8f;
        [SerializeField, Min(0.1f)] private float _runMultiplier = 1.6f;
        [Tooltip("Décalage de la caméra par rapport au joueur pendant la course.")]
        [SerializeField] private Vector2 _followOffset = new Vector2(1.5f, 1.2f);
        [SerializeField] private Vector2 _jumpVelocity = new Vector2(4f, 3.5f);
        [SerializeField, Min(0f)] private float _jumpGravity = 14f;
        [SerializeField, Min(0.1f)] private float _jumpDuration = 0.9f;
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
            yield return Wait(_grabDuration * 0.5f);
            if (_parachutePack != null)
            {
                _parachutePack.SetActive(true);
            }

            if (!string.IsNullOrEmpty(_grabSound))
            {
                GameSfx.Play(_grabSound);
            }

            yield return Wait(_grabDuration * 0.5f);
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

            yield return _hero.JumpOut(_jumpVelocity, _jumpGravity, _jumpDuration, false);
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

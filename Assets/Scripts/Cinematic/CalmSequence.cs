using System.Collections;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Phase A, début : le calme dans la soute. Ouverture au noir, lent travelling, le joueur assis regarde la photo
    /// de sa femme dans son portefeuille, puis gros plan sur la photo.
    /// </summary>
    public class CalmSequence : CinematicSequence
    {
        [SerializeField] private CinematicCamera _camera;
        [SerializeField] private CinematicActor _hero;

        [Header("Caméra")]
        [SerializeField] private Vector2 _cameraStart;
        [SerializeField] private Vector2 _cameraEnd;
        [Tooltip("Durée du travelling (s).")]
        [SerializeField, Min(0f)] private float _panDuration = 5f;
        [Tooltip("Durée de l'ouverture au noir (s).")]
        [SerializeField, Min(0f)] private float _fadeInDuration = 1.5f;

        [Header("Gros plan sur la photo")]
        [SerializeField] private Sprite _closeUp;
        [Tooltip("Pensée du joueur affichée sous la photo, lettre par lettre. Vide = aucun texte.")]
        [SerializeField] private string _closeUpCaption = "Ma bien-aimée…";
        [Tooltip("Attente avant le gros plan (s).")]
        [SerializeField, Min(0f)] private float _beforeCloseUp = 3f;
        [SerializeField, Min(0f)] private float _closeUpDuration = 4f;
        [SerializeField, Min(0f)] private float _closeUpFade = 0.6f;
        [Tooltip("Attente après le gros plan, avant l'impact (s).")]
        [SerializeField, Min(0f)] private float _afterCloseUp = 0.8f;

        [Header("Ambiance")]
        [Tooltip("Boucle sonore de la soute (moteurs). Vide : pas d'ambiance (aucun son de moteur dans le projet).")]
        [SerializeField] private AudioSource _ambience;

        public override IEnumerator Play(CinematicController controller)
        {
            CinematicOverlay overlay = controller.Overlay;
            if (_hero != null)
            {
                _hero.SetPose(ActorPose.SitLookDown, true);
            }

            if (_ambience != null && _ambience.clip != null)
            {
                _ambience.Play();
            }

            if (_camera != null)
            {
                _camera.SetPosition(_cameraStart);
                StartCoroutine(_camera.PanTo(_cameraEnd, _panDuration));
            }

            if (overlay != null)
            {
                overlay.SetFade(1f, Color.black);
                StartCoroutine(overlay.Fade(0f, _fadeInDuration));
            }

            yield return Wait(_beforeCloseUp);
            if (overlay != null && _closeUp != null)
            {
                yield return overlay.ShowCloseUp(_closeUp, _closeUpFade, _closeUpCaption);
                yield return Wait(_closeUpDuration);
                yield return overlay.ShowCloseUp(null, _closeUpFade);
            }

            yield return Wait(_afterCloseUp);
        }
    }
}

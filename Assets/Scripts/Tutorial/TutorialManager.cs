using System;
using System.Collections;
using RackAndRun.Level;
using RackAndRun.Player;
using RackAndRun.UI;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.Events;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Chef d'orchestre du tutoriel : le joueur commence sans arme (zone de l'arme vide, pas de tir, pas de viseur),
    /// suit les instructions des <see cref="TutorialPromptTrigger"/> posées le long du parcours, puis ramasse l'arme
    /// de sa difficulté (<see cref="WeaponPickup"/>). Le tutoriel est alors terminé :
    /// <list type="bullet">
    /// <item><see cref="TutorialCompleted"/> (événement C#) et <c>On Tutorial Completed</c> (UnityEvent, Inspector)
    /// sont déclenchés ;</item>
    /// <item>le tutoriel est mémorisé comme fait (<see cref="TutorialProgress"/>) ;</item>
    /// <item>après un court message, la scène « Scène suivante » est chargée (vide = on reste dans le tutoriel).</item>
    /// </list>
    /// Les morts passent par le système habituel (<see cref="LevelSession"/>, réglé en vies infinies) : le joueur
    /// reprend au dernier checkpoint du tutoriel.
    /// </summary>
    public class TutorialManager : MonoBehaviour
    {
        [Header("Références (vides = cherchées dans la scène)")]
        [SerializeField] private WeaponZoneController _weaponZone;
        [SerializeField] private CrosshairCursor _crosshair;
        [SerializeField] private TutorialPromptDisplay _display;

        [Header("Fin du tutoriel")]
        [Tooltip("Message affiché quand l'arme est ramassée.")]
        [SerializeField] private string _completedMessage = "Arme récupérée ! Fin du tutoriel";
        [Tooltip("Scène chargée après le tutoriel (nom dans les Build Settings). Vide = rester dans le tutoriel.")]
        [SerializeField] private string _nextScene;
        [Tooltip("Délai entre le ramassage de l'arme et le chargement de la scène suivante (s).")]
        [SerializeField, Min(0f)] private float _nextSceneDelay = 3f;
        [Tooltip("Appelé au ramassage de l'arme, avant le chargement de la scène suivante.")]
        [SerializeField] private UnityEvent _onTutorialCompleted = new UnityEvent();

        /// <summary>Le tutoriel de la scène en cours, s'il y en a un.</summary>
        public static TutorialManager Current { get; private set; }

        /// <summary>Déclenché une fois, quand le joueur ramasse l'arme de fin du tutoriel.</summary>
        public static event Action TutorialCompleted;

        /// <summary>Déclenché à chaque instruction réussie (le déclencheur concerné en paramètre).</summary>
        public event Action<TutorialPromptTrigger> StepCompleted;

        public bool IsCompleted { get; private set; }

        /// <summary>Accès à l'UnityEvent de fin, pour s'y abonner par code.</summary>
        public UnityEvent OnTutorialCompleted => _onTutorialCompleted;

        private PlayerController _player;
        private bool _playerFacedCrosshair = true;
        private bool _facingOverridden;

        private void Awake()
        {
            Current = this;
            if (_weaponZone == null)
            {
                _weaponZone = FindFirstObjectByType<WeaponZoneController>();
            }

            if (_crosshair == null)
            {
                _crosshair = FindFirstObjectByType<CrosshairCursor>();
            }

            if (_display == null)
            {
                _display = FindFirstObjectByType<TutorialPromptDisplay>();
            }
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            _player = player != null ? player.GetComponent<PlayerController>() : null;
            SetArmed(_weaponZone != null && !_weaponZone.IsUnarmed);
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Appelé par un déclencheur quand son instruction est réussie.</summary>
        public void NotifyStepCompleted(TutorialPromptTrigger step)
        {
            StepCompleted?.Invoke(step);
        }

        /// <summary>
        /// Fin du tutoriel : donne l'arme de la difficulté, prévient les abonnés et enchaîne sur la scène suivante.
        /// Appelée par <see cref="WeaponPickup"/> ; peut aussi l'être par un autre script.
        /// </summary>
        public void CompleteTutorial()
        {
            if (IsCompleted)
            {
                return;
            }

            IsCompleted = true;
            if (_weaponZone != null)
            {
                _weaponZone.Equip();
            }

            SetArmed(true);
            TutorialProgress.MarkCompleted();

            if (_display != null && !string.IsNullOrEmpty(_completedMessage))
            {
                _display.Show(_completedMessage);
            }

            TutorialCompleted?.Invoke();
            _onTutorialCompleted?.Invoke();

            if (!string.IsNullOrWhiteSpace(_nextScene))
            {
                StartCoroutine(LoadNextScene());
            }
        }

        private IEnumerator LoadNextScene()
        {
            yield return new WaitForSeconds(_nextSceneDelay);
            if (!SceneLoader.Load(_nextScene))
            {
                Debug.LogWarning($"[Tutoriel] Scène suivante « {_nextScene} » absente des Build Settings.", this);
            }
        }

        // Sans arme : pas de viseur, et le personnage regarde dans le sens de la marche.
        private void SetArmed(bool armed)
        {
            if (_crosshair != null)
            {
                _crosshair.enabled = armed;
            }

            if (_player == null)
            {
                return;
            }

            if (!armed && !_facingOverridden)
            {
                _playerFacedCrosshair = _player.FaceCrosshair;
                _player.FaceCrosshair = false;
                _facingOverridden = true;
            }
            else if (armed && _facingOverridden)
            {
                _player.FaceCrosshair = _playerFacedCrosshair;
                _facingOverridden = false;
            }
        }
    }
}

using RackAndRun.Combat;
using RackAndRun.Player;
using RackAndRun.UI;
using UnityEngine;

namespace RackAndRun.Tutorial
{
    /// <summary>Ce que le joueur doit faire pour qu'une instruction du tutoriel soit réussie.</summary>
    public enum TutorialGoal
    {
        /// <summary>Simple information : disparaît seulement quand le joueur quitte la zone.</summary>
        None,
        /// <summary>Se déplacer d'au moins « Valeur » mètres depuis l'entrée dans la zone.</summary>
        Move,
        /// <summary>Sauter.</summary>
        Jump,
        /// <summary>Se poser sur une plateforme traversable (planche).</summary>
        LandOnPlatform,
        /// <summary>Descendre à travers une plateforme traversable.</summary>
        DropThroughPlatform,
        /// <summary>S'accroupir.</summary>
        Crouch,
        /// <summary>Dépasser vers la droite le point « Objectif ».</summary>
        PassPoint,
        /// <summary>Se poser au sol plus haut que le point « Objectif ».</summary>
        LandAbovePoint,
        /// <summary>Réussi de l'extérieur, par <see cref="Complete"/> (ramassage de l'arme…).</summary>
        External,
    }

    /// <summary>
    /// Zone du tutoriel : quand le joueur y entre, son instruction s'affiche dans le bandeau ; elle disparaît quand
    /// il a fait l'action demandée ou quand il sort de la zone. Une instruction réussie ne revient plus (jusqu'à la
    /// prochaine vie). La zone est le Collider2D de l'objet, lu par chevauchement : pas besoin de layer particulier.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class TutorialPromptTrigger : MonoBehaviour
    {
        [Tooltip("Instruction affichée. Jetons remplacés par les touches du joueur : {MoveLeft}, {MoveRight}, {Up}, " +
                 "{Down}, {Jump}, {Crouch}, {Attack}, ou {Map/Action:partie}.")]
        [SerializeField, TextArea(1, 3)] private string _prompt = "{Jump} : sauter";
        [Tooltip("Action qui fait réussir l'instruction.")]
        [SerializeField] private TutorialGoal _goal = TutorialGoal.Jump;
        [Tooltip("Pour « Move » : distance à parcourir (m).")]
        [SerializeField, Min(0f)] private float _value = 2f;
        [Tooltip("Pour « PassPoint » et « LandAbovePoint » : point à dépasser (x) ou à atteindre (y).")]
        [SerializeField] private Transform _goalPoint;
        [Tooltip("Délai avant d'afficher l'instruction une fois dans la zone (s).")]
        [SerializeField, Min(0f)] private float _showDelay = 0.15f;
        [Tooltip("Délai pendant lequel l'instruction reste affichée après la réussite (s).")]
        [SerializeField, Min(0f)] private float _hideDelay = 0.35f;

        private Collider2D _zone;
        private PlayerController _player;
        private Collider2D _playerCollider;
        private Health _playerHealth;
        private bool _inside;
        private bool _shown;
        private bool _completed;
        private bool _jumped;
        private float _enterTime;
        private float _entryX;
        private float _hideTime = -1f;

        public string Prompt => _prompt;

        public TutorialGoal Goal => _goal;

        public bool IsCompleted => _completed;

        public bool IsPlayerInside => _inside;

        private void Awake()
        {
            _zone = GetComponent<Collider2D>();
            _zone.isTrigger = true;
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _player = player.GetComponent<PlayerController>();
                _playerCollider = player.GetComponent<Collider2D>();
                _playerHealth = player.GetComponent<Health>();
            }

            if (_player != null)
            {
                _player.Jumped += OnJumped;
            }
        }

        private void OnDestroy()
        {
            if (_player != null)
            {
                _player.Jumped -= OnJumped;
            }
        }

        private void OnJumped()
        {
            if (_inside)
            {
                _jumped = true;
            }
        }

        private void Update()
        {
            if (_player == null || _zone == null)
            {
                return;
            }

            // Réussie : l'instruction reste un instant, le temps de voir qu'elle a été faite.
            if (_hideTime >= 0f && Time.time >= _hideTime)
            {
                _hideTime = -1f;
                HidePrompt();
            }

            bool alive = _playerHealth == null || !_playerHealth.IsDead;
            Vector2 center = _playerCollider != null ? (Vector2)_playerCollider.bounds.center : (Vector2)_player.transform.position;
            bool inside = alive && _zone.OverlapPoint(center);

            if (inside && !_inside)
            {
                _enterTime = Time.time;
                _entryX = _player.transform.position.x;
                _jumped = false;
            }
            else if (!inside && _inside)
            {
                HidePrompt();
            }

            _inside = inside;
            if (!_inside || _completed || PauseMenu.IsPaused)
            {
                return;
            }

            if (!_shown && Time.time - _enterTime >= _showDelay)
            {
                ShowPrompt();
            }

            if (_shown && IsGoalReached())
            {
                Complete();
            }
        }

        /// <summary>Marque l'instruction réussie : elle s'efface et ne revient plus.</summary>
        public void Complete()
        {
            if (_completed)
            {
                return;
            }

            _completed = true;
            _hideTime = Time.time + _hideDelay;
            TutorialManager.Current?.NotifyStepCompleted(this);
        }

        private bool IsGoalReached()
        {
            switch (_goal)
            {
                case TutorialGoal.Move:
                    return Mathf.Abs(_player.transform.position.x - _entryX) >= _value;
                case TutorialGoal.Jump:
                    return _jumped;
                case TutorialGoal.LandOnPlatform:
                    return _player.IsGrounded && IsOneWay(_player.GroundCollider);
                case TutorialGoal.DropThroughPlatform:
                    return _player.IsDroppingThrough;
                case TutorialGoal.Crouch:
                    return _player.IsCrouching;
                case TutorialGoal.PassPoint:
                    return _goalPoint != null && _player.transform.position.x >= _goalPoint.position.x;
                case TutorialGoal.LandAbovePoint:
                    return _goalPoint != null && _player.IsGrounded && _player.transform.position.y >= _goalPoint.position.y;
                default:
                    return false;
            }
        }

        private static bool IsOneWay(Collider2D collider)
        {
            return collider != null && collider.usedByEffector && collider.GetComponent<PlatformEffector2D>() != null;
        }

        private void ShowPrompt()
        {
            _shown = true;
            TutorialPromptDisplay display = TutorialPromptDisplay.Current;
            if (display != null && !string.IsNullOrEmpty(_prompt))
            {
                display.Show(_prompt);
            }
        }

        private void HidePrompt()
        {
            _shown = false;
            TutorialPromptDisplay display = TutorialPromptDisplay.Current;
            if (display != null)
            {
                // N'efface que notre instruction : celle de la zone suivante a pu la remplacer.
                display.Hide(_prompt);
            }
        }

        private void OnDrawGizmos()
        {
            Collider2D zone = _zone != null ? _zone : GetComponent<Collider2D>();
            if (zone == null)
            {
                return;
            }

            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.35f);
            Gizmos.DrawWireCube(zone.bounds.center, zone.bounds.size);
            if (_goalPoint != null)
            {
                Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.8f);
                Gizmos.DrawLine(_goalPoint.position + Vector3.down * 2f, _goalPoint.position + Vector3.up * 2f);
            }
        }
    }
}

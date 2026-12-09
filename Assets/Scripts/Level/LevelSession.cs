using System.Collections.Generic;
using RackAndRun.Combat;
using RackAndRun.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RackAndRun.Level
{
    /// <summary>
    /// Progression dans le niveau en cours : vies du joueur, dernier checkpoint atteint, ennemis déjà tués.
    /// À la mort, le niveau est rechargé (PlayerHealth) : cette progression, gardée en statique, survit au rechargement.
    ///  - Il reste des vies : le joueur repart du dernier checkpoint atteint (ou du début). Les ennemis tués avant ce
    ///    checkpoint restent morts ; ceux tués après sont de nouveau là.
    ///  - Plus de vie : partie terminée, tout recommence au début avec toutes les vies.
    /// Changer de scène, ou recommencer depuis le menu de pause, remet tout à zéro.
    /// À poser une fois par niveau. S'exécute avant les autres scripts : le joueur est replacé avant que la caméra se cale.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class LevelSession : MonoBehaviour
    {
        [Tooltip("Vies au début du niveau (et après une partie terminée).")]
        [SerializeField, Min(1)] private int _startingLives = 3;
        [Tooltip("Position du compteur de vies (pixels d'écran, pour une hauteur de 1080), sous les cœurs.")]
        [SerializeField] private Vector2 _livesPosition = new Vector2(24f, 72f);
        [Tooltip("Taille du texte du compteur de vies, pour une hauteur de 1080.")]
        [SerializeField, Min(8)] private int _fontSize = 30;
        [Tooltip("Durée d'affichage des messages (checkpoint, vie perdue, partie terminée) (s).")]
        [SerializeField, Min(0f)] private float _messageDuration = 2.5f;

        // Progression gardée d'un rechargement à l'autre de la même scène.
        private static string _sceneKey;
        private static int _lives;
        private static int _checkpointIndex = -1;
        private static Vector3 _checkpointPosition;
        private static readonly HashSet<string> _cleared = new HashSet<string>();
        private static readonly HashSet<string> _killedSinceCheckpoint = new HashSet<string>();
        private static string _pendingMessage;

        private string _message;
        private float _messageUntil;
        private Health _playerHealth;
        private GUIStyle _style;

        public static LevelSession Current { get; private set; }

        public int Lives => _lives;

        public int CheckpointIndex => _checkpointIndex;

        // Play mode relancé sans rechargement du domaine : les statiques repartent de zéro.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _sceneKey = null;
            _pendingMessage = null;
            Current = null;
        }

        private void Awake()
        {
            Current = this;
            string key = SceneManager.GetActiveScene().path;
            if (_sceneKey != key)
            {
                _sceneKey = key;
                ResetRun();
            }

            // Ce qui a été tué depuis le dernier checkpoint revient à chaque vie.
            _killedSinceCheckpoint.Clear();
            EnemyBase.AnyDied += OnEnemyDied;

            if (!string.IsNullOrEmpty(_pendingMessage))
            {
                ShowMessage(_pendingMessage);
                _pendingMessage = null;
            }
        }

        private void Start()
        {
            // Ennemis posés dans la scène : identifiés par leur nom et leur position d'origine (stables d'un chargement à l'autre).
            foreach (EnemyBase enemy in FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (string.IsNullOrEmpty(enemy.SpawnId))
                {
                    enemy.SpawnId = MakeId(enemy.name, enemy.transform.position);
                }

                if (IsCleared(enemy.SpawnId))
                {
                    Destroy(enemy.gameObject);
                }
            }

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && player.TryGetComponent(out _playerHealth))
            {
                _playerHealth.Died += OnPlayerDied;
            }

            // Reprise au checkpoint : le joueur y est replacé avant que la caméra ne se cale sur lui (son Start vient après).
            foreach (Checkpoint checkpoint in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
            {
                if (checkpoint.Index <= _checkpointIndex)
                {
                    checkpoint.SetLit(true);
                }
            }

            if (_checkpointIndex >= 0 && player != null)
            {
                player.transform.position = _checkpointPosition;
                if (player.TryGetComponent(out Rigidbody2D body))
                {
                    body.position = _checkpointPosition;
                    body.linearVelocity = Vector2.zero;
                }
            }
        }

        private void OnDestroy()
        {
            EnemyBase.AnyDied -= OnEnemyDied;
            if (_playerHealth != null)
            {
                _playerHealth.Died -= OnPlayerDied;
            }

            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Identifiant d'un ennemi d'après son nom et sa position d'origine.</summary>
        public static string MakeId(string name, Vector3 position)
        {
            return $"{name}@{position.x:F2},{position.y:F2}";
        }

        /// <summary>Ennemi tué avant le dernier checkpoint atteint : il ne revient pas.</summary>
        public static bool IsCleared(string spawnId)
        {
            return !string.IsNullOrEmpty(spawnId) && _cleared.Contains(spawnId);
        }

        /// <summary>Oublie toute la progression : le prochain chargement repart du début avec toutes les vies.</summary>
        public static void ResetProgress()
        {
            _sceneKey = null;
            _pendingMessage = null;
        }

        /// <summary>Le joueur touche un checkpoint. Faux s'il en avait déjà atteint un plus loin.</summary>
        public bool ReachCheckpoint(Checkpoint checkpoint)
        {
            if (checkpoint == null || checkpoint.Index <= _checkpointIndex)
            {
                return false;
            }

            _checkpointIndex = checkpoint.Index;
            _checkpointPosition = checkpoint.RespawnPosition;
            // Les ennemis tués jusqu'ici restent morts pour la suite.
            _cleared.UnionWith(_killedSinceCheckpoint);
            _killedSinceCheckpoint.Clear();
            ShowMessage("CHECKPOINT");
            return true;
        }

        private void ResetRun()
        {
            _lives = _startingLives;
            _checkpointIndex = -1;
            _cleared.Clear();
            _killedSinceCheckpoint.Clear();
        }

        private void OnEnemyDied(EnemyBase enemy)
        {
            if (enemy != null && !string.IsNullOrEmpty(enemy.SpawnId))
            {
                _killedSinceCheckpoint.Add(enemy.SpawnId);
            }
        }

        private void OnPlayerDied()
        {
            _lives--;
            if (_lives > 0)
            {
                _pendingMessage = _lives == 1 ? "DERNIÈRE VIE" : $"VIE PERDUE : {_lives} RESTANTES";
                return;
            }

            // Partie terminée : le rechargement qui suit la mort repart du début, avec toutes les vies.
            ResetRun();
            _pendingMessage = "PARTIE TERMINÉE";
        }

        private void ShowMessage(string message)
        {
            _message = message;
            _messageUntil = Time.time + _messageDuration;
        }

        private void OnGUI()
        {
            float scale = Screen.height / 1080f;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            }

            _style.fontSize = Mathf.RoundToInt(_fontSize * scale);
            _style.alignment = TextAnchor.UpperLeft;
            DrawShadowed(new Rect(_livesPosition.x * scale, _livesPosition.y * scale, 400f * scale, 60f * scale),
                $"VIES x{Mathf.Max(0, _lives)}");

            if (!string.IsNullOrEmpty(_message) && Time.time < _messageUntil)
            {
                _style.fontSize = Mathf.RoundToInt(_fontSize * 1.6f * scale);
                _style.alignment = TextAnchor.MiddleCenter;
                // Centré sur la zone de jeu (80 % gauche de l'écran).
                float gameWidth = Screen.width * 0.8f;
                DrawShadowed(new Rect(0f, Screen.height * 0.28f, gameWidth, 80f * scale), _message);
            }
        }

        private void DrawShadowed(Rect rect, string text)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, _style);
            GUI.color = new Color(1f, 0.95f, 0.8f, 1f);
            GUI.Label(rect, text, _style);
            GUI.color = previous;
        }
    }
}

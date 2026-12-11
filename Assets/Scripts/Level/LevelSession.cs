using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Enemies;
using RackAndRun.UI;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RackAndRun.Level
{
    /// <summary>
    /// Progression dans le niveau en cours : vies du joueur, dernier checkpoint atteint, ennemis déjà tués.
    /// Gardée en statique, elle survit au rechargement du niveau à chaque mort : le joueur repart du dernier checkpoint,
    /// les ennemis tués avant lui restent morts. Sans vie, tout recommence au début. En passant au niveau suivant, le
    /// joueur garde ses vies et ses cœurs ; seule une nouvelle partie (menu, recommencer) les remet au maximum.
    /// Une par niveau, exécutée avant les autres scripts pour replacer le joueur avant que la caméra se cale.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class LevelSession : MonoBehaviour
    {
        [Tooltip("Vies au début du niveau (et après une partie terminée).")]
        [SerializeField, Min(1)] private int _startingLives = 3;
        [Tooltip("Vies infinies (tutoriel) : une mort ramène toujours au dernier checkpoint, sans compteur de vies.")]
        [SerializeField] private bool _infiniteLives;

        [Header("Sons")]
        [Tooltip("Message « checkpoint » qui s'affiche.")]
        [SerializeField] private string _checkpointSound = "checkpoint_popup";
        [Tooltip("Une vie perdue, joué peu après la mort.")]
        [SerializeField] private string _lifeLostSound = "player_life_lost";
        [Tooltip("Plus de vies : la partie repart du début.")]
        [SerializeField] private string _gameOverSound = "game_over";
        [Tooltip("Délai entre la mort et ces deux sons, le temps d'entendre la mort elle-même (s).")]
        [SerializeField, Min(0f)] private float _lifeSoundDelay = 0.9f;
        [Tooltip("Position du compteur de vies (pixels d'écran, pour une hauteur de 1080), sous les cœurs.")]
        [SerializeField] private Vector2 _livesPosition = new Vector2(24f, 68f);
        [Tooltip("Taille d'un pixel d'art du compteur de vies, pour une hauteur de 1080.")]
        [SerializeField, Range(1, 6)] private int _livesPixelScale = 3;
        [Tooltip("Durée du clignotement rouge quand le joueur perd une vie (s).")]
        [SerializeField, Min(0f)] private float _livesBlinkDuration = 0.6f;
        [Tooltip("Message affiché pendant la dernière mort, avant que le niveau reparte du début.")]
        [SerializeField] private string _gameOverText = "PARTIE TERMINÉE";
        [SerializeField, Min(8)] private int _gameOverFontSize = 64;

        [Header("Message de checkpoint")]
        [Tooltip("Texte qui s'élève du checkpoint quand le joueur l'atteint.")]
        [SerializeField] private string _checkpointText = "CHECKPOINT";
        [Tooltip("Taille du texte, pour une hauteur d'écran de 1080.")]
        [SerializeField, Min(8)] private int _checkpointFontSize = 20;
        [Tooltip("Hauteur dont le texte monte depuis le pied du checkpoint (m).")]
        [SerializeField, Min(0f)] private float _checkpointRise = 2.4f;
        [Tooltip("Durée de la montée, fondu compris (s).")]
        [SerializeField, Min(0.1f)] private float _checkpointDuration = 1.6f;
        [Tooltip("Part de la durée passée à apparaître, puis à s'effacer (0 à 0,5).")]
        [SerializeField, Range(0f, 0.5f)] private float _checkpointFade = 0.25f;

        // Progression gardée d'un rechargement à l'autre de la même scène.
        private static string _sceneKey;
        private static bool _newRun = true;
        private static int _lives;
        // Vie du joueur à la sortie du niveau précédent, rendue au début du suivant. 0 = rien à reprendre.
        private static float _carriedHealth;
        private static bool _gameOver;
        private static int _checkpointIndex = -1;
        private static Vector3 _checkpointPosition;
        private static readonly HashSet<string> _cleared = new HashSet<string>();
        private static readonly HashSet<string> _killedSinceCheckpoint = new HashSet<string>();

        // Message de checkpoint en cours : il part du pied du checkpoint, dans le monde (il défile avec le niveau).
        private bool _popupActive;
        private Vector3 _popupOrigin;
        private float _popupStart;
        private Health _playerHealth;
        private GUIStyle _style;
        private float _livesBlinkEnd = float.NegativeInfinity;

        public static LevelSession Current { get; private set; }

        public int Lives => _lives;

        public int CheckpointIndex => _checkpointIndex;

        // Play mode relancé sans rechargement du domaine : les statiques repartent de zéro.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _sceneKey = null;
            _newRun = true;
            _carriedHealth = 0f;
            _gameOver = false;
            Current = null;
        }

        private void Awake()
        {
            Current = this;
            string key = SceneManager.GetActiveScene().path;
            if (_newRun || _gameOver)
            {
                ResetRun();
            }
            else if (_sceneKey != key)
            {
                ResetLevel();
            }

            _sceneKey = key;

            // Ce qui a été tué depuis le dernier checkpoint revient à chaque vie.
            _killedSinceCheckpoint.Clear();
            EnemyBase.AnyDied += OnEnemyDied;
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
                if (_carriedHealth > 0f)
                {
                    _playerHealth.Restore(_carriedHealth);
                }
            }

            // Ne sert qu'une fois : après une mort dans ce niveau, le joueur repart avec tous ses cœurs.
            _carriedHealth = 0f;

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
            _newRun = true;
            _carriedHealth = 0f;
            RackRunWeapon.ClearCarriedState();
        }

        /// <summary>Le joueur passe au niveau suivant : ses cœurs actuels le suivent.</summary>
        public static void CarryToNextLevel(float playerHealth)
        {
            _carriedHealth = playerHealth;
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
            ShowCheckpointMessage(checkpoint.transform.position);
            return true;
        }

        private void ResetRun()
        {
            _newRun = false;
            _lives = _startingLives;
            _carriedHealth = 0f;
            ResetLevel();
        }

        private static void ResetLevel()
        {
            _gameOver = false;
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
            // Vies infinies : retour au checkpoint sans rien décompter.
            if (_infiniteLives)
            {
                return;
            }

            // Pas de message au retour : le compteur de vies suffit.
            _lives--;
            GameSfx.PlayDelayed(_lives <= 0 ? _gameOverSound : _lifeLostSound, null, _lifeSoundDelay);
            _livesBlinkEnd = Time.time + _livesBlinkDuration;
            // Partie terminée : on affiche 0 vie et le message pendant la mort, et c'est le rechargement qui
            // suit qui repart du début avec toutes les vies.
            _gameOver = _lives <= 0;
        }

        private void ShowCheckpointMessage(Vector3 origin)
        {
            _popupActive = true;
            GameSfx.Play(_checkpointSound, origin, 1f, 0f);
            _popupOrigin = origin;
            _popupStart = Time.time;
        }

        private void OnGUI()
        {
            // Rien par-dessus le menu de pause ni l'écran de chargement.
            if (PauseMenu.IsPaused || SceneLoader.IsLoading)
            {
                return;
            }

            float scale = Screen.height / 1080f;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            }

            bool blinkRed = Time.time < _livesBlinkEnd
                && Mathf.FloorToInt(Time.time / 0.08f) % 2 == 0;
            if (!_infiniteLives)
            {
                PixelLivesHud.Draw(_livesPosition, _lives, _livesPixelScale, blinkRed);
            }

            DrawCheckpointMessage(scale);

            if (_gameOver && !string.IsNullOrEmpty(_gameOverText))
            {
                Rect view = Camera.main != null ? Camera.main.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
                _style.fontSize = Mathf.RoundToInt(_gameOverFontSize * scale);
                _style.alignment = TextAnchor.MiddleCenter;
                DrawShadowed(new Rect(view.x, Screen.height - view.yMax, view.width, view.height), _gameOverText);
            }
        }

        // Placé dans le monde : projeté à chaque image par la caméra du jeu et découpé à sa vue (jamais sur la zone de l'arme).
        private void DrawCheckpointMessage(float scale)
        {
            if (!_popupActive || string.IsNullOrEmpty(_checkpointText))
            {
                return;
            }

            float t = (Time.time - _popupStart) / _checkpointDuration;
            Camera cam = Camera.main;
            if (t >= 1f || cam == null)
            {
                _popupActive = t < 1f;
                return;
            }

            float eased = 1f - (1f - t) * (1f - t);
            Vector3 world = _popupOrigin + Vector3.up * (_checkpointRise * eased);
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f)
            {
                return;
            }

            float alpha = 1f;
            if (_checkpointFade > 0f)
            {
                alpha = Mathf.Min(Mathf.Clamp01(t / _checkpointFade), Mathf.Clamp01((1f - t) / _checkpointFade));
            }

            // Coordonnées GUI : origine en haut.
            Rect view = cam.pixelRect;
            GUI.BeginGroup(new Rect(view.x, Screen.height - view.yMax, view.width, view.height));
            _style.fontSize = Mathf.RoundToInt(_checkpointFontSize * scale);
            _style.alignment = TextAnchor.LowerCenter;
            float width = 400f * scale;
            float height = _style.fontSize * 1.6f;
            float x = screen.x - view.x - width * 0.5f;
            float y = view.yMax - screen.y - height;
            DrawShadowed(new Rect(x, y, width, height), _checkpointText, alpha);
            GUI.EndGroup();
        }

        private void DrawShadowed(Rect rect, string text, float alpha = 1f)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, _style);
            GUI.color = new Color(1f, 0.95f, 0.8f, alpha);
            GUI.Label(rect, text, _style);
            GUI.color = previous;
        }
    }
}

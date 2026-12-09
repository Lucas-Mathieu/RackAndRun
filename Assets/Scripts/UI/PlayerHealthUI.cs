using System.Collections;
using RackAndRun.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace RackAndRun.UI
{
    /// <summary>Vie du joueur en cœurs pixel art et écran affiché à sa mort. À poser sur le joueur.</summary>
    // shortcut: dessiné en IMGUI (OnGUI), sans mise en page ;
    // à remplacer par un vrai HUD (uGUI ou UI Toolkit) quand l'écran 80/20 sera construit.
    [RequireComponent(typeof(Health))]
    public class PlayerHealthUI : MonoBehaviour
    {
        [Tooltip("Coin haut-gauche de la rangée de cœurs, en pixels d'écran.")]
        [SerializeField] private Vector2 _position = new Vector2(24f, 24f);
        [Tooltip("Taille d'un pixel d'art des cœurs à l'écran, pour une hauteur de 1080 (adaptée à la résolution).")]
        [SerializeField, Range(1, 8)] private int _pixelScale = 4;
        [Tooltip("Durée du clignotement d'un cœur perdu (s).")]
        [SerializeField, Min(0f)] private float _heartBlinkDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float _heartBlinkInterval = 0.05f;
        [SerializeField] private string _deathText = "Le personnage est mort";
        [SerializeField] private int _deathFontSize = 64;
        [Tooltip("Assombrissement du fond à la mort : blanc = inchangé, noir = écran noir.")]
        [SerializeField] private Color _deathBackdropTint = new Color(0.142f, 0.138f, 0.138f);
        [Tooltip("Chaque passe divise la résolution du fond par deux : plus il y en a, plus c'est flou.")]
        [SerializeField, Range(1, 6)] private int _deathBlurPasses = 4;
        [SerializeField] private string _retryText = "Réessayer";
        [SerializeField] private Vector2 _retryButtonSize = new Vector2(320f, 72f);
        [SerializeField] private int _retryFontSize = 36;
        [Tooltip("Écart entre le texte de mort (centre de l'écran) et le haut du bouton.")]
        [SerializeField] private float _retryButtonSpacing = 70f;

        private Health _health;
        private RenderTexture _deathBackdrop;
        private HeartFill[] _hearts;
        private HeartFill[] _previousHearts;
        private int _previousCount;
        private float _blinkEnd = float.NegativeInfinity;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _health.Died += OnDied;
            _health.Damaged += OnDamaged;
        }

        private void OnDestroy()
        {
            _health.Died -= OnDied;
            _health.Damaged -= OnDamaged;
            if (_deathBackdrop != null)
            {
                RenderTexture.ReleaseTemporary(_deathBackdrop);
            }
        }

        // Garde les cœurs d'avant le coup : les cœurs perdus clignotent entre l'ancien et le nouvel état.
        private void OnDamaged(float amount)
        {
            _previousCount = PixelHud.ComputeHearts(
                Mathf.Min(_health.Max, _health.Current + amount), _health.Max, ref _previousHearts);
            _blinkEnd = Time.time + _heartBlinkDuration;
        }

        private void OnDied()
        {
            StartCoroutine(CaptureDeathBackdrop());
        }

        // shortcut: le flou est une image figée de l'écran au moment de la mort, réduite puis étirée ;
        // passer à un vrai flou en post-traitement si le jeu doit continuer à bouger derrière.
        private IEnumerator CaptureDeathBackdrop()
        {
            yield return new WaitForEndOfFrame();

            Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();
            RenderTexture current = RenderTexture.GetTemporary(screenshot.width / 2, screenshot.height / 2, 0);
            Graphics.Blit(screenshot, current);
            Destroy(screenshot);

            for (int pass = 1; pass < _deathBlurPasses; pass++)
            {
                RenderTexture next = RenderTexture.GetTemporary(
                    Mathf.Max(1, current.width / 2), Mathf.Max(1, current.height / 2), 0);
                Graphics.Blit(current, next);
                RenderTexture.ReleaseTemporary(current);
                current = next;
            }

            _deathBackdrop = current;
        }

        private void OnGUI()
        {
            if (_health.IsDead)
            {
                DrawDeathScreen();
                return;
            }

            DrawHearts(PixelHud.ScaleFor(_pixelScale));
        }

        private void DrawHearts(int scale)
        {
            int count = PixelHud.ComputeHearts(_health.Current, _health.Max, ref _hearts);
            bool showPrevious = Time.time < _blinkEnd
                && Mathf.FloorToInt(Time.time / _heartBlinkInterval) % 2 == 0;

            float step = (PixelHud.HeartWidth + 1) * scale;
            for (int i = 0; i < count; i++)
            {
                HeartFill fill = showPrevious && i < _previousCount ? _previousHearts[i] : _hearts[i];
                var rect = new Rect(Mathf.Round(_position.x + i * step), Mathf.Round(_position.y),
                    PixelHud.HeartWidth * scale, PixelHud.HeartHeight * scale);
                GUI.DrawTexture(rect, PixelHud.GetHeart(fill));
            }
        }

        private void DrawDeathScreen()
        {
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);

            // Le temps que la capture soit prête (une image), rien n'est dessiné par-dessus la scène.
            if (_deathBackdrop != null)
            {
                GUI.color = _deathBackdropTint;
                GUI.DrawTexture(screen, _deathBackdrop);
                GUI.color = Color.white;
            }

            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = _deathFontSize,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(screen, _deathText, style);

            var buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = _retryFontSize,
                fontStyle = FontStyle.Bold
            };
            var button = new Rect(
                (Screen.width - _retryButtonSize.x) * 0.5f,
                Screen.height * 0.5f + _retryButtonSpacing,
                _retryButtonSize.x,
                _retryButtonSize.y);
            if (GUI.Button(button, _retryText, buttonStyle))
            {
                ReloadScene();
            }
        }

        /// <summary>Recharge la scène en cours depuis son état d'origine.</summary>
        private static void ReloadScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }

#if UNITY_EDITOR
            // Scène absente des Build Settings (démos, scènes de test) : en Play mode dans l'éditeur, on la charge par son chemin.
            EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.name);
#endif
        }
    }
}

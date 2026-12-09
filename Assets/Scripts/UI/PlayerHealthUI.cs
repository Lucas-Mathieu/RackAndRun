using System.Collections;
using RackAndRun.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace RackAndRun.UI
{
    /// <summary>Barre de vie du joueur et écran affiché à sa mort. À poser sur le joueur.</summary>
    // shortcut: dessiné en IMGUI (OnGUI), sans mise en page ni adaptation à la résolution ;
    // à remplacer par un vrai HUD (uGUI ou UI Toolkit) quand l'écran 80/20 sera construit.
    [RequireComponent(typeof(Health))]
    public class PlayerHealthUI : MonoBehaviour
    {
        [SerializeField] private Vector2 _position = new Vector2(24f, 24f);
        [SerializeField] private Vector2 _size = new Vector2(300f, 24f);
        [SerializeField] private Color _backColor = new Color(0.1f, 0.1f, 0.1f, 0.8f);
        [SerializeField] private Color _fillColor = new Color(0.85f, 0.33f, 0.12f);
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

        private void Awake()
        {
            _health = GetComponent<Health>();
            _health.Died += OnDied;
        }

        private void OnDestroy()
        {
            if (_deathBackdrop != null)
            {
                RenderTexture.ReleaseTemporary(_deathBackdrop);
            }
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

            float ratio = Mathf.Clamp01(_health.Current / _health.Max);
            GUI.color = _backColor;
            GUI.DrawTexture(new Rect(_position, _size), Texture2D.whiteTexture);
            GUI.color = _fillColor;
            GUI.DrawTexture(new Rect(_position.x, _position.y, _size.x * ratio, _size.y), Texture2D.whiteTexture);
            GUI.color = Color.white;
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

using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Voile noir plein écran au-dessus de tout, qui survit au chargement de la scène suivante : la cinématique
    /// s'éteint au noir, les crédits se chargent derrière le voile, puis il se lève. Insensible à la pause du temps.
    /// </summary>
    public sealed class ScreenFade : MonoBehaviour
    {
        private static ScreenFade _instance;

        private Image _image;
        private float _fadeInAfterLoad = -1f;
        private Coroutine _routine;

        /// <summary>Opacité actuelle du voile (0 = invisible).</summary>
        public static float Alpha => _instance != null ? _instance._image.color.a : 0f;

        private static ScreenFade Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("Fondu écran");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<ScreenFade>();
                }

                return _instance;
            }
        }

        private void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var go = new GameObject("Voile");
            go.transform.SetParent(transform, false);
            _image = go.AddComponent<Image>();
            _image.color = new Color(0f, 0f, 0f, 0f);
            _image.raycastTarget = false;
            RectTransform rect = _image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>Fond vers cette opacité en <paramref name="seconds"/> (temps réel).</summary>
        public static IEnumerator FadeTo(float alpha, float seconds)
        {
            ScreenFade fade = Instance;
            if (fade._routine != null)
            {
                fade.StopCoroutine(fade._routine);
                fade._routine = null;
            }

            if (seconds <= 0f)
            {
                Set(alpha);
                yield break;
            }

            IEnumerator routine = fade.FadeRoutine(alpha, seconds, false);
            fade._routine = fade.StartCoroutine(routine);
            while (fade != null && fade._routine != null)
            {
                yield return null;
            }
        }

        /// <summary>Opacité posée tout de suite.</summary>
        public static void Set(float alpha)
        {
            Color c = Instance._image.color;
            c.a = alpha;
            Instance._image.color = c;
        }

        /// <summary>Après le prochain chargement de scène, le voile se lève en <paramref name="seconds"/> puis disparaît.</summary>
        public static void FadeInAfterNextLoad(float seconds)
        {
            Instance._fadeInAfterLoad = seconds;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_fadeInAfterLoad < 0f)
            {
                return;
            }

            float seconds = _fadeInAfterLoad;
            _fadeInAfterLoad = -1f;
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(FadeRoutine(0f, seconds, true));
        }

        private IEnumerator FadeRoutine(float target, float seconds, bool destroyAtEnd)
        {
            float start = _image.color.a;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                Color c = _image.color;
                c.a = Mathf.Lerp(start, target, t / seconds);
                _image.color = c;
                yield return null;
            }

            Color end = _image.color;
            end.a = target;
            _image.color = end;
            _routine = null;
            if (destroyAtEnd && target <= 0f)
            {
                Destroy(gameObject);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }
    }
}

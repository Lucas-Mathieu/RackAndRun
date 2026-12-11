using System;
using System.Collections;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace RackAndRun.UI
{
    /// <summary>
    /// Écran de chargement persistant entre les scènes : décor jungle pixel art, panneau PixelUiSkin,
    /// titre bitmap, barre ambre crantée avec soldat coureur animé et conseil de terrain.
    /// Piloté en temps non-scalé (fonctionne aussi depuis le menu pause).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneTransitionScreen : MonoBehaviour
    {
        private const int CanvasSortingOrder = 30000;
        private const int BackdropW = 240;
        private const int BackdropH = 135;
        private const int RunnerW = 12;
        private const int RunnerH = 14;

        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Ink = new Color32(0x1A, 0x14, 0x10, 255);
        private static readonly Color32 SkyTop = new Color32(0x0D, 0x14, 0x0B, 255);
        private static readonly Color32 SkyBot = new Color32(0x1B, 0x28, 0x18, 255);
        private static readonly Color32 Mist = new Color32(0x28, 0x39, 0x24, 255);
        private static readonly Color32 FarTree = new Color32(0x16, 0x22, 0x14, 255);
        private static readonly Color32 NearTree = new Color32(0x0F, 0x17, 0x0D, 255);
        private static readonly Color32 GroundCol = new Color32(0x18, 0x12, 0x0D, 255);
        private static readonly Color32 LeafAccent = new Color32(0x3B, 0x52, 0x2B, 255);

        private static readonly Color32 HelmetLight = new Color32(0x88, 0xA3, 0x5E, 255);
        private static readonly Color32 HelmetMid = new Color32(0x55, 0x6D, 0x3A, 255);
        private static readonly Color32 Uniform = new Color32(0x4E, 0x62, 0x35, 255);
        private static readonly Color32 UniformDark = new Color32(0x31, 0x40, 0x22, 255);
        private static readonly Color32 Skin = new Color32(0xDF, 0xB0, 0x86, 255);
        private static readonly Color32 GunCol = new Color32(0x2B, 0x2E, 0x30, 255);
        private static readonly Color32 GunHi = new Color32(0x6D, 0x73, 0x76, 255);
        private static readonly Color32 BootCol = new Color32(0x3A, 0x24, 0x18, 255);

        // 4 frames du soldat courant vers la droite (12x14) : O contour, h/m casque, s visage, u/d tenue, g/l fusil, b bottes.
        private static readonly string[][] RunnerFrames =
        {
            new[]
            {
                "...OOOOO....",
                "..OhmmmmO...",
                "..OmmmmOO...",
                "...OsssO....",
                "..OOuuuO....",
                ".OuduuuOOlO.",
                ".OduuggggggO",
                "..OOuuuOOOO.",
                "...OdddO....",
                "..Odu.OdO...",
                ".Odu...OdO..",
                ".ObO....ObO.",
                "..OO.....OO.",
                "............",
            },
            new[]
            {
                "............",
                "...OOOOO....",
                "..OhmmmmO...",
                "..OmmmmOO...",
                "...OsssO....",
                "..OOuuuO....",
                ".OuduuuOOlO.",
                ".OduuggggggO",
                "..OOuuuOOOO.",
                "...OdddO....",
                "...OduOdO...",
                "...OdO.ObO..",
                "...ObO..OO..",
                "....OO......",
            },
            new[]
            {
                "...OOOOO....",
                "..OhmmmmO...",
                "..OmmmmOO...",
                "...OsssO....",
                "..OOuuuO....",
                ".OuduuuOOlO.",
                ".OduuggggggO",
                "..OOuuuOOOO.",
                "...OdddO....",
                "..OdO.Odu...",
                ".OdO...Odu..",
                ".ObO....ObO.",
                "..OO.....OO.",
                "............",
            },
            new[]
            {
                "............",
                "...OOOOO....",
                "..OhmmmmO...",
                "..OmmmmOO...",
                "...OsssO....",
                "..OOuuuO....",
                ".OuduuuOOlO.",
                ".OduuggggggO",
                "..OOuuuOOOO.",
                "...OdddO....",
                "...OdOOdu...",
                "..ObO.OdO...",
                "..OO..ObO...",
                ".......OO...",
            },
        };

        private static SceneTransitionScreen _instance;
        private static Sprite _backdropSprite;
        private static Sprite[] _runnerSprites;

        private LoadingScreenConfig _config;
        private bool _ownsConfig;
        private CanvasGroup _group;
        private Text _titleSource;
        private Text _subtitleText;
        private Text _weaponText;
        private Text _statusText;
        private Text _percentText;
        private Text _tipText;
        private RectTransform _barFillRect;
        private RectTransform _barTrackRect;
        private Image _runnerImage;
        private RectTransform _runnerRect;

        private bool _isTransitioning;
        private int _lastTipIndex = -1;

        public static bool IsTransitioning => _instance != null && _instance._isTransitioning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        public static bool BeginLoad(string sceneName, Action onBeforeActivate = null)
        {
            SceneTransitionScreen screen = EnsureInstance();
            if (screen._isTransitioning)
            {
                return false;
            }

            // L'écran reste désactivé entre deux chargements : il faut le rallumer avant d'y lancer la coroutine.
            screen.gameObject.SetActive(true);
            screen.StartCoroutine(screen.TransitionRoutine(
                sceneName,
                isReload: false,
                startAsyncOp: () => SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single),
                onBeforeActivate: onBeforeActivate));
            return true;
        }

        public static bool BeginReload(Action onBeforeActivate = null)
        {
            SceneTransitionScreen screen = EnsureInstance();
            if (screen._isTransitioning)
            {
                return false;
            }

            Scene active = SceneManager.GetActiveScene();
            string sceneName = active.name;
            int buildIndex = active.buildIndex;
            string scenePath = active.path;

            screen.gameObject.SetActive(true);
            screen.StartCoroutine(screen.TransitionRoutine(
                sceneName,
                isReload: true,
                startAsyncOp: () =>
                {
                    if (buildIndex >= 0)
                    {
                        return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
                    }
#if UNITY_EDITOR
                    return EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
                    return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
#endif
                },
                onBeforeActivate: onBeforeActivate));
            return true;
        }

        private static SceneTransitionScreen EnsureInstance()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var go = new GameObject("SceneTransitionScreen");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SceneTransitionScreen>();
            _instance.BuildUi();
            return _instance;
        }

        private void OnDestroy()
        {
            if (_ownsConfig && _config != null)
            {
                Destroy(_config);
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void BuildUi()
        {
            _config = Resources.Load<LoadingScreenConfig>("LoadingScreenConfig");
            if (_config == null)
            {
                _config = ScriptableObject.CreateInstance<LoadingScreenConfig>();
                _ownsConfig = true;
            }

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            float refPpu = canvas.referencePixelsPerUnit;

            // Fond jungle pixel art plein écran.
            var bgGo = new GameObject("JungleBackdrop", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(transform, false);
            var bgRt = (RectTransform)bgGo.transform;
            Stretch(bgRt, Vector2.zero, Vector2.zero);
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = GetBackdropSprite();
            bgImg.type = Image.Type.Simple;
            bgImg.color = Color.white;
            bgImg.raycastTarget = true;

            // Panneau central assorti à PixelUiSkin.
            var panelGo = new GameObject("LoadingPanel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(transform, false);
            var panelRt = (RectTransform)panelGo.transform;
            panelRt.anchorMin = panelRt.anchorMax = panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(920f, 420f);
            var panelImg = panelGo.GetComponent<Image>();
            ApplySliced(panelImg, PixelUiSkin.PanelSprite, refPpu);
            panelImg.color = Color.white;

            // Titre en lettres bitmap PixelUiSkin.
            _titleSource = CreateText("TitleSource", panelRt, "CHARGEMENT", 48, FontStyle.Bold, PixelUiSkin.Highlight, TextAnchor.MiddleCenter);
            SetRect(_titleSource.rectTransform, new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.91f), Vector2.zero, Vector2.zero);

            // Sous-titre de secteur.
            _subtitleText = CreateText("Subtitle", panelRt, "", 24, FontStyle.Bold, PixelUiSkin.TextLight, TextAnchor.MiddleCenter);
            SetRect(_subtitleText.rectTransform, new Vector2(0.06f, 0.58f), new Vector2(0.94f, 0.70f), Vector2.zero, Vector2.zero);

            // Arme emportée (affichée uniquement sur les niveaux).
            _weaponText = CreateText("WeaponTag", panelRt, "", 20, FontStyle.Bold, PixelUiSkin.HighlightLight, TextAnchor.MiddleCenter);
            SetRect(_weaponText.rectTransform, new Vector2(0.06f, 0.49f), new Vector2(0.94f, 0.58f), Vector2.zero, Vector2.zero);

            // Piste de progression creusée.
            var trackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
            trackGo.transform.SetParent(panelRt, false);
            _barTrackRect = (RectTransform)trackGo.transform;
            SetRect(_barTrackRect, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.39f), Vector2.zero, Vector2.zero);
            ApplySliced(trackGo.GetComponent<Image>(), PixelUiSkin.InsetSprite, refPpu);

            // Remplissage ambre.
            float inset = 2f * PixelUiSkin.ArtScale;
            var fillBounds = new GameObject("FillBounds", typeof(RectTransform));
            fillBounds.transform.SetParent(_barTrackRect, false);
            var boundsRt = (RectTransform)fillBounds.transform;
            Stretch(boundsRt, new Vector2(inset, inset), new Vector2(-inset, -inset));

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(boundsRt, false);
            _barFillRect = (RectTransform)fillGo.transform;
            _barFillRect.anchorMin = Vector2.zero;
            _barFillRect.anchorMax = new Vector2(0f, 1f);
            _barFillRect.offsetMin = Vector2.zero;
            _barFillRect.offsetMax = Vector2.zero;
            ApplySliced(fillGo.GetComponent<Image>(), PixelUiSkin.FillSprite, refPpu);

            // Soldat pixel art animé qui court au-dessus de la tête de barre.
            var runnerGo = new GameObject("RunnerSprite", typeof(RectTransform), typeof(Image));
            runnerGo.transform.SetParent(boundsRt, false);
            _runnerRect = (RectTransform)runnerGo.transform;
            _runnerRect.anchorMin = new Vector2(0f, 1f);
            _runnerRect.anchorMax = new Vector2(0f, 1f);
            _runnerRect.pivot = new Vector2(0.5f, 0f);
            _runnerRect.sizeDelta = new Vector2(RunnerW * 4f, RunnerH * 4f);
            _runnerRect.anchoredPosition = new Vector2(0f, 6f);
            _runnerImage = runnerGo.GetComponent<Image>();
            _runnerImage.sprite = GetRunnerSprites()[0];
            _runnerImage.raycastTarget = false;

            // Ligne d'état + pourcentage sous la barre.
            _statusText = CreateText("Status", panelRt, "CHARGEMENT...", 20, FontStyle.Bold, PixelUiSkin.TextDim, TextAnchor.MiddleLeft);
            SetRect(_statusText.rectTransform, new Vector2(0.08f, 0.21f), new Vector2(0.68f, 0.29f), Vector2.zero, Vector2.zero);

            _percentText = CreateText("Percent", panelRt, "0 %", 20, FontStyle.Bold, PixelUiSkin.HighlightLight, TextAnchor.MiddleRight);
            SetRect(_percentText.rectTransform, new Vector2(0.68f, 0.21f), new Vector2(0.92f, 0.29f), Vector2.zero, Vector2.zero);

            // Cartouche conseil de terrain en bas.
            var tipBoxGo = new GameObject("TipBox", typeof(RectTransform), typeof(Image));
            tipBoxGo.transform.SetParent(panelRt, false);
            var tipBoxRt = (RectTransform)tipBoxGo.transform;
            SetRect(tipBoxRt, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.19f), Vector2.zero, Vector2.zero);
            ApplySliced(tipBoxGo.GetComponent<Image>(), PixelUiSkin.InsetSprite, refPpu);

            _tipText = CreateText("TipText", tipBoxRt, "", 19, FontStyle.Normal, PixelUiSkin.TextLight, TextAnchor.MiddleCenter);
            Stretch(_tipText.rectTransform, new Vector2(18f, 6f), new Vector2(-18f, -6f));

            gameObject.SetActive(false);
        }

        private IEnumerator TransitionRoutine(
            string sceneName,
            bool isReload,
            Func<AsyncOperation> startAsyncOp,
            Action onBeforeActivate)
        {
            _isTransitioning = true;
            _group.blocksRaycasts = true;
            _group.interactable = false;

            PrepareContent(sceneName, isReload);
            SetProgressVisual(0f, 0f);

            // Fondu d'entrée.
            float elapsed = 0f;
            float fadeIn = Mathf.Max(0.02f, _config.FadeInDuration);
            while (elapsed < fadeIn)
            {
                elapsed += Time.unscaledDeltaTime;
                _group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeIn));
                UpdateRunnerAndDots(elapsed);
                yield return null;
            }
            _group.alpha = 1f;

            // Lance le chargement asynchrone une fois l'écran masqué.
            AsyncOperation op = startAsyncOp();
            if (op == null)
            {
                yield return FadeOutAndFinish();
                yield break;
            }

            op.allowSceneActivation = false;

            float minHold = isReload ? _config.MinReloadDisplayDuration : _config.MinLoadDisplayDuration;
            float loadElapsed = 0f;
            float shownProgress = 0f;

            while (true)
            {
                float dt = Time.unscaledDeltaTime;
                loadElapsed += dt;
                elapsed += dt;

                float raw = Mathf.Clamp01(op.progress / 0.9f);
                float timeCap = minHold > 0.01f ? Mathf.Clamp01(loadElapsed / minHold) : 1f;
                float target = Mathf.Min(raw, timeCap);
                shownProgress = Mathf.MoveTowards(shownProgress, target, dt * _config.ProgressSmoothSpeed);

                SetProgressVisual(shownProgress, elapsed);

                if (raw >= 0.999f && loadElapsed >= minHold && shownProgress >= 0.99f)
                {
                    break;
                }

                yield return null;
            }

            SetProgressVisual(1f, elapsed);
            onBeforeActivate?.Invoke();
            op.allowSceneActivation = true;

            while (!op.isDone)
            {
                elapsed += Time.unscaledDeltaTime;
                UpdateRunnerAndDots(elapsed);
                yield return null;
            }

            // Laisse une frame à la nouvelle scène pour initialiser sa caméra et ses HUD.
            yield return null;

            yield return FadeOutAndFinish();
        }

        private IEnumerator FadeOutAndFinish()
        {
            // Libère les clics dès le début du fondu sortant pour une réactivité immédiate.
            _group.blocksRaycasts = false;

            float fadeOut = Mathf.Max(0.02f, _config.FadeOutDuration);
            float t = 0f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(t / fadeOut));
                yield return null;
            }

            _group.alpha = 0f;
            gameObject.SetActive(false);
            _isTransitioning = false;
        }

        private void PrepareContent(string sceneName, bool isReload)
        {
            _config.ResolveLabel(sceneName, isReload, out string pixelTitle, out string subtitle);

            Canvas.ForceUpdateCanvases();
            _titleSource.text = pixelTitle;
            PixelUiSkin.StyleTitle(_titleSource);
            _subtitleText.text = subtitle;

            bool isMenuOrCredits = !isReload && (string.Equals(sceneName, "MainMenu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(sceneName, "Credits", StringComparison.OrdinalIgnoreCase));
            string weapon = WeaponSelection.WeaponPrefab;
            if (!isMenuOrCredits && !string.IsNullOrEmpty(weapon))
            {
                _weaponText.text = $"ARMEMENT : {FormatWeaponName(weapon)}";
                _weaponText.gameObject.SetActive(true);
            }
            else
            {
                _weaponText.gameObject.SetActive(false);
            }

            _tipText.text = _config.PickTip(ref _lastTipIndex);
        }

        private void SetProgressVisual(float progress, float animTime)
        {
            float clamped = Mathf.Clamp01(progress);
            _barFillRect.anchorMax = new Vector2(clamped, 1f);
            _runnerRect.anchorMin = new Vector2(clamped, 1f);
            _runnerRect.anchorMax = new Vector2(clamped, 1f);
            _percentText.text = $"{Mathf.RoundToInt(clamped * 100f)} %";
            UpdateRunnerAndDots(animTime);
        }

        private void UpdateRunnerAndDots(float animTime)
        {
            Sprite[] frames = GetRunnerSprites();
            int frameIdx = Mathf.FloorToInt(animTime * _config.RunnerFps) % frames.Length;
            _runnerImage.sprite = frames[frameIdx];

            int dots = (Mathf.FloorToInt(animTime * 3f) % 3) + 1;
            _statusText.text = dots == 1 ? "CHARGEMENT." : dots == 2 ? "CHARGEMENT.." : "CHARGEMENT...";
        }

        private static string FormatWeaponName(string prefabName)
        {
            if (string.Equals(prefabName, "Glock17", StringComparison.OrdinalIgnoreCase))
            {
                return "GLOCK 17";
            }

            return prefabName.ToUpperInvariant();
        }

        private static Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = PixelUiSkin.Ink;
            outline.effectDistance = new Vector2(2f, -2f);
            return txt;
        }

        private static void ApplySliced(Image img, Sprite sprite, float refPpu)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = refPpu / (sprite.pixelsPerUnit * PixelUiSkin.ArtScale);
            img.raycastTarget = false;
        }

        private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        // Décor nocturne de jungle en pixel art (FilterMode.Point) mis en cache.
        private static Sprite GetBackdropSprite()
        {
            if (_backdropSprite != null)
            {
                return _backdropSprite;
            }

            var pixels = new Color32[BackdropW * BackdropH];

            for (int y = 0; y < BackdropH; y++)
            {
                float ty = y / (float)(BackdropH - 1);
                Color sky = Color.Lerp(SkyBot, SkyTop, ty);
                if (ty < 0.45f)
                {
                    sky = Color.Lerp(sky, Mist, (1f - ty / 0.45f) * 0.42f);
                }

                for (int x = 0; x < BackdropW; x++)
                {
                    // Léger tramage Bayer 2x2 pour le dégradé du ciel.
                    int bayer = ((x & 1) + ((y & 1) << 1)) - 1;
                    Color c = sky * (1f + bayer * 0.018f);

                    // Couche lointaine : troncs fins et canopée haute.
                    bool farTrunk = ((x + 7) % 23) < 3;
                    int farCanopy = BackdropH - 22 - (int)(Mathf.Sin(x * 0.16f) * 6f + Mathf.Cos(x * 0.07f) * 4f);
                    if (farTrunk || y >= farCanopy)
                    {
                        c = FarTree;
                    }

                    // Couche proche : troncs plus larges, lianes et feuillage bas.
                    bool nearTrunk = ((x + 3) % 41) < 5;
                    int nearCanopy = BackdropH - 11 - (int)(Mathf.Sin(x * 0.24f + 1.3f) * 5f);
                    int bushH = 14 + (int)(Mathf.Sin(x * 0.19f) * 4f + Mathf.Cos(x * 0.41f) * 2f);
                    bool vine = ((x + 15) % 37) == 0 && y > BackdropH - 46 - ((x * 7) % 18);

                    if (nearTrunk || y >= nearCanopy || vine)
                    {
                        c = NearTree;
                    }

                    if (y < bushH)
                    {
                        c = y == bushH - 1 && ((x & 1) == 0) ? LeafAccent : NearTree;
                    }

                    if (y < 6)
                    {
                        c = GroundCol;
                    }

                    // Vignette sombre sur les bords.
                    float nx = (x / (float)(BackdropW - 1)) * 2f - 1f;
                    float ny = ty * 2f - 1f;
                    float vig = Mathf.Clamp01((nx * nx * 0.35f + ny * ny * 0.45f) * 0.85f);
                    c = Color.Lerp(c, Ink, vig * 0.65f);

                    pixels[y * BackdropW + x] = c;
                }
            }

            _backdropSprite = PixelUiSkin.MakeSprite(BackdropW, BackdropH, pixels, Vector4.zero);
            return _backdropSprite;
        }

        private static Sprite[] GetRunnerSprites()
        {
            if (_runnerSprites != null)
            {
                return _runnerSprites;
            }

            _runnerSprites = new Sprite[RunnerFrames.Length];
            for (int f = 0; f < RunnerFrames.Length; f++)
            {
                string[] mask = RunnerFrames[f];
                var bottomUp = new Color32[RunnerW * RunnerH];
                for (int y = 0; y < RunnerH; y++)
                {
                    string row = mask[RunnerH - 1 - y];
                    for (int x = 0; x < RunnerW; x++)
                    {
                        bottomUp[y * RunnerW + x] = row[x] switch
                        {
                            'O' => Ink,
                            'h' => HelmetLight,
                            'm' => HelmetMid,
                            's' => Skin,
                            'u' => Uniform,
                            'd' => UniformDark,
                            'g' => GunCol,
                            'l' => GunHi,
                            'b' => BootCol,
                            _ => Clear,
                        };
                    }
                }

                _runnerSprites[f] = PixelUiSkin.MakeSprite(RunnerW, RunnerH, bottomUp, Vector4.zero);
            }

            return _runnerSprites;
        }
    }
}

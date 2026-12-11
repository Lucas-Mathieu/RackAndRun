using System;
using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>
    /// Réglages de l'écran de chargement (durées, titres par scène et conseils affichés pendant les transitions).
    /// Optionnel : un asset placé sous Resources/LoadingScreenConfig surcharge les valeurs par défaut.
    /// </summary>
    [CreateAssetMenu(fileName = "LoadingScreenConfig", menuName = "Rack & Run/Écran de chargement")]
    public sealed class LoadingScreenConfig : ScriptableObject
    {
        [Serializable]
        public struct SceneLabel
        {
            [SerializeField] private string _sceneName;
            [Tooltip("Titre court en majuscules sans chiffres (affiché en lettres pixel art).")]
            [SerializeField] private string _pixelTitle;
            [SerializeField] private string _subtitle;

            public string SceneName => _sceneName;
            public string PixelTitle => _pixelTitle;
            public string Subtitle => _subtitle;

            public SceneLabel(string sceneName, string pixelTitle, string subtitle)
            {
                _sceneName = sceneName;
                _pixelTitle = pixelTitle;
                _subtitle = subtitle;
            }
        }

        [Header("Transitions (secondes, temps réel)")]
        [SerializeField, Min(0.02f)] private float _fadeInDuration = 0.18f;
        [SerializeField, Min(0.02f)] private float _fadeOutDuration = 0.22f;
        [SerializeField, Min(0f)] private float _minLoadDisplayDuration = 0.65f;
        [SerializeField, Min(0f)] private float _minReloadDisplayDuration = 0.28f;
        [SerializeField, Min(1f)] private float _progressSmoothSpeed = 6.5f;
        [SerializeField, Min(1f)] private float _runnerFps = 10f;

        [Header("Libellés par scène")]
        [SerializeField] private SceneLabel[] _sceneLabels =
        {
            new SceneLabel("MainMenu", "RACK & RUN", "QUARTIER GÉNÉRAL"),
            new SceneLabel("Demo_JungleMap", "JUNGLE", "SECTEUR 01 · JUNGLE DU VIETNAM"),
            new SceneLabel("JungleMap", "JUNGLE", "SECTEUR 01 · JUNGLE DU VIETNAM"),
            new SceneLabel("JungleMap_Demo", "JUNGLE", "SECTEUR 01 · JUNGLE DU VIETNAM"),
            new SceneLabel("Demo_JungleMapDemo", "JUNGLE", "SECTEUR 01 · JUNGLE DU VIETNAM"),
            new SceneLabel("Demo_WaterMap", "FLEUVE", "SECTEUR 02 · EAUX TROUBLES"),
            new SceneLabel("WaterMap", "FLEUVE", "SECTEUR 02 · EAUX TROUBLES"),
            new SceneLabel("Demo_UndergroundMap", "TUNNELS", "SECTEUR 03 · GALERIES SOUTERRAINES"),
            new SceneLabel("UndergroundMap", "TUNNELS", "SECTEUR 03 · GALERIES SOUTERRAINES"),
            new SceneLabel("Credits", "CREDITS", "ÉQUIPE & REMERCIEMENTS"),
        };

        [Header("Conseils de terrain")]
        [SerializeField] private string[] _tips =
        {
            "Tu peux courir, sauter et esquiver tout en manipulant ton arme à droite.",
            "Rien n'est automatique sur l'arme : éjecte, recharge et réarme toi-même.",
            "Ferme le cache-poussière du M16 pour limiter les risques d'enrayement.",
            "En cas d'incident, vérifie la chambre et agis directement sur les pièces.",
            "Les ennemis réagissent quand tu recharges : garde toujours une issue.",
            "Le M590 se recharge cartouche par cartouche par la fenêtre inférieure.",
            "Utilise les checkpoints pour sécuriser ta progression dans le secteur.",
        };

        public float FadeInDuration => _fadeInDuration;
        public float FadeOutDuration => _fadeOutDuration;
        public float MinLoadDisplayDuration => _minLoadDisplayDuration;
        public float MinReloadDisplayDuration => _minReloadDisplayDuration;
        public float ProgressSmoothSpeed => _progressSmoothSpeed;
        public float RunnerFps => _runnerFps;

        public void ResolveLabel(string sceneName, bool isReload, out string pixelTitle, out string subtitle)
        {
            if (isReload)
            {
                pixelTitle = "REPRISE";
                subtitle = "RETOUR AU DERNIER POINT DE REPRISE";
                return;
            }

            if (!string.IsNullOrEmpty(sceneName) && _sceneLabels != null)
            {
                for (int i = 0; i < _sceneLabels.Length; i++)
                {
                    if (string.Equals(_sceneLabels[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                    {
                        pixelTitle = _sceneLabels[i].PixelTitle;
                        subtitle = _sceneLabels[i].Subtitle;
                        return;
                    }
                }
            }

            pixelTitle = "DEPLOIEMENT";
            subtitle = string.IsNullOrWhiteSpace(sceneName) ? "TRANSITION EN COURS" : sceneName.Replace('_', ' ').ToUpperInvariant();
        }

        public string PickTip(ref int lastIndex)
        {
            if (_tips == null || _tips.Length == 0)
            {
                return string.Empty;
            }

            if (_tips.Length == 1)
            {
                lastIndex = 0;
                return _tips[0];
            }

            int idx = UnityEngine.Random.Range(0, _tips.Length);
            if (idx == lastIndex)
            {
                idx = (idx + 1) % _tips.Length;
            }

            lastIndex = idx;
            return _tips[idx];
        }
    }
}

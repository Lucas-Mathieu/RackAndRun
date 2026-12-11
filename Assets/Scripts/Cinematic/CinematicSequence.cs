using System.Collections;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Une séquence de la cinématique (calme dans l'avion, impact, saut…). Le CinematicController les joue l'une après
    /// l'autre, dans l'ordre de sa liste. Chaque séquence garde ses réglages dans l'Inspector : durées, sons, acteurs.
    /// Pour en ajouter une : hériter de cette classe, écrire Play(), poser le composant dans la scène et l'ajouter à
    /// la liste du contrôleur à l'endroit voulu.
    /// </summary>
    public abstract class CinematicSequence : MonoBehaviour
    {
        [Tooltip("Nom affiché dans les messages de débogage et les prévisualisations.")]
        [SerializeField] private string _label = "";

        public string Label => string.IsNullOrEmpty(_label) ? GetType().Name : _label;

        /// <summary>Joue la séquence jusqu'au bout. Le temps de jeu reste normal (Time.timeScale = 1).</summary>
        public abstract IEnumerator Play(CinematicController controller);

        /// <summary>Attend une durée en temps de jeu.</summary>
        protected static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }
    }
}

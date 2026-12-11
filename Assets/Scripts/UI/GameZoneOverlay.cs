using System;
using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>
    /// Boutons dessinés par-dessus la zone de jeu (IMGUI, hors EventSystem) : un clic dessus ne doit pas tirer.
    /// Chaque bouton s'inscrit avec un test de position (coordonnées écran, origine en bas à gauche) et se retire
    /// en se désactivant ; le tir demande <see cref="Blocks"/> avant de partir.
    /// </summary>
    public static class GameZoneOverlay
    {
        private static readonly List<Func<Vector2, bool>> Blockers = new List<Func<Vector2, bool>>();

        // Rechargement de domaine désactivé : la liste survivrait d'une partie à l'autre dans l'éditeur.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Blockers.Clear();
        }

        public static void Add(Func<Vector2, bool> blocker)
        {
            if (blocker != null && !Blockers.Contains(blocker))
            {
                Blockers.Add(blocker);
            }
        }

        public static void Remove(Func<Vector2, bool> blocker)
        {
            Blockers.Remove(blocker);
        }

        /// <summary>Vrai si un bouton de la zone de jeu se trouve sous cette position.</summary>
        public static bool Blocks(Vector2 screenPos)
        {
            foreach (Func<Vector2, bool> blocker in Blockers)
            {
                if (blocker(screenPos))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

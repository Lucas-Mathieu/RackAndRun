using System.Collections.Generic;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Navigation clavier / manette explicite entre les éléments d'un menu (boutons, curseurs, cases). La navigation automatique de Unity se base sur
    /// la position à l'écran et peut sauter d'un panneau à l'autre ; ici l'ordre est celui de la liste.
    /// </summary>
    public static class MenuNavigation
    {
        /// <summary>
        /// Relie les éléments de haut en bas, en bouclant, en ignorant ceux qui sont masqués ou non cliquables
        /// (bouton grisé). Gauche / droite restent libres : un curseur s'en sert pour changer sa valeur.
        /// Renvoie le premier élément atteignable, ou null.
        /// </summary>
        public static Selectable LinkVertical(IReadOnlyList<Selectable> items)
        {
            var usable = new List<Selectable>();
            foreach (Selectable item in items)
            {
                if (item != null && item.gameObject.activeInHierarchy && item.interactable)
                {
                    usable.Add(item);
                }
            }

            for (int i = 0; i < usable.Count; i++)
            {
                usable[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = usable[(i - 1 + usable.Count) % usable.Count],
                    selectOnDown = usable[(i + 1) % usable.Count],
                };
            }

            return usable.Count > 0 ? usable[0] : null;
        }

        /// <summary>Relie deux boutons côte à côte (gauche / droite, en bouclant).</summary>
        public static void LinkHorizontal(Button left, Button right)
        {
            left.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = right, selectOnLeft = right };
            right.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = left };
        }
    }
}

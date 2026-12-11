using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RackAndRun.UI
{
    /// <summary>
    /// Navigation clavier / manette explicite entre les éléments d'un menu. La navigation automatique de Unity se base
    /// sur la position à l'écran et peut sauter d'un panneau à l'autre ; ici l'ordre est celui de la liste.
    /// </summary>
    public static class MenuNavigation
    {
        /// <summary>
        /// Relie les éléments de haut en bas, en bouclant, sans ceux qui sont masqués ou grisés. Gauche / droite
        /// restent libres pour les curseurs. Renvoie le premier élément atteignable, ou null.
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

        /// <summary>
        /// Comme <see cref="LinkVertical"/>, puis relie gauche / droite entre colonnes côte à côte : chaque élément
        /// mène à l'élément le plus proche en hauteur dans la colonne voisine. Les curseurs (Slider) et sélecteurs
        /// (OptionCycler) gardent gauche / droite pour leur valeur ; on peut quand même les atteindre de côté.
        /// Le panneau doit être actif et mis en page (positions à l'écran). Renvoie le premier élément atteignable.
        /// </summary>
        public static Selectable LinkColumns(IReadOnlyList<Selectable> items)
        {
            Selectable first = LinkVertical(items);
            foreach (Selectable item in items)
            {
                if (!IsUsable(item) || item is Slider || item is OptionCycler)
                {
                    continue;
                }

                Navigation navigation = item.navigation;
                navigation.selectOnLeft = FindBeside(item, items, -1);
                navigation.selectOnRight = FindBeside(item, items, 1);
                item.navigation = navigation;
            }

            return first;
        }

        /// <summary>
        /// Élément de la colonne voisine (direction -1 : à gauche, 1 : à droite) le plus proche en hauteur, ou null.
        /// Est « dans la colonne voisine » tout élément entièrement de ce côté de l'élément de départ.
        /// </summary>
        public static Selectable FindBeside(Selectable from, IReadOnlyList<Selectable> items, int direction)
        {
            if (from == null || !(from.transform is RectTransform fromRect))
            {
                return null;
            }

            Rect origin = WorldRect(fromRect);
            Selectable best = null;
            float bestDy = float.MaxValue;
            float bestDx = float.MaxValue;
            foreach (Selectable item in items)
            {
                if (item == from || !IsUsable(item) || !(item.transform is RectTransform rect))
                {
                    continue;
                }

                Rect r = WorldRect(rect);
                bool beside = direction > 0 ? r.xMin >= origin.xMax - 1f : r.xMax <= origin.xMin + 1f;
                if (!beside)
                {
                    continue;
                }

                float dy = Mathf.Abs(r.center.y - origin.center.y);
                float dx = Mathf.Abs(r.center.x - origin.center.x);
                if (dy < bestDy - 0.5f || (Mathf.Abs(dy - bestDy) <= 0.5f && dx < bestDx))
                {
                    best = item;
                    bestDy = dy;
                    bestDx = dx;
                }
            }

            return best;
        }

        private static bool IsUsable(Selectable item)
        {
            return item != null && item.gameObject.activeInHierarchy && item.interactable;
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        private static Rect WorldRect(RectTransform rect)
        {
            rect.GetWorldCorners(Corners);
            return Rect.MinMaxRect(Corners[0].x, Corners[0].y, Corners[2].x, Corners[2].y);
        }

        /// <summary>Relie deux boutons côte à côte (gauche / droite, en bouclant).</summary>
        public static void LinkHorizontal(Button left, Button right)
        {
            left.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = right, selectOnLeft = right };
            right.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = left };
        }
    }
}

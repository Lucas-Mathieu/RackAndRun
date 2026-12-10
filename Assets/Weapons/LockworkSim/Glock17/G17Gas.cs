using System;

namespace Lockwork.Glock17
{
    /// <summary>
    /// Position des gaz de poudre du G17 à chaque instant d'un tir, pour la vue des gaz (G17GasView).
    /// Un pistolet à court recul n'a pas d'emprunt de gaz : on montre le canon derrière la balle, le souffle à la bouche,
    /// puis le reste du gaz qui s'échappe par la fenêtre d'éjection quand la glissière a sorti la douille de la chambre.
    /// Cotes en m le long de l'âme, dans le repère de l'arme (tête de culasse à -4,20 mm, bouche à 110,0 mm).
    /// </summary>
    public static class G17Gas
    {
        // Collet de la douille en batterie et bouche du canon, en m le long de l'âme.
        public const double BoreFrom = (G17Geometry.BreechX + 19.15) * 0.001, BoreTo = 0.1100;
        // La fuite s'ouvre sur les 2 premiers mm de sortie de la douille (estimé : une douille de 9 mm étanche par la dilatation
        // de son collet, perdue en sortant de la chambre).
        public const double LeakOpens = 0.0020;

        public struct State
        {
            /// <summary>Canon : du collet de la douille au culot de la balle (1 : la bouche), et sa part de pression.</summary>
            public double Bore, BorePress;
            /// <summary>Fuite à la culasse : ouverture (0 à 1), part de pression, et recul de la tête de douille en m (course de la glissière).</summary>
            public double Leak, LeakPress, LeakAt;
            /// <summary>Secondes depuis la sortie de la balle (négatif : encore dans le canon, ou pas de tir).</summary>
            public double SinceExit;
        }

        public static State Of(G17Action a)
        {
            var st = new State(); var b = a.Bore; double t = b.SinceShot;
            st.SinceExit = b.BulletX < 0 && t < 0.05 ? t - b.TimeInBore : -1;
            if (t > 0.05) return st;
            st.BorePress = b.PressureShare * b.ShotGas;
            st.Bore = b.BulletX >= 0 ? Math.Min(1, b.BulletX / b.BoreLength) : 1;
            // Sortie de la douille : course de la glissière au-delà de celle du canon (ils reculent verrouillés sur 4,2 mm).
            double outOf = a.Slide.X - a.Barrel.X;
            st.Leak = Math.Max(0, Math.Min(1, outOf / LeakOpens)); st.LeakAt = a.Slide.X;
            st.LeakPress = st.BorePress * st.Leak;
            return st;
        }
    }
}

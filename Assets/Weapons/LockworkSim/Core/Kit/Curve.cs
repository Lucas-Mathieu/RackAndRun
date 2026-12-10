using System;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// Fonction affine par morceaux y(x) avec sa pente : profil de came, rapport d'un levier, angle d'un canon basculant selon la course
    /// de la glissière, hauteur du bec d'une gâchette. Constante au-delà des deux bouts. Les points sont copiés.
    /// </summary>
    public sealed class Curve
    {
        readonly double[] _x, _y;
        public Curve(double[] x, double[] y)
        {
            if (x == null || y == null || x.Length != y.Length || x.Length == 0) throw new ArgumentException("a curve needs as many y as x, and at least one");
            for (int i = 1; i < x.Length; i++) if (!(x[i] > x[i - 1])) throw new ArgumentException("a curve's x must rise: " + x[i - 1] + " then " + x[i]);
            _x = (double[])x.Clone(); _y = (double[])y.Clone();
        }
        /// <summary>y = k x + c partout (rapport fixe : engrenage, bras de levier).</summary>
        public static Curve Line(double k, double c = 0) => new Curve(new[] { -1e6, 1e6 }, new[] { c - k * 1e6, c + k * 1e6 });
        /// <summary>Égale à x entre a et b, constante ailleurs : suit son entraîneur sur [a, b] puis reste en place.</summary>
        public static Curve Follow(double a, double b) => new Curve(new[] { a, b }, new[] { a, b });
        /// <summary>De (x0, y0) à (x1, y1), constante au-delà.</summary>
        public static Curve Ramp(double x0, double y0, double x1, double y1) => new Curve(new[] { x0, x1 }, new[] { y0, y1 });

        public double MinX => _x[0];
        public double MaxX => _x[_x.Length - 1];

        int Seg(double x)
        {
            int n = _x.Length; if (n == 1 || x <= _x[0]) return -1; if (x >= _x[n - 1]) return n - 1;
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int m = (lo + hi) >> 1; if (_x[m] <= x) lo = m; else hi = m; }
            return lo;
        }
        public double this[double x] => At(x);
        public double At(double x)
        {
            int i = Seg(x); if (i < 0) return _y[0]; if (i >= _x.Length - 1) return _y[_y.Length - 1];
            return _y[i] + (_y[i + 1] - _y[i]) * (x - _x[i]) / (_x[i + 1] - _x[i]);
        }
        /// <summary>dy/dx en x (0 au-delà des bouts ; sur un point, la pente du segment suivant).</summary>
        public double Slope(double x)
        {
            // Un entraîneur posé sur le premier point, un poil en dessous par arrondi, est sur le premier segment
            // (canon verrouillé à sa glissière au repos).
            int n = _x.Length; if (n == 1 || x < _x[0] - 1e-9 || x >= _x[n - 1]) return 0;
            int i = x <= _x[0] ? 0 : Seg(x);
            return (_y[i + 1] - _y[i]) / (_x[i + 1] - _x[i]);
        }
    }

    /// <summary>Unités des cotes des armes, converties dans celles de la simulation (m, kg, rad, s, N).</summary>
    public static class U
    {
        public const double Mm = 0.001, In = 0.0254, G = 0.001, Gr = 6.479891e-5, Lbf = 4.4482216, Deg = Math.PI / 180.0;
        public static double mm(double v) => v * Mm;
        public static double deg(double v) => v * Deg;
        public static double ToDeg(double rad) => rad / Deg;
    }
}

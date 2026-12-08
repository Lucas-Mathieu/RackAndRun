using System;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// A piecewise-linear map y(x) with its slope: a cam's profile, a link's ratio, a tilting barrel's angle against slide travel, a sear's nose height.
    /// Flat past both ends. The breakpoints are copied, so a weapon can build them from its drawing's figures and keep its own arrays.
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
        /// <summary>y = k x + c everywhere (a fixed ratio: a gear, a lever's arms).</summary>
        public static Curve Line(double k, double c = 0) => new Curve(new[] { -1e6, 1e6 }, new[] { c - k * 1e6, c + k * 1e6 });
        /// <summary>Equal to x from a to b, flat outside (moves with its driver over [a, b] and stays put beyond).</summary>
        public static Curve Follow(double a, double b) => new Curve(new[] { a, b }, new[] { a, b });
        /// <summary>From (x0, y0) to (x1, y1) and flat beyond.</summary>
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
        /// <summary>dy/dx at x (0 past the ends; at a breakpoint, the segment ahead of it).</summary>
        public double Slope(double x)
        {
            // (a driver resting on the curve's first point, a hair below it by round-off, is on its first segment: a barrel locked to its slide at rest)
            int n = _x.Length; if (n == 1 || x < _x[0] - 1e-9 || x >= _x[n - 1]) return 0;
            int i = x <= _x[0] ? 0 : Seg(x);
            return (_y[i + 1] - _y[i]) / (_x[i + 1] - _x[i]);
        }
    }

    /// <summary>Units the weapons write their figures in, turned into the kit's own (m, kg, rad, s, N).</summary>
    public static class U
    {
        public const double Mm = 0.001, In = 0.0254, G = 0.001, Gr = 6.479891e-5, Lbf = 4.4482216, Deg = Math.PI / 180.0;
        /// <summary>Millimetres to metres.</summary>
        public static double mm(double v) => v * Mm;
        /// <summary>Degrees to radians.</summary>
        public static double deg(double v) => v * Deg;
        public static double ToDeg(double rad) => rad / Deg;
    }
}

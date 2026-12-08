using System;

namespace Lockwork.Glock17
{
    /// <summary>
    /// (2026-12-04: "expanding gasses don't show") Where the G17's powder gas is at each instant of a shot, from its action's own clocks, for the gas view (G17GasView).
    /// A short-recoil pistol has no gas system: what shows is the bore behind the bullet, the blast out of the muzzle, and what's left in the barrel blowing out at the
    /// breech once the slide has drawn the case out of the chamber (the barrel unlocked at 4.2 mm of the slide's travel, the case starting out of the chamber then),
    /// out of the ejection port.
    /// <para>
    /// Figures in the pistol's frame, m along the bore (the model's X: the breech face at -4.20 mm, the chamber's mouth at the case's 19.15 mm, the muzzle at 110.0,
    /// work/p13/lock/DIMENSIONS_lock.md); the timing is the kit's barrel (Barrel.SinceShot, BulletX, PressureShare) and the slide's travel.
    /// </para>
    /// </summary>
    public static class G17Gas
    {
        /// <summary>The case's mouth in battery and the muzzle (barrel X -4.00 to 110.00, its muzzle 110.05 on the 8K plate), m along the bore.</summary>
        public const double BoreFrom = (G17Geometry.BreechX + 19.15) * 0.001, BoreTo = 0.1100;
        /// <summary>The leak opens over the case's first 2 mm out of the chamber (estimated: a 9 mm case seals by its mouth's expansion, lost as it comes out).</summary>
        public const double LeakOpens = 0.0020;

        public struct State
        {
            /// <summary>The bore: from the case's mouth to the bullet's base (1: the muzzle), and its pressure share.</summary>
            public double Bore, BorePress;
            /// <summary>The breech's leak: how open (0 to 1), its pressure share, and where the case's head is (m back from battery: the slide's travel).</summary>
            public double Leak, LeakPress, LeakAt;
            /// <summary>Seconds since the bullet left the muzzle (negative: still in the bore, or no shot).</summary>
            public double SinceExit;
        }

        public static State Of(G17Action a)
        {
            var st = new State(); var b = a.Bore; double t = b.SinceShot;
            st.SinceExit = b.BulletX < 0 && t < 0.05 ? t - b.TimeInBore : -1;
            if (t > 0.05) return st;
            st.BorePress = b.PressureShare * b.ShotGas;
            st.Bore = b.BulletX >= 0 ? Math.Min(1, b.BulletX / b.BoreLength) : 1;
            // the case out of the chamber: the slide's travel past the barrel's (they go back locked together for 4.2 mm)
            double outOf = a.Slide.X - a.Barrel.X;
            st.Leak = Math.Max(0, Math.Min(1, outOf / LeakOpens)); st.LeakAt = a.Slide.X;
            st.LeakPress = st.BorePress * st.Leak;
            return st;
        }
    }
}

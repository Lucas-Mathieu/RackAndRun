using System;

namespace Lockwork.M16A3
{
    /// <summary>
    /// (2026-12-04: "expanding gasses don't show") Where the M16's powder gas is at each instant of a shot, from its action's own clocks, for the gas view (M16GasView)
    /// and the port's jets (M16Instruments.GasVents). Direct impingement: the bullet passes the barrel's port under the front sight base; the gas goes up the base's
    /// channel into the gas tube, back down the tube into the carrier's key, down the key's slanted channel into the carrier, and fills the chamber between the bolt's
    /// rings and the carrier's bore, which grows as the carrier is driven back off the bolt. Once the carrier has gone about 6 mm, its two vents pass behind the rings
    /// and the chamber blows out of them, out of the ejection port; at 18.4 mm the key comes off the tube's end and what's left in the tube goes into the receiver.
    /// <para>
    /// Every figure is the export's (M16A3/quest/export/M16A3_Quest.blend, measured 2026-12-04 by read-only scripts, rifle frame, metres: x right, y up, z to the
    /// muzzle; the carrier's at the carrier home). The timing is the action's: the bullet's run (Barrel.BulletX), its passing the port (Barrel.PortTime), the push's
    /// delay, rise and fall (M16Action.GasDelay, GasRise, GasFall) and the carrier's travel.
    /// </para>
    /// </summary>
    public static class M16Gas
    {
        // ---- the bore
        /// <summary>The case's mouth (the chambered round's head at z 0.09 mm, the M855 case 44.7 mm long) and the barrel's muzzle (Barrel z 508.41; the compensator
        /// runs on to 538.67).</summary>
        public const double BoreFrom = 0.0448, BoreTo = 0.50841, CompensatorFront = 0.53867;
        // ---- the port and the front sight base's channel
        /// <summary>The barrel's port: open straight up from the bore between z 333.5 and 335.5 mm (O2); the base's channel above it, from the barrel's top (y 12.44)
        /// to y 18.18, through the tube's floor.</summary>
        public const double PortZ = 0.3345, PortWidth = 0.002, PortFromY = 0.0028, PortToY = 0.01818;
        // ---- the gas tube (GasTube: O4.6 outside, O3.0-3.1 bore)
        /// <summary>The tube's bore's centre line: y 15.92 from its front end (z 349.94) back to z 107.4, bent up between 107.4 and 72.4 to y 19.90, straight on at
        /// 19.90 back to its end in the key (z -35.13).</summary>
        public const double TubeFrontZ = 0.34994, TubeLowY = 0.01592, TubeBendFront = 0.1074, TubeBendRear = 0.0724, TubeHighY = 0.0199, TubeRearZ = -0.03513, TubeBore = 0.0031;
        // ---- the carrier's key and the carrier (carried back by the carrier's travel S)
        /// <summary>The key's bore: from its front (z -16.74) back to its drilled end at z -47.0, on y 19.75; then its channel slants down and back to the key's foot
        /// (y 10.68) over the carrier's port (z -51.0 to -55.5, its centre -53.25), which goes on down through the carrier's wall into its bore (r 6.3).</summary>
        public const double KeyFrontZ = -0.01674, KeyBoreEndZ = -0.0470, KeyBoreY = 0.01975, KeyFootY = 0.01068, KeyPortZ = -0.05325, KeyPortWidth = 0.0045;
        /// <summary>The chamber: between the bolt's tail (r 3.3) and the carrier's bore (r 6.3), from the last ring's back face (BoltRing_2, z -49.52) to the end of
        /// the carrier's bore (z -56.0).</summary>
        public const double ChamberInR = 0.0033, ChamberOutR = 0.0063, RingFace = -0.04952, CarrierStep = -0.0560;
        /// <summary>The carrier's two vents, on its right side at 0 and 45 degrees up, O1.5, centred at z -43.25 (open from -42.5 to -44.0), through the wall from
        /// r 6.3 to the carrier's side (about r 10).</summary>
        public const double VentZ = -0.04325, VentHalf = 0.00075, VentOutR = 0.0100;
        public static readonly double[] VentDeg = { 0, 45 };
        /// <summary>Carrier travel at which the vents' back edges reach the rings' back face (5.5 mm) and their front edges (7.0): the chamber opens through them.</summary>
        public const double VentOpens = VentZ - VentHalf - RingFace, VentOpen = VentZ + VentHalf - RingFace;
        /// <summary>Carrier travel at which the key comes off the tube's end (18.4 mm).</summary>
        public const double KeyOff = KeyFrontZ - TubeRearZ;

        /// <summary>The gas at one instant. Shares run 0 to 1 along each passage; pressures are shares of their peak.</summary>
        public struct State
        {
            /// <summary>The bore: from the case's mouth to the bullet's base (1: the muzzle), and its pressure (Barrel.PressureShare).</summary>
            public double Bore, BorePress;
            /// <summary>The port and channel up to the tube (0 or 1), the tube from the port back to the key, and their pressure.</summary>
            public double Port, Tube, TubePress;
            /// <summary>The key and the chamber: filled (0 or 1), the chamber's length (m) and its front and back (z, rifle frame), and their pressure: the push's share.</summary>
            public double Chamber, ChamberLength, ChamberFront, ChamberBack, ChamberPress;
            /// <summary>The vents: how open (0 to 1) and the jet's pressure; the key off the tube's end.</summary>
            public double Vent, VentPress; public bool KeyOff;
            /// <summary>Seconds since the bullet left the muzzle (negative: still in the bore, or no shot).</summary>
            public double SinceExit;
        }

        /// <summary>The vents' open share at carrier travel s, against the rings (the bolt moves with the carrier once it's picked up, so they stay open).</summary>
        public static double VentShare(double s, double boltBack)
        {
            double rel = s - boltBack;      // the carrier's travel on the bolt
            return Math.Max(0, Math.Min(1, (rel - VentOpens) / (VentOpen - VentOpens)));
        }

        public static State Of(M16Action a)
        {
            var st = new State(); var b = a.Bore; double t = b.SinceShot;
            double s = a.Carrier.X, back = a.BoltBack;
            st.ChamberFront = RingFace - back; st.ChamberBack = CarrierStep - s; st.ChamberLength = st.ChamberFront - st.ChamberBack;
            st.Vent = VentShare(s, back); st.KeyOff = s > KeyOff;
            st.SinceExit = b.BulletX < 0 && t < 0.05 ? t - b.TimeInBore : -1;
            if (t > 0.05) return st;
            bool inBore = b.BulletX >= 0;
            st.BorePress = b.PressureShare;
            st.Bore = inBore ? Math.Min(1, b.BulletX / b.BoreLength) : 1;
            // the port: once the bullet has passed it, for as long as the bore has pressure
            double sincePort = t - b.PortTime;
            if (sincePort < 0 || !a.PartPresent("gas tube")) return st;
            st.Port = 1;
            // the tube fills from the port back to the key over the push's delay (the action's: the push starts when the gas reaches the key)
            st.Tube = Math.Min(1, sincePort / GasDelayOrMin);
            // in the tube: the bore's pressure behind the bullet until the push starts, then the push's own
            double push = Math.Max(0, Math.Min(1.2, a.GasShare));
            st.TubePress = sincePort < M16Action.GasDelay ? 0.6 * st.BorePress : Math.Max(push, 0.3 * st.BorePress);
            if (st.Tube >= 1)
            {
                st.Chamber = 1; st.ChamberPress = push;
                st.VentPress = push * st.Vent;
            }
            return st;
        }
        const double GasDelayOrMin = M16Action.GasDelay > 1e-5 ? M16Action.GasDelay : 1e-5;
    }
}

using System;

namespace Lockwork.Glock17
{
    /// <summary>
    /// (2026-12-04: "now work on implementing the G17 in game, same level of polish as the AKM") The G17's figures and the kinematics its action and its rig share, in the model's
    /// own frame and units (Glock17.blend, TRUE coordinates: mm, +X to the muzzle, +Y the shooter's left, +Z up, Z 0 the bore's axis in battery, the breech face at X -4.20).
    /// Every figure keeps its source: Glock17/references/DIMENSIONS.md (section), the thirteenth pass's group tables (work/p13/lock, fcg, slide, mag: DIMENSIONS_*.md),
    /// its traces (lock/out/unlock_trace.txt) and its mechanism check (work/check_all_mech.py), or "estimated" with why.
    /// <para>
    /// The game's frame is the export's (the kit's RIG_FRAMES): x = -Y, y = Z, z = X, in metres. That axis map is a reflection, so a turn of t about a model axis w is a
    /// turn of t about -M(w) in the game (model R_y(t) is Unity's AngleAxis(t, right)): UnityAxis.
    /// </para>
    /// </summary>
    public static class G17Geometry
    {
        /// <summary>The breech face in battery (BREECH_X, the lead's ruling of the thirteenth pass), mm.</summary>
        public const double BreechX = -4.20;

        // ======================================================================== the barrel (lock DIMENSIONS, unlock_trace.txt, check_all_mech.py section D)
        /// <summary>The barrel goes back with the slide until its lug's slot end meets the locking block's bridge and the cam has it down: left at 4.2 mm back (unlock_trace:
        /// "barrel left at d 4.2"; its rear stop at 4.6).</summary>
        public const double BarrelBack = 4.2;
        /// <summary>The slide's muzzle bore, the point the barrel's front turns in: X 105.2 less the slide's travel (check_all_mech: "pivoted at muzzle bore nx = 105.2 - s").</summary>
        public const double PivotX = 105.2;
        /// <summary>
        /// The barrel's turn (breech down, deg) by the slide's travel (mm). Up to 4.2 mm, the trace's upper figures (the barrel held up on its cam: "can start to drop at s
        /// 1.7, the cam forces it from 1.9"); from 4.4 the poses check_all_mech swept clear of the block, frame, slide lock and slide (1.60 at 4.4 to 2.55 at 46.7, the angle
        /// growing as the slide's bore slides back along the barrel); 46.82 carried on from 46.7 (the stroke is 46.0 since 2026-12-05: the table reaches past it).
        /// </summary>
        public static readonly double[] TiltS = { 0, 1.6, 2.0, 2.4, 2.8, 3.2, 3.6, 4.0, 4.2, 4.4, 6.0, 10.0, 25.0, 40.65, 46.7, 46.82 },
            TiltDeg = { 0, 0.07, 0.29, 0.51, 0.73, 0.96, 1.19, 1.42, 1.53, 1.60, 1.65, 1.72, 2.00, 2.45, 2.55, 2.55 };
        /// <summary>The barrel's pose at a slide travel s (mm): back (mm), turned breech down (deg) about the slide's muzzle bore at pivotX.</summary>
        public static void BarrelPose(double sMm, out double backMm, out double tiltDeg, out double pivotX)
        {
            backMm = Math.Max(0, Math.Min(BarrelBack, sMm)); tiltDeg = Interp(TiltS, TiltDeg, sMm); pivotX = PivotX - Math.Max(0, sMm);
        }
        /// <summary>A point of the barrel (x, z: mm, in battery) where the barrel has it at a slide travel s.</summary>
        public static void BarrelPoint(double sMm, double x, double z, out double xo, out double zo)
        {
            BarrelPose(sMm, out double back, out double tilt, out double px);
            double a = -tilt * Math.PI / 180, dx = x - back - px;
            xo = px + dx * Math.Cos(a) + z * Math.Sin(a); zo = -dx * Math.Sin(a) + z * Math.Cos(a);
        }

        // ======================================================================== the trigger, its bar, the striker (fcg DIMENSIONS, DIMENSIONS.md 6 and "Trigger with trigger bar")
        /// <summary>The trigger pin's axis (X, Z), about which the trigger turns (pass 13: TriggerPin (6.962, -22.499); (2026-12-05, the export agent: "every frame-side mesh is 0.30 higher")
        /// E1 final: -22.199).</summary>
        public const double PinX = 6.962, PinZ = -22.199;
        /// <summary>Where the finger's pad meets the shoe's face (its middle: X 12.32 at Z -43.5, DIMENSIONS.md "Trigger"; the frame side 0.30 higher at E1: -43.20), mm.</summary>
        public const double PadX = 12.32, PadZ = -43.20;
        /// <summary>From the pin to the pad, mm.</summary>
        public static readonly double PadArm = Math.Sqrt((PadX - PinX) * (PadX - PinX) + (PadZ - PinZ) * (PadZ - PinZ));
        // (2026-12-05 18:55, the export agent: "Rigid rivet-arc law, flex 0") The trigger, its bar and the firing pin safety are the export's tables from here, traced on the
        // re-registered meshes (RigData.Fcg*: 53 rows, the shoe 0 to 13.0 mm by 0.25; Glock17/quest/fcg_tables.json). A new export regenerates them: nothing to re-read here.
        /// <summary>The arm the shoe's travel is taken at, mm (RigData.ShoeArmMm: 27.6, low on the shoe, where the manual's 12.5 to the break turns the trigger the meshes'
        /// 25.9 degrees; at the pad's 21.7 the break would be 33 degrees, the shoe 5 degrees into the frame).</summary>
        public const double ShoeArm = RigData.ShoeArmMm;
        /// <summary>The shoe meets the frame's slot wall at this turn about the pin, degrees (RigData.TriggerStopDeg, 27.37).</summary>
        public const double TriggerStopDeg = RigData.TriggerStopDeg;
        /// <summary>The shoe's travel to the frame, m (13.18 mm).</summary>
        public const double StopTravel = TriggerStopDeg * Math.PI / 180 * ShoeArm * 0.001;
        /// <summary>
        /// The trigger bar's rivet in the trigger (the export agent: "the bar's rivet (3.828, -33.148) rides the trigger's arc", the frame side at E1), and its sear face on the
        /// striker's lug (X -62.13, Z -7.10 before E1; at E1 the bar's rest tilt eased by 0.30 over its 67 mm, BAR_TILT_DEG 2.2435, its sear face 0.12 further back: X -62.25).
        /// </summary>
        public const double RivetX = 3.828, RivetZ = -33.148, SearX = -62.25, SearZ = -7.10;
        /// <summary>The trigger's turn (rad, + takes the shoe back: model R_y) for the shoe's travel (m): the tables' FcgTriggerDeg, linear at ShoeArm.</summary>
        public static double TriggerTurn(double shoeM) => shoeM * 1000 / ShoeArm;
        /// <summary>A column of the export's trigger tables at the shoe's travel (mm), between its rows; past the last row (13.0, to the frame's 13.18) its last step goes on.</summary>
        static double Fcg(float[] col, double shoeMm)
        {
            var x = RigData.FcgShoeMm; int n = x.Length, i = 1; double s = Math.Max(0, shoeMm);
            while (i < n - 1 && s > x[i]) i++;
            return col[i - 1] + (col[i] - col[i - 1]) * (s - x[i - 1]) / (x[i] - x[i - 1]);
        }
        /// <summary>How the bar's front (its rivet) moves for the shoe's travel: back (+, mm) and up (+, mm) (FcgRivetBackMm, FcgRivetUpMm).</summary>
        public static void BarFront(double shoeM, out double backMm, out double upMm)
        {
            backMm = Fcg(RigData.FcgRivetBackMm, shoeM * 1000); upMm = Fcg(RigData.FcgRivetUpMm, shoeM * 1000);
        }
        /// <summary>Where the sear face is with the rivet moved (back, up) and the bar turned (rad): how far it has gone back (mm) and its height (model Z).</summary>
        static void SearAt(double rb, double ru, double tilt, out double backMm, out double z)
        {
            double nrx = RivetX - rb, nrz = RivetZ + ru, dx = SearX - RivetX, dz = SearZ - RivetZ, c = Math.Cos(tilt), s = Math.Sin(tilt);
            backMm = SearX - (nrx + dx * c + dz * s); z = nrz - dx * s + dz * c;
        }
        /// <summary>The bar's turn about the moved rivet that puts its sear face at the height z.</summary>
        static double TiltForSearAt(double ru, double z)
        {
            double nrz = RivetZ + ru, A = SearZ - RivetZ, B = -(SearX - RivetX), d = Math.Atan2(B, A);
            return d - Math.Acos(Math.Max(-1, Math.Min(1, (z - nrz) / Math.Sqrt(A * A + B * B))));
        }
        /// <summary>
        /// (2026-12-05, the export agent: dead-trigger rest "21.00 deg / 10.12 mm, rivet (0.112, -31.298), bar tilt -2.19 deg ... The bar's arm is held under the housing's
        /// shelf") Off the lug the bar's rear can't rise above where the shelf holds it: the sear face's height at that rest, model Z.
        /// </summary>
        public static readonly double ShelfZ = ShelfHeight();
        static double ShelfHeight()
        {
            BarFront(RigData.DeadRestShoeMm * 0.001, out double rb, out double ru);
            SearAt(rb, ru, RigData.DeadRestTiltDeg * Math.PI / 180, out _, out double z); return z;
        }
        /// <summary>
        /// The bar is one stiff piece hung on the trigger's rivet: the rivet goes round on the trigger's arc and the bar turns about it (FcgBarTiltDeg: its cruciform's arm
        /// kept at its rest height on the lug, then lowered about the rivet where its tail meets the connector's lip). Off the lug (the shot gone) it is held lower, under the
        /// housing's shelf (ShelfZ), wherever the table would have it higher. Out: its turn about the rivet (rad, model R_y: negative, its rear down against its front), and
        /// how far its sear face has gone back, mm.
        /// </summary>
        public static void BarPose(double shoeM, bool onLug, out double tilt, out double searBackMm)
        {
            BarFront(shoeM, out double rb, out double ru);
            tilt = Fcg(RigData.FcgBarTiltDeg, shoeM * 1000) * Math.PI / 180;
            if (!onLug) tilt = Math.Min(tilt, TiltForSearAt(ru, ShelfZ));
            SearAt(rb, ru, tilt, out searBackMm, out _);
        }
        /// <summary>
        /// (2026-12-05, the export agent: "it rides rigidly with the bar at the hook point H = (-46.45, 0, -12.30) ... Only the X of the result moves the bearing; it slides
        /// along the rod") Where the trigger spring's bearing is hooked on the bar, model mm (0.55 lower since the fit pass of 2026-12-05: -12.85, was -12.30).
        /// </summary>
        public const double HookX = -46.45, HookZ = -12.85;
        /// <summary>
        /// How far the trigger spring's bearing has gone back along its rod for the shoe's travel, mm: the hook carried with the bar, on the lug or held under the shelf off it
        /// (the rivet's 3.716 at the dead rest and about 0.76 by the bar's turn). The export's FcgBearingMm column agreed to 0.001 with the hook at -12.30; it isn't regenerated
        /// for the fit pass's hook 0.55 lower (0.034 off at most), so the hook itself is used until it is.
        /// </summary>
        public static double BearingBackMm(double shoeM, bool onLug) => HookBack(shoeM, onLug);
        static double HookBack(double shoeM, bool onLug)
        {
            BarFront(shoeM, out double rb, out _); BarPose(shoeM, onLug, out double t, out _);
            double dx = HookX - RivetX, dz = HookZ - RivetZ;
            return rb - (dx * Math.Cos(t) + dz * Math.Sin(t) - dx);
        }
        /// <summary>How far the bar's rear (its sear face, the cruciform) has gone back for the shoe's travel on the lug, mm: what draws the striker.</summary>
        public static double BarBack(double shoeM) { BarPose(shoeM, true, out _, out double b); return b; }

        /// <summary>
        /// The slack, to the wall: where the bar's tail meets the connector's lip (RigData.TriggerWallDeg 21.95: 10.58 mm at ShoeArm), and the break: where the sear leaves the
        /// lug (RigData.BarReleaseShoeMm, 12.44), m. The meshes' figures, so the wall the finger feels and the shot are where the bar meets the lip and lets go; the manual
        /// (ARM1992 p010: "slack 10.0, total 12.5 to discharge") has the wall 0.58 sooner and the break 0.06 later.
        /// </summary>
        public const double Slack = RigData.TriggerWallDeg * Math.PI / 180 * ShoeArm * 0.001, Break = RigData.BarReleaseShoeMm * 0.001;
        /// <summary>The striker's lug held by the bar's sear, back from where it strikes (the model's pre-set pose, RigData.StrikerFiredMm: 6.80 at E1, was 6.66).</summary>
        public const double PreCockedMm = RigData.StrikerFiredMm;
        /// <summary>Drawn fully back at the break: the pre-set and the bar's rear's travel then, mm.</summary>
        public static readonly double FullMm = PreCockedMm + BarBack(Break);

        /// <summary>
        /// (2026-12-06, the user's open issues: "The firing pin safety should drop on its spring as the slide's foot leaves the fin while the slide comes off"; the export
        /// agent's Glock17/quest/fin_lift_grid.json, work/rereg/fin_grid.py: rigid meshes, no shrink) The bar's fin under the firing pin safety's foot, mm, for the shoe's travel
        /// (m) and the slide's (mm, + back, - forward of home off its rails on the takedown): RigData.FinLiftMm, the bar in each traced row's pose (the trigger tables' rivet
        /// arc and tilt; the last row its stop at 13.18), the slide every 0.25 mm from -10 to +12; none outside. At home it is FcgFpsLiftMm (0.131 at 3.0, 2.246 at 12.0,
        /// 1.773 at 13.0); with the trigger at its stop, 1.689 at home, 2.451 from 1 to 3 back (the foot over the fin's crest), 1.639 at 5, off it from 8; with the trigger
        /// forward the fin is only under the foot with the slide 2 to 6 mm forward of home (0.47 at most). Off the lug (the shot gone, the striker forward) the export's
        /// own rows for the trigger let go from its stop to its dead rest (2026-12-06, the 01:32 export: RigData.FinAfterLiftMm, sweep_dead's poses, the bar held down by
        /// the connector's lip to 11.55 and by the striker's lug under that; shoe 10.10 to 12.99: 1.914 at 10.10, 2.163 at 11.31, 2.245 at 12.03, 1.779 at 12.99 at home);
        /// at the dead rest and short of it, its row RigData.FinDeadLiftMm (1.915 from 0.5 forward to 0.5 back, 0.722 at 2.0 forward, off it from 2.75 forward); past 12.99
        /// to the stop, the grid's rows (the bar's pose the same on the lug or off it there).
        /// </summary>
        public static double FinLift(double shoeM, bool onLug, double sMm)
        {
            double sh = Math.Max(0, shoeM * 1000); var a = RigData.FinAfterShoeMm;
            if (onLug || sh > a[a.Length - 1]) return FinRow(RigData.FinShoeMm, RigData.FinLiftMm, sh, sMm);
            if (sh <= Math.Max(a[0], RigData.DeadRestShoeMm)) return FinCol(RigData.FinDeadLiftMm, 0, sMm);
            return FinRow(a, RigData.FinAfterLiftMm, sh, sMm);
        }
        /// <summary>The fin's lift for the shoe's travel (mm) from a table of rows by shoe travel (x, ascending) on the grid's slide columns: the rows either side blended.</summary>
        static double FinRow(float[] x, float[] lift, double shMm, double sMm)
        {
            int n = x.Length, w = RigData.FinSlideMm.Length, i = 1;
            double sh = Math.Min(Math.Max(x[0], shMm), x[n - 1]);
            while (i < n - 1 && sh > x[i]) i++;
            double lo = FinCol(lift, (i - 1) * w, sMm), hi = FinCol(lift, i * w, sMm);
            return lo + (hi - lo) * (sh - x[i - 1]) / (x[i] - x[i - 1]);
        }
        /// <summary>One row of the grid (starting at off) at the slide's travel (mm), between its columns; none off the grid's ends.</summary>
        static double FinCol(float[] t, int off, double sMm)
        {
            var x = RigData.FinSlideMm; int n = x.Length;
            if (!(sMm >= x[0] && sMm <= x[n - 1])) return 0;
            double step = (x[n - 1] - x[0]) / (n - 1), f = (sMm - x[0]) / step; int i = Math.Min(n - 2, (int)f);
            return t[off + i] + (t[off + i + 1] - t[off + i]) * (f - i);
        }
        /// <summary>
        /// The firing pin safety lifted by the magazine's right lip as the slide goes back over a magazine, mm, for the slide's travel (mm): none. (2026-12-05, the 23:29
        /// export, DIMENSIONS 15: "0 lift at every slide travel (was 1.52 from 15 to 31): the foot (bottom -7.05) passes over the lowered right lip (-7.45)", the tube 117.0
        /// long, not 119.0.) Kept as the place the action asks, so MEASURE and the action read the meshes' answer.
        /// </summary>
        public static double FpsLipLift(double sMm) => 0;
        /// <summary>The firing pin safety's most lift on the fin, mm: the grid's highest (2.451, the fin's crest under the foot). The strip's check lets it settle this far (and 0.2).</summary>
        public static readonly double FpsMostLiftMm = MostLift();
        static double MostLift() { double m = 0; foreach (var v in RigData.FinLiftMm) m = Math.Max(m, v); foreach (var v in RigData.FinDeadLiftMm) m = Math.Max(m, v); return m; }
        /// <summary>The lift the striker's block needs to pass under the plunger's head (slide DIMENSIONS 4: "head's lower edge +0.60 over the block's top +2.20 needs 1.6").</summary>
        public const double FpsNeeded = 1.6;

        // ======================================================================== the recoil spring assembly (lock DIMENSIONS "Recoil spring assembly", REPORT 4)
        /// <summary>
        /// (2026-12-05, the export agent on the rebuilt RSA) The outer spring's length in battery and its solid length (20.0 solid; 51.02 long before E1, the slide lock's corner
        /// moving the assembly 0.085 forward: 30.93 of travel, RigData.SlideFullMm - RsaSleeveStackedMm); the inner's, from the rod's flange to the sleeve's rear lip (29.25,
        /// solid 14.18: the sleeve goes RigData.RsaSleeveStackedMm, 15.07, before it stacks), mm. Together RigData.SlideFullMm, 46.0: the slide stops on the stacked assembly
        /// (Fikus et al. 2016, Problemy Mechatroniki 7(4) 23-32, Fig. 2b: a Phantom v12 film of a G17 firing, 7 shots peaking at 45.3 to 47.0 mm, then a hard stop).
        /// </summary>
        public const double OuterSolid = 20.0, OuterLong = OuterSolid + RigData.SlideFullMm - RigData.RsaSleeveStackedMm, InnerSolid = 14.18, InnerLong = InnerSolid + RigData.RsaSleeveStackedMm;
        /// <summary>
        /// The two springs are in series through the floating tube, so the outer takes k_inner / (k_inner + k_outer) of the slide's travel: k by d^4 / (D^3 n), the inner 1.05 wire
        /// on 7.65 x 13 turns (the rebuilt RSA: OD 8.70), the outer 1.25 on 11.9 x 16 (lock DIMENSIONS): 0.70. The outer goes solid first (at 44.5 mm), the inner takes the last
        /// 1.6 and stacks at 46.0, the slide's full stroke.
        /// </summary>
        public static readonly double OuterShare = InnerK / (InnerK + OuterK);
        static double InnerK => Math.Pow(1.05, 4) / (Math.Pow(8.70 - 1.05, 3) * 13);
        static double OuterK => Math.Pow(1.25, 4) / (Math.Pow(13.15 - 1.25, 3) * 16);
        /// <summary>How far each spring is pressed at a slide travel s (mm): the outer to its solid, then the inner takes the rest.</summary>
        public static void RecoilSprings(double sMm, out double outerMm, out double innerMm)
        {
            double s = Math.Max(0, sMm), o = Math.Min(OuterLong - OuterSolid, s * OuterShare);
            outerMm = o; innerMm = Math.Min(InnerLong - InnerSolid, s - o);
        }

        // ======================================================================== the magazine's top round and the feed (mag DIMENSIONS, magazine_load_table.json)
        /// <summary>The top round's head and axis with the slide back (the table's "free"), mm. (2026-12-05, the 23:29 export's magazine_load_table.json, DIMENSIONS 15: head
        /// X -40.66, axis -11.557, 3.61 under the lips' underside, the tube 117.0 long and its lips 1.90 lower; was -40.06, -8.875 on the 119.0 tube.)</summary>
        public const double TopHeadX = -40.66, TopAxisZ = -11.557;
        /// <summary>Where the lips let the head go (mag DIMENSIONS: lips from the rear to u 14.5 along the tube, its rear face at the top X -42.74 + 1.3 of wall), mm (estimated
        /// along the bore's line).</summary>
        public const double LipsEndX = -27.5;
        /// <summary>The feed ramp and the chamber's floor in battery (lock DIMENSIONS: "r 4.90 trough, foot (-2.90,-10.30) to chamber floor (1.60,-4.95)", the chamber P1 r
        /// 5.00), then the bore's floor: X, Z mm.</summary>
        static readonly double[] RampX = { -2.90, 1.60, 14.95, 40.0 }, RampZ = { -10.30, -4.95, -4.95, -4.43 };
        /// <summary>The round's underside, where it meets the ramp: along its axis from the head (mm) and its radius there (C.I.P. 9x19: the case's mouth 9.65 at 19.02, the bullet
        /// 9.03; its round nose to the tip at 29.56, estimated by its profile).</summary>
        static readonly double[] ProbeAlong = { 19.0, 22.0, 25.0, 27.0, 28.5, 29.4 }, ProbeR = { 4.83, 4.515, 4.0, 3.2, 2.2, 1.0 };
        /// <summary>
        /// The round on its way from the lips to the chamber, its head on the breech face at a slide travel s (mm): its head's height (mm, model Z) and its nose's rise (deg). The
        /// head stays down in the lips, then rises to the chamber's axis as it leaves them; the nose rides up the ramp: the least rise that keeps the round's underside on or
        /// over the ramp, the chamber's floor and the bore, all where the barrel is at that travel. It ends in the chamber along the bore.
        /// </summary>
        public static void FeedPose(double sMm, out double headX, out double headZ, out double riseDeg)
        {
            headX = BreechX - sMm;
            // the chamber's axis where the head is (the bore's line where the barrel is)
            BarrelPoint(sMm, BreechX, 0, out double ax0, out double az0); BarrelPoint(sMm, 100, 0, out double ax1, out double az1);
            double slope = (az1 - az0) / (ax1 - ax0), zc = az0 + (headX - ax0) * slope;
            double home = BreechX - BarrelBack, u = Clamp01((headX - LipsEndX) / (home - LipsEndX));
            headZ = TopAxisZ + (zc - TopAxisZ) * (u * u * (3 - 2 * u));
            // the ramp and the floor where the barrel is now
            var fx = new double[RampX.Length]; var fz = new double[RampX.Length];
            for (int i = 0; i < fx.Length; i++) BarrelPoint(sMm, RampX[i], RampZ[i], out fx[i], out fz[i]);
            double bore = Math.Atan(slope) * 180 / Math.PI;
            riseDeg = 35;
            for (double a = 0; a <= 35; a += 0.05)
            {
                double c = Math.Cos(a * Math.PI / 180), si = Math.Sin(a * Math.PI / 180); bool ok = true;
                for (int k = 0; k < ProbeAlong.Length && ok; k++)
                {
                    double px = headX + ProbeAlong[k] * c + ProbeR[k] * si, pz = headZ + ProbeAlong[k] * si - ProbeR[k] * c;
                    if (px >= fx[0] && pz < Interp(fx, fz, px) - 1e-6) ok = false;
                }
                if (ok) { riseDeg = a; break; }
            }
            // home, it lies along the bore
            if (u >= 1) riseDeg = Math.Max(riseDeg, bore);
        }
        /// <summary>The lowest point of the round's underside under the ramp, the floor and the bore at a slide travel s (mm; negative: inside them). For the tests.</summary>
        public static double FeedClearance(double sMm)
        {
            FeedPose(sMm, out double hx, out double hz, out double rise);
            var fx = new double[RampX.Length]; var fz = new double[RampX.Length];
            for (int i = 0; i < fx.Length; i++) BarrelPoint(sMm, RampX[i], RampZ[i], out fx[i], out fz[i]);
            double c = Math.Cos(rise * Math.PI / 180), si = Math.Sin(rise * Math.PI / 180), least = double.MaxValue;
            for (int k = 0; k < ProbeAlong.Length; k++)
            {
                double px = hx + ProbeAlong[k] * c + ProbeR[k] * si, pz = hz + ProbeAlong[k] * si - ProbeR[k] * c;
                if (px >= fx[0]) least = Math.Min(least, pz - Interp(fx, fz, px));
            }
            return least;
        }

        // ======================================================================== the fired case, the extractor's claw and the fixed ejector (slide DIMENSIONS 5, fcg DIMENSIONS)
        /// <summary>The extractor's claw on the rim (Y, Z mm): its hook at r 4.5 in the groove, toward its pocket's middle (claw Y -3.70..-4.55, Z 1.10..5.60): Y -3.58, Z 2.73.</summary>
        public const double ClawY = -3.58, ClawZ = 2.73;
        /// <summary>
        /// Where the ejector takes the rim, mm: its top's inner edge. (2026-12-05, the 23:29 export, DIMENSIONS 15: the ejector back at its photo height, top Z -5.10, Y
        /// 3.05..4.15, "The ejector takes the rim on its top's inner edge at Y 3.05..3.42, Z -5.10": its middle there, Y 3.23. The fit pass had raised it to -4.30 at Y
        /// 1.80..2.90 to meet a case on the bore's axis, but the case's head drops with the barrel's breech: CaseDropMm.)
        /// </summary>
        public const double EjectorY = 3.23, EjectorZ = -5.10;
        /// <summary>
        /// The extracted case's head below the bore's axis, mm, and its nose down, deg. (2026-12-05, the 23:29 export, DIMENSIONS 15 and work/fit/ejmag/ejchk.py: "The real
        /// case head drops with the barrel's breech, sliding down the tall claw, about 1.5 under the bore"; "the case (head dropped 1.5, nose down 4.8 deg) meets the ejector
        /// at 32.1 mm of slide travel; level 32.4 ... on the bore's axis it never meets". The claw, inner Y -4.20, Z 1.6..5.4, holds the rim down to an axis about -1.6.)
        /// </summary>
        public const double CaseDropMm = 1.5, CaseNoseDownDeg = 4.8;
        /// <summary>From the claw to the ejector's contact, mm.</summary>
        public static readonly double EjectorArm = Math.Sqrt((EjectorY - ClawY) * (EjectorY - ClawY) + (EjectorZ - ClawZ) * (EjectorZ - ClawZ));
        /// <summary>The slide's travel at which the rim reaches the ejector, mm (2026-12-05, the 23:29 export's sweep on the meshes, ejchk.py: the case dropped 1.5 and nose
        /// down 4.8 meets it at 32.1; was 32.5 against the raised tip).</summary>
        public const double EjectorAtMm = 32.1;
        /// <summary>
        /// The axis the case turns about as the ejector holds its left edge and the claw draws its right one back (model frame, unit): square to the bore and to the arm, so
        /// the case's mouth swings out to the right and up through the port.
        /// </summary>
        public static readonly double[] CaseAxis = { 0, (EjectorZ - ClawZ) / EjectorArm, -(EjectorY - ClawY) / EjectorArm };
        /// <summary>The rim slips out of the claw's hook with the case turned this far, deg (estimated: the hook's face is 0.9 deep in a 1.27 rim; the M16's leaves at 18.7).</summary>
        public const double CaseLeavesDeg = 20.0;
        /// <summary>The case's centre of mass from its head, mm (estimated: a thick head and a thin wall over 19.02), and its mass, kg (C.I.P. case: about 4.0 g).</summary>
        public const double CaseCentreMm = 7.5, CaseMass = 0.0040;
        /// <summary>The slide's travel at which the rim leaves the claw: the ejector's contact held while the claw goes on back by the arm's turn, mm.</summary>
        public static readonly double CaseLeavesAtMm = EjectorAtMm + EjectorArm * Math.Sin(CaseLeavesDeg * Math.PI / 180);
        /// <summary>The case's turn about the claw at a slide travel s (rad): nothing before the ejector, then as the claw draws back past it.</summary>
        public static double CaseTurn(double sMm) => sMm <= EjectorAtMm ? 0 : Math.Asin(Math.Min(1, (sMm - EjectorAtMm) / EjectorArm));
        /// <summary>
        /// The thrown case's centre's speed as the rim leaves the claw (model frame, m/s), for the slide going back at v (m/s): the slide's own speed, and its turn about
        /// the claw (rad/s: v over the arm's lever then).
        /// </summary>
        public static void CaseThrow(double v, out double spin, out double vx, out double vy, out double vz)
        {
            double th = CaseLeavesDeg * Math.PI / 180; spin = Math.Max(0, v) / (EjectorArm * 0.001 * Math.Cos(th));
            // its centre from the claw before the turn: the head CaseDropMm under the bore, its axis nose down CaseNoseDownDeg
            double tilt = CaseNoseDownDeg * Math.PI / 180;
            var r = Rot(CaseAxis, th, new[] { CaseCentreMm * Math.Cos(tilt) * 0.001, -ClawY * 0.001, (-CaseDropMm - CaseCentreMm * Math.Sin(tilt) - ClawZ) * 0.001 });
            double[] w = CaseAxis;
            vx = spin * (w[1] * r[2] - w[2] * r[1]) - Math.Max(0, v); vy = spin * (w[2] * r[0] - w[0] * r[2]); vz = spin * (w[0] * r[1] - w[1] * r[0]);
        }

        // ======================================================================== the controls (lock DIMENSIONS)
        /// <summary>The slide stop lever: lifted 2.77 deg about the trigger pin into the slide's notch (lock DIMENSIONS: "lifted 1.30 (2.77 deg)"; RigData.StopUpDeg).</summary>
        public const double StopUpDeg = RigData.StopUpDeg;
        /// <summary>The slide lock: 2.85 mm down along its slot's plane, which leans 15.85 deg (its bottom to the rear): the way down in the model's X, Z (lock DIMENSIONS;
        /// RigData.LockDownMm).</summary>
        public const double LockDownMm = RigData.LockDownMm;
        public static readonly double[] LockDown = { -Math.Sin(15.85 * Math.PI / 180), -Math.Cos(15.85 * Math.PI / 180) };
        /// <summary>The slide lock frees the barrel once 2.0 mm down (lock REPORT 5: "down 1.0 it still blocks; down 2.0 and 2.85 it is free").</summary>
        public const double LockFreesMm = 2.0;
        /// <summary>The magazine catch: pressed from the left it goes 2.2 mm to the right (mag DIMENSIONS: "travel 2.2"), its tooth out of the band from 0.83 ("engagement 0.83").</summary>
        public const double CatchTravelMm = RigData.CatchPressedMm, CatchClearsMm = 0.83;

        // ======================================================================== frames and small maths
        /// <summary>A model point or way (mm) in the game's frame (m).</summary>
        public static void ToUnity(double x, double y, double z, out double ux, out double uy, out double uz) { ux = -y * 0.001; uy = z * 0.001; uz = x * 0.001; }
        /// <summary>A model axis as the game's AngleAxis wants it for the same turn (the axis map is a reflection).</summary>
        public static void UnityAxis(double[] w, out double ux, out double uy, out double uz) { ux = w[1]; uy = -w[2]; uz = -w[0]; }
        /// <summary>v turned by ang (rad) about the unit axis a (right-handed).</summary>
        public static double[] Rot(double[] a, double ang, double[] v)
        {
            double co = Math.Cos(ang), si = Math.Sin(ang), d = a[0] * v[0] + a[1] * v[1] + a[2] * v[2];
            double cx = a[1] * v[2] - a[2] * v[1], cy = a[2] * v[0] - a[0] * v[2], cz = a[0] * v[1] - a[1] * v[0];
            return new[] { v[0] * co + cx * si + a[0] * d * (1 - co), v[1] * co + cy * si + a[1] * d * (1 - co), v[2] * co + cz * si + a[2] * d * (1 - co) };
        }
        public static double Interp(double[] xs, double[] ys, double x)
        {
            int n = xs.Length; if (x <= xs[0]) return ys[0]; if (x >= xs[n - 1]) return ys[n - 1];
            int i = 1; while (xs[i] < x) i++;
            double t = (x - xs[i - 1]) / (xs[i] - xs[i - 1]); return ys[i - 1] + (ys[i] - ys[i - 1]) * t;
        }
        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}

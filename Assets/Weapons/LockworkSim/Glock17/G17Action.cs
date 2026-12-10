using System;
using Lockwork.Sim;
using Lockwork.Sim.Kit;
using static Lockwork.Sim.Kit.U;
using G = Lockwork.Glock17.G17Geometry;

namespace Lockwork.Glock17
{
    /// <summary>
    /// The G17's action (2026-12-04: "now work on implementing the G17 in game, same level of polish as the AKM"), built from the kit on its StrikerPistol archetype with the
    /// model's traced figures (G17Geometry has them and their sources). Safe Action: the trigger's blade (its safety) has to be pressed in before the trigger moves; the
    /// trigger bar's cruciform holds the striker's lug part cocked (6.80 mm back, left so by the slide closing on it) and draws it the rest of the way (to about 12.2 mm, G17Geometry.FullMm) as the
    /// trigger is pulled, lifting the firing pin safety with its fin on the way; at the wall the bar rides the connector, which presses it down off the lug at the break,
    /// and the striker flies. The drop safety's shelf holds the bar on the lug: a jolt can't take it off. Short recoil: the slide and barrel go back locked, the barrel's lug
    /// cams down on the locking block's bridge and stops 4.2 mm back while the slide runs on, draws the case on the extractor's claw, turns it about the claw on the fixed
    /// ejector and throws it out of the port, rides the connector's tab on its cam (the bar's reset), strips the next round and closes. The empty magazine's follower lifts
    /// the slide stop: the slide is held open until a thumb presses the lever down or the slide is drawn back off it (the slingshot).
    /// </summary>
    public sealed class G17Action : ActionSim
    {
        public readonly Body Slide, Barrel, Tilt, Striker, TriggerShoe;
        public readonly Barrel Bore;
        public readonly BoxMagazine Mag = new BoxMagazine(17);
        public readonly Catch SlideStop, TriggerSafety, FiringPinSafety;
        readonly HandDrive _slideHand;

        // ---- the slide's travel, m (0 in battery, + rearward)
        /// <summary>Its full stroke: the recoil spring assembly stacked, 46.0 mm (RigData.SlideFullMm, the model's springs; Fikus et al. 2016's high-speed film of a G17
        /// firing: 45.3 to 47.0 mm, a hard stop; G17Geometry.RecoilSprings). It was 46.82 on the old RSA (lock REPORT 4).</summary>
        public new const double Stroke = RigData.SlideFullMm * Mm;
        /// <summary>The barrel back with it, its hood clear of the port's front wall from 4.4 mm (unlock_trace: "hood 0.10 clear of the wall at s 4.4").</summary>
        public const double LockedTravel = G.BarrelBack * Mm, UnlockedAt = 0.0044;
        /// <summary>The breech face meets the top round's head as the slide comes forward: its -4.20 to the head's -40.66, 36.46 mm (the 23:29 export's magazine_load_table "free").</summary>
        public const double StripAt = (G.BreechX - G.TopHeadX) * Mm;
        /// <summary>The slide stop's catches, lifted into the slide's notches, hold the slide here: 38.6 mm, the export's hold_open state (the notch against the lever's tooth,
        /// the export agent 2026-12-05; it was lock REPORT 6's 40.3 on the model before the RSA's rebuild).</summary>
        public const double StopAt = RigData.SlideHoldOpenMm * Mm;
        /// <summary>The slide's cam ridge meets the connector's tab 12 mm back, and lets the bar up under the lug's way again (check_all_mech: "engages at -12 mm").</summary>
        public const double ConnectorCam = 0.012;
        /// <summary>The rim reaches the fixed ejector (32.1 mm, the case's head 1.5 under the bore) and leaves the claw turned 20 deg (35.65 mm): G17Geometry.</summary>
        public static readonly double EjectorAt = G.EjectorAtMm * Mm, CaseLeavesAt = G.CaseLeavesAtMm * Mm;

        // ---- the striker, m back from where it strikes
        public static readonly double PreCocked = G.PreCockedMm * Mm, Full = G.FullMm * Mm;
        /// <summary>The firing pin safety, down, stops the striker's block 1.0 mm short of the primer (check_all_mech: the pin moved forward from its pre-set meets the plunger).</summary>
        public const double BlockedAt = 0.0010;

        // ---- the trigger, m at the shoe
        /// <summary>The slack to the wall (10.58) and the break (12.44), the travel to the frame (13.18; G17Geometry, the export's tables); the reset where the bar's tail comes
        /// back off the connector's lip, the wall (2026-12-05: was 9.5, estimated); the blade's tail meets the frame's wall after its 0.35 mm at 19.3 mm from the pin (fcg:
        /// "0.35 mm ahead of frame rear wall"), that turn at the shoe's arm.</summary>
        public const double TriggerTravel = G.StopTravel, Slack = G.Slack, Break = G.Break, Reset = G.Slack;
        public static readonly double SafetyStops = 0.35 / 19.3 * G.ShoeArm * Mm;
        /// <summary>
        /// (2026-12-05) Let go after the striker has fallen, the trigger stays back ("the trigger should then be in the rearward position", ARM2018, "Slide Removal"): the bar's
        /// rear, pressed down off the lug, is held under the housing's shelf until the slide's cam lets it up, so the trigger's spring brings the shoe only this far forward
        /// (RigData.DeadRestShoeMm, the export agent on the meshes: 10.12 mm, 21.00 degrees).
        /// </summary>
        public const double DeadAt = RigData.DeadRestShoeMm * Mm;

        /// <summary>A finger on the trigger's blade (its safety pressed in).</summary>
        public bool OnBlade = true;
        /// <summary>A thumb pushes the slide stop lever up (to hold the slide open) or down (to let it go).</summary>
        public bool StopUp, StopDown;
        /// <summary>How far the slide lock is pulled down now, m (fingers on both its ends, or the strip).</summary>
        public double LockDown;
        bool _onLug, _canBreak = true;
        readonly ActionTraits _traits = new ActionTraits
        {
            Operation = Operation.ShortRecoil, Locking = Locking.TiltingBarrel, FiresFrom = FiresFrom.ClosedBolt, Ignition = Ignition.Striker, Trigger = TriggerAction.Precocked,
            Feed = FeedKind.DetachableBox, Loading = Loading.Magazine, Ejection = Ejection.Side, Manual = ManualAction.Charging, Summary = "short recoil, linkless tilting barrel, Safe Action striker",
        };
        public override ActionTraits Traits => _traits;

        public G17Action()
        {
            // 9x19 M882 Ball: 11.60 g, a 112 gr bullet, 6 gr of HPC-26, about 360 m/s, C.I.P. Pmax 2350 bar, the case 19.15 mm, groove 9.02 (DIMENSIONS.md 8)
            var round = new Cartridge { Name = "9x19 M882", BulletMass = 112 * Gr, PowderMass = 6 * Gr, MuzzleVelocity = 360, PeakPressure = 235e6, Bore = 9.02 * Mm, CaseLength = 19.15 * Mm, GasFactor = 1.5 };
            Bore = AddBarrel(new Barrel(round, 0.114));      // barrel 114 mm (DIMENSIONS.md 4)
            Feed = Mag;

            // ---- the slide: (2026-12-06, the user asked to fix the open issues: the mass) the real slide group, slide, sights and internals without barrel or recoil spring:
            // OEM slides weighed at 349 to 354 g (12.30 to 12.50 oz; DIMENSIONS.md 9 and 13: 340 to 365), 352; the model's 385.1 is 33 g heavy in its rear block (the
            // export agent's to find: work/mass/part_masses.txt, the slide's own mesh 368.3 g at steel's 7.85, its internals 16.8). With a third of the recoil spring
            // assembly's 14.3 g (the model's springs, tube and rod at their densities, part_masses) that rides with it, 4.8 (estimated): 357 g (was 359 with 7 for the
            // assembly's share; 394 from the model's). The striker rides inside it, so its own body's mass is part of this as well (its body only moves against the slide)
            Slide = Linear("slide", 0.3570, 0, Stroke); Slide.Friction = 3; Slide.BounceMax = 0.15; Main = Slide; Slide.Requires = "slide";      // friction, bounce: the archetype's
            // the dual recoil spring assembly, "17 lb equivalent" (DIMENSIONS.md 4): 40 N in battery to 76 N (17 lbf) as it goes solid (estimated: no rate is published)
            Slide.Spring(40, 76, () => Has("recoil spring"), () => WearSpring);
            Slide.Force(BreechDrive(Bore));
            _slideHand = Handle(Slide, pushMax: 40, pullMax: 250);
            // the barrel, 114 g (2026-12-06: weighed by Fikus et al. 2016, DIMENSIONS.md 13; the model's 113.2, section 9's 95 to 105): back with the slide its 4.2 mm, turned
            // down at the breech by the slide's travel (G17Geometry.TiltDeg)
            Barrel = Linear("barrel", 0.114, 0, LockedTravel).Follows(Slide, Curve.Follow(0, LockedTravel)); Barrel.Requires = "barrel";
            var kx = new double[G.TiltS.Length]; var ky = new double[kx.Length];
            for (int i = 0; i < kx.Length; i++) { kx[i] = G.TiltS[i] * Mm; ky[i] = deg(G.TiltDeg[i]); }
            Tilt = Angular("barrel tilt", 1e-6, 0, deg(G.TiltDeg[G.TiltDeg.Length - 1])).Follows(Slide, new Curve(kx, ky));

            // ---- the striker: the Gen 5 firing pin and its cups and a third of its spring, 7.0 g (2026-12-06: the model's meshes at steel's density, part_masses: the pin
            // 6.51, the cups 0.10, the spring's 1.20 a third; no weighed figure found; was 8.5 estimated); its spring 24 N drawn fully back (ARM2018 p035), 11.7 N
            // fired (33.4 mm long to 21.3 cocked, free 45 estimated)
            Striker = Linear("striker", 0.0070, 0, Full); Striker.Requires = "striker";
            Striker.Spring(11.7, 24.0, () => Has("striker spring"), () => WearHammer);

            // ---- the trigger with its bar, at the shoe: 23-33 N to the break (ARM2018 p055) comes from the striker's spring through the bar's 0.44 lever and the trigger's
            // own spring (4 to 9 N, estimated); a finger gives more than that. Its mass at the shoe 7.5 g (2026-12-06: the model's meshes, part_masses: the bar 6.15 that
            // moves with the shoe, the trigger 1.16 and its safety 0.18, a third of the trigger spring's 0.20; no weighed figure found; was 6 estimated)
            TriggerShoe = TriggerOn(Linear("trigger", 0.0075, 0, TriggerTravel), fingerForce: 60); TriggerShoe.Requires = "trigger";
            TriggerShoe.Spring(4, 9, () => Has("trigger spring"));
            TriggerSafety = Catch("trigger safety", TriggerShoe, SafetyStops, +1, () => !OnBlade && Has("trigger safety"));
            // (2026-12-05) the dead trigger stays back until the slide is racked (DeadAt)
            Catch("dead trigger", TriggerShoe, DeadAt, -1, () => !_onLug && Has("trigger") && Has("connector"));
            // the cruciform under the lug: as the slide closes its last 6.80 mm the bar's sear holds the lug and the striker's spring is pressed
            Contact("cruciform takes the lug", Slide, Striker, new Curve(new[] { 0.0, PreCocked }, new[] { PreCocked, 0.0 }), Side.Above, () => _onLug && Has("trigger"));
            // the trigger draws it back with the bar (the bar's travel for the shoe's, G17Geometry.BarBack)
            var tx = new double[28]; var sx = new double[tx.Length];
            for (int i = 0; i < tx.Length; i++) { tx[i] = TriggerTravel * i / (tx.Length - 1); sx[i] = PreCocked + G.BarBack(tx[i]) * Mm; }
            Contact("trigger draws the striker", TriggerShoe, Striker, new Curve(tx, sx), Side.Above, () => _onLug && Has("trigger") && Slide.X < 0.0005);
            // the firing pin safety: down, it stops the striker short of the primer; the bar's fin lifts it as the trigger comes back
            FiringPinSafety = Catch("firing pin safety", Striker, BlockedAt, -1, () => Has("firing pin safety") && !FpsClear);

            Strike("striker", Striker, 0, -1, minSpeed: IgniteSpeed, canFire: () => Slide.X < 0.0004 && Has("barrel") && Has("locking block"), needs: "striker");
            // (estimated, as the M1911's) a case thrown too slowly stands in the port, caught between the port's front edge and the breech face, the slide stopped 10 mm back;
            // a tired magazine spring needs 40 ms to lift the next round
            AddBreech(new BreechFeed(Slide) { StripAt = StripAt, ChamberAt = LockedTravel, ExtractAt = UnlockedAt, EjectAt = CaseLeavesAt, StovepipeAt = 0.010, WeakSpringRise = 0.04, Needs = "slide", NeedsEjector = "ejector" });
            SlideStop = Catch("slide stop", Slide, StopAt, -1, () => Has("slide stop") && !StopDown && (StopUp || Mag.FollowerUp || (SlideStop != null && SlideStop.Holding)));
            OnStrike += (id, speed) => { if (id == "striker") { LastStrikeSpeed = speed; LastStrikeEnergy = 0.5 * Striker.Mass * speed * speed; } };
            foreach (var p in new[] { "slide", "barrel", "locking block", "recoil spring", "striker", "striker spring", "firing pin safety", "extractor", "ejector",
                "trigger", "trigger safety", "trigger spring", "connector", "slide stop", "slide lock" }) Part(p);
            Build();
            _onLug = true; Striker.X = PreCocked;
        }

        /// <summary>The striker's least speed at the primer that fires it, m/s (the archetype's 3; at 24 N on 8.5 g over 12 mm it comes in near 6, estimated).</summary>
        public const double IgniteSpeed = 3;
        public double LastStrikeSpeed;

        // ---- what the rest reads
        /// <summary>The bar's cruciform is on the striker's lug (it holds it, or the trigger draws it).</summary>
        public bool OnLug => _onLug;
        /// <summary>The trigger let forward past its reset since the last break.</summary>
        public bool CanBreak => _canBreak;
        /// <summary>How far back the bar is, mm (its rivet's way back for the shoe's travel).</summary>
        public double BarBackMm => G.BarBack(TriggerShoe.X);
        /// <summary>
        /// The firing pin safety's lift, mm: by the bar's fin (G17Geometry.FinLift, the export's grid by the trigger's travel and the slide's: carried back over the fin's
        /// crest and off it by 8 mm), or by the magazine's right lip under its foot as the slide goes back over a magazine (G17Geometry.FpsLipLift: none since the 23:29
        /// export lowered the lips to -7.45 under the foot's -7.05): the higher.
        /// </summary>
        public double FpsLiftMm => FpsLiftAt(Slide.X * 1000);
        /// <summary>
        /// (2026-12-06) The same with the slide at sMm (+ back, - forward of home): the rig asks it while the slide goes forward off its rails on the takedown, where the
        /// action's slide stays home (with the dead trigger, 1.915 to 0.5 forward, 0.722 at 2.0, none from 2.75).
        /// </summary>
        public double FpsLiftAt(double sMm) => Math.Max(Has("trigger") ? G.FinLift(TriggerShoe.X, _onLug, sMm) : 0, Mag.Seated ? G.FpsLipLift(sMm) : 0);
        /// <summary>The plunger is high enough for the striker to pass.</summary>
        public bool FpsClear => FpsLiftMm >= G.FpsNeeded;
        /// <summary>The slide lock is down far enough for the barrel's lug to pass it: the slide comes forward off the frame (only with the striker off the bar, as the real one).</summary>
        public bool LockFree => LockDown >= G.LockFreesMm * Mm || !Has("slide lock");
        /// <summary>The slide can go forward off the rails: the slide lock down and the striker let go (the cruciform no longer holds the lug back against the slide).</summary>
        public bool SlideComesOff => LockFree && (!_onLug || !Has("trigger"));
        /// <summary>The slide stop's catches are up in the notches: lifted by the follower or a thumb, the slide back far enough for them.</summary>
        public bool StopShownUp => Has("slide stop") && !StopDown && (StopUp || Mag.FollowerUp || SlideStop.Holding) && Slide.X >= StopAt - 0.0005;
        public bool SlideHeld => _slideHand.Holding;
        public IHandDrive SlideHand => _slideHand;

        /// <summary>
        /// (2026-12-04: "THERE IS NO SET ORDER TO TAKE OFF THINGS, only impose it if its physically impossible IRL") The strip's "pull the trigger" done for the hand: the
        /// trigger drawn through its whole travel for the given time, a finger on its blade, then let go. Through the action itself, so with a round in the chamber it fires.
        /// </summary>
        public void PullThrough(double seconds = 0.08) { _pullUntil = Time + seconds; }
        double _pullUntil = -1;
        /// <summary>The strip's pull is drawing the trigger now.</summary>
        public bool PullingThrough => _pullUntil > 0;

        protected override void BeforeStep(double h)
        {
            if (_pullUntil > 0) { if (Time < _pullUntil) { TriggerInput = 1; OnBlade = true; } else { TriggerInput = 0; _pullUntil = -1; } }
            // at the wall the bar rides the connector, which presses it down off the lug at the break; the shelf of the drop safety lets it down only there, and only
            // with the slide home (out of battery the connector's tab is held aside by the slide's cam)
            if (_onLug && _canBreak && TriggerShoe.X >= Break && Slide.X < 0.0005 && Has("connector")) { _onLug = false; _canBreak = false; }
            // the slide's cam on the connector's tab lets the bar's spring lift it back under the lug's way
            if (Slide.X > ConnectorCam && Has("trigger")) _onLug = true;
            if (TriggerShoe.X < Reset) _canBreak = true;
        }

        /// <summary>
        /// A jolt (the pistol dropped on its muzzle or butt): the striker's inertia against what holds it. The cruciform holds the lug and the drop safety's shelf holds the bar
        /// up under it: nothing comes off. Returns whether it fired (never, with the parts in; with the trigger out the striker falls onto the firing pin safety).
        /// </summary>
        public bool Jolt(double speed)
        {
            int was = ShotsFired;
            if (!Has("trigger")) _onLug = false;
            if (!_onLug || Striker.X <= BlockedAt) Striker.V -= Math.Abs(speed);
            Advance(0.02);
            return ShotsFired > was;
        }

        // ---- the fired case on the breech face (2026-12-04, the user's M16 complaint: "ejected casings don't eject at a realistic angle or at the right moment & clip with
        // the receiver"): on the G17 the extractor's claw holds the rim's right edge on its spring-loaded bearing, the fixed ejector stops the left edge as the slide goes
        // on back, and the case turns about the claw until its rim slips out of the hook: thrown right and up through the port with the spin and speed the slide gave it
        /// <summary>The case's turn about the claw now, rad, and its spin, rad/s.</summary>
        public double CaseTurn, CaseSpin;
        void StepCase()
        {
            var br = Breech;
            if (br == null || !br.CaseOnBolt || !Has("ejector")) { CaseTurn = 0; CaseSpin = 0; return; }
            CaseTurn = G.CaseTurn(Slide.X / Mm);
            CaseSpin = CaseTurn > 0 ? Math.Max(0, Slide.V) / (G.EjectorArm * Mm * Math.Cos(CaseTurn)) : 0;
        }
        /// <summary>The thrown case's spin (rad/s) and its centre's speed (model frame, m/s) as it leaves the claw, at the slide's speed now.</summary>
        public void CaseThrow(out double spin, out double vx, out double vy, out double vz) => G.CaseThrow(Math.Max(LastEjectSpeed, Slide.V), out spin, out vx, out vy, out vz);

        // ---- what MEASURE reads, as the M1911's
        /// <summary>Every 0.25 ms of the action's own time: the replay and the stroke trace keep their beat in slow motion too.</summary>
        public event Action OnSample;
        public const double SampleEvery = 0.00025;
        /// <summary>The slide's top speed on its last stroke back, m/s; the striker's last blow, J.</summary>
        public double LastStrokeTop, LastStrikeEnergy;
        double _nextSample, _strokeTop; bool _goingBack;
        protected override void AfterStep(double h)
        {
            StepCase();
            if (Slide.V > 0.05) { _goingBack = true; if (Slide.V > _strokeTop) _strokeTop = Slide.V; }
            else if (_goingBack && Slide.V < -0.05) { _goingBack = false; LastStrokeTop = _strokeTop; _strokeTop = 0; }
            if (OnSample != null && Time >= _nextSample) { _nextSample = Time + SampleEvery; OnSample(); }
        }
        /// <summary>A replay's frame: the free parts where they were, the chamber, the round on its way and the magazine's count.</summary>
        public void ShowFrame(double slide, double slideV, double striker, double trigger, Chamber chamber, bool feeding, double feedT, bool caseOnBolt, bool caseLive, int magRounds, bool magSeated)
        {
            ShowBodies(b => b == Slide ? slide : b == Striker ? striker : b == TriggerShoe ? trigger : b.X, b => b == Slide ? slideV : 0, chamber);
            var br = Breech; br.Feeding = feeding; br.FeedT = feedT; br.CaseOnBolt = caseOnBolt; br.CaseLive = caseLive;
            if (Mag.Count != magRounds) Mag.Set(magRounds, null, Mag.Fault);
            Mag.Seated = magSeated;
            StepCase();
        }
        /// <summary>At rest: the slide home, the striker on the bar part cocked (as the model has it).</summary>
        public override void AtRest() { base.AtRest(); _onLug = true; _canBreak = true; Striker.X = PreCocked; Striker.V = 0; LockDown = 0; StopUp = StopDown = false; }
        protected override double RestAt(Body b) => b == Striker ? PreCocked : base.RestAt(b);
        protected override object SaveExtra() => new[] { _onLug, _canBreak };
        protected override void LoadExtra(object extra) { if (extra is bool[] a && a.Length >= 2) { _onLug = a[0]; _canBreak = a[1]; } }

        /// <summary>The trigger's turn about its pin, deg (+ the shoe back).</summary>
        public double TriggerDeg => ToDeg(G.TriggerTurn(TriggerShoe.X));
        /// <summary>The barrel's turn down at the breech, deg.</summary>
        public double TiltNowDeg => ToDeg(Tilt.X);
    }
}

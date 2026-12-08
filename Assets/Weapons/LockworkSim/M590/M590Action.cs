using System;
using Lockwork.Sim;
using Lockwork.Sim.Kit;
using static Lockwork.Sim.Kit.U;

namespace Lockwork.M590
{
    /// <summary>
    /// The M590A1's action (2026-12-01: "implement the mossberg 590 in the game with firing, disassembly & reassembly on a similar level of quality to the AKM"), built from
    /// the kit's PumpShotgun archetype with the gun's own figures, traced on its model after the 2026-12-01 mechanism fixes (Mossberg590/docs/LOG.md, the last entry;
    /// blender/tools/check_kinematics.py). The fore-end is the hand's: its first 12 mm move only the bolt slide, whose boss leaves the bolt lock so it tilts 8 deg down out of
    /// the barrel extension's recess; then the bolt goes back with it, 80 mm. The bolt face and then the slide press the hammer back past the sear; the extractors draw the
    /// hull onto the fixed ejector at 67 mm; the elevator swings down, the cartridge stop lets one shell back onto it, and at the end of the stroke the elevator lifts it level
    /// in front of the bolt face; forward, the bolt rams it into the chamber and the slide's boss lifts the lock into the barrel. While the hammer is cocked the action lock
    /// holds the fore-end shut; the falling hammer's strut lug turns the lever off the bar, and so does a finger on the lever behind the trigger guard. The tang safety blocks
    /// the trigger through the connector. After a shot the disconnector keeps the trigger off the sear until it's let go: pumped with the trigger held, the hammer stays cocked.
    /// <para>
    /// The hammer's angle is the model's: degrees from its built pose toward the firing pin (the export's rest is 0; the bolt slide presses it back to 23, the sear holds it at
    /// 26.25, it meets the firing pin's head at 91). Figures with no source say "estimated".
    /// </para>
    /// </summary>
    public sealed class M590Action : ActionSim
    {
        public readonly Body Forend, Bolt, BoltLock, Elevator, Hammer, TriggerShoe;
        public readonly Barrel Bore;
        /// <summary>Seven M162 shells in the tube (TM 9-1005-338 p 18 and Table 1: 7 in the magazine, 8 with one chambered; the model's tube holds seven, LOG 2026-11-25).</summary>
        public readonly TubeMagazine Tube = new TubeMagazine(7);
        public readonly Catch ActionLock, FullCock, TangSafety;

        // ---- the fore-end (the action slide and its bars), m back from shut
        /// <summary>Its stroke 92 mm, the first 12 the bolt slide's lost motion off the bolt lock (Mossberg590_lib SLIDE_STROKE, SLIDE_LOST).</summary>
        public const double Stroke = 0.092, UnlockTravel = 0.012;
        /// <summary>The bolt's stroke, 80 mm (PUMP_STROKE).</summary>
        public const double BoltStroke = Stroke - UnlockTravel;
        /// <summary>The action lock's hook meets the left bar's tip after 1.25 mm (traced, check_kinematics 3).</summary>
        public const double LockAt = 0.00125;
        /// <summary>The bolt lock tilts down from 2 mm of the fore-end's travel to its full 8 deg at 12 (the slide's boss runs off its foot; estimated start, traced end).</summary>
        public static readonly double LockTilt = deg(8);

        // ---- the bolt, m back from battery
        /// <summary>The bolt face meets the head of the shell the elevator has lifted (at x -83.4 mm, against the trigger housing's face) 67.4 mm back (traced).</summary>
        public const double StripAt = 0.0674;
        /// <summary>
        /// The fired hull, held by the extractors, meets the ejector at 67.75 mm (traced, check_kinematics 13; 2026-12-04, the user: "check & finish the m590 too":
        /// the ejector moved 1 mm back so the elevator's arm has begun to drop and lets the hull turn out about the right claw; it is forced to its 13.5 deg release by 72.75).
        /// </summary>
        public const double EjectAt = 0.06775;
        public const double ChamberAt = 0.0008, ExtractAt = 0.0005;

        // ---- the elevator: rad, 0 up (the action-shut pose, under the bolt slide), + swung down; the receiver stops it at 15.1 deg (check_kinematics 9)
        /// <summary>
        /// (2026-12-04, the user: "check & finish the m590 too") Swung down 13.6 deg at the end of the stroke: the cradle's top 0.3 mm under a shell let back from the tube
        /// (Mossberg590_lib ELEV_DOWN_DEG, on the corrected pivot at x -155.3, z -1.4; was 19 for the old arm on the old pivot).
        /// </summary>
        public static readonly double ElevatorDown = deg(13.6);
        /// <summary>
        /// (2026-12-04) Its drive, as the real gun's (US 11,598,596: no spring, the front-heavy elevator rides the bolt slide): a wide section of the slide holds the arms'
        /// front up through the first 37 mm, the slide's front cams hold the knee through the rest, and at the end of the stroke they let it down while the rear cams lift its
        /// rear corner (Mossberg590_lib elev_cam_deg, traced every 0.5 mm both ways in check_kinematics 8: held within 1.0 deg of this law at every travel). Up until 80 mm of
        /// the fore-end's travel, down at an even rate (0.5 mm blends) to 13.6 deg by 90.5, where the cartridge stop lets a shell back, and the other way coming forward, so
        /// the shell is lifted by 80, before the bolt's face reaches its head at 79.4. (Was a smoothstep 80..90 to 19 deg, for a pin-and-slot cam that the real gun hasn't.)
        /// </summary>
        public const double CamFrom = 0.080, CamTo = 0.0905, CamBlend = 0.0005, ReleaseAt = 0.0905;
        /// <summary>The elevator's angle the cam gives at a fore-end travel s, rad.</summary>
        public static double CamAngle(double s)
        {
            if (s <= CamFrom) return 0;
            if (s >= CamTo) return ElevatorDown;
            double len = CamTo - CamFrom, u = s - CamFrom, v = ElevatorDown / (len - CamBlend);
            if (u < CamBlend) return 0.5 * v / CamBlend * u * u;
            if (u > len - CamBlend) return ElevatorDown - 0.5 * v / CamBlend * (len - u) * (len - u);
            return v * (u - 0.5 * CamBlend);
        }

        // ---- the hammer: rad, the model's angle (0 built, + toward the firing pin)
        public static readonly double HammerBack = deg(20), Cocked = deg(26.25), StrikeAt = deg(90.5), HammerFwd = deg(91);
        /// <summary>
        /// How far toward the firing pin the hammer can stand, by the fore-end's travel (mm, deg): pushed by the bolt's face, then held by the bolt slide's underside, traced
        /// every 2 to 10 mm on the fixed model (trace4: free to 90 until 12, 74 at 20, 50.5 at 30, 35 at 40, 26 at 50, 23 from 60).
        /// </summary>
        static readonly double[] HamS = { 12, 14, 16, 18, 20, 24, 28, 30, 32, 36, 40, 44, 48, 50, 55, 60, 92 },
            HamDeg = { 91.5, 86.5, 82.5, 78, 74, 64, 54.5, 50.5, 46.5, 40, 35, 30.5, 27.3, 26, 24.2, 23, 23 };
        /// <summary>The falling hammer's strut lug reaches the action lock's finger at 72 deg and has turned the lever off the bar (3 deg) by 85 (traced).</summary>
        public static readonly double TripsLock = deg(83);

        // ---- the trigger: m at the finger, 25 mm under its pin (the blade's middle, measured on the model)
        /// <summary>Its 8.75 deg pull to its stop on the mainspring pin, 3.8 mm at the finger; the sear lets the hammer go at 6.25 deg, 2.7 mm (traced).</summary>
        public const double TriggerTravel = 0.0038, Break = 0.0027, Reset = 0.0015;
        /// <summary>About 8.5 lb (DIMENSIONS.md: the 590A1's factory pull, "approx."); the spring's share of it at the finger is estimated.</summary>
        public const double PullLbf = 8.5;

        /// <summary>A finger on the action lock lever behind the trigger guard: lets the fore-end go with the hammer cocked.</summary>
        public bool LeverPressed;
        bool _needReset;
        readonly HandDrive _hand;
        readonly ActionTraits _traits = new ActionTraits
        {
            Operation = Operation.Manual, Manual = ManualAction.Pump, Locking = Locking.VerticalBlock, FiresFrom = FiresFrom.ClosedBolt, Ignition = Ignition.Hammer, Trigger = TriggerAction.SingleAction,
            Feed = FeedKind.Tube, Loading = Loading.Single, Ejection = Ejection.Side, Summary = "pump action, tube magazine, tilting bolt lock",
        };
        public override ActionTraits Traits => _traits;

        public M590Action()
        {
            FireModes = new[] { new FireMode("SAFE", FireModeKind.Safe), new FireMode("FIRE", FireModeKind.Single) };
            // M162 12 gauge 00 buckshot: 1,325 ft/s and 11,000 psi (TM 43-0001-27 pp 2-7, 2-9: "No. 00 commercial shot", no count given); 9 pellets of 53.8 gr is the model's reading
            // of the sheet's 736 gr round (LOG 2026-11-25), as the part cards say;
            // the 18.52 mm bore (0.729 in), the case 64.3 mm crimped; the powder about 2 g (estimated, as the archetype's)
            var shell = new Cartridge { Name = "12 gauge 00 buckshot M162", BulletMass = 9 * 53.8 * Gr, PowderMass = 2.0 * G, MuzzleVelocity = 1325 * 0.3048, PeakPressure = 11000 * 6894.76, Bore = 18.52 * Mm, CaseLength = 64.3 * Mm, Pellets = 9, GasFactor = 1.5 };
            Bore = AddBarrel(new Barrel(shell, 0.508));          // 20 in barrel (docs/CONFIGURATION.md)
            Feed = Tube;

            // ---- the fore-end: the action slide's tube and bars (29.2 cm3 of steel, 229 g) and the polymer forend (about 120 g, estimated)
            Forend = Linear("forend", 0.35, 0, Stroke); Forend.Friction = 6; Main = Forend;      // friction: the archetype's (estimated)
            _hand = Handle(Forend, pushMax: 250, pullMax: 250);
            // ---- the bolt (27.6 cm3 of steel, 216 g, with its lock, firing pin and extractors about 0.27 kg) after the bolt slide's 12 mm
            Bolt = Linear("bolt", 0.27, 0, BoltStroke).Follows(Forend, Curve.Ramp(UnlockTravel, 0, Stroke, BoltStroke)); Bolt.Requires = "bolt";
            BoltLock = Angular("bolt lock", 1e-6, 0, LockTilt).Follows(Forend, Curve.Ramp(0.002, 0, UnlockTravel, LockTilt));
            // ---- the elevator, worked by the bars (BeforeStep)
            Elevator = Angular("elevator", 2e-6, 0, ElevatorDown); Elevator.Requires = "elevator";

            // ---- the hammer: 2.24 cm3 of steel (17.6 g) about 35 mm long with its strut and plunger: 1e-5 kg m2 (estimated); the mainspring 0.8 N m cocked, 0.45 down (estimated)
            Hammer = Angular("hammer", 1e-5, HammerBack, HammerFwd); Hammer.Requires = "hammer";
            Hammer.SpringToMax(0.8, 0.45, () => Has("mainspring"), () => WearHammer);
            var hs = new double[HamS.Length]; var hd = new double[HamS.Length];
            for (int i = 0; i < hs.Length; i++) { hs[i] = HamS[i] * Mm; hd[i] = deg(HamDeg[i]); }
            _onHammer = Contact("bolt and slide on the hammer", Forend, Hammer, new Curve(hs, hd), Side.Below);

            // ---- the trigger and the tang safety
            TriggerShoe = TriggerOn(Linear("trigger", 0.012, 0, TriggerTravel), fingerForce: 2.5 * PullLbf * Lbf);
            TriggerShoe.Spring(0.6 * PullLbf * Lbf, 0.8 * PullLbf * Lbf, () => Has("trigger spring")); TriggerShoe.Requires = "trigger";
            TangSafety = Catch("tang safety", TriggerShoe, 0.0004, +1, () => Safe);
            FullCock = Catch("sear", Hammer, Cocked, +1, SearIn);
            ActionLock = Catch("action lock", Forend, LockAt, +1, () => Has("action lock") && !LeverPressed && Hammer.X < TripsLock);

            Strike("firing pin", Hammer, StrikeAt, +1, minSpeed: IgniteSpeed, canFire: () => Forend.X < 0.0004 && Has("bolt lock") && Has("barrel"), needs: "firing pin");
            var b = AddBreech(new BreechFeed(Bolt) { StripAt = StripAt, ChamberAt = ChamberAt, ExtractAt = ExtractAt, EjectAt = EjectAt, Lifter = Elevator, LifterUp = deg(0.5), LifterUpDir = -1, NeedsExtractor = "extractors", NeedsEjector = "ejector" });
            // the cartridge stop and interrupter let the rearmost shell back onto the elevator, once it's down and the bolt's face is behind where the shell lies
            Gate("cartridge stop", Forend, ReleaseAt, +1, v => { if (!b.OnLifter && Tube.Count > 0 && Has("cartridge stop") && Has("magazine spring") && Elevator.X > ElevatorDown - deg(1)) b.LoadLifter(Tube.Release().Value); });
            OnShot += () => _needReset = true;
            OnStrike += (id, speed) => { if (id == "firing pin") { LastStrikeSpeed = speed; LastStrikeEnergy = 0.5 * Hammer.Mass * speed * speed; } };
            foreach (var p in new[] { "bolt", "bolt lock", "barrel", "firing pin", "extractors", "ejector", "hammer", "mainspring", "sear", "sear spring", "disconnector", "trigger", "trigger spring",
                                      "action lock", "elevator", "cartridge stop", "magazine spring", "tang safety" }) Part(p);
            Build();
            Hammer.X = Cocked; base.Mode = 0;
        }

        /// <summary>The hammer's least speed at the firing pin that fires a primer, rad/s: as the AKM's, about a fifth of a full blow's (estimated; the hammer comes in near 300 rad/s).</summary>
        public const double IgniteSpeed = 60;
        /// <summary>The hammer's last blow on the firing pin, rad/s and J.</summary>
        public double LastStrikeSpeed, LastStrikeEnergy;

        /// <summary>The trigger's lug draws the disconnector, whose tab pulls the sear's leg: it lets the hammer go past the break, unless SAFE, or after a shot until the trigger's
        /// been let go. Without the disconnector the trigger reaches nothing; without the sear or its spring nothing holds the hammer back.</summary>
        bool SearOut() => !Safe && TriggerShoe.X >= Break && Has("trigger") && Has("disconnector") && (WearDisconnector || !_needReset);
        bool SearIn() => Has("sear") && Has("sear spring") && !SearOut();
        /// <summary>On SAFE only with the safety's block there.</summary>
        public override bool Safe => base.Safe && Has("tang safety");

        Contact _onHammer;
        protected override void BeforeStep(double h)
        {
            // the disconnector: lifted off the sear by the action slide as soon as the fore-end leaves home, and after a shot; back on once the trigger's been let go with the
            // action shut (so pumped with the trigger held, the hammer stays cocked: no slam-fire)
            if (Forend.X > 0.002) _needReset = true; else if (TriggerShoe.X < Reset) _needReset = false;
            // ---- the elevator: where the bars' pins in its cam slot put it (without the action slide nothing drives it: it stays where it is)
            if (Has("elevator") && Has("bolt")) { Elevator.X = CamAngle(Forend.X); Elevator.V = 0; }
            // ---- (2026-12-03, found by the desktop check) a hammer forward of where the bolt and its slide hold it can only come from a jump: the strip lets the hammer down
            // with the trigger housing on the bench and sets the fore-end straight to the receiver's cuts, and the housing goes back in with the hammer down. The contact acts
            // only on bodies that meet, so it left the hammer there, and the first pump after the rebuild didn't cock it. Put where the bolt holds it, as it would be.
            if (Has("hammer") && Has("bolt") && _onHammer.Gap < -deg(2)) { Hammer.X = _onHammer.Map.At(Forend.X); Hammer.V = 0; }
        }
        protected override double RestAt(Body b) => b == Hammer ? Cocked : base.RestAt(b);
        protected override object SaveExtra() => _needReset;
        protected override void LoadExtra(object extra) { _needReset = extra is bool b && b; }

        // ---- loading by hand
        /// <summary>A shell thumbed into the tube through the loading port: the action shut or open, the elevator out of the way under the bolt (up) or not in front of the tube.</summary>
        public bool LoadTube(RoundKind k = RoundKind.Good) => Has("cartridge stop") && Tube.Load(k);
        /// <summary>The tube can take one through the port now (room in it, and the port not covered by a shell let back onto the elevator).</summary>
        public bool TubeTakes => !Tube.Full && Has("cartridge stop") && !(Breech.OnLifter && Elevator.X > deg(1));
        /// <summary>
        /// A shell put into the open action through the ejection port onto the elevator ("the shotshell can be inserted directly into the chamber or placed on top of the
        /// elevator", the 500's manual p 9): the action open past where the bolt's face clears the elevator, nothing on it, the chamber empty.
        /// </summary>
        public bool PlaceOnElevator(RoundKind k = RoundKind.Good)
        {
            return Forend.X >= StripAt + UnlockTravel + 0.002 && !Breech.OnLifter && Breech.LoadLifter(k);
        }
        public bool ElevatorTakes => Forend.X >= StripAt + UnlockTravel + 0.002 && !Breech.OnLifter && !Breech.CaseOnBolt && Has("elevator");

        // ---- what MEASURE reads (M590Instruments), as the M1911's
        public event Action OnSample;
        public const double SampleEvery = 0.00025;
        public double LastStrokeTop;
        double _nextSample, _strokeTop; bool _goingBack;
        protected override void AfterStep(double h)
        {
            if (Forend.V > 0.05) { _goingBack = true; if (Forend.V > _strokeTop) _strokeTop = Forend.V; }
            else if (_goingBack && Forend.V < -0.05) { _goingBack = false; LastStrokeTop = _strokeTop; _strokeTop = 0; }
            if (OnSample != null && Time >= _nextSample) { _nextSample = Time + SampleEvery; OnSample(); }
        }
        /// <summary>A replay's frame: the free parts where they were, the chamber and the tube's count.</summary>
        public void ShowFrame(double forend, double forendV, double hammer, double trigger, Chamber chamber, int tube)
        {
            ShowBodies(x => x == Forend ? forend : x == Hammer ? hammer : x == TriggerShoe ? trigger : x.X, x => x == Forend ? forendV : 0, chamber);
            if (Tube.Count != tube) Tube.Set(tube, null, Tube.Fault);
        }
        /// <summary>At rest: shut, the hammer cocked, on SAFE.</summary>
        public override void AtRest() { base.AtRest(); Hammer.X = Cocked; _needReset = false; base.Mode = 0; }

        // ---- what the rig and the controls read
        public double HammerDeg => ToDeg(Hammer.X);
        public double ElevatorDeg => ToDeg(Elevator.X);
        public double BoltLockDeg => ToDeg(BoltLock.X);
        /// <summary>The action lock lever's turn, deg: pressed by a finger, turned by the falling hammer's strut lug (72 to 90 deg of the hammer: 0 to 4), ridden down by the bar.</summary>
        public double LockLeverDeg
        {
            get
            {
                double h = HammerDeg, byHammer = h <= 72 ? 0 : Math.Min(4.0, (h - 72) / 18.0 * 4.0);
                double byBar = Forend.X > LockAt ? 3.5 : 0;
                return Math.Max(LeverPressed ? 4.0 : 0, Math.Max(byHammer, byBar));
            }
        }
        /// <summary>A shell on the elevator, lifted (the cam has it up).</summary>
        public bool Lifted => Breech.OnLifter && Elevator.X < deg(1);
        /// <summary>The disconnector is off the sear (the fore-end has moved, or a shot, and the trigger not yet let go with the action shut).</summary>
        public bool Disconnected => _needReset;
        public bool ForendHeld => _hand != null && _hand.Holding;
    }
}

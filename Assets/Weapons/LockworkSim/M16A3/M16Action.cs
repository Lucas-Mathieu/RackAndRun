using System;
using Lockwork.Sim;
using Lockwork.Sim.Kit;
using static Lockwork.Sim.Kit.U;

namespace Lockwork.M16A3
{
    /// <summary>
    /// The figures that differ between the two lowers on the one M16A2 upper (M16A3 docs/CONFIGURATION.md, "Decision"): the A3's auto fire control (hammer 8448612,
    /// trigger 8448592, disconnect 8448635) and the A2's burst one (hammer 9349106 with its burst cam 9349108, trigger, two disconnects). Angles in the model's own
    /// frame, degrees, as the export's rig has them: the hammer cocked at 0 and turning forward (+) onto the firing pin, the trigger at rest at 0 and its nose up (+).
    /// </summary>
    public sealed class M16Lower
    {
        public string Name;
        public bool Burst;
        /// <summary>Hammer: where it meets the firing pin with the bolt home, and its back stop on the receiver (measured on the export, 2026-11-30: the hammer turned
        /// about its pin until its mesh first meets the firing pin, then the lower receiver).</summary>
        public double HammerOnPinDeg, HammerBackDeg;
        /// <summary>The hammer's forward-most angle under the carrier at each carrier travel (mm, deg; measured the same way, the carrier drawn back along the bore).</summary>
        public double[] UnderCarrierMm, UnderCarrierDeg;
        /// <summary>Trigger: where the hammer's notch leaves its sear (measured: the least turn at which the hammer can come 2 degrees forward of cocked) and where it stops.</summary>
        public double TriggerBreakDeg, TriggerStopDeg;
        /// <summary>
        /// (2026-12-05, the audit: "disconnector vs hammer past cocked: tell real contact from a fault ... fix it to the drawing") The fire control rebuilt to its sheets
        /// (hammer 8448613 / 9349111, disconnectors 8448635 / 9349114 / 9349113, trigger 8448592, selector 9381367) and measured on the meshes (M16A3/work/sandbox/fcg4):
        /// where the trigger stops on each selector setting (the trigger's tail on the selector's flats; TriggerStopDeg is now its stop on the receiver), where the
        /// disconnector's hook takes the hammer coming forward (it rides aside on its spring as the hammer goes back past it, and snaps over), and where the hook
        /// stops the hammer going back with the trigger held (the hook in the hammer's U). Degrees, the trigger + pulled, the hammer + toward the firing pin.
        /// </summary>
        public double TriggerSafeDeg, TriggerSemiDeg, TriggerFullDeg, DisconnectorDeg, HookStopDeg;
        /// <summary>The hammer's mass (g, part_masses.json) and its spring's torque at the drawing's 170 degrees (in-lb).</summary>
        public double HammerGrams, HammerSpringInLb;
        /// <summary>
        /// (2026-12-04: "make sure no issues like the ones I noted above on ANY of the weapons") The hammer spring's rate, in-lb per degree, from its own sheet, and the
        /// hammer's moment of inertia about its pin, kg m2, measured on the export (the mesh's volume integrals at the drawn mass, part_masses.json; its origin is on the
        /// hammer pin's axis to 0.01 mm). The sheets' 170 degrees is the cocked hammer (A2: its second load, at 118, is 52 degrees on, the hammer's 51.5 swing to the pin).
        /// </summary>
        public double HammerSpringRate, HammerInertia;
        /// <summary>
        /// (2026-12-04: "m18 auto sea doesn't move fix that") Where the hammer, coming forward from under the carrier, first meets the auto sear standing set at its
        /// stop on the selector (-20.15 deg; -14.75 on the traced sear): measured on each export, the hammer turned forward in 0.05 deg steps until its mesh meets the sear's
        /// (A3 -9.30, A2 -11.90 on the rebuilt sear, 2026-12-06; were -10.05, -12.65).
        /// </summary>
        public double AutoSearHoldDeg;

        /// <summary>M16A3: SAFE / SEMI / AUTO. Measured on M16A3/quest/export/M16A3_Quest.blend (A3 lower).</summary>
        public static readonly M16Lower A3 = new M16Lower
        {
            Name = "M16A3", Burst = false, HammerOnPinDeg = 54.25, HammerBackDeg = -32.75,
            UnderCarrierMm = new double[] { 0, 2, 4, 6, 8, 10, 12, 15, 20, 25, 30, 35, 40, 50, 60, 70 },
            // (2026-12-06, the new export: "re-measure UnderCarrierDeg ... on the new export") at 0.05 deg (work/audit1204/m20_tables.py); the table was the same
            // measurement floored to 0.5 deg (52.95 -> 52.5, -10.45 -> -10.5); the rebuilt hammer rides the carrier as the old one did (within 0.05)
            UnderCarrierDeg = new double[] { 54.25, 54.25, 52.95, 48.25, 43.55, 38.90, 34.35, 27.90, 18.40, 10.60, 4.40, -0.45, -4.45, -7.80, -9.15, -10.45 },
            // (2026-12-05) on the rebuilt fire control: the hammer let go at 4.9; stops SAFE 1.4, SEMI 5.7, AUTO 5.2 (the selector's rib pushes the disconnector to its
            // 4.4 deg rock stop: 0.3 deg past the release, the drawings' nominal), the receiver 11.0. Was 4.8 and 9.4 (its own pin), on the traced parts
            TriggerBreakDeg = 4.9, TriggerStopDeg = 11.0, TriggerSafeDeg = 1.4, TriggerSemiDeg = 5.7, TriggerFullDeg = 5.2,
            DisconnectorDeg = -7.50, HookStopDeg = -11.25,
            HammerGrams = 34.08, HammerSpringInLb = 6.0,      // (2026-12-06) the rebuilt hammer (8448613), was 34.35
                 // spring 8448611: 6.0 lb-in at 170 deg (DIMENSIONS.md 6.3)
            // 8448611 rev E (TDP p048): "TORQUE AT 170 DEG = 6.0 +/-.5 LB IN OR 170 DEG +/-14 DEG AT 6.0 LB IN": its tolerances in torque and in angle are the same spring, so .5 in-lb per 14 deg
            HammerSpringRate = 0.5 / 14, HammerInertia = 2.201e-5,      // (2026-12-06) the rebuilt hammer about its pin, was 2.216e-5
            AutoSearHoldDeg = -9.30,      // (2026-12-06) on the new export's rebuilt auto sear (selector cut C-C to 9381367; -9.35 on the source meshes); was -10.05
        };
        /// <summary>M16A2: SAFE / SEMI / BURST. Measured on M16A3/quest/export_A2/M16A2_Quest.blend (A2 lower).</summary>
        public static readonly M16Lower A2 = new M16Lower
        {
            Name = "M16A2", Burst = true, HammerOnPinDeg = 51.5, HammerBackDeg = -35.25,
            UnderCarrierMm = new double[] { 0, 2, 4, 6, 8, 10, 12, 15, 20, 25, 30, 35, 40, 50, 60, 70 },
            // (2026-12-06) at 0.05 deg as the A3's, on the A2's new export (work/audit1204/m20_new_A2.txt); was floored to 0.5 deg (-13.05 -> -13.5)
            UnderCarrierDeg = new double[] { 51.5, 51.5, 50.35, 45.65, 40.95, 36.30, 31.75, 25.30, 15.80, 8.00, 1.80, -3.05, -7.05, -10.40, -11.75, -13.05 },
            // (2026-12-05) on the rebuilt fire control: let go at 5.2; stops SAFE 1.7, SEMI 6.4, BURST 6.4, the receiver 11.3. Was 5.1 and 10.8
            TriggerBreakDeg = 5.2, TriggerStopDeg = 11.3, TriggerSafeDeg = 1.7, TriggerSemiDeg = 6.4, TriggerFullDeg = 6.4,
            DisconnectorDeg = -10.30, HookStopDeg = -13.75,
            HammerGrams = 32.75, HammerSpringInLb = 6.7,      // (2026-12-06) the rebuilt hammer (9349111), was 33.01
                 // spring 9349107: 6.7 in-lb at 170 deg (DIMENSIONS.md 6.2)
            // 9349107 rev E (TDP p095): loads "170 DEG 6.7 IN LBS +/-.33" and "118 DEG 4.2 IN LBS +/-.3", so 2.5 in-lb over 52 deg
            HammerSpringRate = (6.7 - 4.2) / 52, HammerInertia = 2.184e-5,      // (2026-12-06) was 2.198e-5
            AutoSearHoldDeg = -11.90,      // (2026-12-06) on the A2's new export (-11.95 on the source meshes); was -12.65
        };
    }

    /// <summary>
    /// The M16A3's and M16A2's action (2026-11-30: "start implementing the m16a2 and a3 in the game ... start with the cycling of the weapon"), built from the kit on
    /// the GasRifle archetype with the rifle's own figures: direct gas into the carrier's key, a rotating bolt turned by the cam pin in the carrier's track, the hammer
    /// ridden down by the carrier, trigger sear, disconnector, an auto sear tripped by the carrier at battery, and a bolt catch lifted by the empty magazine's
    /// follower. The A2's burst cam is the real one: a ratchet on the hammer that turns a notch with every shot in any mode and never resets, so a burst after a
    /// short pull, or after shots on SEMI, fires only what is left of its three (ES-93-1: the cam's deep notch is met once in three pulls on SEMI as well).
    /// <para>
    /// The charging handle is its own body: it draws the carrier back by the key, the carrier drives it home when let go, and it stays where it is while the carrier
    /// recoils (it doesn't follow it under fire). Its latch holds it home unless a hand has it.
    /// </para>
    /// Every figure keeps its source beside it: the drawings and reports as read in M16A3/references/DIMENSIONS.md (section numbers given), the export's rig json,
    /// and what was measured on the export (marked so). What is estimated is marked "estimated".
    /// </summary>
    public sealed class M16Action : ActionSim
    {
        public readonly M16Lower Lower;
        public readonly Body Carrier, ChargingHandle, Bolt, Hammer, TriggerShoe, Cover, Assist;
        public readonly Barrel Bore;
        public readonly BoxMagazine Mag = new BoxMagazine(30);
        public readonly Catch Sear, Disconnector, AutoSear, BoltCatch, SafeBlock, HandleLatch, CoverLatch, SemiStop, FullStop, HookStop;
        readonly HandDrive _handleHand, _coverHand, _assistHand;

        // ---- carrier travel, m (the bolt carrier group's frame: 0 in battery, + rearward)
        /// <summary>The carrier's stroke until the buffer bottoms in the receiver extension: the rig's 96.22 mm (DPS-2754 Fig 2.16-1 reads 3.8 in = 96.5).</summary>
        public static new readonly double Stroke = RigStrokeMm * Mm;
        const double RigStrokeMm = 96.22;      // RigData.CarrierStrokeMm (the same in both variants' exports)
        /// <summary>The cam track (carrier sheet 8448507, sh 2): .042 straight, 22.5 deg of turn over .213, then .070 straight before the carrier picks the bolt up.</summary>
        public static readonly double CamDwell = 0.042 * In, CamTurned = (0.042 + 0.213) * In, BoltPickUp = 0.325 * In;
        /// <summary>The bolt's turn to unlock: 22.5 deg (rig json Bolt "unlocked").</summary>
        public static readonly double BoltTurn = deg(22.5);
        /// <summary>
        /// The bolt face meets the top round's case head going forward at 69.3 mm behind battery (the magazine table's top round, case head at Unity z -0.0693 with the
        /// magazine seated), so the carrier strips it at that plus the bolt's lag of .325 in.
        /// </summary>
        public static readonly double StripAt = 0.0693 + BoltPickUp;
        /// <summary>
        /// (2026-12-04: "ejected casings don't eject at a realistic angle or at the right moment & clip with the receiver") The case's mouth clear of the port's front
        /// edge: the bolt face 54.3 mm back. Measured on the export: the case turned about the extractor's claw (its rim at 22.5 deg, the bolt unlocked) as far as the
        /// receiver, barrel extension and carrier let it, the bolt drawn back in 0.1 mm steps: 16 deg at 54.2 mm, free at 54.3 (CaseWallMm). Was 47 mm, estimated from
        /// the case length: thrown there, it was 7 mm short of the port's front edge.
        /// </summary>
        public static readonly double EjectAt = 0.0543 + BoltPickUp;
        /// <summary>The bolt catch's face: the catch's rear at 84 mm behind the bolt face's battery place (the export's BoltCatch, 70.5 to 84.0 mm), so the bolt face
        /// stops on it with the carrier .325 in further back.</summary>
        public static readonly double CatchAt = 0.0837 + BoltPickUp;
        /// <summary>
        /// The carrier trips the auto sear in its last 1.713 mm home (2026-12-06, measured on the new export's rebuilt auto sear and selector: the hammer held on the set
        /// sear frees once the sear is turned forward to -10.25 deg, which the carrier's shoulder does at 1.713 mm; AutoSearModelDeg). Was 1.575 on the traced sear
        /// (2026-12-04), 2.5 mm before that, the archetype's estimate.
        /// </summary>
        public const double TripAt = 0.001713;
        /// <summary>The hammer's strike fires only with the bolt locked: the carrier inside the cam's straight dwell.</summary>
        public static readonly double LockedBelow = CamDwell * 0.5;

        // ---- hammer: radians in the action's frame, 0 on the firing pin, negative back (the model's cocked 0 is at -HammerOnPin)
        public readonly double OnSear, OnDisconnector, OnAutoSear, HammerMin;
        // ---- trigger: m of travel at the finger, on an arm of TriggerArm below its pin
        /// <summary>The finger's place on the blade: 22 mm below the trigger pin, the middle of the blade (the blade runs 36.7 mm below the pin on the export) (estimated).</summary>
        public const double TriggerArm = 0.022;
        /// <summary>(2026-12-04) The trigger spring's torque, in-lb, with the trigger turned deg from rest: 8448593's 1.5 in-lb at 45 deg wound, from the 41.2 deg it
        /// stands wound at rest on the export (loop and legs 3.8 deg apart against the sheet's free 45).</summary>
        public static double TriggerSpringInLb(double deg) => 1.5 / 45 * (45 - 3.8 + deg);
        public readonly double TriggerTravel, Break, Reset;

        /// <summary>The burst cam's place, 0..2 (A2): it turns with every shot; on its deep notch (0) the burst disconnector takes the hammer.</summary>
        public int Cam;
        /// <summary>The bolt catch's upper paddle pressed (it lets the carrier go), or its lower one (it holds it back).</summary>
        public bool ReleasePressed, CatchPressed;
        readonly ActionTraits _traits;
        public override ActionTraits Traits => _traits;

        public M16Action(M16Lower lower)
        {
            Lower = lower ?? M16Lower.A3;
            _traits = new ActionTraits
            {
                Operation = Operation.GasDirect, Locking = Locking.RotatingBolt, FiresFrom = FiresFrom.ClosedBolt, Ignition = Ignition.Hammer, Trigger = TriggerAction.SingleAction,
                Feed = FeedKind.DetachableBox, Loading = Loading.Magazine, Ejection = Ejection.Side, Manual = ManualAction.Charging,
                Summary = "gas, direct impingement into the carrier, rotating bolt, closed bolt",
            };
            FireModes = Lower.Burst
                ? new[] { new FireMode("SAFE", FireModeKind.Safe), new FireMode("SEMI", FireModeKind.Semi), new FireMode("BURST", FireModeKind.Burst, 3) }
                : new[] { new FireMode("SAFE", FireModeKind.Safe), new FireMode("SEMI", FireModeKind.Semi), new FireMode("AUTO", FireModeKind.Auto) };

            // M855 ball (DIMENSIONS.md 10 and 11.2): bullet 62 gr, cartridge 57.4 mm, case 44.7 mm, 3,100 fps (TM 23&P p 27), 55,000 psi (M855 data sheet).
            // (2026-12-04: "make sure no issues like the ones I noted above on ANY of the weapons") powder 26.1 gr of WC 844, the M855's data sheet (TM 43-0001-27 p 10-19,
            // references/scale/TM43-0001-27_p170_M855_ball.png); was 26 gr, estimated
            var round = new Cartridge { Name = "5.56x45 M855", BulletMass = 62 * Gr, PowderMass = 26.1 * Gr, MuzzleVelocity = 945.5, PeakPressure = 55000 * 6894.76, Bore = 5.56 * Mm, CaseLength = 44.7 * Mm };
            // 20 in barrel; the gas port 13.17 in from the bolt face (DIMENSIONS.md 2, derived from the port's .295 ahead of its shoulder); 1 in 7 twist
            Bore = AddBarrel(new Barrel(round, 20 * In) { GasPortAt = 13.17 * In, Twist = 7 * In });
            Feed = Mag;

            // ---- the cycling group: carrier assembly, buffer and a third of the action spring, 17.49 oz = 496 g (DPS-2754 p 84 note d)
            Carrier = Linear("carrier", 0.496, 0, Stroke); Main = Carrier;
            Carrier.Friction = 3;            // N, the archetype's (estimated)
            Carrier.BounceMax = 0.10;        // the buffer's sliding weights take the bounce out (DPS-2754 2.16): less than the archetype's .15 (estimated)
            // action spring 8448629: 5.6 lb closed, 11.0 lb at full recoil (DPS-2754 p 86-87)
            // (2026-11-30: "make sure both the 1911 and m16 are completely done") DIAGNOSE's worn parts scale the spring, the gas and the hammer spring (ActionSim.Wear*)
            Carrier.Spring(5.6 * Lbf, 11.0 * Lbf, () => Has("action spring"), () => WearSpring);
            // the gas in the carrier's key: tuned so the carrier leaves at about 5 m/s (BRL 1548 Fig 4: 0.2 in per ms between 1 and 3 ms) and the rifle runs
            // 700-900 rds/min on AUTO (A3 spec 1992 3.4.5); its delay, rise and fall from BRL 1548's measured pressures (GasRise)
            var gas = GasDrive(Bore, impulse: GasImpulse, rise: GasRise, fall: GasFall, delay: GasDelay, present: () => Has("gas tube"), scale: () => WearGas);
            // (2026-11-30) the push kept as it's given, for MEASURE (M16Instruments): now and its peak since the shot
            Carrier.Force(() => { double f = gas(); GasNow = f; if (f > GasPeak) GasPeak = f; return f; });

            // ---- the charging handle: draws the carrier by its key, is driven home by it, stays home under fire (rig json ChargingHandle: "does not follow it forward under recoil")
            // (2026-11-30: "the charging handle should be able to move freely with gravity when bolt lock rearward and latch not engaged") off its latch it is a free body in
            // its channel: with the carrier held back on the catch, it slides between home and the carrier's key as the rifle is tilted, and latches when it reaches home.
            // 30 g, the mil-spec handle's weight (DIMENSIONS.md 13: retailers' 30 g / 1.1 oz; the export gives no mass); a loose fit in the receiver's T-slot, so a
            // little friction (estimated: it has to slide at a few degrees of tilt, as a real one does)
            ChargingHandle = Linear("handle", 0.030, 0, 104.94 * Mm);      // its travel, rig json
            ChargingHandle.Friction = 0.05;
            // home it doesn't bounce: the latch's tooth snaps into its recess (let go with the bolt held open, it rides forward with the carrier, goes on home and latches)
            ChargingHandle.BounceMin = 0;
            ChargingHandle.Force(() => ChargingHandle.Mass * -GravZ);         // its weight along the bore, + rearward
            _handleHand = Handle(ChargingHandle, pushMax: 60, pullMax: 400);
            Contact("handle on key", ChargingHandle, Carrier, Curve.Follow(0, 1), Side.Above);       // the carrier is at least as far back as the handle
            // Le levier n'a pas d'élan propre : la clé le pousse, le frottement de son verrou sur la carcasse l'arrête. Lâché arme ouverte, il suit la
            // carcasse jusqu'à l'arrêtoir et reste là où elle s'arrête (sans ça il filait seul jusqu'au bout sur son élan). Il ne s'en sépare que si
            // l'inclinaison de l'arme vainc son frottement, ou si on le tient.
            Contact("handle rides key", ChargingHandle, Carrier, Curve.Follow(0, 1), Side.Below,
                () => !_handleHand.Holding && ChargingHandle.X > 0.001 && ChargingHandle.X >= Carrier.X - 0.0005 && Carrier.V <= 0.05
                      && ChargingHandle.Mass * Math.Abs(GravZ) <= ChargingHandle.Friction);
            // the latch's tooth drops into the receiver's recess at home and holds it there; a hand on the handle presses the latch (at the left wing) and frees it
            HandleLatch = Catch("handle latch", ChargingHandle, 0, +1, () => !_handleHand.Holding);

            // ---- the ejection port cover (2026-11-30: "the dust cover that can be put on or opened by hand and must open realistically when the bcg goes rearward"):
            // a hinged flap on its pin, sprung open by its torsion spring, held shut by its latch plunger in the receiver. The carrier going back meets the latch's housing
            // on the cover's inside at 13.6 mm of travel (measured on the export: the carrier drawn back until it first meets the cover, at z -54 to -44 mm, the latch's
            // place) and pushes it out: the latch lets go and the spring throws the cover open until it lies against the lower receiver at 185 degrees (measured: the
            // cover turned about its pin's axis until it first meets the lower receiver). A hand pulls it open or swings it shut; shut, the latch snaps in again.
            // It can't be shut on a carrier held back: the carrier holds the housing out.
            Cover = Angular("cover", CoverInertia, 0, deg(CoverOpenDeg));
            Cover.Friction = 2e-4;           // N m, its roll on the pin (estimated)
            Cover.BounceMax = 0.12;          // steel on the receiver's side: it bounces back a little and settles (estimated)
            // spring 8448532: wire .022, ID .135, 29-3/4 coils (DIMENSIONS.md 2.3): k = E d^4 / (64 D n) = 2.66e-3 N m/rad; wound 40 degrees past free at the open stop
            // (estimated: the sheet's free leg angle 65 +/- 25 degrees, not its installed wind), so 1.9e-3 N m open and 10.2e-3 shut
            Cover.SpringToMax(CoverSpringRate * deg(40 + CoverOpenDeg), CoverSpringRate * deg(40));
            Cover.Force(CoverWeight);
            _coverHand = Handle(Cover, pushMax: 0.05, pullMax: 0.05);        // a finger at 15-20 mm: about 3 N
            _coverHand.MaxSpeed = 30;                                         // rad/s: a finger swings it shut in a tenth of a second
            Contact("carrier on cover", Carrier, Cover, new Curve(new[] { CoverKickAt, CoverKickAt + 0.002 }, new[] { 0.0, deg(6) }), Side.Above);
            // the plunger's ball nose: out while the carrier holds it out, or a finger pulls the cover open against it (the hand wants it more than 3 degrees open)
            CoverLatch = Catch("cover latch", Cover, 0, +1, () => Carrier.X < CoverKickAt && !(_coverHand.Holding && _coverHand.Target > deg(3)));

            // ---- (2026-12-04: "m16 forward assist should also work and be slitly pushed realistically") the forward assist: the plunger pushed in by a thumb or a palm
            // along its bore (rig json ForwardAssistPlunger: 7.22 mm, 20 degrees in from the bore's line) against its return spring; its pawl's tooth comes down into the
            // carrier's serrations and shoves the carrier home by the rearward face it meets (AssistMeets, measured). In battery it bottoms on the carrier at 7.1 mm.
            Assist = Linear("assist", AssistMass, 0, AssistStroke);
            Assist.Friction = 1.0;      // N, its O-ring-less fit in the receiver's bore (estimated)
            Assist.BounceMin = 0;
            // the return spring: 8448540 rev G (TDP p011, on the 9349086 assembly): "LOAD AT .630 = 4.0 LB +/-.4", 1.13 REF free after setting, solid .405 MAX, so 8.0 lb/in.
            // (2026-12-04: "make sure no issues like the ones I noted above on ANY of the weapons") its installed length on the export is .691 in along the plunger's way, so
            // 3.51 lb seated, and .407 in (5.79 lb, a hair off solid) with the plunger pushed its 7.22 mm. Was 2 lb and 5.5 lb, estimated.
            Assist.Spring(AssistSpringLb(AssistSeatedIn) * Lbf, AssistSpringLb(AssistSeatedIn - AssistStroke / In) * Lbf);
            _assistHand = Handle(Assist, pushMax: 0, pullMax: 200);      // a finger can't pull it out; a palm pushes 200 N at most (estimated)
            _assistHand.MaxSpeed = 0.5;
            var pm = new double[AssistPlungerMm.Length]; var cs = new double[pm.Length];
            for (int i = 0; i < pm.Length; i++) { pm[i] = AssistPlungerMm[i] * Mm; cs[i] = AssistCarrierMm[i] * Mm; }
            Pawl = Contact("pawl on carrier", Assist, Carrier, new Curve(pm, cs), Side.Below, () => _assistTooth >= 0 && Carrier.V < 0.5);
            Pawl.Shift = () => _assistTooth * SerrationPitch;

            // ---- the bolt, turned by the cam pin: locked 0, unlocked 22.5 deg over the cam's turning part
            // (2026-12-04) inertia about its axis 9.68e-7 kg m2, measured on the export (38.2 g, its mesh's volume integrals); was 1.2e-6, estimated
            Bolt = Angular("bolt", 9.68e-7, 0, BoltTurn).Follows(Carrier, new Curve(new[] { CamDwell, CamTurned }, new[] { 0.0, BoltTurn }));
            Bolt.Requires = "bolt";

            // ---- the hammer, in the action's frame: 0 on the firing pin
            double pin = deg(Lower.HammerOnPinDeg);
            HammerMin = deg(Lower.HammerBackDeg) - pin;
            OnSear = -pin;                       // cocked on the trigger's sear: the model's 0
            OnAutoSear = deg(Lower.AutoSearHoldDeg) - pin;      // (2026-12-04) measured, was -4 (estimated): the hammer meets the set auto sear coming forward from under the carrier
            OnDisconnector = deg(Lower.DisconnectorDeg) - pin;      // (2026-12-05) measured on the rebuilt hook (M16Lower.DisconnectorDeg); was -7, estimated
            // (2026-12-04: "make sure no issues like the ones I noted above on ANY of the weapons") inertia measured on the export (M16Lower.HammerInertia: A3 2.216e-5,
            // A2 2.198e-5 kg m2, a 25.4 mm radius of gyration); was its mass at 15 mm, 7.7e-6, estimated, a third of it
            Hammer = Angular("hammer", Lower.HammerInertia, HammerMin, 0); Hammer.Requires = "hammer";
            // its spring from its sheet: the 170 deg torque on the cocked hammer, and the sheet's rate on to the back stop and down to the firing pin (A3 6.0 cocked, 4.06 on
            // the pin; A2 6.7 and 4.22, its sheet's 118 deg load 4.2). Was 1.15 and 0.66 of the 170 deg torque at the ends, estimated
            double t0 = Lower.HammerSpringInLb * Lbf * In, rate = Lower.HammerSpringRate * Lbf * In;
            Hammer.SpringToMax(t0 + rate * -Lower.HammerBackDeg, t0 - rate * Lower.HammerOnPinDeg, () => Has("hammer spring"), () => WearHammer);
            var cam = new double[Lower.UnderCarrierMm.Length]; var ham = new double[cam.Length];
            for (int i = 0; i < cam.Length; i++) { cam[i] = Lower.UnderCarrierMm[i] * Mm; ham[i] = Math.Min(0, deg(Lower.UnderCarrierDeg[i]) - pin); }
            Contact("carrier on hammer", Carrier, Hammer, new Curve(cam, ham), Side.Below);

            // ---- the trigger, as travel at the finger
            TriggerTravel = deg(Lower.TriggerStopDeg) * TriggerArm; Break = deg(Lower.TriggerBreakDeg) * TriggerArm; Reset = Break * 0.7;      // reset: the archetype's share (estimated)
            // pull 5.5-8.5 lb on the A3, 5.5-9.5 on the A2 (DIMENSIONS.md 6.4); the finger can give a little more than the most
            TriggerShoe = TriggerOn(Linear("trigger", 0.012, 0, TriggerTravel), fingerForce: 12 * Lbf);
            // (2026-12-04: "make sure no issues like the ones I noted above on ANY of the weapons") its return spring at the finger: 8448593 (TDP p044, both lowers) "1.5 +/-.27
            // LB IN TORQUE AT 45 DEG DEFLECTION" from its free 45 deg between loop and legs; installed on the export they stand 3.8 deg apart, so 41.2 deg wound at rest and
            // 1.37 in-lb (1.59 lb at the finger), 1.69 in-lb (1.95 lb) at the A3's stop. Was 1.5 and 2.5 lb, estimated
            TriggerShoe.Spring(TriggerSpringInLb(0) * Lbf * In / TriggerArm, TriggerSpringInLb(Lower.TriggerStopDeg) * Lbf * In / TriggerArm, () => Has("trigger spring")); TriggerShoe.Requires = "trigger";
            SafeBlock = Catch("safety", TriggerShoe, deg(Lower.TriggerSafeDeg) * TriggerArm, +1, () => Safe);       // on SAFE the selector's flat stands under the trigger's tail (2026-12-05: its 1.4 / 1.7 deg of play, measured; was 0.3 mm)
            // (2026-12-05) on SEMI and on AUTO / BURST the trigger's tail stops on the selector's flats (M16Lower.TriggerSemiDeg, TriggerFullDeg): without the selector it
            // goes on to the receiver
            SemiStop = Catch("selector, semi", TriggerShoe, deg(Lower.TriggerSemiDeg) * TriggerArm, +1, () => !Safe && Has("selector") && CurrentMode.Kind == FireModeKind.Semi);
            FullStop = Catch("selector, " + (Lower.Burst ? "burst" : "auto"), TriggerShoe, deg(Lower.TriggerFullDeg) * TriggerArm, +1, () => !Safe && Has("selector") && FullOn());

            Sear = Catch("trigger sear", Hammer, OnSear, +1, () => Has("trigger") && TriggerShoe.X < Break);
            // (a worn disconnector's hook doesn't hold: the hammer follows the carrier home and falls)
            Disconnector = Catch("disconnector", Hammer, OnDisconnector, +1, () => Has("disconnector") && !WearDisconnector && TriggerShoe.X >= Reset && DisconnectorOn());
            // (2026-12-05: "with the trigger held the hook stops the hammer at -11.25 / -13.75 instead of HammerBackDeg") the trigger held, the disconnector's hook stands in
            // the hammer's U: a hammer thrown back past the carrier's ride stops on it, not on the receiver
            HookStop = Catch("disconnector's hook, held", Hammer, deg(Lower.HookStopDeg) - pin, -1, () => Has("disconnector") && TriggerShoe.X >= Break && DisconnectorOn());
            AutoSear = Catch("auto sear", Hammer, OnAutoSear, +1, () => Has("auto sear") && FullOn() && Carrier.X > TripAt);
            // (2026-11-30) holding the carrier, the catch stays up under its pressure: the magazine taken out doesn't let it go; the paddle pressed or the carrier
            // drawn back off it does
            BoltCatch = Catch("bolt catch", Carrier, CatchAt, -1, () => !ReleasePressed && (CatchPressed || Mag.FollowerUp || (BoltCatch != null && BoltCatch.Holding)));

            Strike("firing pin", Hammer, 0, +1, minSpeed: IgniteSpeedOf(Lower), canFire: () => Carrier.X < LockedBelow && Has("bolt"), needs: "firing pin");
            // (2026-11-30) a case thrown too slowly stands up in the port, the carrier stopped on it 8 mm short of the ejector, as the AKM's (estimated); a hand on the
            // handle tips it out
            // a tired magazine spring needs 60 ms to lift the next round (estimated: a shot's carrier is back over it in about 15, a hand's rack takes 100 or more)
            AddBreech(new BreechFeed(Carrier) { StripAt = StripAt, ChamberAt = BoltPickUp, ExtractAt = BoltPickUp, EjectAt = EjectAt, StovepipeAt = EjectAt - 0.008, HandOn = () => _handleHand.Holding, WeakSpringRise = 0.06, NeedsEjector = "ejector" });
            // the A2's cam turns a notch with every shot, in any mode (ES-93-1; TM 23&P p 207-211). (2026-12-05) as the hammer is forced back, not at the shot: TM 23&P 3-18 c (g)
            // "rotate one notch as the hammer is forced back", so a hand's rack turns it too (StepSearAndCam)
            _ownShot = () => { GasPeak = 0; };
            _ownStrike = (id, speed) => { if (id == "firing pin") { LastStrikeSpeed = speed; LastStrikeEnergy = 0.5 * Hammer.Mass * speed * speed; } };
            OnShot += _ownShot; OnStrike += _ownStrike;
            foreach (var p in new[] { "bolt", "firing pin", "extractor", "ejector", "hammer", "hammer spring", "trigger", "trigger spring", "disconnector", "auto sear", "selector", "action spring", "gas tube" }) Part(p);
            Build();
            Hammer.X = OnSear;      // cocked, as built
        }

        // its own listeners on its own events, kept apart from the world's (TakeListeners)
        readonly Action _ownShot; readonly Action<string, double> _ownStrike;
        /// <summary>
        /// (2026-11-30: "have the A3 lower by default and the A2 one on the kit tray") The rifle put on its other lower: this action takes the old one's place. The world's
        /// listeners come over (the rifle, the rig, MEASURE, the sounds), each action keeps its own; and the upper's state as it was: the carrier, the charging handle, the
        /// port cover and what is in the chamber (the upper was off: nothing in it moved).
        /// </summary>
        public override void TakeListeners(ActionSim from)
        {
            base.TakeListeners(from);
            if (from is M16Action m) { OnShot -= m._ownShot; OnStrike -= m._ownStrike; OnSample = m.OnSample; }
            OnShot -= _ownShot; OnStrike -= _ownStrike; OnShot += _ownShot; OnStrike += _ownStrike;
        }
        /// <summary>The upper's parts where they were on another action (TakeListeners), the lower's (hammer, selector, burst cam) as this lower last had them.</summary>
        public void TakeUpper(M16Action from, double hammer, int mode, int cam)
        {
            ShowFrame(from.Carrier.X, 0, from.ChargingHandle.X, double.IsNaN(hammer) ? Hammer.X : hammer, 0, from.Cover.X, from.Chamber, false, 0, false, false, from.MagRounds, from.MagSeated);
            Cam = cam; if (mode >= 0 && mode < FireModes.Length) Mode = mode;
        }
        /// <summary>The gas's push on the carrier, N s (tuned: see the constructor). (2026-12-04) 2.95, was 2.75: with BRL 1548's longer push and the hammer's measured
        /// inertia together (the carrier rides the hammer down), 2.75 left the carrier at 4.68 m/s; 2.95 gives 5.07 (BRL 1548 Fig 4's 5.08, Fig 8's 5.1) and
        /// 795 rds/min on AUTO.</summary>
        public static double GasImpulse = 2.95;
        /// <summary>
        /// The gas push's rise and fall, s, and its delay after the bullet passes the port (named 2026-12-04 for the gas view, M16Gas). (2026-12-04: "make sure no issues
        /// like the ones I noted above on ANY of the weapons") read off BRL 1548 (an M16A1 fired on a mount, pressures against time from the shot's exit): the port's
        /// pressure jumps at -0.22 ms (Fig 7), the carrier cavity's leaves zero at 0.0 and peaks at 0.64 ms, 2.5 kpsi (Figs 5, 8); its fall's area is 1.46 ms of its peak
        /// (Fig 8 read every 0.5 ms to 5 ms), the exponential fall with the same push. Were 0.4, 1.2 and 0.2 ms (the delay was Rausch's dwell, which BRL's 0.22 bears out).
        /// The cavity's measured velocity curve levels at 16.8 ft/s (5.1 m/s), which the tuned GasImpulse is held to.
        /// </summary>
        public const double GasRise = 0.00064, GasFall = 0.00146, GasDelay = 0.00022;
        /// <summary>The push now as a share of the full one's peak (GasDrive's: impulse / (rise / 2 + fall)): the gas in the key and the carrier's chamber, 0 to about 1.</summary>
        public double GasShare => GasNow / (GasImpulse / (GasRise / 2 + GasFall));
        /// <summary>
        /// The primer's all-fire energy, N m: (2026-12-04: "make sure no issues like the ones I noted above on ANY of the weapons") "a none-to-fire limit of 12
        /// inch-ounces and an all-to-fire limit of 48 inch-ounces", steel balls dropped on a firing pin resting on a primed case (M16 Rifle Review Panel App 4, pp 4-12 and
        /// after, PDF p 46). The hammer strikes the same pin, so a hammer with that much energy at the pin fires every primer.
        /// </summary>
        public const double PrimerAllFire = 48 * 0.0070615518;
        /// <summary>
        /// The hammer's least speed at the firing pin that fires a primer, rad/s: the all-fire energy in the hammer's measured inertia (A3 175 rad/s; the A2's 0.4 %
        /// faster). (2026-11-30: "make sure both the 1911 and m16 are completely done") Was 70, from the AKM's share of its strike speed, estimated; before that 10.
        /// IgniteSpeed is the A3's, what MEASURE shows.
        /// </summary>
        public static double IgniteSpeedOf(M16Lower lower) => Math.Sqrt(2 * PrimerAllFire / lower.HammerInertia);
        public static readonly double IgniteSpeed = IgniteSpeedOf(M16Lower.A3);

        // ---- (2026-11-30: "is the measurement panel adapted ?") what MEASURE reads (M16Instruments)
        /// <summary>Every 0.25 ms of the action's own time, as the AKM's Mechanism samples: the replay and the stroke trace keep their beat in slow motion too.</summary>
        public event Action OnSample;
        public const double SampleEvery = 0.00025;
        /// <summary>The gas's push on the carrier's key now and its peak since the last shot, N; the carrier's top speed on its last stroke back, m/s; the hammer's last
        /// blow on the firing pin, rad/s and J.</summary>
        public double GasNow, GasPeak, LastStrokeTop, LastStrikeSpeed, LastStrikeEnergy;
        double _nextSample, _strokeTop; bool _goingBack;
        protected override void AfterStep(double h)
        {
            if (Carrier.V > 0.05) { _goingBack = true; if (Carrier.V > _strokeTop) _strokeTop = Carrier.V; }
            else if (_goingBack && Carrier.V < -0.05) { _goingBack = false; LastStrokeTop = _strokeTop; _strokeTop = 0; }
            HoldPawl(); StepCase(h); StepSearAndCam();
            if (OnSample != null && Time >= _nextSample) { _nextSample = Time + SampleEvery; OnSample(); }
        }
        protected override void BeforeStep(double h)
        {
            // the forward assist's pawl comes down on whichever serration is under it as the plunger leaves home
            if (Assist.X <= AssistHome) _assistTooth = ToothUnder(Carrier.X);
            // (2026-12-04) a round seating as the lugs cam home: the drag that stops a carrier eased forward by hand short of battery (SeatDrag)
            Carrier.Friction = CarrierFriction + (Chamber != Chamber.Empty && Carrier.X > CamDwell && Carrier.X < SeatDragTo ? SeatDrag : 0);
        }

        // ======================================================================== (2026-12-04) the case on the bolt face, the ejector's push
        // ("ejected casings don't eject at a realistic angle or at the right moment & clip with the receiver (simulate the constant pressure of the ejector spring)")
        /// <summary>
        /// How far the receiver, the barrel extension and the carrier let the case turn about the extractor's claw at each place of the bolt face (mm back from battery,
        /// deg). Measured on the export (2026-12-04): the case as a body of revolution, its rim held at the claw's place (22.5 deg up from the right, the bolt unlocked),
        /// turned until it first meets them. Past 54.3 mm its mouth is clear of the port's front edge and it turns free (EjectAt).
        /// </summary>
        public static readonly double[] CaseWallMm = { 0, 18, 19, 31, 32, 33, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 51.1, 51.5, 52, 52.5, 53, 53.5, 53.6, 53.7, 53.8, 53.9, 54.0, 54.1, 54.2, 54.3 },
            CaseWallDeg = { 0, 0, 0.5, 0.66, 1.38, 2.09, 2.16, 3.06, 4.28, 4.84, 4.78, 6.12, 6.5, 6.5, 7.75, 8.62, 5.78, 5.75, 6.5, 7.03, 7.84, 8.34, 8.78, 9.0, 9.97, 10.91, 11.72, 12.5, 14.16, 15.97, 90 };
        /// <summary>The extractor's claw on the rim, in the rifle's frame once the bolt has turned to unlock: 22.5 deg up from the right, at the rim's 4.737 mm (measured).</summary>
        public const double ClawDeg = 22.5, RimR = 0.004737;
        /// <summary>The ejector: 4.27 mm off the bolt's axis opposite the claw (rig json Ejector), so it turns the case about the claw on an arm of 9.0 mm; its stroke
        /// out of the face 2.883 mm (rig json "flush").</summary>
        public const double EjectorArm = RimR + 0.00427, EjectorStroke = 0.002883;
        /// <summary>
        /// The ejector spring 8448516 rev G (TDP p058; 27 coils, .926 REF free, solid .650 max): "LOAD AT COMPRESSED LENGTH OF .850 2.94 LB +/-.30 LB / .784 5.50 LB
        /// +/-.25 LB", so 38.8 lb/in. In the bolt's 1.12 in bore behind the .450 in ejector (sheets 8448510, 8448515) it is .670 in long with the ejector flush and
        /// .784 proud, the sheet's own second length: 9.92 lb pressed, 5.50 lb out. (2026-12-04: "make sure no issues like the ones I noted above on ANY of the
        /// weapons") The figures were these; their note called them estimated, and the sheet holds the loads.
        /// </summary>
        public const double EjectorOut = 5.50 * 4.44822, EjectorPressed = EjectorOut + (5.50 - 2.94) / (0.850 - 0.784) * (0.784 - 0.670) * 4.44822;
        /// <summary>The fired case about the claw: 6.6 g (the M855's 190 gr less its 62 gr bullet and 26.1 gr powder, TM 43-0001-27 p 10-19: 101.9 gr), its centre
        /// 14.9 mm ahead of the head; 2.86e-6 kg m2 (the centre and inertia estimated: a head and a thin tapering wall; no held sheet gives the case's wall).</summary>
        public const double CaseMass = 0.0066, CaseCentre = 0.0149, CaseInertia = 2.86e-6;
        /// <summary>The case's turn about the claw now (rad, the nose toward the claw's side: out and up through the port) and its speed (rad/s).</summary>
        public double CaseTurn, CaseSpin;
        /// <summary>The bolt face back from battery, m (the case rides it).</summary>
        double FaceBack => Math.Max(0, Carrier.X - BoltPickUp);
        void StepCase(double h)
        {
            var br = Breech;
            if (br == null || !br.CaseOnBolt) { CaseTurn = 0; CaseSpin = 0; return; }
            double wall = deg(Interp(CaseWallMm, CaseWallDeg, FaceBack / Mm));
            double tau = Has("ejector") ? EjectorTorque(CaseTurn) : 0;
            CaseSpin += tau / CaseInertia * h; double next = CaseTurn + CaseSpin * h;
            // the walls: it lies against them, turning only as fast as they open
            if (next > wall) { next = Math.Max(0, wall); CaseSpin = Math.Max(0, (next - CaseTurn) / h); }
            CaseTurn = next;
        }
        /// <summary>The ejector's push on the case head about the claw, N m: its spring at the stroke it has left, on its arm.</summary>
        static double EjectorTorque(double turn)
        {
            double e = EjectorArm * Math.Sin(turn); if (e >= EjectorStroke || turn < 0) return 0;
            double f = EjectorPressed - (EjectorPressed - EjectorOut) * e / EjectorStroke;
            return f * EjectorArm * Math.Cos(turn);
        }
        /// <summary>How far the ejector stands out of the bolt face now, m (0 flush with a case on it, EjectorStroke with none).</summary>
        public double EjectorOutNow => Breech != null && Breech.CaseOnBolt ? Math.Min(EjectorStroke, EjectorArm * Math.Sin(CaseTurn)) : EjectorStroke;
        /// <summary>
        /// The case's spin as it leaves the claw: what it had at the release, plus what the ejector spring still had to give over the rest of its stroke (the work of a
        /// linear spring from where it stands to its end), rad/s.
        /// </summary>
        public double ReleaseSpin()
        {
            double e0 = Math.Min(EjectorStroke, EjectorArm * Math.Sin(Math.Max(0, CaseTurn))), k = (EjectorPressed - EjectorOut) / EjectorStroke;
            double w = Has("ejector") ? EjectorPressed * (EjectorStroke - e0) - 0.5 * k * (EjectorStroke * EjectorStroke - e0 * e0) : 0;
            return Math.Sqrt(CaseSpin * CaseSpin + 2 * Math.Max(0, w) / CaseInertia);
        }
        /// <summary>Where the case leaves the claw: the ejector's stroke spent (18.7 deg), rad.</summary>
        public static readonly double CaseLeavesAt = Math.Asin(EjectorStroke / EjectorArm);
        /// <summary>The axis the case turns about (rifle frame, X right, Y up, Z to the muzzle): square to the claw's radius, so the nose swings toward the claw's side.</summary>
        public static readonly double[] CaseAxis = { -Math.Sin(ClawDeg * Math.PI / 180), Math.Cos(ClawDeg * Math.PI / 180), 0 };
        /// <summary>
        /// The thrown case's centre's speed as it leaves the claw, in the rifle's frame (m/s): the bolt's speed back, and its turn about the claw at spin (rad/s) with the
        /// case turned CaseLeavesAt. On a shot: about 3.0 right, 1.2 up and 4.1 back, so it lands at 4 to 5 o'clock (simlab, M16CycleFxTests).
        /// </summary>
        public void CaseThrow(double spin, out double vx, out double vy, out double vz)
        {
            double c = Math.Cos(ClawDeg * Math.PI / 180), s = Math.Sin(ClawDeg * Math.PI / 180);
            // from the claw to the case's centre, unturned: back across the rim to the axis and forward along it
            double[] r = Rot(CaseAxis, CaseLeavesAt, new[] { -RimR * c, -RimR * s, CaseCentre });
            double[] a = CaseAxis;
            vx = spin * (a[1] * r[2] - a[2] * r[1]); vy = spin * (a[2] * r[0] - a[0] * r[2]); vz = spin * (a[0] * r[1] - a[1] * r[0]) - Math.Max(0, Carrier.V);
        }
        /// <summary>v turned by ang (rad) about the unit axis a (right-handed, as Unity's Quaternion.AngleAxis).</summary>
        public static double[] Rot(double[] a, double ang, double[] v)
        {
            double co = Math.Cos(ang), si = Math.Sin(ang), d = a[0] * v[0] + a[1] * v[1] + a[2] * v[2];
            double cx = a[1] * v[2] - a[2] * v[1], cy = a[2] * v[0] - a[0] * v[2], cz = a[0] * v[1] - a[1] * v[0];
            return new[] { v[0] * co + cx * si + a[0] * d * (1 - co), v[1] * co + cy * si + a[1] * d * (1 - co), v[2] * co + cz * si + a[2] * d * (1 - co) };
        }
        static double Interp(double[] xs, double[] ys, double x)
        {
            if (x <= xs[0]) return ys[0]; int n = xs.Length; if (x >= xs[n - 1]) return ys[n - 1];
            int i = 1; while (xs[i] < x) i++;
            double t = (x - xs[i - 1]) / (xs[i] - xs[i - 1]); return ys[i - 1] + (ys[i] - ys[i - 1]) * t;
        }

        // ======================================================================== (2026-12-04: "m18 auto sea doesn't move fix that") the auto sear, the burst cam
        /// <summary>
        /// The auto sear's turn in the model's frame (deg about +X through its pin, rig json AutoSear; + turns its top forward). On SEMI and SAFE the selector's cam holds
        /// it at 0 (measured: free only from -0.75 to 4.85 there). On AUTO or BURST its spring stands it back onto the selector at -20.15 (measured), where its hook
        /// takes the hammer coming forward from under the carrier (AutoSearHoldDeg); the hammer's back slope pushes it forward going back past it
        /// (SearByHammer); the carrier's shoulder turns it forward in its last 3.41 mm home and frees the hammer at 1.713 (SearByCarrier, TripAt). All measured on
        /// the meshes: the sear's mesh turned against each part's until they first meet (2026-12-06, the rebuilt sear and selector: work/audit1204/m20_tables.py;
        /// was -14.75, 2.35 mm and 1.575 on the traced ones).
        /// </summary>
        public double AutoSearModelDeg { get; private set; }
        /// <summary>The A2's burst cam's turn in the model's frame (deg about +X through the hammer's pin): the hammer's turn and the notches it has been turned on.</summary>
        public double BurstCamModelDeg => HammerModelDeg + _camOff;
        /// <summary>
        /// (2026-12-05, the audit: the model's burst cam was built in the mirror image, so it turned with the hammer's fall; rebuilt to 9349108 TDP p094) Where the burst
        /// disconnector's beak drops into the cam's next tooth as the hammer goes back under the carrier, for the notch it's going to (1, 2, then the deep one, 0): by how
        /// far the cam has turned back from the tooth face it stood on, deg; the 65 deg stroke (51.5 to -13.5) less the 8.4, 5.1 and 3.6 deg it drops in before the end
        /// (measured on the meshes, M16A3/work/sandbox/fcg4 burst2.py). One notch a stroke, and none for a hand's rack from cocked (13.5 deg). The cam rests 0.8 deg off
        /// the beak's face as built.
        /// </summary>
        public static readonly double[] CamDropTravel = { 61.4, 56.6, 59.9 };
        public const double CamRestOffDeg = 0.8;
        public const double SearSetDeg = -20.15;
        /// <summary>The least turn the carrier lets the sear have at each carrier travel (mm, deg; measured).</summary>
        public static readonly double[] SearByCarrierMm = { 0, 0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 2.75, 3.0, 3.25, 3.408 },
            SearByCarrierDeg = { 0.05, -1.50, -3.05, -4.55, -6.05, -7.55, -9.00, -10.50, -11.95, -13.40, -14.85, -16.30, -17.75, -19.20, -20.15 };
        /// <summary>The least turn the hammer's back slope lets it have, by how far the hammer stands forward of AutoSearHoldDeg going back past it (deg, deg; measured).</summary>
        /// (2026-12-06) on the new export's rebuilt sear: the first entry is where it lets the held hammer go (-10.25), and the slope reaches the set angle 6 deg forward of the hold
        public static readonly double[] SearByHammerDeg = { 0, 0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 2.75, 3.0, 3.25, 3.5, 4.0, 4.5, 5.0, 5.5, 6.0 },
            SearByHammerSear = { -10.25, -10.55, -10.85, -11.15, -11.50, -11.85, -12.20, -12.60, -12.95, -13.25, -13.65, -14.00, -14.40, -14.80, -15.25, -16.20, -17.20, -18.15, -19.10, -20.10 };
        /// <summary>How far forward of the hold the hammer's back slope reaches the sear, deg (the last of SearByHammerDeg).</summary>
        public const double SearByHammerSpan = 6.0;
        bool _hookPast; double _camOff, _camStop = CamRestOffDeg, _camHam = double.NaN;
        void StepSearAndCam()
        {
            double hm = HammerModelDeg, hold = Lower.AutoSearHoldDeg;
            // the hammer's hook behind the sear (it went back past it), or ahead of it (it went forward past it, or never came back that far)
            if (hm < hold - 0.05) _hookPast = true; else if (hm > hold + SearByHammerSpan) _hookPast = false;
            double a = 0;
            if (Has("auto sear") && FullOn() && Has("selector"))
            {
                a = Math.Max(SearSetDeg, Interp(SearByCarrierMm, SearByCarrierDeg, Carrier.X / Mm));
                if (!_hookPast && hm >= hold && hm < hold + SearByHammerSpan) a = Math.Max(a, Interp(SearByHammerDeg, SearByHammerSear, hm - hold));
            }
            AutoSearModelDeg = a;
            // the burst cam (2026-12-05, rebuilt to 9349108): its clutch spring turns it with the hammer; going back under the carrier the beak rides its tooth's back and drops
            // in ahead of the next one (a notch: 60 deg, six teeth), and on the hammer's fall the tooth's hooked face meets the beak and the cam stays while the hammer
            // slips on in its clutch (TM 23&P 3-18 c (g): "rotate one notch as the hammer is forced back"; NOTE: "anytime the hammer falls forward ... the front hook ...
            // keep it in place"). Was the other way round, as the mirrored model had it: held going back, turned with the fall
            if (!Lower.Burst) return;
            if (!double.IsNaN(_camHam))
            {
                double cam = hm + _camOff;
                if (hm < _camHam && _camStop - cam >= CamDropTravel[(Cam + 1) % 3]) { Cam = (Cam + 1) % 3; _camStop -= 60; }
                if (hm > _camHam && cam > _camStop) _camOff = _camStop - hm;
            }
            _camHam = hm;
            if (_camStop <= -360) { _camStop += 360; _camOff += 360; }
        }

        // ======================================================================== (2026-12-04) the forward assist
        /// <summary>The plunger's stroke (rig json "pushed" 7.22 mm) and its way in the rifle's frame (rig json direction: 20 deg in from the bore's line, forward).</summary>
        public static readonly double AssistStroke = 7.22 * Mm;
        /// <summary>
        /// (2026-12-04: "make sure no issues like the ones I noted above on ANY of the weapons") What moves when it's pushed: plunger 8448546, cap 9349084, pawl 8448543
        /// and detent 8448544, all steel on their sheets, their meshes on the export 8.19 + 8.76 + 2.55 + 0.21 g, the pins and pawl spring 0.29 g, and a third of the
        /// return spring's 1.15 g: 20.4 g. Was 25 g, estimated.
        /// </summary>
        public const double AssistMass = 0.0204;
        /// <summary>The return spring's installed length along the plunger's way (in, measured on the export), and its load at a length (sheet 8448540: 4.0 lb at .630,
        /// 1.13 free).</summary>
        public const double AssistSeatedIn = 0.691;
        public static double AssistSpringLb(double lengthIn) => 4.0 / (1.13 - 0.630) * (1.13 - lengthIn);
        const double AssistHome = 0.0002;
        /// <summary>
        /// The pawl against the carrier's serrations, measured on the export (2026-12-04): the carrier set back from battery in 0.1 mm steps and the plunger pushed in in
        /// 0.05 mm steps until the pawl's mesh meets the carrier's. In battery it meets at 7.1 mm; 2.2 mm back at 5.2; between 2.2 and 2.85 mm back the tooth comes
        /// down on the land between two notches and stops there; further back it falls in the next notch, 3.175 mm on (.125 in pitch, rig json). As pairs: the plunger's
        /// travel and the farthest back the carrier can be there (mm); past 7.1 the plunger is stopped on a carrier home.
        /// </summary>
        public static readonly double[] AssistPlungerMm = { 0, 5.0, 5.15, 5.2, 5.3, 5.65, 6.15, 6.6, 7.1, 7.22 }, AssistCarrierMm = { 50, 50, 2.85, 2.2, 2.0, 1.5, 1.0, 0.5, 0, -0.115 };
        public static readonly double SerrationPitch = 0.125 * In;
        int _assistTooth = -1;
        /// <summary>
        /// The tooth is steel on steel: a hand pressing the plunger against a carrier that can't go further (home, or held) doesn't creep it in (the solver lets a hand
        /// that fights a contact gain a little every step). The plunger is put back where its tooth meets the serration.
        /// </summary>
        void HoldPawl()
        {
            if (_assistTooth < 0 || Carrier.V >= 0.5 || Pawl.Gap > -1e-7) return;
            double c = (Carrier.X - _assistTooth * SerrationPitch) / Mm;
            for (int i = 2; i < AssistPlungerMm.Length; i++)
            {
                double y0 = AssistCarrierMm[i - 1], y1 = AssistCarrierMm[i]; if (c > y0 || c < y1) continue;
                double p = (AssistPlungerMm[i - 1] + (AssistPlungerMm[i] - AssistPlungerMm[i - 1]) * (y0 - c) / (y0 - y1)) * Mm;
                if (p < Assist.X) { Assist.X = p; if (Assist.V > 0) Assist.V = 0; }
                return;
            }
        }
        static int ToothUnder(double carrier)
        {
            int k = (int)Math.Floor((carrier / Mm + 0.325) / (SerrationPitch / Mm));
            return k >= 0 && k <= 7 ? k : -1;      // eight notches (measured: z -143.75 to -121.25 mm on the carrier's right side)
        }
        /// <summary>The hand on the plunger: pushing it in to Target (m), or not.</summary>
        public HandDrive AssistHand => _assistHand;
        /// <summary>The pawl's tooth on the carrier's serrations.</summary>
        public readonly Contact Pawl;
        /// <summary>
        /// (2026-12-04) The carrier eased home by hand with a round going in stops short of battery: the round's shoulder seating and the lugs camming home take more
        /// than the action spring's 5.6 lb once it has no speed left (a carrier let go runs through on its speed: 36 N over these 0.43 mm is 0.015 J of its 4).
        /// From the cam's dwell to 1.5 mm back, the part of the stroke the forward assist reaches (AssistCarrierMm). 36 N (estimated).
        /// </summary>
        public const double SeatDrag = 36, CarrierFriction = 3;
        public static readonly double SeatDragTo = 0.0015;
        /// <summary>Locked: the carrier inside the cam's straight dwell, the hammer can fire it.</summary>
        public bool InBattery => Carrier.X < LockedBelow;
        /// <summary>A replay's frame (M16Instruments.Show): the free parts where they were, the chamber, the round on its way and the magazine's count.</summary>
        public void ShowFrame(double carrier, double carrierV, double handle, double hammer, double trigger, double cover, Chamber chamber, bool feeding, double feedT, bool caseOnBolt, bool caseLive, int magRounds, bool magSeated)
        {
            ShowBodies(b => b == Carrier ? carrier : b == ChargingHandle ? handle : b == Hammer ? hammer : b == TriggerShoe ? trigger : b == Cover ? cover : b.X, b => b == Carrier ? carrierV : 0, chamber);
            var br = Breech; br.Feeding = feeding; br.FeedT = feedT; br.CaseOnBolt = caseOnBolt; br.CaseLive = caseLive;
            // (2026-12-04) the case on the face as the ejector holds it: against the walls (a replay keeps no spin)
            CaseTurn = caseOnBolt ? Math.Min(CaseLeavesAt, deg(Interp(CaseWallMm, CaseWallDeg, FaceBack / Mm))) : 0; CaseSpin = 0;
            StepSearAndCam();
            if (Mag.Count != magRounds) Mag.Set(magRounds, null, Mag.Fault);
            Mag.Seated = magSeated;
        }

        /// <summary>
        /// Gravity in the rifle's frame (X right, Y up, Z to the muzzle), m/s2: the rig sets it every frame from how the rifle is held. Level, it is straight down. The
        /// loose charging handle and the open cover feel it.
        /// </summary>
        public double GravX, GravY = -9.81, GravZ;

        // ---- the port cover
        /// <summary>The cover's open stop: on the lower receiver's side (measured), 0.5 degree short of where its mesh first meets it. (2026-12-06, the new export: the cover
        /// on its pin moved to 9349063 DETAIL H meets it at 185.0, so 184.5; was 178.5)</summary>
        public const double CoverOpenDeg = 184.5;
        /// <summary>Where the carrier meets the cover's latch housing going back, m (measured).</summary>
        public const double CoverKickAt = 0.0136;
        /// <summary>The cover: 8448785, 3.130 x .790 in of .025 in steel (DIMENSIONS.md 2.3) is 8 g; with its hinge roll, latch and housing 10 g (estimated), about its pin as a
        /// plate 20 mm wide: m w^2 / 3.</summary>
        public const double CoverMass = 0.010, CoverInertia = CoverMass * 0.020 * 0.020 / 3;
        /// <summary>The cover spring's rate, N m/rad: E d^4 / (64 D n), E 207 GPa, d .022 in, D .157 in (ID .135 + d), n 29.75.</summary>
        public static readonly double CoverSpringRate = 207e9 * Math.Pow(0.022 * In, 4) / (64 * 0.157 * In * 29.75);
        /// <summary>The cover's middle from its hinge, shut, in the rifle's frame (X, Y), m: the cover at x 12.60, y 1.57 mm, its pin at x 16.711, y -6.825 (measured on the
        /// 2026-12-06 export; was x 14.8, y 2.1 on a pin at 16.18, -6.71).</summary>
        public const double CoverArmX = -0.004108, CoverArmY = 0.008394;
        /// <summary>
        /// The cover's weight about its pin as it turns: its middle swings out and down (turning about -Z, the rig's axis), so gravity's push along that swing times the arm.
        /// </summary>
        double CoverWeight()
        {
            double c = Math.Cos(Cover.X), s = Math.Sin(Cover.X);
            double dx = -CoverArmX * s + CoverArmY * c, dy = -CoverArmX * c - CoverArmY * s;      // d(arm)/d(angle)
            return CoverMass * (GravX * dx + GravY * dy);
        }
        /// <summary>The cover's angle open, deg.</summary>
        public double CoverDeg => ToDeg(Cover.X);
        /// <summary>A hand on the charging handle has its latch pressed.</summary>
        public bool HandleLatchPressed => _handleHand.Holding;

        /// <summary>The hammer's angle in the model's frame, deg (cocked 0, + forward): what the rig turns the hammer by.</summary>
        public double HammerModelDeg => ToDeg(Hammer.X) + Lower.HammerOnPinDeg;
        /// <summary>The trigger's turn in the model's frame, deg (+ nose up).</summary>
        public double TriggerModelDeg => ToDeg(TriggerShoe.X / TriggerArm);
        /// <summary>How far the bolt has come back with the carrier, m (0 while the carrier only turns it).</summary>
        public double BoltBack => Math.Max(0, Carrier.X - BoltPickUp);
        /// <summary>The bolt catch is up (it holds, or rides under the carrier ready to).</summary>
        public bool CatchUp => BoltCatch.Armed;
        /// <summary>The auto sear is set to take the hammer (AUTO, or BURST on the A2).</summary>
        public bool AutoSearSet => FullOn();

        bool FullOn() => CurrentMode.Kind == FireModeKind.Auto || CurrentMode.Kind == FireModeKind.Burst;
        /// <summary>SEMI: the disconnector always takes the hammer. BURST (A2): only on the cam's deep notch. AUTO (A3): never.</summary>
        bool DisconnectorOn() => CurrentMode.Kind == FireModeKind.Semi || (CurrentMode.Kind == FireModeKind.Burst && Cam == 0);
        protected override double RestAt(Body b) => b == Hammer ? OnSear : base.RestAt(b);
        protected override object SaveExtra() => Cam;
        protected override void LoadExtra(object extra) { if (extra is int c) Cam = c; }
        /// <summary>
        /// On SAFE only with the hammer cocked (DIMENSIONS.md 11.4 and 6.5, TM 23&P p 206 step 16: "with the hammer down the selector will not go to SAFE"): the selector's cam meets the
        /// trigger's tail, which a fallen hammer leaves up.
        /// </summary>
        public override int Mode
        {
            get => base.Mode;
            set { if (value >= 0 && value < FireModes.Length && FireModes[value].Kind == FireModeKind.Safe && (Hammer != null && Hammer.X > OnSear + deg(3) || !Has("selector"))) return; base.Mode = value; }
        }
        /// <summary>(2026-11-30: "can you shoot while weapon incomplete and have it behave realistically ?") On SAFE only with the selector there: its flat is what
        /// stands under the trigger's tail.</summary>
        public override bool Safe => base.Safe && Has("selector");
    }
}

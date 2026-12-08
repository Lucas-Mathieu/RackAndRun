using System;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// The way a round goes with a reciprocating breech (bolt, slide, carrier's bolt, breechblock): stripped off the feed as the breech goes forward, pushed into
    /// the chamber, drawn out by the extractor as the breech opens, thrown off the ejector. Places are along the breech body's X, its travel back from battery.
    /// <list type="bullet">
    /// <item>Push feed (AKM, M16, most self-loaders): the round is pushed and left where it is if the breech is drawn back before the extractor has its rim.</item>
    /// <item>Controlled feed (Kar98k, the bolt's claw takes the rim off the lips): the round goes back with the breech, and out of the ejector live.</item>
    /// <item>With a lifter (pump and lever guns): the round must be on the lifter (put there by the tube's stop, LoadLifter) and the lifter up before the breech
    /// can take it.</item>
    /// </list>
    /// Revolvers and break actions have no breech of this kind: their chambers are loaded and emptied straight (ActionSim.LoadChamber, EjectChamber).
    /// </summary>
    public sealed class BreechFeed
    {
        public readonly Body Bolt;
        /// <summary>Going forward past this, the breech meets the top round's head and starts it off the lips.</summary>
        public double StripAt;
        /// <summary>The round is home in the chamber when the breech is this far forward (the extractor over the rim, the bolt about to lock).</summary>
        public double ChamberAt;
        /// <summary>Going back past this (unlocked, the bolt starting back), the extractor draws whatever is in the chamber.</summary>
        public double ExtractAt;
        /// <summary>The case's head meets the ejector here going back, and is thrown.</summary>
        public double EjectAt;
        public bool Controlled;
        /// <summary>Which chamber the breech serves (0 on all but the odd weapon).</summary>
        public int Chamber;
        /// <summary>The share of FeedT past which a push-fed round has left the lips: a magazine taken off before it takes the round back with it.</summary>
        public double LipsLetGo = 0.78;
        /// <summary>A lifter (carrier, elevator) the round must be on, and up, before the breech can take it; null when the breech strips straight off a box or belt.</summary>
        public Body Lifter; public double LifterUp; public int LifterUpDir = 1;
        /// <summary>The parts it needs, in the weapon's words.</summary>
        public string Needs = "bolt", NeedsExtractor = "extractor";
        /// <summary>(2026-11-30: "can you shoot while weapon incomplete and have it behave realistically ?") The ejector, in the weapon's words: without it the drawn
        /// case rides the breech face past the port and goes back into the chamber as the breech closes. Null: always there.</summary>
        public string NeedsEjector;

        // (2026-11-30: "make sure both the 1911 and m16 are completely done") the stoppages a bad magazine or a slow stroke makes, as the AKM's Mechanism has them
        /// <summary>A tired magazine spring (MagKind.WeakSpring), past half empty, needs this long after the breech has gone back past the top round to lift the next
        /// one: a breech back for it sooner (a shot's) rides over it and closes on nothing; one racked by hand has had the time. s.</summary>
        public double WeakSpringRise = 0.12;
        /// <summary>A double feed (MagKind.BentLips, every other round): the second round comes up with the first and the two jam; the breech stops this share of the
        /// way from StripAt to ChamberAt.</summary>
        public double JamT = 0.35;
        /// <summary>A stovepipe: a case thrown slower than StovepipeSpeed, by a stroke that turned back within StovepipeTurn past the ejector, stands up in the port and
        /// stops the breech at StovepipeAt; racked back StovepipeClear past that, it falls free. NaN: the weapon has none.</summary>
        public double StovepipeAt = double.NaN, StovepipeSpeed = 0.7, StovepipeTurn = 0.006, StovepipeClear = 0.015;
        /// <summary>A hand racking the breech (no stovepipe then: the hand's stroke tips the case out); null: a hand on the breech's own body.</summary>
        public Func<bool> HandOn;
        public bool Jammed, Stovepipe; public RoundKind StoveKind;
        /// <summary>Optional external forward stop (m) for Rack &amp; Run malfunctions (out-of-battery, hands-in-chamber double feed, tube jam).</summary>
        public double ExternalMin;
        public double JamX => StripAt - JamT * (StripAt - ChamberAt);
        double _backPast = -1, _ejectV, _ejectMax, _min0 = double.NaN; bool _ejecting, _ejectLive, _stoveHit; RoundKind _ejectKind;
        bool StoveOn => !double.IsNaN(StovepipeAt);
        bool Racking => HandOn != null ? HandOn() : Bolt.Hand != null && Bolt.Hand.Holding;
        /// <summary>The breech's forward limit while a jam or a stovepipe stops it short of battery (each step, before the solver).</summary>
        internal void Floor()
        {
            if (double.IsNaN(_min0)) _min0 = Bolt.Min;
            double f = Jammed ? Math.Max(_min0, JamX) : Stovepipe ? Math.Max(_min0, StovepipeAt) : _min0;
            Bolt.Min = Math.Max(f, ExternalMin);
        }

        // ---- where the rounds are
        /// <summary>A round on its way from the feed to the chamber: FeedT 0 at the lips, 1 home.</summary>
        public bool Feeding; public double FeedT; public RoundKind FeedKind;
        /// <summary>Drawn out, riding the breech face.</summary>
        public bool CaseOnBolt, CaseLive; public RoundKind CaseKind;
        /// <summary>A round on the lifter.</summary>
        public bool OnLifter; public RoundKind LifterKind;
        bool _torn;

        public BreechFeed(Body bolt) { Bolt = bolt; }

        public bool LifterIsUp => Lifter == null || (LifterUpDir > 0 ? Lifter.X >= LifterUp : Lifter.X <= LifterUp);
        /// <summary>The tube's stop lets a shell onto the lifter (false if one is already there).</summary>
        public bool LoadLifter(RoundKind k) { if (OnLifter) return false; OnLifter = true; LifterKind = k; return true; }

        internal void Cross(ActionSim sim, double a, double b, double speed)
        {
            if (!sim.Has(Needs)) return;
            ref var slot = ref sim.ChamberRef(Chamber);
            // ---- back: the extractor draws what's in the chamber, the ejector throws it
            if (b <= ExtractAt) _torn = false;
            if (b > ExtractAt && !slot.Empty && !CaseOnBolt && !_torn && sim.Has(NeedsExtractor))
            {
                if (slot.Stuck) { _torn = true; sim.CaseTorn(); }      // swollen into the chamber: the claw tears off its rim; the case stays
                // (2026-11-30) a worn claw slips off a fired case's rim when the breech snaps back: the case stays in; racked by hand it holds
                else if (sim.WearExtractor && slot.State == Sim.Chamber.Spent && speed > 2.0) { _torn = true; sim.ExtractorSlips++; }
                else { CaseOnBolt = true; CaseLive = slot.State == Sim.Chamber.Live; CaseKind = slot.Kind; slot = default; sim.Extracted(CaseLive); }
            }
            // a short stroke: it never reached the ejector, so it goes back in
            if (CaseOnBolt && b <= ExtractAt && slot.Empty) { CaseOnBolt = false; slot.State = CaseLive ? Sim.Chamber.Live : Sim.Chamber.Spent; slot.Kind = CaseKind; }
            if (CaseOnBolt && a < EjectAt && b >= EjectAt && sim.Has(NeedsEjector))
            {
                CaseOnBolt = false;
                // slow, and nobody's hand on it: whether it gets out is seen when the stroke turns (Stovepipe)
                if (StoveOn && speed < StovepipeSpeed && !Racking) { _ejecting = true; _ejectV = speed; _ejectMax = b; _ejectLive = CaseLive; _ejectKind = CaseKind; }
                else sim.Ejected(CaseLive, CaseKind, speed);
            }
            if (_ejecting)
            {
                _ejectMax = Math.Max(_ejectMax, b);
                if (b < a - 1e-9 || b >= Bolt.Max - 1e-4)
                {
                    _ejecting = false;
                    if (b < a - 1e-9 && _ejectMax - EjectAt < StovepipeTurn && !Racking) { Stovepipe = true; StoveKind = _ejectKind; sim.Stovepiped(); }
                    else sim.Ejected(_ejectLive, _ejectKind, _ejectV);
                }
            }
            // stopped on it, then racked back off it: the case falls free
            if (Stovepipe && b <= StovepipeAt + 1e-5) _stoveHit = true;
            if (Stovepipe && _stoveHit && b > StovepipeAt + StovepipeClear) { Stovepipe = false; _stoveHit = false; sim.StoveCleared(StoveKind, speed); }
            // gone back past the top round: the stack starts to rise
            if (a < StripAt && b >= StripAt) _backPast = sim.Time;
            // ---- the round on its way
            if (Feeding)
            {
                double t = Clamp((StripAt - b) / (StripAt - ChamberAt));
                if (Controlled)
                {
                    FeedT = t;
                    // under the claw, it comes back with the bolt face, and goes out of the ejector live
                    if (b > StripAt) { Feeding = false; FeedT = 0; CaseOnBolt = true; CaseLive = true; CaseKind = FeedKind; if (a < EjectAt && b >= EjectAt) { CaseOnBolt = false; sim.Ejected(true, FeedKind, speed); } }
                }
                else if (t > FeedT) FeedT = t;
                if (Feeding && FeedT >= 1 && b <= ChamberAt && slot.Empty) { Feeding = false; FeedT = 1; slot.State = Sim.Chamber.Live; slot.Kind = FeedKind; sim.Chambered(); }
                // push-fed, no magazine under it, the breech gone back behind it: it drops out through the well
                else if (Feeding && !Controlled && (sim.Feed == null || !sim.Feed.Seated) && Lifter == null && t < FeedT - 0.12) { Feeding = false; FeedT = 0; sim.Dropped(FeedKind); }
            }
            // ---- forward past the top round: the breech takes it
            if (!Feeding && !CaseOnBolt && slot.Empty && a >= StripAt && b < StripAt)
            {
                bool got = false; RoundKind k = RoundKind.Good;
                if (Lifter != null) { if (OnLifter && LifterIsUp) { got = true; k = LifterKind; OnLifter = false; } }
                else if (sim.Feed != null && sim.Feed.Ready && sim.FeedMayGive())
                {
                    var f = sim.Feed;
                    // (2026-11-30) a weak spring, past half empty: the next round isn't up yet when a firing breech comes back for it, and the breech rides over it
                    if (f.Fault == MagKind.WeakSpring && f.Count <= f.Capacity / 2 && _backPast >= 0 && sim.Time - _backPast < WeakSpringRise) sim.Misfed();
                    else
                    {
                        got = true; k = f.Take();
                        // a bent lip: whenever the top round comes off that side, the next one comes up with it, and the two jam
                        if (f.Fault == MagKind.BentLips && f.Count >= 1 && (f.Count + 1) % 2 == 0 && !Controlled) { Jammed = true; sim.DoubleFed(); }
                    }
                }
                if (got) { Feeding = true; FeedT = 0; FeedKind = k; sim.FeedStarted(); }
            }
        }

        /// <summary>The magazine comes off: a push-fed round still in its lips goes with it. Returns that round, if any.</summary>
        internal RoundKind? OffWithMagazine()
        {
            // (a double feed's second round never left the magazine: it goes with it, and the jam with it)
            Jammed = false;
            if (Feeding && !Controlled && Lifter == null && FeedT < LipsLetGo) { Feeding = false; FeedT = 0; return FeedKind; }
            return null;
        }

        internal void Clear() { Feeding = false; FeedT = 0; CaseOnBolt = false; CaseLive = false; OnLifter = false; _torn = false; Jammed = false; Stovepipe = false; _stoveHit = false; _ejecting = false; _backPast = -1; }
        internal void CopyFrom(BreechFeed o)
        {
            Feeding = o.Feeding; FeedT = o.FeedT; FeedKind = o.FeedKind; CaseOnBolt = o.CaseOnBolt; CaseLive = o.CaseLive; CaseKind = o.CaseKind; OnLifter = o.OnLifter; LifterKind = o.LifterKind; _torn = o._torn;
            Jammed = o.Jammed; Stovepipe = o.Stovepipe; StoveKind = o.StoveKind; _backPast = o._backPast; _ejecting = o._ejecting; _ejectV = o._ejectV; _ejectMax = o._ejectMax; _ejectLive = o._ejectLive; _ejectKind = o._ejectKind; _stoveHit = o._stoveHit;
        }
        internal BreechFeed Clone() { var c = new BreechFeed(Bolt) { StripAt = StripAt, ChamberAt = ChamberAt, StovepipeAt = StovepipeAt }; c.CopyFrom(this); return c; }
        static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }

    /// <summary>
    /// Whatever strikes the primer: a hammer reaching its firing pin, a striker reaching its stop, an open bolt's fixed pin reaching the case head. When its body
    /// crosses At going Dir fast enough, and CanFire (locked, in battery, the firing pin there and free), the chamber it serves fires; slower, it only dents the
    /// primer; out of battery it clicks.
    /// </summary>
    public sealed class Striker
    {
        public readonly string Id; public readonly Body Body; public readonly double At; public readonly int Dir;
        /// <summary>Below this speed (m/s or rad/s) at the strike nothing goes off: a light strike.</summary>
        public double MinSpeed;
        /// <summary>Above this, a strike that fires nothing is still heard.</summary>
        public double ClickSpeed;
        /// <summary>The breech locked and the way to the primer clear (firing pin there, hammer block or transfer bar out of the way).</summary>
        public Func<bool> CanFire;
        /// <summary>The chamber it fires (a revolver's under the hammer, a double gun's barrel by its own hammer); null: the firing chamber.</summary>
        public Func<int> ChamberOf;
        public string Needs;
        public Striker(string id, Body body, double at, int dir, double minSpeed) { Id = id; Body = body; At = at; Dir = dir >= 0 ? 1 : -1; MinSpeed = minSpeed; ClickSpeed = minSpeed * 0.2; }
        internal double Was;
        public double LastSpeed;
    }
}

using System;
using System.Collections.Generic;
using System.Text;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// A weapon's action built from the kit's parts and run as one mechanism: bodies with mass, springs and limits; followers on cams and links; contacts where
    /// one part bears on another; catches that hold; gates that act at a place; strikers; a breech that feeds, extracts and ejects; the shot's drives (gas,
    /// blowback, recoil). No clips and no scripted animation: a cycle, its rate, a hand's slow rack and slow motion all come out of the parts, as with the AKM.
    /// <para>
    /// A weapon subclasses it, builds its parts in its constructor (Add, Contact, Catch, Gate, Strike, Breech...) and ends with Build(). It overrides only what is
    /// truly its own: the selector's logic, a burst cam's count, a revolver's index. docs/ACTION_MODEL.md shows each family of weapon built this way.
    /// </para>
    /// How it steps: each body's forces (and its followers', through their curves' slopes) give its acceleration; the contacts and catches that touch, the limits
    /// and the stops are then met as one-way constraints on the speeds (a few rounds of projected Gauss-Seidel), so touching parts move together and feel each
    /// other's mass; then the bodies move, followers take their places, and every gate, striker and the breech look at what was crossed. Steps are 20 us while
    /// anything is fast or a shot is on, 200 us otherwise (the AKM's Mechanism does the same).
    /// </summary>
    public abstract class ActionSim : IMechanism
    {
        // ======================================================================== the parts
        readonly List<Body> _bodies = new List<Body>();
        readonly List<Contact> _contacts = new List<Contact>();
        readonly List<Catch> _catches = new List<Catch>();
        readonly List<Gate> _gates = new List<Gate>();
        readonly List<Striker> _strikers = new List<Striker>();
        readonly List<Barrel> _barrels = new List<Barrel>();
        readonly Dictionary<string, Body> _byId = new Dictionary<string, Body>();
        readonly HashSet<string> _missing = new HashSet<string>();
        readonly List<string> _partOrder = new List<string>();
        ChamberSlot[] _chambers = new ChamberSlot[1];
        bool _built;

        public IReadOnlyList<Body> Bodies => _bodies;
        public IReadOnlyList<Catch> Catches => _catches;
        public IReadOnlyList<Contact> Contacts => _contacts;
        /// <summary>What strikes the primer (a hammer at its firing pin, a striker): OnStrike names one of these, not a body.</summary>
        public IReadOnlyList<Striker> Strikers => _strikers;
        public IReadOnlyList<Barrel> Barrels => _barrels;
        public BreechFeed Breech { get; private set; }
        public Feed Feed { get; protected set; }
        /// <summary>The body whose travel is S (the carrier, slide, bolt, fore-end); null on a revolver or a break action.</summary>
        public Body Main { get; protected set; }
        /// <summary>The trigger: a body a finger drives (Pull), with its own spring and whatever bears on it (a DA revolver's hammer, a striker's bar).</summary>
        public Body Trigger { get; private set; }

        public abstract ActionTraits Traits { get; }

        // ---- building
        protected Body Add(Body b)
        {
            if (_built) throw new InvalidOperationException("add parts before Build()");
            if (_byId.ContainsKey(b.Id)) throw new ArgumentException("two bodies called " + b.Id);
            _bodies.Add(b); _byId[b.Id] = b; return b;
        }
        protected Body Linear(string id, double mass, double min, double max) => Add(new Body(id, MemberKind.Linear, mass, min, max));
        protected Body Angular(string id, double inertia, double min, double max) => Add(new Body(id, MemberKind.Angular, inertia, min, max));
        protected Contact Contact(string id, Body a, Body b, Curve map, Side side, Func<bool> when = null) { var c = new Contact(id, a, b, map, side) { When = when }; _contacts.Add(c); return c; }
        protected Catch Catch(string id, Body body, double at, int holds, Func<bool> engaged) { var c = new Catch(id, body, at, holds, engaged); _catches.Add(c); return c; }
        protected Gate Gate(string id, Body body, double at, int dir, Action<double> crossed, Func<bool> when = null) { var g = new Gate(id, body, at, dir, crossed) { When = when }; _gates.Add(g); return g; }
        protected Striker Strike(string id, Body body, double at, int dir, double minSpeed, Func<bool> canFire = null, string needs = null)
        { var s = new Striker(id, body, at, dir, minSpeed) { CanFire = canFire, Needs = needs }; _strikers.Add(s); return s; }
        protected Barrel AddBarrel(Barrel b) { _barrels.Add(b); return b; }
        protected BreechFeed AddBreech(BreechFeed f) { Breech = f; return f; }
        protected void Chambers(int n) { _chambers = new ChamberSlot[Math.Max(1, n)]; }
        /// <summary>
        /// Makes a body the trigger, pulled toward Min + TriggerInput (Max - Min) by a finger as strong as fingerForce (N at the shoe, or N m). A finger only pulls:
        /// the trigger's own spring (or whatever bears on it) brings it forward.
        /// </summary>
        protected Body TriggerOn(Body t, double fingerForce)
        {
            Trigger = t; _finger = new HandDrive(0, fingerForce) { TearSpeed = 1e9, Rate = 300, MaxSpeed = 0.5 }; t.Hand = _finger; return t;
        }
        HandDrive _finger;
        /// <summary>A hand that can work this body (the charging handle, the slide, the pump, the lever, the bolt handle, the hammer's spur, the hinge).</summary>
        protected HandDrive Handle(Body b, double pushMax, double pullMax) { var h = new HandDrive(pushMax, pullMax); b.Hand = h; h.Knocked += () => HandsKnocked++; return h; }
        /// <summary>Names a removable part (in the weapon's own words) so Missing() lists it in this order.</summary>
        protected void Part(string key) { if (!_partOrder.Contains(key)) _partOrder.Add(key); }

        /// <summary>Ends the building: checks the parts and readies the solver.</summary>
        protected void Build()
        {
            if (_barrels.Count == 0) throw new InvalidOperationException(GetType().Name + ": no barrel");
            foreach (var b in _bodies)
            {
                if (!b.IsFollower && !(b.Mass > 0)) throw new InvalidOperationException(GetType().Name + ": free body " + b.Id + " needs a mass");
                if (b.Max < b.Min) throw new InvalidOperationException(GetType().Name + ": " + b.Id + " max below min");
                if (b.IsFollower && !_bodies.Contains(b.Driver)) throw new InvalidOperationException(GetType().Name + ": " + b.Id + " follows " + b.Driver.Id + ", which isn't added");
            }
            _roots = new List<Body>(); foreach (var b in _bodies) if (!b.IsFollower) _roots.Add(b);
            _m = new double[_roots.Count]; _f = new double[_roots.Count]; _v0 = new double[_roots.Count]; _fr = new double[_roots.Count];
            foreach (var b in _bodies) b.Root = _roots.IndexOf(Top(b));
            _rows = new Row[_bodies.Count * 3 + _contacts.Count + _catches.Count];
            for (int i = 0; i < _rows.Length; i++) _rows[i] = new Row();
            _order = new List<Body>(); var done = new HashSet<Body>(); foreach (var b in _bodies) Order(b, done);
            Pose();
            foreach (var g in _gates) g.Was = g.Body.X; foreach (var s in _strikers) s.Was = s.Body.X;
            _built = true;
        }
        static Body Top(Body b) { while (b.Driver != null) b = b.Driver; return b; }
        void Order(Body b, HashSet<Body> done) { if (done.Contains(b)) return; if (b.Driver != null) Order(b.Driver, done); done.Add(b); _order.Add(b); }

        // ======================================================================== state the game reads
        public double Time { get; private set; }
        double IMechanism.Time => Time;
        public double S => Main != null && Main.Kind == MemberKind.Linear ? Main.X : 0;
        public double V => Main != null && Main.Kind == MemberKind.Linear ? Main.V : 0;
        public double Stroke => Main != null && Main.Kind == MemberKind.Linear ? Main.Max : 0;
        public string MainMember => Main?.Id;
        IReadOnlyList<IMember> IMechanism.Members => _bodies;
        public IMember Member(string id) => _byId.TryGetValue(id, out var b) ? b : null;
        public Body Get(string id) => _byId.TryGetValue(id, out var b) ? b : throw new KeyNotFoundException(GetType().Name + " has no body " + id);
        public IHandDrive Hand(string memberId) => _byId.TryGetValue(memberId, out var b) && b.Hand != null && b.Hand != _finger ? b.Hand : null;

        public double TriggerInput { get; set; }
        public FireMode[] FireModes = { new FireMode("FIRE", FireModeKind.Single) };
        IReadOnlyList<FireMode> IMechanism.Modes => FireModes;
        public virtual int Mode { get; set; }
        public FireMode CurrentMode => FireModes[Math.Max(0, Math.Min(FireModes.Length - 1, Mode))];
        /// <summary>Nothing can fire: by default the selector on SAFE. A weapon with a thumb, grip or tang safety adds its own.</summary>
        public virtual bool Safe => CurrentMode.Kind == FireModeKind.Safe;

        // ---- ammunition
        /// <summary>The chamber the firing pin serves now (a revolver's under the hammer); 0 by default.</summary>
        public virtual int FiringChamber => 0;
        /// <summary>The barrel a chamber fires through.</summary>
        public virtual int BarrelOf(int chamber) => Math.Min(chamber, _barrels.Count - 1);
        public Chamber Chamber => _chambers[Clamp(FiringChamber, 0, _chambers.Length - 1)].State;
        public int ChamberCount => _chambers.Length;
        public Chamber ChamberAt(int i) => _chambers[i].State;
        public RoundKind KindAt(int i) => _chambers[i].Kind;
        public ChamberSlot Slot(int i) => _chambers[i];
        internal ref ChamberSlot ChamberRef(int i) => ref _chambers[i];
        public void DebugChamber(RoundKind kind = RoundKind.Good) { ref var c = ref _chambers[Clamp(FiringChamber, 0, _chambers.Length - 1)]; c.State = Chamber.Live; c.Kind = kind; c.Stuck = false; }
        /// <summary>A round put straight into a chamber by hand (a revolver's, a break action's, a single-shot's); false if it's taken.</summary>
        public bool LoadChamber(int i, RoundKind kind = RoundKind.Good) { if (!_chambers[i].Empty) return false; _chambers[i] = new ChamberSlot { State = Chamber.Live, Kind = kind }; return true; }
        /// <summary>A chamber emptied out (a star or rod pushing the case out, a hand plucking it): true if anything came out.</summary>
        public bool EjectChamber(int i, double speed = 0)
        {
            var c = _chambers[i]; if (c.Empty) return false;
            if (c.Stuck && speed > 0) return false;
            _chambers[i] = default; Ejected(c.State == Chamber.Live, c.Kind, speed); return true;
        }

        public FeedKind FeedKind => Feed?.Kind ?? (_chambers.Length > 1 ? FeedKind.Cylinder : FeedKind.SingleShot);
        public int MagRounds => Feed?.Count ?? 0;
        public bool MagSeated => Feed != null && Feed.Seated;
        public int MagCapacity => Feed?.Capacity ?? 0;
        public void SetMagazine(int rounds, IList<RoundKind> kinds, MagKind fault) { if (Feed == null) return; Feed.Set(rounds, kinds, fault); Feed.Seated = true; }
        public int TakeMagazine()
        {
            if (Feed == null || !Feed.Detachable) return Feed?.Count ?? 0;
            Feed.Seated = false;
            var back = Breech?.OffWithMagazine(); if (back.HasValue) Feed.Rounds.Add(back.Value);
            if (Feed is Belt belt && belt.Positioned) belt.Positioned = false;
            return Feed.Count;
        }
        public List<RoundKind> KindsNow() => Feed != null ? new List<RoundKind>(Feed.Rounds) : new List<RoundKind>();
        /// <summary>Whether the feed may give a round to the breech now (a weak spring's slow rise, a belt not yet advanced): true by default.</summary>
        protected internal virtual bool FeedMayGive() => true;

        // ---- the shot
        public int ShotsFired { get; protected set; }
        public int DryFires, LightStrikes, OutOfBatteryClicks, Ejections, ChamberedCount, FedFromMag, HandsKnocked, RoundsDropped, CasesStuck, Duds, Hangfires;
        /// <summary>(2026-11-30: "make sure both the 1911 and m16 are completely done") the stoppages of a bad magazine, a slow stroke, a slow primer opened, a worn claw.</summary>
        public int SpringMisses, DoubleFeeds, Stovepipes, HangsOpened, CasesPushedOut, ExtractorSlips;
        /// <summary>
        /// The worn parts DIAGNOSE puts in (WeaponDef.Wear): a weapon reads the scales in its own springs and gas (Body.Spring's scale, GasDrive's) and the
        /// disconnector in its own trigger group; the extractor is the breech's (BreechFeed). 1 and false: as new.
        /// </summary>
        public double WearSpring = 1, WearGas = 1, WearHammer = 1; public bool WearDisconnector, WearExtractor;
        /// <summary>A slow primer struck and not yet gone off.</summary>
        public bool Hanging => _hanging;
        public int LastBarrel { get; private set; }
        Barrel Last => _barrels[Clamp(LastBarrel, 0, _barrels.Count - 1)];
        public double TimeSinceShot => Last.SinceShot;
        public double BulletSpeed => Last.BulletSpeed;
        public double BulletX => Last.BulletX;
        public double ChamberPressure => Last.Pressure;
        public double MuzzleVelocity => _barrels[0].Round.MuzzleVelocity;
        public Cartridge Round => _barrels[0].Round;
        /// <summary>A light charge gives this share of the gas; a slow primer fires this long after the strike, s.</summary>
        public double WeakGas = 0.42, HangDelay = 1.5;
        bool _hanging; double _hangAt; int _hangChamber;

        // ---- parts out
        public bool Has(string key) => key == null || !_missing.Contains(key);
        public void SetPartPresent(string key, bool present) { if (key == null) return; if (present) _missing.Remove(key); else { _missing.Add(key); if (!_partOrder.Contains(key)) _partOrder.Add(key); } }
        public bool PartPresent(string key) => Has(key);
        public string Missing()
        {
            var sb = new StringBuilder();
            foreach (var k in _partOrder) if (_missing.Contains(k)) { if (sb.Length > 0) sb.Append(", "); sb.Append(k); }
            return sb.ToString();
        }

        // ---- events
        public event Action OnShot, OnBulletExit, OnDry, OnFeedStart, OnChambered;
        public event Action<bool> OnEject;
        public event Action<string, double, MemberEnd> OnImpact;
        public event Action<string> OnCaught;
        /// <summary>A strike: the striker's id and speed (whether or not anything fired).</summary>
        public event Action<string, double> OnStrike;
        /// <summary>A round dropped out through an empty well; a case left in the chamber with its rim torn off.</summary>
        public event Action OnRoundDropped, OnCaseStuck, OnHangFire;
        /// <summary>A weak magazine spring's round missed; a double feed; a case stood up in the port, and fallen free; a slow primer's round drawn out before it went; a
        /// case pushed out of the chamber from the muzzle.</summary>
        public event Action OnMisfeed, OnDoubleFeed, OnStovepipe, OnStovepipeCleared, OnHangOpened, OnCasePushedOut;
        /// <summary>
        /// (2026-11-30: "have the A3 lower by default and the A2 one on the kit tray") An action built to take another's place (a weapon whose action changes with a part
        /// fitted to it: the M16's lowers): whoever listens to that one listens to this one from now on (the rifle, the sounds, MEASURE, the replay).
        /// </summary>
        public virtual void TakeListeners(ActionSim from)
        {
            OnShot = from.OnShot; OnBulletExit = from.OnBulletExit; OnDry = from.OnDry; OnFeedStart = from.OnFeedStart; OnChambered = from.OnChambered; OnEject = from.OnEject;
            OnImpact = from.OnImpact; OnCaught = from.OnCaught; OnStrike = from.OnStrike; OnRoundDropped = from.OnRoundDropped; OnCaseStuck = from.OnCaseStuck; OnHangFire = from.OnHangFire;
            OnMisfeed = from.OnMisfeed; OnDoubleFeed = from.OnDoubleFeed; OnStovepipe = from.OnStovepipe; OnStovepipeCleared = from.OnStovepipeCleared; OnHangOpened = from.OnHangOpened; OnCasePushedOut = from.OnCasePushedOut;
            ContactHit = from.ContactHit;
        }

        // the breech's calls back
        internal void Extracted(bool live) { if (_hanging && live) { _hanging = false; HangsOpened++; OnHangOpened?.Invoke(); } }
        internal void Misfed() { SpringMisses++; OnMisfeed?.Invoke(); }
        internal void DoubleFed() { DoubleFeeds++; OnDoubleFeed?.Invoke(); }
        internal void Stovepiped() { Stovepipes++; OnStovepipe?.Invoke(); }
        internal void StoveCleared(RoundKind kind, double speed) { OnStovepipeCleared?.Invoke(); Ejected(false, kind, speed); }
        /// <summary>A fired case pushed out of the chamber from the muzzle (a rod down the bore with the breech open, or the barrel out and the case tapped out of it: open).
        /// True if one went.</summary>
        public bool PushOutCase(int i = 0, bool open = false)
        {
            if (i < 0 || i >= _chambers.Length || _chambers[i].State != Chamber.Spent || (!open && Breech != null && Breech.Chamber == i && Breech.Bolt.X < Breech.ExtractAt)) return false;
            _chambers[i] = default; CasesPushedOut++; OnCasePushedOut?.Invoke(); return true;
        }
        /// <summary>A chamber emptied without a throw (a lesson's start: the round taken out by hand).</summary>
        public void ClearChamber(int i = 0) { if (i >= 0 && i < _chambers.Length) _chambers[i] = default; if (Breech != null) Breech.Clear(); }
        /// <summary>(a clearing drill's start) A fired case stood up in the port and the breech stopped on it, as a slow stroke leaves it.</summary>
        public void SetStovepipe()
        {
            if (Breech == null || double.IsNaN(Breech.StovepipeAt)) return;
            int i = Breech.Chamber; _chambers[i] = default; Breech.Clear(); Breech.Stovepipe = true; Breech.StoveKind = RoundKind.Good; Stovepipes++;
            Breech.Bolt.X = Math.Max(Breech.Bolt.X, Breech.StovepipeAt); Breech.Bolt.V = 0; Pose(); _mainWas = Breech.Bolt.X;
        }
        internal void Ejected(bool live, RoundKind kind, double speed) { Ejections++; LastEjectSpeed = speed; OnEject?.Invoke(live); }
        internal void Chambered() { ChamberedCount++; OnChambered?.Invoke(); }
        internal void FeedStarted() { FedFromMag++; OnFeedStart?.Invoke(); }
        internal void Dropped(RoundKind k) { RoundsDropped++; OnRoundDropped?.Invoke(); }
        internal void CaseTorn() { CasesStuck++; OnCaseStuck?.Invoke(); }
        public double LastEjectSpeed;

        // ======================================================================== running
        public void Advance(double dt)
        {
            if (!_built) throw new InvalidOperationException(GetType().Name + ": Build() wasn't called");
            int guard = 0;
            while (dt > 1e-9 && guard++ < 200000)
            {
                double h = Fast() ? FastStep : SlowStep; if (h > dt) h = dt;
                Step(h); dt -= h;
            }
        }
        public double FastStep = 2e-5, SlowStep = 2e-4;
        /// <summary>Above these a body is "fast" and the step is short: m/s, rad/s.</summary>
        public double FastLinear = 0.8, FastAngular = 20;
        bool Fast()
        {
            foreach (var b in _barrels) if (b.SinceShot < 0.008) return true;
            foreach (var b in _bodies) if (Math.Abs(b.V) > (b.Kind == MemberKind.Linear ? FastLinear : FastAngular)) return true;
            return false;
        }

        /// <summary>The weapon's own logic before the parts move (a selector's effect, a burst cam's count, a trigger blocked by a safety): runs every step.</summary>
        protected virtual void BeforeStep(double h) { }
        /// <summary>After the parts have moved and every crossing was seen.</summary>
        protected virtual void AfterStep(double h) { }

        void Step(double h)
        {
            Time += h;
            for (int i = 0; i < _barrels.Count; i++) if (_barrels[i].Step(h)) { LastBarrel = i; OnBulletExit?.Invoke(); }
            if (Trigger != null) { double inp = Clamp01(TriggerInput); _finger.Holding = inp > 1e-3; _finger.Target = Trigger.Min + (Trigger.Max - Trigger.Min) * inp; }
            BeforeStep(h);
            foreach (var b in _bodies) b.Gone = !Has(b.Requires) || (b.Driver != null && b.Driver.Gone);
            Breech?.Floor();
            Solve(h);
            Crossings(h);
            if (_hanging && Time >= _hangAt)
            {
                _hanging = false;
                if (_chambers[_hangChamber].State == Chamber.Live && _chambers[_hangChamber].Kind == RoundKind.Hang && Locked(_hangChamber)) { Hangfires++; OnHangFire?.Invoke(); Fire(_hangChamber); }
            }
            AfterStep(h);
        }

        /// <summary>Whether a chamber is shut and locked for firing: true by default (a revolver's crane closed, a bolt turned down is the weapon's to say).</summary>
        protected virtual bool Locked(int chamber) => true;

        // ======================================================================== the solver
        List<Body> _roots, _order; double[] _m, _f, _v0, _fr; Row[] _rows; int _nRows;
        sealed class Row
        {
            public int A = -1, B = -1; public double Ja, Jb, Gap, Target, Lambda, Den, Vin, Lo, Hi = double.MaxValue; public double Bounce; public object Src; public MemberEnd End; public bool Impact;
        }
        public int SolverRounds = 12;

        /// <summary>Puts followers where their drivers' places say, and works out every body's ratio to its root.</summary>
        void Pose()
        {
            foreach (var b in _order)
            {
                if (b.Driver == null) { b.Ratio = 1; continue; }
                double x = b.Driver.X, s = b.Map.Slope(x);
                b.X = b.Map.At(x); b.Ratio = s * b.Driver.Ratio; b.V = b.Ratio * _roots[b.Root].V;
            }
        }

        void Solve(double h)
        {
            Pose();
            int n = _roots.Count;
            for (int i = 0; i < n; i++) { _m[i] = 0; _f[i] = 0; _fr[i] = 0; }
            foreach (var b in _bodies)
            {
                if (b.Gone) continue;
                double r = b.Ratio; int i = b.Root;
                _m[i] += b.Mass * r * r; _fr[i] += b.Friction * Math.Abs(r);
            }
            foreach (var b in _bodies) { if (b.Gone) continue; double f = b.SumForces(); _f[b.Root] += f * b.Ratio; }
            // ---- speeds from the forces, dry friction
            for (int i = 0; i < n; i++)
            {
                var root = _roots[i]; if (root.Gone || _m[i] <= 0) { root.V = 0; _v0[i] = 0; continue; }
                double v = root.V, f = _f[i], fr = _fr[i];
                if (Math.Abs(v) < 1e-7 && Math.Abs(f) <= fr) { root.V = 0; _v0[i] = 0; continue; }       // it stays: friction holds it
                double vn = v + f / _m[i] * h;
                if (fr > 0) { double dv = fr / _m[i] * h; double sgn = Math.Abs(v) > 1e-7 ? Math.Sign(v) : Math.Sign(vn); vn -= sgn * dv; if (Math.Sign(vn) != sgn && Math.Abs(v) > 1e-7) vn = 0; }
                root.V = vn; _v0[i] = vn;
            }
            foreach (var b in _bodies) b.VIn = b.Ratio * _v0[b.Root];
            // ---- what touches: limits, contacts, catches, as one-way constraints on the speeds
            _nRows = 0;
            foreach (var b in _bodies)
            {
                if (b.Gone) continue;
                double r = b.Ratio; if (Math.Abs(r) < 1e-12) continue;
                if (b.IsFollower)
                {
                    // a follower's own limits only bite where its curve would take it past them (a bolt handle's stop); a curve that stays inside them is left alone
                    double next = b.Map.At(b.Driver.X + b.Driver.V * h * 2);
                    if (next < b.Min - 1e-9) Limit(b, b.X - b.Min, r, MemberEnd.Min, b.BounceMin, h);
                    if (next > b.Max + 1e-9) Limit(b, b.Max - b.X, -r, MemberEnd.Max, b.BounceMax, h);
                    continue;
                }
                Limit(b, b.X - b.Min, r, MemberEnd.Min, b.BounceMin, h);
                Limit(b, b.Max - b.X, -r, MemberEnd.Max, b.BounceMax, h);
            }
            foreach (var c in _contacts)
            {
                if (c.A.Gone || c.B.Gone || (c.When != null && !c.When())) { c.Touching = false; continue; }
                double gap = c.Gap, sl = c.Map.Slope(c.A.X), sd = (int)c.Side;
                // g = side * (B - f(A)) for Above, side * (f(A) - B) for Below: dg/dA = -sd f'(A) rA, dg/dB = sd rB
                AddRow(c.A.Root, -sd * sl * c.A.Ratio, c.B.Root, sd * c.B.Ratio, gap, c.Bounce, h, c, MemberEnd.Min);
            }
            foreach (var k in _catches)
            {
                if (k.Body.Gone || k.Engaged == null || !k.Engaged()) { k.Armed = false; k.Holding = false; continue; }
                if (!k.Armed && k.Gap >= -k.Slack) k.Armed = true;       // the nose up in front of it (or as good as): it will hold
                if (!k.Armed) { k.Holding = false; continue; }
                AddRow(k.Body.Root, -k.Holds * k.Body.Ratio, -1, 0, k.Gap, 0, h, k, MemberEnd.Max);
            }
            // hands, as motors with a force limit
            int hands0 = _nRows;
            foreach (var b in _bodies)
            {
                var hd = b.Hand; if (hd == null || !hd.Holding || b.Gone || Math.Abs(b.Ratio) < 1e-12) continue;
                double den = b.Ratio * b.Ratio / _m[b.Root]; if (den <= 1e-18) continue;
                var w = _rows[_nRows++]; w.A = b.Root; w.Ja = b.Ratio; w.B = -1; w.Jb = 0; w.Den = den; w.Lambda = 0; w.Src = hd; w.Gap = 0; w.Impact = false;
                w.Target = hd.WantSpeed(b); w.Lo = -hd.PushMax * h; w.Hi = hd.PullMax * h; w.Vin = 0;
            }
            // ---- projected Gauss-Seidel on the speeds
            for (int it = 0; it < SolverRounds; it++)
                for (int j = 0; j < _nRows; j++)
                {
                    var w = _rows[j]; double vrel = Rel(w), dl = (w.Target - vrel) / w.Den, l0 = w.Lambda;
                    w.Lambda = Math.Min(w.Hi, Math.Max(w.Lo, l0 + dl)); dl = w.Lambda - l0; if (dl == 0) continue;
                    if (w.A >= 0) _roots[w.A].V += w.Ja * dl / _m[w.A];
                    if (w.B >= 0) _roots[w.B].V += w.Jb * dl / _m[w.B];
                }
            // ---- move
            for (int i = 0; i < n; i++) { var root = _roots[i]; if (!root.Gone) root.X += root.V * h; }
            Pose();
            // ---- what was struck or caught this step; and drift pushed back
            for (int j = 0; j < _nRows; j++)
            {
                var w = _rows[j];
                if (w.Src is Body lb)
                {
                    // one impact per arrival: the step after it lands, it's still closing on what it hit at what's left of its speed
                    if (w.Impact && w.Lambda > 0 && (Time - lb.HitAt[(int)w.End] > 0.001)) OnImpact?.Invoke(lb.Id, w.Vin, w.End);
                    if (w.Lambda > 0) lb.HitAt[(int)w.End] = Time;
                }
                else if (w.Src is Contact c) { bool was = c.Touching; c.Touching = w.Lambda > 0 || c.Gap < 1e-7; if (w.Impact && w.Lambda > 0 && !was) ContactHit?.Invoke(c.Id, w.Vin); }
                else if (w.Src is Catch k) { bool was = k.Holding; k.Holding = k.Gap < 1e-7; if (!was && k.Holding) { k.TimesCaught++; OnCaught?.Invoke(k.Id); } }
                else if (w.Src is HandDrive hd) { var hb = HandBody(hd); if (hb != null) hd.After(hb, w.Lambda / h, w.Lambda <= w.Lo + 1e-12 || w.Lambda >= w.Hi - 1e-12); }
            }
            Unpierce();
        }
        Body HandBody(HandDrive hd) { foreach (var b in _bodies) if (b.Hand == hd) return b; return null; }
        /// <summary>Two bodies met through a contact (its id, the closing speed).</summary>
        public event Action<string, double> ContactHit;

        void Limit(Body b, double gap, double j, MemberEnd end, double bounce, double h)
        {
            if (gap > Math.Abs(b.V) * h * 4 + 1e-6) return;
            AddRow(b.Root, j, -1, 0, gap, bounce, h, b, end);
        }
        void AddRow(int a, double ja, int bb, double jb, double gap, double bounce, double h, object src, MemberEnd end)
        {
            if (a == bb && a >= 0) { ja += jb; bb = -1; jb = 0; }
            double den = (a >= 0 ? ja * ja / _m[a] : 0) + (bb >= 0 ? jb * jb / _m[bb] : 0);
            if (den <= 1e-18) return;
            var w = _rows[_nRows++]; w.A = a; w.Ja = ja; w.B = bb; w.Jb = jb; w.Gap = gap; w.Den = den; w.Lambda = 0; w.Src = src; w.End = end; w.Bounce = bounce; w.Lo = 0; w.Hi = double.MaxValue;
            double vrel = Rel(w); w.Vin = -vrel;
            // closing on it: it may close the gap this step but not pass it. Reaching it this step and closing fast is an impact, at the speed it came in with:
            // it stops there, or bounces off with its share of that speed
            w.Impact = vrel < -0.05 && gap + vrel * h <= 1e-7;
            if (gap < -1e-7) w.Target = Math.Min(-gap / h * 0.2, 0.05);     // already past it (a part put back, a catch armed late): eased out
            else if (w.Impact && bounce > 0) w.Target = -bounce * vrel;
            else w.Target = gap > 1e-7 ? -gap / h : 0;
        }
        double Rel(Row w) => (w.A >= 0 ? w.Ja * _roots[w.A].V : 0) + (w.B >= 0 ? w.Jb * _roots[w.B].V : 0);
        /// <summary>Clamps what the speeds left past its limits (round-off) back onto them.</summary>
        void Unpierce()
        {
            foreach (var b in _roots)
            {
                if (b.X < b.Min - 1e-9) { b.X = b.Min; if (b.V < 0) b.V = 0; }
                if (b.X > b.Max + 1e-9) { b.X = b.Max; if (b.V > 0) b.V = 0; }
            }
            Pose();
        }

        // ======================================================================== crossings: gates, strikers, the breech
        double _mainWas = double.NaN;
        void Crossings(double h)
        {
            foreach (var g in _gates)
            {
                double a = g.Was, b = g.Body.X; g.Was = b;
                if (g.Body.Gone || (g.When != null && !g.When())) continue;
                bool up = a < g.At && b >= g.At, down = a > g.At && b <= g.At;
                if ((g.Dir >= 0 && up) || (g.Dir <= 0 && down)) g.Crossed(Speed(g.Body, a, b, h));
            }
            foreach (var s in _strikers)
            {
                double a = s.Was, b = s.Body.X; s.Was = b;
                if (s.Body.Gone || !Has(s.Needs)) continue;
                // (a body stopped on a limit at its striking place comes to rest within the solver's 1e-7 of it)
                const double tol = 1e-6;
                bool crossed = s.Dir > 0 ? a < s.At - tol && b >= s.At - tol : a > s.At + tol && b <= s.At + tol;
                if (!crossed) continue;
                double speed = Speed(s.Body, a, b, h); s.LastSpeed = speed; OnStrike?.Invoke(s.Id, speed);
                int ch = s.ChamberOf != null ? s.ChamberOf() : FiringChamber;
                StruckChamber(s, ch, speed);
            }
            if (Breech != null && !Breech.Bolt.Gone)
            {
                double a = double.IsNaN(_mainWas) ? Breech.Bolt.X : _mainWas, b = Breech.Bolt.X; _mainWas = b;
                Breech.Cross(this, a, b, Speed(Breech.Bolt, a, b, h));
            }
        }
        /// <summary>
        /// How fast a body crossed a place this step: the speed it came into the step with, if it was going that way (a striker stopped on its limit at the very
        /// place it strikes covers only part of a step's way, and its distance over the step would make it slow), else its way over the step.
        /// </summary>
        static double Speed(Body body, double a, double b, double h)
        {
            double moved = Math.Abs(b - a) / h;
            return Math.Sign(body.VIn) == Math.Sign(b - a) ? Math.Max(moved, Math.Abs(body.VIn)) : moved;
        }

        void StruckChamber(Striker s, int ch, double speed)
        {
            bool can = s.CanFire == null || s.CanFire();
            if (ch < 0 || ch >= _chambers.Length) { if (speed > s.ClickSpeed) { DryFires++; OnDry?.Invoke(); } return; }
            ref var c = ref _chambers[ch];
            if (!can) { if (speed > s.ClickSpeed) { OutOfBatteryClicks++; OnDry?.Invoke(); } return; }
            if (c.State == Chamber.Live && speed >= s.MinSpeed)
            {
                if (c.Kind == RoundKind.Dud) { LightStrikes++; Duds++; OnDry?.Invoke(); }
                else if (c.Kind == RoundKind.Hang) { if (!_hanging) { _hanging = true; _hangAt = Time + HangDelay; _hangChamber = ch; } OnDry?.Invoke(); }
                else Fire(ch);
            }
            else if (speed > s.ClickSpeed) { if (c.State == Chamber.Live) LightStrikes++; else DryFires++; OnDry?.Invoke(); }
        }

        /// <summary>The round in a chamber goes off: through its barrel, with its kind's gas.</summary>
        protected void Fire(int chamber)
        {
            ref var c = ref _chambers[chamber];
            double gas = c.Kind == RoundKind.Weak ? WeakGas : 1;
            bool stuck = c.Kind == RoundKind.Stuck;
            c.State = Chamber.Spent; c.Kind = stuck ? RoundKind.Stuck : RoundKind.Good; c.Stuck = stuck;
            int bi = Clamp(BarrelOf(chamber), 0, _barrels.Count - 1); _barrels[bi].Fire(gas); LastBarrel = bi;
            ShotsFired++; OnShot?.Invoke();
        }

        // ======================================================================== the shot's drives
        /// <summary>
        /// Gas on a piston or carrier, N, a fast sin2 rise over rise and an exponential fall over fall, integrating to impulse (N s), starting delay after the bullet
        /// passes the port (the AKM's GasForce, for any gas gun). Only while present() (the gas tube, the piston, the regulator open); scale() for a regulator setting
        /// or worn rings.
        /// </summary>
        protected Func<double> GasDrive(Barrel barrel, double impulse, double rise, double fall, double delay = 0.0009, Func<bool> present = null, Func<double> scale = null)
        {
            double peak = impulse / (rise / 2 + fall);
            return () =>
            {
                if (present != null && !present()) return 0;
                double t = barrel.SinceShot - barrel.PortTime - delay; if (t <= 0 || t > 0.03) return 0;
                double f = t < rise ? peak * Math.Pow(Math.Sin(Math.PI * t / (2 * rise)), 2) : peak * Math.Exp(-(t - rise) / fall);
                return f * barrel.ShotGas * (scale != null ? scale() : 1);
            };
        }

        /// <summary>
        /// What the shot pushes back on the breech, N (Barrel.BreechForce), times share(): 1 for a straight blowback bolt; for a locked breech, what reaches the part
        /// the drive is on (0 while locked to the frame, 1 once free). Put on a recoiling barrel it is short and long recoil's drive; on a bolt, blowback's.
        /// </summary>
        protected Func<double> BreechDrive(Barrel barrel, Func<double> share = null) =>
            () => { double f = barrel.BreechForce(barrel.SinceShot); return f == 0 ? 0 : f * (share != null ? share() : 1); };

        // ======================================================================== whole state
        sealed class State
        {
            public double Time, Input; public int Mode, Shots, LastBarrel; public double[] X, V, Target; public bool[] Holding, Armed, Touch; public ChamberSlot[] Chambers;
            public double[] Since, Bullet, Gas; public BreechFeed Breech; public List<RoundKind> Rounds; public bool Seated, Positioned; public MagKind Fault; public string[] Missing;
            public bool Hanging; public double HangAt; public int HangChamber; public object Extra;
        }
        public object Snapshot()
        {
            int n = _bodies.Count;
            var s = new State
            {
                Time = Time, Input = TriggerInput, Mode = Mode, Shots = ShotsFired, LastBarrel = LastBarrel, X = new double[n], V = new double[n], Target = new double[n], Holding = new bool[n],
                Armed = new bool[_catches.Count], Touch = new bool[_contacts.Count], Chambers = (ChamberSlot[])_chambers.Clone(),
                Since = new double[_barrels.Count], Bullet = new double[_barrels.Count], Gas = new double[_barrels.Count], Breech = Breech?.Clone(),
                Rounds = Feed != null ? new List<RoundKind>(Feed.Rounds) : null, Seated = Feed != null && Feed.Seated, Positioned = Feed is Belt bt && bt.Positioned, Fault = Feed?.Fault ?? MagKind.Good,
                Missing = new List<string>(_missing).ToArray(), Hanging = _hanging, HangAt = _hangAt, HangChamber = _hangChamber, Extra = SaveExtra(),
            };
            for (int i = 0; i < n; i++) { var b = _bodies[i]; s.X[i] = b.X; s.V[i] = b.V; if (b.Hand != null) { s.Holding[i] = b.Hand.Holding; s.Target[i] = b.Hand.Target; } }
            for (int i = 0; i < _catches.Count; i++) s.Armed[i] = _catches[i].Armed;
            for (int i = 0; i < _contacts.Count; i++) s.Touch[i] = _contacts[i].Touching;
            for (int i = 0; i < _barrels.Count; i++) { s.Since[i] = _barrels[i].SinceShot; s.Bullet[i] = _barrels[i].BulletX; s.Gas[i] = _barrels[i].ShotGas; }
            return s;
        }
        public void Restore(object snapshot)
        {
            if (!(snapshot is State s)) throw new ArgumentException("not a snapshot of this kind of action");
            Time = s.Time; TriggerInput = s.Input; Mode = s.Mode; ShotsFired = s.Shots; LastBarrel = s.LastBarrel;
            for (int i = 0; i < _bodies.Count; i++) { var b = _bodies[i]; b.X = s.X[i]; b.V = s.V[i]; if (b.Hand != null && b.Hand != _finger) { b.Hand.Holding = s.Holding[i]; b.Hand.Target = s.Target[i]; } }
            for (int i = 0; i < _catches.Count; i++) _catches[i].Armed = s.Armed[i];
            for (int i = 0; i < _contacts.Count; i++) _contacts[i].Touching = s.Touch[i];
            _chambers = (ChamberSlot[])s.Chambers.Clone();
            for (int i = 0; i < _barrels.Count; i++) { _barrels[i].SinceShot = s.Since[i]; _barrels[i].BulletX = s.Bullet[i]; _barrels[i].ShotGas = s.Gas[i]; }
            if (Breech != null && s.Breech != null) Breech.CopyFrom(s.Breech);
            if (Feed != null && s.Rounds != null) { Feed.Rounds.Clear(); Feed.Rounds.AddRange(s.Rounds); Feed.Seated = s.Seated; Feed.Fault = s.Fault; if (Feed is Belt bt) bt.Positioned = s.Positioned; }
            _missing.Clear(); foreach (var m in s.Missing) _missing.Add(m);
            _hanging = s.Hanging; _hangAt = s.HangAt; _hangChamber = s.HangChamber; LoadExtra(s.Extra);
            Pose(); foreach (var g in _gates) g.Was = g.Body.X; foreach (var k in _strikers) k.Was = k.Body.X; _mainWas = Breech != null ? Breech.Bolt.X : double.NaN;
        }
        /// <summary>The weapon's own state beyond the parts (a burst cam's count): saved and put back with the rest.</summary>
        protected virtual object SaveExtra() => null;
        protected virtual void LoadExtra(object extra) { }

        /// <summary>Home, at rest: every body at its rest place (RestAt, by default its Min), no speeds, the chambers and the breech's round cleared, on the first mode.</summary>
        public virtual void AtRest()
        {
            foreach (var b in _bodies) { if (!b.IsFollower) b.X = RestAt(b); b.V = 0; if (b.Hand != null && b.Hand != _finger) b.Hand.Holding = false; }
            for (int i = 0; i < _chambers.Length; i++) _chambers[i] = default;
            Breech?.Clear(); Mode = 0; _hanging = false;
            foreach (var k in _catches) { k.Armed = false; k.Holding = false; }
            Pose(); foreach (var g in _gates) g.Was = g.Body.X; foreach (var s in _strikers) s.Was = s.Body.X; _mainWas = Breech != null ? Breech.Bolt.X : double.NaN;
        }
        /// <summary>
        /// (2026-11-30, for a weapon's replay: ActionInstruments.Show) A recorded frame put on the action without running it: every free body at x's place with v's speed,
        /// the firing chamber so, and the followers posed from them. Snapshot and Restore put the action back after.
        /// </summary>
        protected void ShowBodies(Func<Body, double> x, Func<Body, double> v, Chamber chamber, RoundKind kind = RoundKind.Good)
        {
            foreach (var b in _bodies) if (!b.IsFollower) { b.X = x(b); b.V = v(b); }
            ref var c = ref _chambers[Clamp(FiringChamber, 0, _chambers.Length - 1)]; c.State = chamber; c.Kind = kind; c.Stuck = false;
            Pose();
        }
        /// <summary>Where a free body rests (a cocked hammer rests at its sear, not at its stop).</summary>
        protected virtual double RestAt(Body b) => b.Min;

        static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}

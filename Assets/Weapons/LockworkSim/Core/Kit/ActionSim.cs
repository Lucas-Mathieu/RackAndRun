using System;
using System.Collections.Generic;
using System.Text;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// Mécanisme d'arme assemblé à partir des pièces du kit et simulé d'un bloc : corps avec masse, ressorts et butées, suiveurs sur cames,
    /// contacts, arrêts, déclencheurs de position, percuteurs, culasse qui alimente, extrait et éjecte, et forces du tir (gaz, culasse
    /// non calée, recul). Aucune animation scriptée : le cycle, sa cadence et une manœuvre lente à la main découlent des pièces.
    /// Une arme en hérite, crée ses pièces dans son constructeur (Add, Contact, Catch, Gate, Strike, Breech...) puis appelle Build().
    /// Elle ne surcharge que ce qui lui est propre : logique du sélecteur, compteur de rafale, indexation d'un barillet.
    /// À chaque pas, les forces donnent les accélérations ; butées, contacts et arrêts sont ensuite résolus comme contraintes unilatérales
    /// sur les vitesses (Gauss-Seidel projeté), pour que les pièces en contact bougent ensemble ; puis les corps avancent et l'on regarde
    /// ce qui a été franchi. Pas de 20 µs quand une pièce va vite ou qu'un tir est en cours, 200 µs sinon.
    /// </summary>
    public abstract class ActionSim : IMechanism
    {
        // Pièces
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
        /// <summary>Ce qui frappe l'amorce (chien, percuteur) : OnStrike désigne l'un d'eux, pas un corps.</summary>
        public IReadOnlyList<Striker> Strikers => _strikers;
        public IReadOnlyList<Barrel> Barrels => _barrels;
        public BreechFeed Breech { get; private set; }
        public Feed Feed { get; protected set; }
        /// <summary>Corps dont la course donne S (porte-culasse, glissière, pompe) ; null sur un revolver ou une arme à bascule.</summary>
        public Body Main { get; protected set; }
        /// <summary>Détente : corps mené par le doigt, avec son propre ressort et ce qui appuie dessus.</summary>
        public Body Trigger { get; private set; }

        public abstract ActionTraits Traits { get; }

        // Construction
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
        /// Fait d'un corps la détente, tirée vers Min + TriggerInput (Max - Min) par un doigt de force fingerForce (N sur la queue de détente,
        /// ou N m). Le doigt ne fait que tirer : c'est le ressort de détente qui la ramène.
        /// </summary>
        protected Body TriggerOn(Body t, double fingerForce)
        {
            Trigger = t; _finger = new HandDrive(0, fingerForce) { TearSpeed = 1e9, Rate = 300, MaxSpeed = 0.5 }; t.Hand = _finger; return t;
        }
        HandDrive _finger;
        /// <summary>Main capable de manœuvrer ce corps (levier d'armement, glissière, pompe, chien...).</summary>
        protected HandDrive Handle(Body b, double pushMax, double pullMax) { var h = new HandDrive(pushMax, pullMax); b.Hand = h; h.Knocked += () => HandsKnocked++; return h; }
        // Déclare une pièce amovible (nom côté arme) pour que Missing() la liste dans cet ordre.
        protected void Part(string key) { if (!_partOrder.Contains(key)) _partOrder.Add(key); }

        /// <summary>Termine la construction : vérifie les pièces et prépare le solveur.</summary>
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

        // État lu par le jeu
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
        /// <summary>
        /// Aucun tir possible : par défaut, sélecteur sur SAFE. Une arme avec une sûreté manuelle ou de poignée ajoute la sienne.
        /// </summary>
        public virtual bool Safe => CurrentMode.Kind == FireModeKind.Safe;

        // Munitions
        /// <summary>Chambre servie par le percuteur (celle sous le chien d'un revolver) ; 0 par défaut.</summary>
        public virtual int FiringChamber => 0;
        /// <summary>Canon par lequel tire une chambre.</summary>
        public virtual int BarrelOf(int chamber) => Math.Min(chamber, _barrels.Count - 1);
        public Chamber Chamber => _chambers[Clamp(FiringChamber, 0, _chambers.Length - 1)].State;
        public int ChamberCount => _chambers.Length;
        public Chamber ChamberAt(int i) => _chambers[i].State;
        public RoundKind KindAt(int i) => _chambers[i].Kind;
        public ChamberSlot Slot(int i) => _chambers[i];
        internal ref ChamberSlot ChamberRef(int i) => ref _chambers[i];
        public void DebugChamber(RoundKind kind = RoundKind.Good) { ref var c = ref _chambers[Clamp(FiringChamber, 0, _chambers.Length - 1)]; c.State = Chamber.Live; c.Kind = kind; c.Stuck = false; }
        /// <summary>Cartouche mise à la main dans une chambre (revolver, bascule, arme à un coup) ; false si elle est occupée.</summary>
        public bool LoadChamber(int i, RoundKind kind = RoundKind.Good) { if (!_chambers[i].Empty) return false; _chambers[i] = new ChamberSlot { State = Chamber.Live, Kind = kind }; return true; }
        /// <summary>
        /// Vide une chambre (étoile, baguette ou main) ; true si quelque chose est sorti.
        /// Une douille gonflée ne sort pas avec de la vitesse.
        /// </summary>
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
        // L'alimentation peut-elle donner une cartouche maintenant (bande pas encore avancée...) : vrai par défaut.
        protected internal virtual bool FeedMayGive() => true;

        // Tir
        public int ShotsFired { get; protected set; }
        public int DryFires, LightStrikes, OutOfBatteryClicks, Ejections, ChamberedCount, FedFromMag, HandsKnocked, RoundsDropped, CasesStuck, Duds, Hangfires;
        // Incidents : ressort de chargeur faible, double alimentation, cheminée, long feu ouvert, douille chassée, griffe d'extracteur qui glisse.
        public int SpringMisses, DoubleFeeds, Stovepipes, HangsOpened, CasesPushedOut, ExtractorSlips;
        /// <summary>
        /// Usure des pièces (WeaponDef.Wear) : l'arme applique ces facteurs à ses ressorts et à ses gaz, et le déconnecteur à son
        /// mécanisme de détente ; l'extracteur est géré par BreechFeed. 1 et false : état neuf.
        /// </summary>
        public double WearSpring = 1, WearGas = 1, WearHammer = 1; public bool WearDisconnector, WearExtractor;
        /// <summary>Amorce lente frappée, coup pas encore parti.</summary>
        public bool Hanging => _hanging;
        public int LastBarrel { get; private set; }
        Barrel Last => _barrels[Clamp(LastBarrel, 0, _barrels.Count - 1)];
        public double TimeSinceShot => Last.SinceShot;
        public double BulletSpeed => Last.BulletSpeed;
        public double BulletX => Last.BulletX;
        public double ChamberPressure => Last.Pressure;
        public double MuzzleVelocity => _barrels[0].Round.MuzzleVelocity;
        public Cartridge Round => _barrels[0].Round;
        /// <summary>Part des gaz d'une charge faible ; délai de départ d'une amorce lente après la frappe, s.</summary>
        public double WeakGas = 0.42, HangDelay = 1.5;
        bool _hanging; double _hangAt; int _hangChamber;

        // Pièces retirées
        public bool Has(string key) => key == null || !_missing.Contains(key);
        public void SetPartPresent(string key, bool present) { if (key == null) return; if (present) _missing.Remove(key); else { _missing.Add(key); if (!_partOrder.Contains(key)) _partOrder.Add(key); } }
        public bool PartPresent(string key) => Has(key);
        public string Missing()
        {
            var sb = new StringBuilder();
            foreach (var k in _partOrder) if (_missing.Contains(k)) { if (sb.Length > 0) sb.Append(", "); sb.Append(k); }
            return sb.ToString();
        }

        // Événements
        public event Action OnShot, OnBulletExit, OnDry, OnFeedStart, OnChambered;
        public event Action<bool> OnEject;
        public event Action<string, double, MemberEnd> OnImpact;
        public event Action<string> OnCaught;
        /// <summary>Frappe : id du percuteur et vitesse (qu'un coup parte ou non).</summary>
        public event Action<string, double> OnStrike;
        /// <summary>Cartouche tombée par un puits vide ; douille restée en chambre, bourrelet arraché ; long feu parti.</summary>
        public event Action OnRoundDropped, OnCaseStuck, OnHangFire;
        /// <summary>
        /// Cartouche ratée par un ressort faible ; double alimentation ; cheminée, puis dégagée ; cartouche à amorce lente extraite avant
        /// le départ ; douille chassée de la chambre par la bouche.
        /// </summary>
        public event Action OnMisfeed, OnDoubleFeed, OnStovepipe, OnStovepipeCleared, OnHangOpened, OnCasePushedOut;
        /// <summary>
        /// Mécanisme qui en remplace un autre (arme dont le mécanisme change avec une pièce, comme les carcasses inférieures du M16) :
        /// reprend tous les abonnés de l'ancien.
        /// </summary>
        public virtual void TakeListeners(ActionSim from)
        {
            OnShot = from.OnShot; OnBulletExit = from.OnBulletExit; OnDry = from.OnDry; OnFeedStart = from.OnFeedStart; OnChambered = from.OnChambered; OnEject = from.OnEject;
            OnImpact = from.OnImpact; OnCaught = from.OnCaught; OnStrike = from.OnStrike; OnRoundDropped = from.OnRoundDropped; OnCaseStuck = from.OnCaseStuck; OnHangFire = from.OnHangFire;
            OnMisfeed = from.OnMisfeed; OnDoubleFeed = from.OnDoubleFeed; OnStovepipe = from.OnStovepipe; OnStovepipeCleared = from.OnStovepipeCleared; OnHangOpened = from.OnHangOpened; OnCasePushedOut = from.OnCasePushedOut;
            ContactHit = from.ContactHit;
        }

        // Rappels de la culasse
        internal void Extracted(bool live) { if (_hanging && live) { _hanging = false; HangsOpened++; OnHangOpened?.Invoke(); } }
        internal void Misfed() { SpringMisses++; OnMisfeed?.Invoke(); }
        internal void DoubleFed() { DoubleFeeds++; OnDoubleFeed?.Invoke(); }
        internal void Stovepiped() { Stovepipes++; OnStovepipe?.Invoke(); }
        internal void StoveCleared(RoundKind kind, double speed) { OnStovepipeCleared?.Invoke(); Ejected(false, kind, speed); }
        /// <summary>
        /// Chasse une douille tirée de la chambre par la bouche (baguette dans l'âme culasse ouverte, ou canon démonté : open).
        /// True si elle est sortie.
        /// </summary>
        public bool PushOutCase(int i = 0, bool open = false)
        {
            if (i < 0 || i >= _chambers.Length || _chambers[i].State != Chamber.Spent || (!open && Breech != null && Breech.Chamber == i && Breech.Bolt.X < Breech.ExtractAt)) return false;
            _chambers[i] = default; CasesPushedOut++; OnCasePushedOut?.Invoke(); return true;
        }
        /// <summary>Vide une chambre sans éjection (cartouche retirée à la main).</summary>
        public void ClearChamber(int i = 0) { if (i >= 0 && i < _chambers.Length) _chambers[i] = default; if (Breech != null) Breech.Clear(); }
        /// <summary>
        /// Met en place une cheminée : douille dressée dans la fenêtre, culasse arrêtée dessus, comme après une course trop lente.
        /// </summary>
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

        // Simulation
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
        /// <summary>Au-delà de ces vitesses (m/s, rad/s), un corps est « rapide » et le pas devient court.</summary>
        public double FastLinear = 0.8, FastAngular = 20;
        bool Fast()
        {
            foreach (var b in _barrels) if (b.SinceShot < 0.008) return true;
            foreach (var b in _bodies) if (Math.Abs(b.V) > (b.Kind == MemberKind.Linear ? FastLinear : FastAngular)) return true;
            return false;
        }

        /// <summary>
        /// Logique propre à l'arme avant le mouvement des pièces (sélecteur, rafale, détente bloquée par une sûreté), à chaque pas.
        /// </summary>
        protected virtual void BeforeStep(double h) { }
        /// <summary>Après le mouvement des pièces et le traitement des franchissements.</summary>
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

        /// <summary>Chambre fermée et verrouillée pour le tir : vrai par défaut, c'est à l'arme de préciser.</summary>
        protected virtual bool Locked(int chamber) => true;

        // Solveur
        List<Body> _roots, _order; double[] _m, _f, _v0, _fr; Row[] _rows; int _nRows;
        sealed class Row
        {
            public int A = -1, B = -1; public double Ja, Jb, Gap, Target, Lambda, Den, Vin, Lo, Hi = double.MaxValue; public double Bounce; public object Src; public MemberEnd End; public bool Impact;
        }
        public int SolverRounds = 12;

        // Place les suiveurs selon leur entraîneur et calcule le rapport de chaque corps à sa racine.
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
            // Vitesses à partir des forces, avec frottement sec
            for (int i = 0; i < n; i++)
            {
                var root = _roots[i]; if (root.Gone || _m[i] <= 0) { root.V = 0; _v0[i] = 0; continue; }
                double v = root.V, f = _f[i], fr = _fr[i];
                if (Math.Abs(v) < 1e-7 && Math.Abs(f) <= fr) { root.V = 0; _v0[i] = 0; continue; }       // le frottement le retient
                double vn = v + f / _m[i] * h;
                if (fr > 0) { double dv = fr / _m[i] * h; double sgn = Math.Abs(v) > 1e-7 ? Math.Sign(v) : Math.Sign(vn); vn -= sgn * dv; if (Math.Sign(vn) != sgn && Math.Abs(v) > 1e-7) vn = 0; }
                root.V = vn; _v0[i] = vn;
            }
            foreach (var b in _bodies) b.VIn = b.Ratio * _v0[b.Root];
            // Butées, contacts et arrêts, comme contraintes unilatérales sur les vitesses
            _nRows = 0;
            foreach (var b in _bodies)
            {
                if (b.Gone) continue;
                double r = b.Ratio; if (Math.Abs(r) < 1e-12) continue;
                if (b.IsFollower)
                {
                    // Les butées d'un suiveur n'agissent que si sa courbe l'emmènerait au-delà ; sinon on le laisse faire.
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
                // g = side * (B - f(A)) pour Above, side * (f(A) - B) pour Below : dg/dA = -sd f'(A) rA, dg/dB = sd rB
                AddRow(c.A.Root, -sd * sl * c.A.Ratio, c.B.Root, sd * c.B.Ratio, gap, c.Bounce, h, c, MemberEnd.Min);
            }
            foreach (var k in _catches)
            {
                if (k.Body.Gone || k.Engaged == null || !k.Engaged()) { k.Armed = false; k.Holding = false; continue; }
                if (!k.Armed && k.Gap >= -k.Slack) k.Armed = true;       // bec levé devant le corps (ou presque) : il retiendra
                if (!k.Armed) { k.Holding = false; continue; }
                AddRow(k.Body.Root, -k.Holds * k.Body.Ratio, -1, 0, k.Gap, 0, h, k, MemberEnd.Max);
            }
            // Mains, vues comme des moteurs à force limitée
            int hands0 = _nRows;
            foreach (var b in _bodies)
            {
                var hd = b.Hand; if (hd == null || !hd.Holding || b.Gone || Math.Abs(b.Ratio) < 1e-12) continue;
                double den = b.Ratio * b.Ratio / _m[b.Root]; if (den <= 1e-18) continue;
                var w = _rows[_nRows++]; w.A = b.Root; w.Ja = b.Ratio; w.B = -1; w.Jb = 0; w.Den = den; w.Lambda = 0; w.Src = hd; w.Gap = 0; w.Impact = false;
                w.Target = hd.WantSpeed(b); w.Lo = -hd.PushMax * h; w.Hi = hd.PullMax * h; w.Vin = 0;
            }
            // Gauss-Seidel projeté sur les vitesses
            for (int it = 0; it < SolverRounds; it++)
                for (int j = 0; j < _nRows; j++)
                {
                    var w = _rows[j]; double vrel = Rel(w), dl = (w.Target - vrel) / w.Den, l0 = w.Lambda;
                    w.Lambda = Math.Min(w.Hi, Math.Max(w.Lo, l0 + dl)); dl = w.Lambda - l0; if (dl == 0) continue;
                    if (w.A >= 0) _roots[w.A].V += w.Ja * dl / _m[w.A];
                    if (w.B >= 0) _roots[w.B].V += w.Jb * dl / _m[w.B];
                }
            // Déplacement
            for (int i = 0; i < n; i++) { var root = _roots[i]; if (!root.Gone) root.X += root.V * h; }
            Pose();
            // Chocs et retenues du pas, puis correction de la dérive
            for (int j = 0; j < _nRows; j++)
            {
                var w = _rows[j];
                if (w.Src is Body lb)
                {
                    // Un seul choc par arrivée : au pas suivant, le corps appuie encore avec ce qui lui reste de vitesse.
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
        /// <summary>Deux corps se sont heurtés via un contact (son id, la vitesse de rapprochement).</summary>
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
            // En approche, le corps peut combler l'écart pendant le pas mais pas le dépasser. L'atteindre vite pendant ce pas est un choc,
            // à sa vitesse d'arrivée : il s'arrête, ou rebondit avec sa part de cette vitesse.
            w.Impact = vrel < -0.05 && gap + vrel * h <= 1e-7;
            if (gap < -1e-7) w.Target = Math.Min(-gap / h * 0.2, 0.05);     // déjà au-delà (pièce remise, arrêt armé en retard) : ressorti en douceur
            else if (w.Impact && bounce > 0) w.Target = -bounce * vrel;
            else w.Target = gap > 1e-7 ? -gap / h : 0;
        }
        double Rel(Row w) => (w.A >= 0 ? w.Ja * _roots[w.A].V : 0) + (w.B >= 0 ? w.Jb * _roots[w.B].V : 0);
        // Ramène sur leurs butées les corps qui les ont dépassées par arrondi.
        void Unpierce()
        {
            foreach (var b in _roots)
            {
                if (b.X < b.Min - 1e-9) { b.X = b.Min; if (b.V < 0) b.V = 0; }
                if (b.X > b.Max + 1e-9) { b.X = b.Max; if (b.V > 0) b.V = 0; }
            }
            Pose();
        }

        // Franchissements : gates, percuteurs, culasse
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
                // Un corps arrêté sur une butée à sa position de frappe s'immobilise à 1e-7 près (tolérance du solveur).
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
        // Vitesse de franchissement : celle d'entrée dans le pas si le corps allait dans ce sens, sinon la distance parcourue sur le pas.
        // Un percuteur arrêté sur sa butée pile à sa position de frappe ne parcourt qu'une partie du pas et paraîtrait lent.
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

        /// <summary>La cartouche d'une chambre part : par son canon, avec les gaz correspondant à son type.</summary>
        protected void Fire(int chamber)
        {
            ref var c = ref _chambers[chamber];
            double gas = c.Kind == RoundKind.Weak ? WeakGas : 1;
            bool stuck = c.Kind == RoundKind.Stuck;
            c.State = Chamber.Spent; c.Kind = stuck ? RoundKind.Stuck : RoundKind.Good; c.Stuck = stuck;
            int bi = Clamp(BarrelOf(chamber), 0, _barrels.Count - 1); _barrels[bi].Fire(gas); LastBarrel = bi;
            ShotsFired++; OnShot?.Invoke();
        }

        // Forces du tir
        /// <summary>
        /// Poussée des gaz sur un piston ou un porte-culasse, N : montée rapide en sin² sur rise, décroissance exponentielle sur fall,
        /// d'intégrale impulse (N s), débutant delay après le passage de la balle devant l'évent. Active seulement si present()
        /// (tube, piston, régulateur ouvert) ; scale() pour un réglage de régulateur ou des segments usés.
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
        /// Poussée du coup sur la culasse, N (Barrel.BreechForce), multipliée par share() : 1 pour une culasse non calée ; pour une culasse
        /// verrouillée, la part qui atteint la pièce (0 tant qu'elle est verrouillée à la carcasse, 1 une fois libre). Sur un canon
        /// qui recule, c'est la force du court ou long recul ; sur une culasse, celle de la culasse non calée.
        /// </summary>
        protected Func<double> BreechDrive(Barrel barrel, Func<double> share = null) =>
            () => { double f = barrel.BreechForce(barrel.SinceShot); return f == 0 ? 0 : f * (share != null ? share() : 1); };

        // État complet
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
        /// <summary>État propre à l'arme en plus des pièces (compteur de rafale), sauvegardé et restauré avec le reste.</summary>
        protected virtual object SaveExtra() => null;
        protected virtual void LoadExtra(object extra) { }

        /// <summary>
        /// Repos : chaque corps à sa position de repos (RestAt, Min par défaut), vitesses nulles, chambres et culasse vidées, premier mode.
        /// </summary>
        public virtual void AtRest()
        {
            foreach (var b in _bodies) { if (!b.IsFollower) b.X = RestAt(b); b.V = 0; if (b.Hand != null && b.Hand != _finger) b.Hand.Holding = false; }
            for (int i = 0; i < _chambers.Length; i++) _chambers[i] = default;
            Breech?.Clear(); Mode = 0; _hanging = false;
            foreach (var k in _catches) { k.Armed = false; k.Holding = false; }
            Pose(); foreach (var g in _gates) g.Was = g.Body.X; foreach (var s in _strikers) s.Was = s.Body.X; _mainWas = Breech != null ? Breech.Bolt.X : double.NaN;
        }
        /// <summary>
        /// Applique une image enregistrée sans simuler (replay) : chaque corps libre à la position x et à la vitesse v, la chambre de tir
        /// dans l'état donné, les suiveurs placés en conséquence. Snapshot et Restore remettent le mécanisme en état ensuite.
        /// </summary>
        protected void ShowBodies(Func<Body, double> x, Func<Body, double> v, Chamber chamber, RoundKind kind = RoundKind.Good)
        {
            foreach (var b in _bodies) if (!b.IsFollower) { b.X = x(b); b.V = v(b); }
            ref var c = ref _chambers[Clamp(FiringChamber, 0, _chambers.Length - 1)]; c.State = chamber; c.Kind = kind; c.Stuck = false;
            Pose();
        }
        /// <summary>Position de repos d'un corps libre (un chien armé repose sur sa gâchette, pas sur sa butée).</summary>
        protected virtual double RestAt(Body b) => b.Min;

        static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}

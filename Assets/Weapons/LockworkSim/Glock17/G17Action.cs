using System;
using Lockwork.Sim;
using Lockwork.Sim.Kit;
using static Lockwork.Sim.Kit.U;
using G = Lockwork.Glock17.G17Geometry;

namespace Lockwork.Glock17
{
    /// <summary>
    /// Mécanisme du G17, sur l'archétype StrikerPistol du kit, avec les cotes relevées sur le modèle (voir G17Geometry).
    /// Safe Action : la lame de sécurité de la détente doit être enfoncée avant que la détente bouge. La croix de la barre de détente
    /// retient l'ergot du percuteur pré-armé (6,80 mm, laissé ainsi par la fermeture de la glissière) et finit de l'armer pendant
    /// la course de la détente, en soulevant au passage la sécurité de percuteur avec son aileron. Au point dur, la barre monte sur
    /// le connecteur qui l'abaisse hors de l'ergot au départ, et le percuteur part. L'épaulement de la sécurité de chute maintient la
    /// barre sur l'ergot : un choc ne peut pas la décrocher.
    /// Court recul : glissière et canon reculent verrouillés, la came du canon descend sur le bloc de verrouillage et s'arrête à
    /// 4,2 mm pendant que la glissière continue, extrait la douille, la fait pivoter sur l'éjecteur fixe, réarme la barre via le
    /// connecteur, puis prend la cartouche suivante et referme. Chargeur vide, l'élévateur relève l'arrêtoir : la glissière reste
    /// ouverte jusqu'à ce qu'on abaisse le levier ou qu'on tire la glissière en arrière.
    /// </summary>
    public sealed class G17Action : ActionSim
    {
        public readonly Body Slide, Barrel, Tilt, Striker, TriggerShoe;
        public readonly Barrel Bore;
        public readonly BoxMagazine Mag = new BoxMagazine(17);
        public readonly Catch SlideStop, TriggerSafety, FiringPinSafety;
        readonly HandDrive _slideHand;

        // Course de la glissière, en m (0 en batterie, + vers l'arrière).
        /// <summary>
        /// Course complète : ensemble ressort récupérateur comprimé, 46,0 mm (film rapide d'un G17 par Fikus et al. 2016 : 45,3 à
        /// 47,0 mm, puis butée franche).
        /// </summary>
        public new const double Stroke = RigData.SlideFullMm * Mm;
        /// <summary>Recul verrouillé du canon avec la glissière ; sa tête dégage la paroi avant de la fenêtre à partir de 4,4 mm.</summary>
        public const double LockedTravel = G.BarrelBack * Mm, UnlockedAt = 0.0044;
        /// <summary>La tête de culasse rencontre le culot de la cartouche du dessus en revenant vers l'avant : 36,46 mm.</summary>
        public const double StripAt = (G.BreechX - G.TopHeadX) * Mm;
        /// <summary>L'arrêtoir, relevé dans l'encoche de la glissière, la retient ici : 38,6 mm (encoche contre la dent du levier).</summary>
        public const double StopAt = RigData.SlideHoldOpenMm * Mm;
        /// <summary>La came de la glissière rencontre la patte du connecteur à 12 mm de recul et laisse remonter la barre sous l'ergot.</summary>
        public const double ConnectorCam = 0.012;
        /// <summary>Le bourrelet atteint l'éjecteur fixe (32,1 mm) et quitte la griffe après 20° de rotation (35,65 mm).</summary>
        public static readonly double EjectorAt = G.EjectorAtMm * Mm, CaseLeavesAt = G.CaseLeavesAtMm * Mm;

        // Percuteur, en m en arrière de sa position de frappe.
        public static readonly double PreCocked = G.PreCockedMm * Mm, Full = G.FullMm * Mm;
        /// <summary>Sécurité de percuteur baissée : elle arrête le bloc du percuteur 1,0 mm avant l'amorce.</summary>
        public const double BlockedAt = 0.0010;

        // Détente, en m à la queue de détente.
        /// <summary>
        /// Garde jusqu'au point dur (10,58), départ (12,44) et course jusqu'à la carcasse (13,18). Le réarmement se fait au point dur,
        /// quand la queue de la barre quitte la lèvre du connecteur. La lame de sécurité touche la paroi de la carcasse après 0,35 mm
        /// à 19,3 mm de la goupille, ramenés au bras de la queue.
        /// </summary>
        public const double TriggerTravel = G.StopTravel, Slack = G.Slack, Break = G.Break, Reset = G.Slack;
        public static readonly double SafetyStops = 0.35 / 19.3 * G.ShoeArm * Mm;
        /// <summary>
        /// Relâchée après la chute du percuteur, la détente reste en arrière (ARM2018, « Slide Removal ») : l'arrière de la barre,
        /// abaissé hors de l'ergot, est retenu sous l'épaulement du boîtier jusqu'à ce que la came de la glissière le libère. Le
        /// ressort de détente ne ramène donc la queue que jusqu'ici (10,12 mm, 21,00°).
        /// </summary>
        public const double DeadAt = RigData.DeadRestShoeMm * Mm;

        /// <summary>Un doigt sur la lame de la détente (sécurité enfoncée).</summary>
        public bool OnBlade = true;
        /// <summary>Le pouce pousse le levier d'arrêtoir vers le haut (garder la glissière ouverte) ou vers le bas (la relâcher).</summary>
        public bool StopUp, StopDown;
        /// <summary>Descente actuelle du verrou de démontage, m.</summary>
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
            // 9x19 M882 Ball : 11,60 g, balle de 112 gr, 6 gr de HPC-26, environ 360 m/s, Pmax C.I.P. 2350 bar, douille de 19,15 mm, fond de rayure 9,02.
            var round = new Cartridge { Name = "9x19 M882", BulletMass = 112 * Gr, PowderMass = 6 * Gr, MuzzleVelocity = 360, PeakPressure = 235e6, Bore = 9.02 * Mm, CaseLength = 19.15 * Mm, GasFactor = 1.5 };
            Bore = AddBarrel(new Barrel(round, 0.114));      // canon de 114 mm
            Feed = Mag;

            // Glissière : ensemble réel (glissière, organes de visée et pièces internes, sans canon ni ressort), pesé entre 349 et
            // 354 g d'origine, soit 352, plus environ un tiers de l'ensemble ressort récupérateur qui l'accompagne (4,8 g, estimé) :
            // 357 g. Le percuteur se déplace dans la glissière, sa masse en fait donc partie aussi.
            Slide = Linear("slide", 0.3570, 0, Stroke); Slide.Friction = 3; Slide.BounceMax = 0.15; Main = Slide; Slide.Requires = "slide";      // frottement et rebond de l'archétype
            // Double ressort récupérateur « 17 lb » : 40 N en batterie à 76 N (17 lbf) à spires jointives (estimé : aucune raideur publiée).
            Slide.Spring(40, 76, () => Has("recoil spring"), () => WearSpring);
            Slide.Force(BreechDrive(Bore));
            _slideHand = Handle(Slide, pushMax: 40, pullMax: 250);
            // Canon : 114 g (pesé, Fikus et al. 2016). Il recule de 4,2 mm avec la glissière et bascule culasse vers le bas selon
            // la course de celle-ci (G17Geometry.TiltDeg).
            Barrel = Linear("barrel", 0.114, 0, LockedTravel).Follows(Slide, Curve.Follow(0, LockedTravel)); Barrel.Requires = "barrel";
            var kx = new double[G.TiltS.Length]; var ky = new double[kx.Length];
            for (int i = 0; i < kx.Length; i++) { kx[i] = G.TiltS[i] * Mm; ky[i] = deg(G.TiltDeg[i]); }
            Tilt = Angular("barrel tilt", 1e-6, 0, deg(G.TiltDeg[G.TiltDeg.Length - 1])).Follows(Slide, new Curve(kx, ky));

            // Percuteur Gen 5 avec ses coupelles et un tiers de son ressort : 7,0 g (meshes à la densité de l'acier, pas de pesée
            // trouvée). Ressort : 24 N armé à fond (ARM2018 p. 35), 11,7 N détendu (33,4 mm de long, 21,3 armé, 45 libre estimé).
            Striker = Linear("striker", 0.0070, 0, Full); Striker.Requires = "striker";
            Striker.Spring(11.7, 24.0, () => Has("striker spring"), () => WearHammer);

            // Détente et sa barre, ramenées à la queue : les 23 à 33 N au départ (ARM2018 p. 55) viennent du ressort de percuteur
            // via le levier de 0,44 de la barre et du ressort de détente (4 à 9 N, estimé). Masse à la queue : 7,5 g (barre, détente,
            // sécurité et un tiers du ressort, d'après les meshes).
            TriggerShoe = TriggerOn(Linear("trigger", 0.0075, 0, TriggerTravel), fingerForce: 60); TriggerShoe.Requires = "trigger";
            TriggerShoe.Spring(4, 9, () => Has("trigger spring"));
            TriggerSafety = Catch("trigger safety", TriggerShoe, SafetyStops, +1, () => !OnBlade && Has("trigger safety"));
            // Détente morte : elle reste en arrière tant que la glissière n'a pas été manœuvrée (DeadAt).
            Catch("dead trigger", TriggerShoe, DeadAt, -1, () => !_onLug && Has("trigger") && Has("connector"));
            // La croix sous l'ergot : sur les 6,80 derniers mm de fermeture, la gâchette de la barre retient l'ergot et comprime le ressort.
            Contact("cruciform takes the lug", Slide, Striker, new Curve(new[] { 0.0, PreCocked }, new[] { PreCocked, 0.0 }), Side.Above, () => _onLug && Has("trigger"));
            // La détente tire le percuteur en arrière via la barre (G17Geometry.BarBack).
            var tx = new double[28]; var sx = new double[tx.Length];
            for (int i = 0; i < tx.Length; i++) { tx[i] = TriggerTravel * i / (tx.Length - 1); sx[i] = PreCocked + G.BarBack(tx[i]) * Mm; }
            Contact("trigger draws the striker", TriggerShoe, Striker, new Curve(tx, sx), Side.Above, () => _onLug && Has("trigger") && Slide.X < 0.0005);
            // Sécurité de percuteur : baissée, elle arrête le percuteur avant l'amorce ; l'aileron de la barre la soulève quand la détente recule.
            FiringPinSafety = Catch("firing pin safety", Striker, BlockedAt, -1, () => Has("firing pin safety") && !FpsClear);

            Strike("striker", Striker, 0, -1, minSpeed: IgniteSpeed, canFire: () => Slide.X < 0.0004 && Has("barrel") && Has("locking block"), needs: "striker");
            // Estimé comme sur le M1911 : une douille éjectée trop lentement reste coincée debout dans la fenêtre, entre son bord avant
            // et la tête de culasse, glissière bloquée à 10 mm. Un ressort de chargeur fatigué met 40 ms à remonter la cartouche suivante.
            AddBreech(new BreechFeed(Slide) { StripAt = StripAt, ChamberAt = LockedTravel, ExtractAt = UnlockedAt, EjectAt = CaseLeavesAt, StovepipeAt = 0.010, WeakSpringRise = 0.04, Needs = "slide", NeedsEjector = "ejector" });
            SlideStop = Catch("slide stop", Slide, StopAt, -1, () => Has("slide stop") && !StopDown && (StopUp || Mag.FollowerUp || (SlideStop != null && SlideStop.Holding)));
            OnStrike += (id, speed) => { if (id == "striker") { LastStrikeSpeed = speed; LastStrikeEnergy = 0.5 * Striker.Mass * speed * speed; } };
            foreach (var p in new[] { "slide", "barrel", "locking block", "recoil spring", "striker", "striker spring", "firing pin safety", "extractor", "ejector",
                "trigger", "trigger safety", "trigger spring", "connector", "slide stop", "slide lock" }) Part(p);
            Build();
            _onLug = true; Striker.X = PreCocked;
        }

        /// <summary>Vitesse minimale du percuteur à l'amorce pour la mise à feu, m/s (valeur de l'archétype ; à 24 N sur 12 mm, il arrive vers 6, estimé).</summary>
        public const double IgniteSpeed = 3;
        public double LastStrikeSpeed;

        // État lu par le reste du jeu
        /// <summary>La croix de la barre est sur l'ergot du percuteur (elle le retient, ou la détente le tire).</summary>
        public bool OnLug => _onLug;
        /// <summary>La détente est revenue au-delà du réarmement depuis le dernier départ.</summary>
        public bool CanBreak => _canBreak;
        /// <summary>Recul de la barre, mm (celui de son rivet pour la course de la queue).</summary>
        public double BarBackMm => G.BarBack(TriggerShoe.X);
        /// <summary>
        /// Levée de la sécurité de percuteur, mm : la plus haute entre celle de l'aileron de la barre (G17Geometry.FinLift, selon la
        /// course de la détente et celle de la glissière) et celle de la lèvre droite du chargeur (G17Geometry.FpsLipLift, nulle).
        /// </summary>
        public double FpsLiftMm => FpsLiftAt(Slide.X * 1000);
        /// <summary>
        /// Idem avec la glissière à sMm (+ vers l'arrière, - en avant de sa position) : le rig la demande pendant que la glissière
        /// sort de ses rails vers l'avant au démontage, alors que celle du mécanisme reste en place.
        /// </summary>
        public double FpsLiftAt(double sMm) => Math.Max(Has("trigger") ? G.FinLift(TriggerShoe.X, _onLug, sMm) : 0, Mag.Seated ? G.FpsLipLift(sMm) : 0);
        /// <summary>Le poussoir est assez haut pour laisser passer le percuteur.</summary>
        public bool FpsClear => FpsLiftMm >= G.FpsNeeded;
        /// <summary>Le verrou de démontage est assez bas pour laisser passer la came du canon : la glissière peut sortir de la carcasse.</summary>
        public bool LockFree => LockDown >= G.LockFreesMm * Mm || !Has("slide lock");
        /// <summary>La glissière peut sortir des rails vers l'avant : verrou baissé et percuteur relâché (la croix ne le retient plus contre la glissière).</summary>
        public bool SlideComesOff => LockFree && (!_onLug || !Has("trigger"));
        /// <summary>L'arrêtoir est relevé dans l'encoche : soulevé par l'élévateur ou le pouce, la glissière assez reculée.</summary>
        public bool StopShownUp => Has("slide stop") && !StopDown && (StopUp || Mag.FollowerUp || SlideStop.Holding) && Slide.X >= StopAt - 0.0005;
        public bool SlideHeld => _slideHand.Holding;
        public IHandDrive SlideHand => _slideHand;

        /// <summary>
        /// Le « tirer la détente » du démontage, fait à la place de la main : détente tirée sur toute sa course pendant la durée
        /// donnée, doigt sur la lame, puis relâchée. Cela passe par le mécanisme : avec une cartouche chambrée, le coup part.
        /// </summary>
        public void PullThrough(double seconds = 0.08) { _pullUntil = Time + seconds; }
        double _pullUntil = -1;
        public bool PullingThrough => _pullUntil > 0;

        protected override void BeforeStep(double h)
        {
            if (_pullUntil > 0) { if (Time < _pullUntil) { TriggerInput = 1; OnBlade = true; } else { TriggerInput = 0; _pullUntil = -1; } }
            // Au point dur, la barre monte sur le connecteur qui l'abaisse hors de l'ergot au départ. Seulement glissière fermée :
            // hors batterie, la came de la glissière écarte la patte du connecteur.
            if (_onLug && _canBreak && TriggerShoe.X >= Break && Slide.X < 0.0005 && Has("connector")) { _onLug = false; _canBreak = false; }
            // La came de la glissière sur la patte du connecteur laisse le ressort de la barre la remonter sous l'ergot.
            if (Slide.X > ConnectorCam && Has("trigger")) _onLug = true;
            if (TriggerShoe.X < Reset) _canBreak = true;
        }

        /// <summary>
        /// Choc (arme tombée sur la bouche ou la crosse) : l'inertie du percuteur contre ce qui le retient. La croix tient l'ergot et
        /// l'épaulement de la sécurité de chute tient la barre : rien ne se décroche. Renvoie si le coup est parti (jamais, pièces en
        /// place ; sans détente, le percuteur tombe sur la sécurité de percuteur).
        /// </summary>
        public bool Jolt(double speed)
        {
            int was = ShotsFired;
            if (!Has("trigger")) _onLug = false;
            if (!_onLug || Striker.X <= BlockedAt) Striker.V -= Math.Abs(speed);
            Advance(0.02);
            return ShotsFired > was;
        }

        // Douille tirée sur la tête de culasse : la griffe de l'extracteur tient le bord droit du bourrelet, l'éjecteur fixe arrête
        // le bord gauche pendant que la glissière recule, et la douille pivote autour de la griffe jusqu'à échapper au crochet.
        // Elle part à droite et vers le haut par la fenêtre, avec la rotation et la vitesse données par la glissière.
        /// <summary>Rotation actuelle de la douille autour de la griffe, rad, et sa vitesse de rotation, rad/s.</summary>
        public double CaseTurn, CaseSpin;
        void StepCase()
        {
            var br = Breech;
            if (br == null || !br.CaseOnBolt || !Has("ejector")) { CaseTurn = 0; CaseSpin = 0; return; }
            CaseTurn = G.CaseTurn(Slide.X / Mm);
            CaseSpin = CaseTurn > 0 ? Math.Max(0, Slide.V) / (G.EjectorArm * Mm * Math.Cos(CaseTurn)) : 0;
        }
        /// <summary>Rotation (rad/s) et vitesse du centre (repère modèle, m/s) de la douille éjectée quand elle quitte la griffe, à la vitesse actuelle de la glissière.</summary>
        public void CaseThrow(out double spin, out double vx, out double vy, out double vz) => G.CaseThrow(Math.Max(LastEjectSpeed, Slide.V), out spin, out vx, out vy, out vz);

        // Mesures, comme sur le M1911
        /// <summary>Toutes les 0,25 ms du temps propre du mécanisme : le replay et le tracé de course gardent leur cadence au ralenti.</summary>
        public event Action OnSample;
        public const double SampleEvery = 0.00025;
        /// <summary>Vitesse maximale de la glissière lors de son dernier recul, m/s ; énergie du dernier coup de percuteur, J.</summary>
        public double LastStrokeTop, LastStrikeEnergy;
        double _nextSample, _strokeTop; bool _goingBack;
        protected override void AfterStep(double h)
        {
            StepCase();
            if (Slide.V > 0.05) { _goingBack = true; if (Slide.V > _strokeTop) _strokeTop = Slide.V; }
            else if (_goingBack && Slide.V < -0.05) { _goingBack = false; LastStrokeTop = _strokeTop; _strokeTop = 0; }
            if (OnSample != null && Time >= _nextSample) { _nextSample = Time + SampleEvery; OnSample(); }
        }
        /// <summary>Image de replay : pièces libres à leur position, chambre, cartouche en cours d'alimentation et nombre de cartouches du chargeur.</summary>
        public void ShowFrame(double slide, double slideV, double striker, double trigger, Chamber chamber, bool feeding, double feedT, bool caseOnBolt, bool caseLive, int magRounds, bool magSeated)
        {
            ShowBodies(b => b == Slide ? slide : b == Striker ? striker : b == TriggerShoe ? trigger : b.X, b => b == Slide ? slideV : 0, chamber);
            var br = Breech; br.Feeding = feeding; br.FeedT = feedT; br.CaseOnBolt = caseOnBolt; br.CaseLive = caseLive;
            if (Mag.Count != magRounds) Mag.Set(magRounds, null, Mag.Fault);
            Mag.Seated = magSeated;
            StepCase();
        }
        /// <summary>Au repos : glissière fermée, percuteur pré-armé sur la barre (comme sur le modèle).</summary>
        public override void AtRest() { base.AtRest(); _onLug = true; _canBreak = true; Striker.X = PreCocked; Striker.V = 0; LockDown = 0; StopUp = StopDown = false; }
        protected override double RestAt(Body b) => b == Striker ? PreCocked : base.RestAt(b);
        protected override object SaveExtra() => new[] { _onLug, _canBreak };
        protected override void LoadExtra(object extra) { if (extra is bool[] a && a.Length >= 2) { _onLug = a[0]; _canBreak = a[1]; } }

        /// <summary>Rotation de la détente autour de sa goupille, degrés (+ : queue vers l'arrière).</summary>
        public double TriggerDeg => ToDeg(G.TriggerTurn(TriggerShoe.X));
        /// <summary>Basculement du canon, culasse vers le bas, degrés.</summary>
        public double TiltNowDeg => ToDeg(Tilt.X);
    }
}

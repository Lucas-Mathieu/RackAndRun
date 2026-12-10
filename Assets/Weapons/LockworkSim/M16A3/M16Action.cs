using System;
using Lockwork.Sim;
using Lockwork.Sim.Kit;
using static Lockwork.Sim.Kit.U;

namespace Lockwork.M16A3
{
    /// <summary>
    /// Cotes qui diffèrent entre les deux carcasses inférieures montées sur la même carcasse supérieure de M16A2 : mécanisme auto du
    /// A3 (chien 8448612, détente 8448592, disconnecteur 8448635) et rafale du A2 (chien 9349106 avec sa came de rafale 9349108,
    /// détente, deux disconnecteurs). Angles en degrés dans le repère du modèle, comme dans le rig de l'export : chien armé à 0,
    /// positif vers le percuteur ; détente au repos à 0, positive bec vers le haut.
    /// </summary>
    public sealed class M16Lower
    {
        public string Name;
        public bool Burst;
        /// <summary>Chien : angle au contact du percuteur culasse fermée, et butée arrière sur la carcasse (mesurés sur l'export).</summary>
        public double HammerOnPinDeg, HammerBackDeg;
        /// <summary>Angle le plus avancé du chien sous la porte-culasse selon la course de celle-ci (mm, degrés ; mesuré).</summary>
        public double[] UnderCarrierMm, UnderCarrierDeg;
        /// <summary>Détente : angle où le cran du chien quitte la gâchette (plus petite rotation qui laisse le chien avancer de 2° au-delà de l'armé), et butée.</summary>
        public double TriggerBreakDeg, TriggerStopDeg;
        /// <summary>
        /// Mécanisme reconstruit d'après ses plans (chien 8448613 / 9349111, disconnecteurs 8448635 / 9349114 / 9349113, détente
        /// 8448592, sélecteur 9381367) et mesuré sur les meshes : butée de la détente pour chaque position du sélecteur (queue de
        /// détente sur les méplats du sélecteur ; TriggerStopDeg est la butée sur la carcasse), angle où le crochet du disconnecteur
        /// prend le chien qui revient (il s'efface sur son ressort quand le chien recule, puis se rabat), et angle où ce crochet
        /// arrête le chien qui recule détente tenue. Degrés, détente + tirée, chien + vers le percuteur.
        /// </summary>
        public double TriggerSafeDeg, TriggerSemiDeg, TriggerFullDeg, DisconnectorDeg, HookStopDeg;
        /// <summary>Masse du chien (g) et couple de son ressort aux 170° du plan (in-lb).</summary>
        public double HammerGrams, HammerSpringInLb;
        /// <summary>
        /// Raideur du ressort de chien d'après son plan, in-lb par degré, et moment d'inertie du chien autour de son axe, kg m2,
        /// mesuré sur l'export (intégrales de volume du mesh à la masse du plan). Les 170° du plan correspondent au chien armé
        /// (A2 : la seconde charge, à 118°, est 52° plus loin, pour 51,5° de course jusqu'au percuteur).
        /// </summary>
        public double HammerSpringRate, HammerInertia;
        /// <summary>
        /// Angle où le chien, revenant de sous la porte-culasse, rencontre la gâchette auto armée en butée sur le sélecteur (-20,15°).
        /// Mesuré sur chaque export en avançant le chien par pas de 0,05° jusqu'au contact.
        /// </summary>
        public double AutoSearHoldDeg;

        /// <summary>M16A3 : SAFE / SEMI / AUTO, mesuré sur l'export de la carcasse A3.</summary>
        public static readonly M16Lower A3 = new M16Lower
        {
            Name = "M16A3", Burst = false, HammerOnPinDeg = 54.25, HammerBackDeg = -32.75,
            UnderCarrierMm = new double[] { 0, 2, 4, 6, 8, 10, 12, 15, 20, 25, 30, 35, 40, 50, 60, 70 },
            // Mesuré par pas de 0,05°.
            UnderCarrierDeg = new double[] { 54.25, 54.25, 52.95, 48.25, 43.55, 38.90, 34.35, 27.90, 18.40, 10.60, 4.40, -0.45, -4.45, -7.80, -9.15, -10.45 },
            // Chien libéré à 4,9° ; butées SAFE 1,4, SEMI 5,7, AUTO 5,2 (la nervure du sélecteur pousse le disconnecteur contre sa
            // butée à 4,4° : 0,3° au-delà de la libération, la cote nominale des plans), carcasse 11,0.
            TriggerBreakDeg = 4.9, TriggerStopDeg = 11.0, TriggerSafeDeg = 1.4, TriggerSemiDeg = 5.7, TriggerFullDeg = 5.2,
            DisconnectorDeg = -7.50, HookStopDeg = -11.25,
            HammerGrams = 34.08, HammerSpringInLb = 6.0,      // chien 8448613, ressort 8448611
            // Ressort 8448611 rév. E (TDP p. 48) : « 6,0 ± 0,5 lb-in à 170°, ou 170° ± 14° à 6,0 lb-in ». Les tolérances en couple et
            // en angle décrivent le même ressort, d'où 0,5 in-lb pour 14°.
            HammerSpringRate = 0.5 / 14, HammerInertia = 2.201e-5,
            AutoSearHoldDeg = -9.30,      // gâchette auto reconstruite (coupe C-C du sélecteur 9381367)
        };
        /// <summary>M16A2 : SAFE / SEMI / BURST, mesuré sur l'export de la carcasse A2.</summary>
        public static readonly M16Lower A2 = new M16Lower
        {
            Name = "M16A2", Burst = true, HammerOnPinDeg = 51.5, HammerBackDeg = -35.25,
            UnderCarrierMm = new double[] { 0, 2, 4, 6, 8, 10, 12, 15, 20, 25, 30, 35, 40, 50, 60, 70 },
            // Mesuré par pas de 0,05°, comme le A3.
            UnderCarrierDeg = new double[] { 51.5, 51.5, 50.35, 45.65, 40.95, 36.30, 31.75, 25.30, 15.80, 8.00, 1.80, -3.05, -7.05, -10.40, -11.75, -13.05 },
            // Chien libéré à 5,2° ; butées SAFE 1,7, SEMI 6,4, BURST 6,4, carcasse 11,3.
            TriggerBreakDeg = 5.2, TriggerStopDeg = 11.3, TriggerSafeDeg = 1.7, TriggerSemiDeg = 6.4, TriggerFullDeg = 6.4,
            DisconnectorDeg = -10.30, HookStopDeg = -13.75,
            HammerGrams = 32.75, HammerSpringInLb = 6.7,      // chien 9349111, ressort 9349107
            // Ressort 9349107 rév. E (TDP p. 95) : 6,7 in-lb ± 0,33 à 170° et 4,2 ± 0,3 à 118°, soit 2,5 in-lb sur 52°.
            HammerSpringRate = (6.7 - 4.2) / 52, HammerInertia = 2.184e-5,
            AutoSearHoldDeg = -11.90,
        };
    }

    /// <summary>
    /// Mécanisme du M16A3 et du M16A2, sur l'archétype GasRifle du kit avec les cotes du fusil : emprunt direct dans la clé de la
    /// porte-culasse, culasse rotative tournée par le téton de came, chien rabattu par la porte-culasse, gâchette de détente,
    /// disconnecteur, gâchette auto déclenchée par la porte-culasse en batterie, et arrêtoir de culasse relevé par l'élévateur du
    /// chargeur vide.
    /// La came de rafale du A2 est fidèle : un rochet sur le chien qui tourne d'un cran à chaque tir, quel que soit le mode, et ne
    /// revient jamais à zéro. Une rafale après un appui court ou des tirs en SEMI ne tire donc que ce qui reste de ses trois coups
    /// (ES-93-1).
    /// Le levier d'armement est un corps à part : il tire la porte-culasse par la clé, elle le ramène quand on le lâche, et il ne
    /// la suit pas au tir. Son verrou le maintient en place sauf si une main le tient.
    /// Les valeurs estimées sont marquées comme telles ; les autres viennent des plans, des rapports ou de mesures sur l'export.
    /// </summary>
    public sealed class M16Action : ActionSim
    {
        public readonly M16Lower Lower;
        public readonly Body Carrier, ChargingHandle, Bolt, Hammer, TriggerShoe, Cover, Assist;
        public readonly Barrel Bore;
        public readonly BoxMagazine Mag = new BoxMagazine(30);
        public readonly Catch Sear, Disconnector, AutoSear, BoltCatch, SafeBlock, HandleLatch, CoverLatch, SemiStop, FullStop, HookStop;
        readonly HandDrive _handleHand, _coverHand, _assistHand;

        // Course de la porte-culasse, en m (0 en batterie, + vers l'arrière).
        /// <summary>Course jusqu'à ce que le tampon bute au fond du tube de crosse : 96,22 mm (DPS-2754 fig. 2.16-1 : 3,8 in, soit 96,5).</summary>
        public static new readonly double Stroke = RigStrokeMm * Mm;
        const double RigStrokeMm = 96.22;      // RigData.CarrierStrokeMm (identique dans les deux exports)
        /// <summary>Rampe de came (plan 8448507, f. 2) : 0,042 in droit, 22,5° de rotation sur 0,213, puis 0,070 droit avant que la porte-culasse n'entraîne la culasse.</summary>
        public static readonly double CamDwell = 0.042 * In, CamTurned = (0.042 + 0.213) * In, BoltPickUp = 0.325 * In;
        public static readonly double BoltTurn = deg(22.5);
        /// <summary>
        /// La tête de culasse rencontre le culot de la cartouche du dessus à 69,3 mm en arrière de la batterie (chargeur en place) ;
        /// la porte-culasse la prend donc à cette valeur plus le retard de la culasse (0,325 in).
        /// </summary>
        public static readonly double StripAt = 0.0693 + BoltPickUp;
        /// <summary>
        /// Collet de la douille dégagé du bord avant de la fenêtre : tête de culasse à 54,3 mm. Mesuré sur l'export en faisant pivoter
        /// la douille autour de la griffe de l'extracteur aussi loin que le permettent la carcasse, l'extension de canon et la
        /// porte-culasse, culasse reculée par pas de 0,1 mm : 16° à 54,2 mm, libre à 54,3 (CaseWallMm).
        /// </summary>
        public static readonly double EjectAt = 0.0543 + BoltPickUp;
        /// <summary>Face de l'arrêtoir de culasse, à 84 mm derrière la tête de culasse en batterie : la tête s'y arrête, porte-culasse 0,325 in plus loin.</summary>
        public static readonly double CatchAt = 0.0837 + BoltPickUp;
        /// <summary>
        /// La porte-culasse déclenche la gâchette auto sur ses 1,713 derniers mm : le chien retenu est libéré quand la gâchette a
        /// tourné jusqu'à -10,25°, ce que fait l'épaulement de la porte-culasse à 1,713 mm (mesuré, voir AutoSearModelDeg).
        /// </summary>
        public const double TripAt = 0.001713;
        /// <summary>Le chien ne fait partir le coup que culasse verrouillée : porte-culasse dans la partie droite de la came.</summary>
        public static readonly double LockedBelow = CamDwell * 0.5;

        // Chien : radians dans le repère du mécanisme, 0 sur le percuteur, négatif vers l'arrière (l'armé du modèle est à -HammerOnPin).
        public readonly double OnSear, OnDisconnector, OnAutoSear, HammerMin;
        // Détente : course en m au doigt, sur un bras de TriggerArm sous son axe.
        /// <summary>Position du doigt sur la détente : 22 mm sous l'axe, au milieu de la lame qui descend à 36,7 mm (estimé).</summary>
        public const double TriggerArm = 0.022;
        /// <summary>
        /// Couple du ressort de détente, in-lb, détente tournée de deg depuis le repos : 1,5 in-lb à 45° d'armement (plan 8448593),
        /// le ressort étant déjà armé de 41,2° au repos sur l'export (boucle et branches à 3,8° au lieu des 45 libres).
        /// </summary>
        public static double TriggerSpringInLb(double deg) => 1.5 / 45 * (45 - 3.8 + deg);
        public readonly double TriggerTravel, Break, Reset;

        /// <summary>Position de la came de rafale, 0 à 2 (A2) : elle tourne à chaque tir ; sur son cran profond (0), le disconnecteur de rafale prend le chien.</summary>
        public int Cam;
        /// <summary>Palette haute de l'arrêtoir de culasse enfoncée (libère la porte-culasse), ou palette basse (la retient).</summary>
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

            // M855 : balle de 62 gr, cartouche de 57,4 mm, douille de 44,7 mm, 3 100 fps (TM 23&P p. 27), 55 000 psi (fiche M855).
            // Poudre : 26,1 gr de WC 844 (TM 43-0001-27 p. 10-19).
            var round = new Cartridge { Name = "5.56x45 M855", BulletMass = 62 * Gr, PowderMass = 26.1 * Gr, MuzzleVelocity = 945.5, PeakPressure = 55000 * 6894.76, Bore = 5.56 * Mm, CaseLength = 44.7 * Mm };
            // Canon de 20 in, évent à 13,17 in de la tête de culasse, pas de rayure 1 en 7.
            Bore = AddBarrel(new Barrel(round, 20 * In) { GasPortAt = 13.17 * In, Twist = 7 * In });
            Feed = Mag;

            // Ensemble mobile : porte-culasse, tampon et un tiers du ressort récupérateur, 17,49 oz = 496 g (DPS-2754 p. 84 note d).
            Carrier = Linear("carrier", 0.496, 0, Stroke); Main = Carrier;
            Carrier.Friction = 3;            // N, valeur de l'archétype (estimé)
            Carrier.BounceMax = 0.10;        // les masselottes du tampon absorbent le rebond (DPS-2754 2.16) : moins que les 0,15 de l'archétype (estimé)
            // Ressort récupérateur 8448629 : 5,6 lb fermé, 11,0 lb en fin de recul (DPS-2754 p. 86-87). L'usure (ActionSim.Wear*)
            // module ce ressort, le gaz et le ressort de chien.
            Carrier.Spring(5.6 * Lbf, 11.0 * Lbf, () => Has("action spring"), () => WearSpring);
            // Gaz dans la clé : réglé pour que la porte-culasse parte à environ 5 m/s (BRL 1548 fig. 4 : 0,2 in par ms entre 1 et 3 ms)
            // et que le fusil tire 700 à 900 coups/min en AUTO (spécification A3 de 1992, 3.4.5). Délai, montée et descente d'après
            // les pressions mesurées dans BRL 1548 (GasRise).
            var gas = GasDrive(Bore, impulse: GasImpulse, rise: GasRise, fall: GasFall, delay: GasDelay, present: () => Has("gas tube"), scale: () => WearGas);
            // Poussée conservée pour les mesures (M16Instruments) : valeur instantanée et pic depuis le tir.
            Carrier.Force(() => { double f = gas(); GasNow = f; if (f > GasPeak) GasPeak = f; return f; });

            // Levier d'armement : tire la porte-culasse par sa clé, ramené par elle, reste en place au tir. Hors de son verrou, c'est
            // un corps libre dans sa glissière : porte-culasse retenue sur l'arrêtoir, il glisse entre sa position et la clé selon
            // l'inclinaison de l'arme, et se verrouille en revenant en place. 30 g, masse d'un levier réglementaire (1,1 oz) ;
            // ajustement lâche dans la rainure en T, donc peu de frottement (estimé : il doit glisser dès quelques degrés
            // d'inclinaison, comme un vrai).
            ChargingHandle = Linear("handle", 0.030, 0, 104.94 * Mm);      // sa course
            ChargingHandle.Friction = 0.05;
            // En place, il ne rebondit pas : la dent du verrou s'enclenche dans son logement.
            ChargingHandle.BounceMin = 0;
            ChargingHandle.Force(() => ChargingHandle.Mass * -GravZ);         // son poids le long de l'âme, + vers l'arrière
            _handleHand = Handle(ChargingHandle, pushMax: 60, pullMax: 400);
            Contact("handle on key", ChargingHandle, Carrier, Curve.Follow(0, 1), Side.Above);       // la porte-culasse est au moins aussi reculée que le levier
            // Le levier n'a pas d'élan propre : la clé le pousse, le frottement de son verrou sur la carcasse l'arrête. Lâché arme ouverte, il suit la
            // carcasse jusqu'à l'arrêtoir et reste là où elle s'arrête (sans ça il filait seul jusqu'au bout sur son élan). Il ne s'en sépare que si
            // l'inclinaison de l'arme vainc son frottement, ou si on le tient.
            Contact("handle rides key", ChargingHandle, Carrier, Curve.Follow(0, 1), Side.Below,
                () => !_handleHand.Holding && ChargingHandle.X > 0.001 && ChargingHandle.X >= Carrier.X - 0.0005 && Carrier.V <= 0.05
                      && ChargingHandle.Mass * Math.Abs(GravZ) <= ChargingHandle.Friction);
            // La dent du verrou tombe dans le logement de la carcasse et l'y retient ; une main sur le levier presse le verrou et le libère.
            HandleLatch = Catch("handle latch", ChargingHandle, 0, +1, () => !_handleHand.Holding);

            // Couvre-culasse : volet sur un axe, ouvert par son ressort de torsion, maintenu fermé par son poussoir de verrou. En
            // reculant, la porte-culasse rencontre le logement du verrou à 13,6 mm de course (mesuré) et le repousse : le verrou cède
            // et le ressort ouvre le volet jusqu'à la carcasse inférieure. Une main peut l'ouvrir ou le rabattre ; fermé, le verrou
            // se réenclenche. Impossible à fermer sur une porte-culasse retenue en arrière : elle repousse le logement.
            Cover = Angular("cover", CoverInertia, 0, deg(CoverOpenDeg));
            Cover.Friction = 2e-4;           // N m, roulement sur l'axe (estimé)
            Cover.BounceMax = 0.12;          // acier contre le flanc de la carcasse : léger rebond puis arrêt (estimé)
            // Ressort 8448532 : fil 0,022, DI 0,135, 29 3/4 spires : k = E d^4 / (64 D n) = 2,66e-3 N m/rad. Armé de 40° au-delà du
            // libre en butée ouverte (estimé : le plan donne l'angle libre des branches, 65 ± 25°, pas l'armement monté), soit
            // 1,9e-3 N m ouvert et 10,2e-3 fermé.
            Cover.SpringToMax(CoverSpringRate * deg(40 + CoverOpenDeg), CoverSpringRate * deg(40));
            Cover.Force(CoverWeight);
            _coverHand = Handle(Cover, pushMax: 0.05, pullMax: 0.05);        // un doigt à 15-20 mm : environ 3 N
            _coverHand.MaxSpeed = 30;                                         // rad/s : un doigt le rabat en un dixième de seconde
            Contact("carrier on cover", Carrier, Cover, new Curve(new[] { CoverKickAt, CoverKickAt + 0.002 }, new[] { 0.0, deg(6) }), Side.Above);
            // Bille du poussoir : sortie tant que la porte-culasse la repousse, ou qu'un doigt tire le volet contre elle (ouvert de plus de 3°).
            CoverLatch = Catch("cover latch", Cover, 0, +1, () => Carrier.X < CoverKickAt && !(_coverHand.Holding && _coverHand.Target > deg(3)));

            // Assistance à la fermeture : poussoir enfoncé par le pouce ou la paume dans son alésage (7,22 mm, à 20° de l'axe de
            // l'âme) contre son ressort de rappel. La dent de son cliquet descend dans les crans de la porte-culasse et la pousse vers
            // l'avant par la face arrière qu'elle rencontre (AssistPlungerMm, mesuré). En batterie, il bute sur la porte-culasse à 7,1 mm.
            Assist = Linear("assist", AssistMass, 0, AssistStroke);
            Assist.Friction = 1.0;      // N, ajustement sans joint dans l'alésage (estimé)
            Assist.BounceMin = 0;
            // Ressort de rappel 8448540 rév. G (TDP p. 11) : 4,0 lb ± 0,4 à 0,630 in, 1,13 libre, 0,405 jointif max, soit 8,0 lb/in.
            // Monté sur l'export à 0,691 in : 3,51 lb au repos, et 0,407 in (5,79 lb, presque jointif) poussoir enfoncé de 7,22 mm.
            Assist.Spring(AssistSpringLb(AssistSeatedIn) * Lbf, AssistSpringLb(AssistSeatedIn - AssistStroke / In) * Lbf);
            _assistHand = Handle(Assist, pushMax: 0, pullMax: 200);      // un doigt ne peut pas le tirer ; une paume pousse 200 N au plus (estimé)
            _assistHand.MaxSpeed = 0.5;
            var pm = new double[AssistPlungerMm.Length]; var cs = new double[pm.Length];
            for (int i = 0; i < pm.Length; i++) { pm[i] = AssistPlungerMm[i] * Mm; cs[i] = AssistCarrierMm[i] * Mm; }
            Pawl = Contact("pawl on carrier", Assist, Carrier, new Curve(pm, cs), Side.Below, () => _assistTooth >= 0 && Carrier.V < 0.5);
            Pawl.Shift = () => _assistTooth * SerrationPitch;

            // Culasse, tournée par le téton de came : verrouillée à 0, déverrouillée à 22,5° sur la partie tournante de la came.
            // Inertie autour de son axe : 9,68e-7 kg m2, mesurée sur l'export (38,2 g).
            Bolt = Angular("bolt", 9.68e-7, 0, BoltTurn).Follows(Carrier, new Curve(new[] { CamDwell, CamTurned }, new[] { 0.0, BoltTurn }));
            Bolt.Requires = "bolt";

            // Chien, dans le repère du mécanisme : 0 sur le percuteur.
            double pin = deg(Lower.HammerOnPinDeg);
            HammerMin = deg(Lower.HammerBackDeg) - pin;
            OnSear = -pin;                       // armé sur la gâchette de détente : le 0 du modèle
            OnAutoSear = deg(Lower.AutoSearHoldDeg) - pin;      // mesuré : le chien rencontre la gâchette auto armée en revenant de sous la porte-culasse
            OnDisconnector = deg(Lower.DisconnectorDeg) - pin;      // mesuré sur le crochet reconstruit (M16Lower.DisconnectorDeg)
            // Inertie mesurée sur l'export (M16Lower.HammerInertia : environ 2,2e-5 kg m2, rayon de giration de 25,4 mm).
            Hammer = Angular("hammer", Lower.HammerInertia, HammerMin, 0); Hammer.Requires = "hammer";
            // Ressort d'après son plan : couple à 170° sur le chien armé, puis la raideur du plan jusqu'à la butée arrière et jusqu'au
            // percuteur (A3 : 6,0 armé, 4,06 sur le percuteur ; A2 : 6,7 et 4,22).
            double t0 = Lower.HammerSpringInLb * Lbf * In, rate = Lower.HammerSpringRate * Lbf * In;
            Hammer.SpringToMax(t0 + rate * -Lower.HammerBackDeg, t0 - rate * Lower.HammerOnPinDeg, () => Has("hammer spring"), () => WearHammer);
            var cam = new double[Lower.UnderCarrierMm.Length]; var ham = new double[cam.Length];
            for (int i = 0; i < cam.Length; i++) { cam[i] = Lower.UnderCarrierMm[i] * Mm; ham[i] = Math.Min(0, deg(Lower.UnderCarrierDeg[i]) - pin); }
            Contact("carrier on hammer", Carrier, Hammer, new Curve(cam, ham), Side.Below);

            // Détente, en course au doigt.
            TriggerTravel = deg(Lower.TriggerStopDeg) * TriggerArm; Break = deg(Lower.TriggerBreakDeg) * TriggerArm; Reset = Break * 0.7;      // réarmement : part de l'archétype (estimé)
            // Poids de détente 5,5 à 8,5 lb sur le A3, 5,5 à 9,5 sur le A2 ; le doigt peut donner un peu plus que le maximum.
            TriggerShoe = TriggerOn(Linear("trigger", 0.012, 0, TriggerTravel), fingerForce: 12 * Lbf);
            // Ressort de rappel ramené au doigt : 8448593 (TDP p. 44, les deux carcasses), 1,5 ± 0,27 in-lb à 45° d'armement depuis
            // son libre. Monté sur l'export, boucle et branches sont à 3,8° : armé de 41,2° au repos, 1,37 in-lb (1,59 lb au doigt),
            // 1,69 in-lb (1,95 lb) en butée sur le A3.
            TriggerShoe.Spring(TriggerSpringInLb(0) * Lbf * In / TriggerArm, TriggerSpringInLb(Lower.TriggerStopDeg) * Lbf * In / TriggerArm, () => Has("trigger spring")); TriggerShoe.Requires = "trigger";
            SafeBlock = Catch("safety", TriggerShoe, deg(Lower.TriggerSafeDeg) * TriggerArm, +1, () => Safe);       // en SAFE, le méplat du sélecteur est sous la queue de détente (1,4 / 1,7° de jeu, mesuré)
            // En SEMI et en AUTO / BURST, la queue de détente bute sur les méplats du sélecteur (M16Lower.TriggerSemiDeg,
            // TriggerFullDeg) ; sans sélecteur, elle va jusqu'à la carcasse.
            SemiStop = Catch("selector, semi", TriggerShoe, deg(Lower.TriggerSemiDeg) * TriggerArm, +1, () => !Safe && Has("selector") && CurrentMode.Kind == FireModeKind.Semi);
            FullStop = Catch("selector, " + (Lower.Burst ? "burst" : "auto"), TriggerShoe, deg(Lower.TriggerFullDeg) * TriggerArm, +1, () => !Safe && Has("selector") && FullOn());

            Sear = Catch("trigger sear", Hammer, OnSear, +1, () => Has("trigger") && TriggerShoe.X < Break);
            // Un crochet de disconnecteur usé ne retient pas : le chien suit la porte-culasse et tombe.
            Disconnector = Catch("disconnector", Hammer, OnDisconnector, +1, () => Has("disconnector") && !WearDisconnector && TriggerShoe.X >= Reset && DisconnectorOn());
            // Détente tenue, le crochet du disconnecteur est dans le U du chien : un chien projeté en arrière au-delà de la
            // porte-culasse s'y arrête, pas sur la carcasse.
            HookStop = Catch("disconnector's hook, held", Hammer, deg(Lower.HookStopDeg) - pin, -1, () => Has("disconnector") && TriggerShoe.X >= Break && DisconnectorOn());
            AutoSear = Catch("auto sear", Hammer, OnAutoSear, +1, () => Has("auto sear") && FullOn() && Carrier.X > TripAt);
            // Porte-culasse retenue, l'arrêtoir reste levé sous sa pression : retirer le chargeur ne la libère pas ; appuyer sur la
            // palette ou tirer la porte-culasse, si.
            BoltCatch = Catch("bolt catch", Carrier, CatchAt, -1, () => !ReleasePressed && (CatchPressed || Mag.FollowerUp || (BoltCatch != null && BoltCatch.Holding)));

            Strike("firing pin", Hammer, 0, +1, minSpeed: IgniteSpeedOf(Lower), canFire: () => Carrier.X < LockedBelow && Has("bolt"), needs: "firing pin");
            // Une douille éjectée trop lentement reste debout dans la fenêtre, porte-culasse arrêtée dessus 8 mm avant l'éjecteur,
            // comme sur l'AKM (estimé) ; une main sur le levier la fait tomber.
            // Un ressort de chargeur fatigué met 60 ms à remonter la cartouche suivante (estimé : au tir, la porte-culasse repasse
            // au-dessus en 15 ms environ, une manœuvre à la main en prend 100 ou plus).
            AddBreech(new BreechFeed(Carrier) { StripAt = StripAt, ChamberAt = BoltPickUp, ExtractAt = BoltPickUp, EjectAt = EjectAt, StovepipeAt = EjectAt - 0.008, HandOn = () => _handleHand.Holding, WeakSpringRise = 0.06, NeedsEjector = "ejector" });
            // La came du A2 tourne d'un cran à chaque tir, quel que soit le mode (ES-93-1 ; TM 23&P p. 207-211), quand le chien est
            // repoussé et non au départ (TM 23&P 3-18 c (g)) : une manœuvre à la main la fait donc tourner aussi (StepSearAndCam).
            _ownShot = () => { GasPeak = 0; };
            _ownStrike = (id, speed) => { if (id == "firing pin") { LastStrikeSpeed = speed; LastStrikeEnergy = 0.5 * Hammer.Mass * speed * speed; } };
            OnShot += _ownShot; OnStrike += _ownStrike;
            foreach (var p in new[] { "bolt", "firing pin", "extractor", "ejector", "hammer", "hammer spring", "trigger", "trigger spring", "disconnector", "auto sear", "selector", "action spring", "gas tube" }) Part(p);
            Build();
            Hammer.X = OnSear;      // armé, comme monté
        }

        // Ses propres abonnés à ses propres événements, séparés de ceux du monde (TakeListeners).
        readonly Action _ownShot; readonly Action<string, double> _ownStrike;
        /// <summary>
        /// Le fusil monté sur son autre carcasse inférieure : ce mécanisme remplace l'ancien. Les abonnés du monde sont repris (fusil,
        /// rig, mesures, sons), chaque mécanisme garde les siens ; l'état de la carcasse supérieure aussi (porte-culasse, levier
        /// d'armement, couvre-culasse, contenu de la chambre).
        /// </summary>
        public override void TakeListeners(ActionSim from)
        {
            base.TakeListeners(from);
            if (from is M16Action m) { OnShot -= m._ownShot; OnStrike -= m._ownStrike; OnSample = m.OnSample; }
            OnShot -= _ownShot; OnStrike -= _ownStrike; OnShot += _ownShot; OnStrike += _ownStrike;
        }
        /// <summary>Reprend les pièces de la carcasse supérieure d'un autre mécanisme ; celles de la carcasse inférieure (chien, sélecteur, came de rafale) restent comme cette carcasse les avait laissées.</summary>
        public void TakeUpper(M16Action from, double hammer, int mode, int cam)
        {
            ShowFrame(from.Carrier.X, 0, from.ChargingHandle.X, double.IsNaN(hammer) ? Hammer.X : hammer, 0, from.Cover.X, from.Chamber, false, 0, false, false, from.MagRounds, from.MagSeated);
            Cam = cam; if (mode >= 0 && mode < FireModes.Length) Mode = mode;
        }
        /// <summary>
        /// Impulsion du gaz sur la porte-culasse, N s (réglée) : 2,95 la fait partir à 5,07 m/s (BRL 1548 : 5,08 fig. 4, 5,1 fig. 8)
        /// et donne 795 coups/min en AUTO, compte tenu de l'inertie mesurée du chien que la porte-culasse rabat.
        /// </summary>
        public static double GasImpulse = 2.95;
        /// <summary>
        /// Montée et descente de la poussée du gaz, s, et son délai après le passage de la balle devant l'évent. Lu dans BRL 1548
        /// (M16A1 tiré sur affût, pressions en fonction du temps) : la pression à l'évent saute à -0,22 ms (fig. 7), celle de la
        /// cavité de la porte-culasse décolle à 0,0 et culmine à 0,64 ms, 2,5 kpsi (fig. 5 et 8) ; l'aire de sa descente vaut
        /// 1,46 ms de son pic (fig. 8). La vitesse mesurée plafonne à 16,8 ft/s (5,1 m/s), valeur sur laquelle GasImpulse est réglée.
        /// </summary>
        public const double GasRise = 0.00064, GasFall = 0.00146, GasDelay = 0.00022;
        /// <summary>Poussée actuelle en part du pic de la poussée complète (impulse / (rise / 2 + fall)) : le gaz dans la clé et la chambre, de 0 à environ 1.</summary>
        public double GasShare => GasNow / (GasImpulse / (GasRise / 2 + GasFall));
        /// <summary>
        /// Énergie de mise à feu certaine de l'amorce, N m : 12 in-oz sans mise à feu, 48 in-oz pour une mise à feu certaine, billes
        /// d'acier lâchées sur un percuteur posé sur une douille amorcée (M16 Rifle Review Panel, annexe 4). Le chien frappe le même
        /// percuteur : avec cette énergie, toutes les amorces partent.
        /// </summary>
        public const double PrimerAllFire = 48 * 0.0070615518;
        /// <summary>
        /// Vitesse minimale du chien au percuteur pour la mise à feu, rad/s : l'énergie de mise à feu certaine dans l'inertie mesurée
        /// du chien (A3 : 175 rad/s ; A2 : 0,4 % de plus). IgniteSpeed est celle du A3, affichée par les mesures.
        /// </summary>
        public static double IgniteSpeedOf(M16Lower lower) => Math.Sqrt(2 * PrimerAllFire / lower.HammerInertia);
        public static readonly double IgniteSpeed = IgniteSpeedOf(M16Lower.A3);

        // Mesures (M16Instruments)
        /// <summary>Toutes les 0,25 ms du temps propre du mécanisme : le replay et le tracé de course gardent leur cadence au ralenti.</summary>
        public event Action OnSample;
        public const double SampleEvery = 0.00025;
        /// <summary>
        /// Poussée du gaz sur la clé et son pic depuis le dernier tir, N ; vitesse maximale de la porte-culasse au dernier recul, m/s ;
        /// dernier coup du chien sur le percuteur, rad/s et J.
        /// </summary>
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
            // Le cliquet de l'assistance descend sur le cran qui se trouve sous lui quand le poussoir quitte sa position.
            if (Assist.X <= AssistHome) _assistTooth = ToothUnder(Carrier.X);
            // Cartouche qui se loge pendant que les tenons se verrouillent : la résistance qui arrête une porte-culasse ramenée
            // doucement à la main avant la batterie (SeatDrag).
            Carrier.Friction = CarrierFriction + (Chamber != Chamber.Empty && Carrier.X > CamDwell && Carrier.X < SeatDragTo ? SeatDrag : 0);
        }

        // Douille sur la tête de culasse, poussée de l'éjecteur
        /// <summary>
        /// Rotation que la carcasse, l'extension de canon et la porte-culasse laissent à la douille autour de la griffe de
        /// l'extracteur, selon le recul de la tête de culasse (mm, degrés). Mesuré sur l'export : douille en solide de révolution,
        /// bourrelet tenu par la griffe (22,5° au-dessus de la droite, culasse déverrouillée), tournée jusqu'au premier contact.
        /// Au-delà de 54,3 mm, son collet dégage le bord avant de la fenêtre et elle tourne librement (EjectAt).
        /// </summary>
        public static readonly double[] CaseWallMm = { 0, 18, 19, 31, 32, 33, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 51.1, 51.5, 52, 52.5, 53, 53.5, 53.6, 53.7, 53.8, 53.9, 54.0, 54.1, 54.2, 54.3 },
            CaseWallDeg = { 0, 0, 0.5, 0.66, 1.38, 2.09, 2.16, 3.06, 4.28, 4.84, 4.78, 6.12, 6.5, 6.5, 7.75, 8.62, 5.78, 5.75, 6.5, 7.03, 7.84, 8.34, 8.78, 9.0, 9.97, 10.91, 11.72, 12.5, 14.16, 15.97, 90 };
        /// <summary>Griffe de l'extracteur sur le bourrelet, repère du fusil, culasse déverrouillée : 22,5° au-dessus de la droite, au rayon de 4,737 mm (mesuré).</summary>
        public const double ClawDeg = 22.5, RimR = 0.004737;
        /// <summary>
        /// Éjecteur : à 4,27 mm de l'axe de la culasse, à l'opposé de la griffe, il fait pivoter la douille autour de la griffe sur un
        /// bras de 9,0 mm ; il dépasse de la tête de 2,883 mm.
        /// </summary>
        public const double EjectorArm = RimR + 0.00427, EjectorStroke = 0.002883;
        /// <summary>
        /// Ressort d'éjecteur 8448516 rév. G (TDP p. 58 ; 27 spires, 0,926 libre, 0,650 jointif max) : 2,94 lb ± 0,30 à 0,850 in,
        /// 5,50 lb ± 0,25 à 0,784, soit 38,8 lb/in. Dans l'alésage de la culasse, derrière l'éjecteur (plans 8448510, 8448515), il
        /// mesure 0,670 in éjecteur affleurant et 0,784 sorti : 9,92 lb comprimé, 5,50 lb sorti.
        /// </summary>
        public const double EjectorOut = 5.50 * 4.44822, EjectorPressed = EjectorOut + (5.50 - 2.94) / (0.850 - 0.784) * (0.784 - 0.670) * 4.44822;
        /// <summary>
        /// Douille tirée : 6,6 g (les 190 gr de la M855 moins la balle de 62 gr et les 26,1 gr de poudre, TM 43-0001-27 p. 10-19),
        /// centre à 14,9 mm du culot, 2,86e-6 kg m2 autour de la griffe (centre et inertie estimés : culot et paroi fine conique).
        /// </summary>
        public const double CaseMass = 0.0066, CaseCentre = 0.0149, CaseInertia = 2.86e-6;
        /// <summary>Rotation actuelle de la douille autour de la griffe (rad, collet vers le côté de la griffe : vers l'extérieur et le haut par la fenêtre) et sa vitesse (rad/s).</summary>
        public double CaseTurn, CaseSpin;
        // Recul de la tête de culasse depuis la batterie, m (la douille la suit).
        double FaceBack => Math.Max(0, Carrier.X - BoltPickUp);
        void StepCase(double h)
        {
            var br = Breech;
            if (br == null || !br.CaseOnBolt) { CaseTurn = 0; CaseSpin = 0; return; }
            double wall = deg(Interp(CaseWallMm, CaseWallDeg, FaceBack / Mm));
            double tau = Has("ejector") ? EjectorTorque(CaseTurn) : 0;
            CaseSpin += tau / CaseInertia * h; double next = CaseTurn + CaseSpin * h;
            // Contre les parois : elle s'y appuie et ne tourne qu'au rythme où elles s'ouvrent.
            if (next > wall) { next = Math.Max(0, wall); CaseSpin = Math.Max(0, (next - CaseTurn) / h); }
            CaseTurn = next;
        }
        // Couple de l'éjecteur sur le culot autour de la griffe, N m : son ressort à la course qu'il lui reste, sur son bras.
        static double EjectorTorque(double turn)
        {
            double e = EjectorArm * Math.Sin(turn); if (e >= EjectorStroke || turn < 0) return 0;
            double f = EjectorPressed - (EjectorPressed - EjectorOut) * e / EjectorStroke;
            return f * EjectorArm * Math.Cos(turn);
        }
        /// <summary>Saillie actuelle de l'éjecteur hors de la tête de culasse, m (0 affleurant avec une douille, EjectorStroke sans).</summary>
        public double EjectorOutNow => Breech != null && Breech.CaseOnBolt ? Math.Min(EjectorStroke, EjectorArm * Math.Sin(CaseTurn)) : EjectorStroke;
        /// <summary>
        /// Vitesse de rotation de la douille quand elle quitte la griffe, rad/s : celle qu'elle avait, plus le travail restant du
        /// ressort d'éjecteur sur le reste de sa course.
        /// </summary>
        public double ReleaseSpin()
        {
            double e0 = Math.Min(EjectorStroke, EjectorArm * Math.Sin(Math.Max(0, CaseTurn))), k = (EjectorPressed - EjectorOut) / EjectorStroke;
            double w = Has("ejector") ? EjectorPressed * (EjectorStroke - e0) - 0.5 * k * (EjectorStroke * EjectorStroke - e0 * e0) : 0;
            return Math.Sqrt(CaseSpin * CaseSpin + 2 * Math.Max(0, w) / CaseInertia);
        }
        /// <summary>Rotation à laquelle la douille quitte la griffe : course de l'éjecteur épuisée (18,7°), rad.</summary>
        public static readonly double CaseLeavesAt = Math.Asin(EjectorStroke / EjectorArm);
        /// <summary>Axe de rotation de la douille (repère du fusil, X à droite, Y en haut, Z vers la bouche) : perpendiculaire au rayon de la griffe, le collet part vers le côté de la griffe.</summary>
        public static readonly double[] CaseAxis = { -Math.Sin(ClawDeg * Math.PI / 180), Math.Cos(ClawDeg * Math.PI / 180), 0 };
        /// <summary>
        /// Vitesse du centre de la douille quand elle quitte la griffe, repère du fusil (m/s) : recul de la culasse plus rotation
        /// autour de la griffe à spin (rad/s), douille tournée de CaseLeavesAt. Au tir : environ 3,0 à droite, 1,2 vers le haut et
        /// 4,1 vers l'arrière, d'où une chute vers 4-5 heures.
        /// </summary>
        public void CaseThrow(double spin, out double vx, out double vy, out double vz)
        {
            double c = Math.Cos(ClawDeg * Math.PI / 180), s = Math.Sin(ClawDeg * Math.PI / 180);
            // De la griffe au centre de la douille, avant rotation : en travers du bourrelet jusqu'à l'axe, puis vers l'avant le long de celui-ci.
            double[] r = Rot(CaseAxis, CaseLeavesAt, new[] { -RimR * c, -RimR * s, CaseCentre });
            double[] a = CaseAxis;
            vx = spin * (a[1] * r[2] - a[2] * r[1]); vy = spin * (a[2] * r[0] - a[0] * r[2]); vz = spin * (a[0] * r[1] - a[1] * r[0]) - Math.Max(0, Carrier.V);
        }
        /// <summary>v tourné de ang (rad) autour de l'axe unitaire a (sens direct, comme Quaternion.AngleAxis).</summary>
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

        // Gâchette auto et came de rafale
        /// <summary>
        /// Rotation de la gâchette auto dans le repère du modèle (degrés autour de +X par son axe ; + : haut vers l'avant). En SEMI et
        /// SAFE, la came du sélecteur la tient à 0. En AUTO ou BURST, son ressort la plaque sur le sélecteur à -20,15°, où son crochet
        /// prend le chien qui revient de sous la porte-culasse (AutoSearHoldDeg) ; le dos du chien la repousse en avant quand il
        /// recule au-delà (SearByHammer) ; l'épaulement de la porte-culasse la fait avancer sur ses 3,41 derniers mm et libère le
        /// chien à 1,713 (SearByCarrier, TripAt). Tout est mesuré sur les meshes, en tournant la gâchette jusqu'au contact de chaque pièce.
        /// </summary>
        public double AutoSearModelDeg { get; private set; }
        /// <summary>Rotation de la came de rafale du A2 dans le repère du modèle (degrés autour de +X par l'axe du chien) : rotation du chien plus les crans parcourus.</summary>
        public double BurstCamModelDeg => HammerModelDeg + _camOff;
        /// <summary>
        /// Point où le bec du disconnecteur de rafale tombe dans la dent suivante de la came quand le chien recule sous la
        /// porte-culasse, pour le cran visé (1, 2, puis le profond, 0) : rotation de la came depuis la face de dent où elle reposait,
        /// degrés. Ce sont les 65° de course (51,5 à -13,5) moins les 8,4, 5,1 et 3,6° de chute avant la fin (mesuré sur les meshes,
        /// came reconstruite d'après le plan 9349108). Un cran par course, aucun pour une manœuvre à la main depuis l'armé (13,5°).
        /// Au montage, la came repose à 0,8° de la face du bec.
        /// </summary>
        public static readonly double[] CamDropTravel = { 61.4, 56.6, 59.9 };
        public const double CamRestOffDeg = 0.8;
        public const double SearSetDeg = -20.15;
        /// <summary>Rotation minimale que la porte-culasse laisse à la gâchette selon sa course (mm, degrés ; mesuré).</summary>
        public static readonly double[] SearByCarrierMm = { 0, 0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 2.75, 3.0, 3.25, 3.408 },
            SearByCarrierDeg = { 0.05, -1.50, -3.05, -4.55, -6.05, -7.55, -9.00, -10.50, -11.95, -13.40, -14.85, -16.30, -17.75, -19.20, -20.15 };
        /// <summary>
        /// Rotation minimale que laisse le dos du chien, selon son avance sur AutoSearHoldDeg quand il recule au-delà (degrés, degrés ;
        /// mesuré). La première valeur est celle où la gâchette libère le chien retenu (-10,25) ; la pente atteint l'angle armé 6° en
        /// avant de la retenue.
        /// </summary>
        public static readonly double[] SearByHammerDeg = { 0, 0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 2.75, 3.0, 3.25, 3.5, 4.0, 4.5, 5.0, 5.5, 6.0 },
            SearByHammerSear = { -10.25, -10.55, -10.85, -11.15, -11.50, -11.85, -12.20, -12.60, -12.95, -13.25, -13.65, -14.00, -14.40, -14.80, -15.25, -16.20, -17.20, -18.15, -19.10, -20.10 };
        /// <summary>Avance du chien sur la retenue à laquelle son dos atteint la gâchette, degrés (dernière valeur de SearByHammerDeg).</summary>
        public const double SearByHammerSpan = 6.0;
        bool _hookPast; double _camOff, _camStop = CamRestOffDeg, _camHam = double.NaN;
        void StepSearAndCam()
        {
            double hm = HammerModelDeg, hold = Lower.AutoSearHoldDeg;
            // Crochet du chien derrière la gâchette (il l'a dépassée en reculant) ou devant (il l'a dépassée en avançant, ou n'est jamais revenu si loin).
            if (hm < hold - 0.05) _hookPast = true; else if (hm > hold + SearByHammerSpan) _hookPast = false;
            double a = 0;
            if (Has("auto sear") && FullOn() && Has("selector"))
            {
                a = Math.Max(SearSetDeg, Interp(SearByCarrierMm, SearByCarrierDeg, Carrier.X / Mm));
                if (!_hookPast && hm >= hold && hm < hold + SearByHammerSpan) a = Math.Max(a, Interp(SearByHammerDeg, SearByHammerSear, hm - hold));
            }
            AutoSearModelDeg = a;
            // Came de rafale : son ressort d'embrayage la fait tourner avec le chien. Quand le chien recule sous la porte-culasse, le
            // bec glisse sur le dos de la dent et tombe devant la suivante (un cran : 60°, six dents) ; à la chute du chien, la face
            // crochue de la dent rencontre le bec et la came reste en place pendant que le chien glisse dans son embrayage
            // (TM 23&P 3-18 c (g) : « rotate one notch as the hammer is forced back »).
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

        // Assistance à la fermeture
        /// <summary>Course du poussoir, m (7,22 mm, à 20° de l'axe de l'âme, vers l'avant).</summary>
        public static readonly double AssistStroke = 7.22 * Mm;
        /// <summary>
        /// Masse en mouvement quand on pousse : poussoir 8448546, chapeau 9349084, cliquet 8448543 et arrêtoir 8448544, tous en acier
        /// (meshes : 8,19 + 8,76 + 2,55 + 0,21 g), goupilles et ressort de cliquet 0,29 g, et un tiers des 1,15 g du ressort de
        /// rappel : 20,4 g.
        /// </summary>
        public const double AssistMass = 0.0204;
        /// <summary>Longueur montée du ressort de rappel le long du poussoir (in, mesuré sur l'export), et sa charge selon la longueur (plan 8448540 : 4,0 lb à 0,630, 1,13 libre).</summary>
        public const double AssistSeatedIn = 0.691;
        public static double AssistSpringLb(double lengthIn) => 4.0 / (1.13 - 0.630) * (1.13 - lengthIn);
        const double AssistHome = 0.0002;
        /// <summary>
        /// Cliquet contre les crans de la porte-culasse, mesuré sur l'export (porte-culasse reculée par pas de 0,1 mm, poussoir enfoncé
        /// par pas de 0,05 mm jusqu'au contact). En batterie, contact à 7,1 mm ; à 2,2 mm de recul, à 5,2 ; entre 2,2 et 2,85 mm, la
        /// dent tombe sur le plat entre deux crans et s'y arrête ; plus loin, elle tombe dans le cran suivant, 3,175 mm plus loin (pas
        /// de 0,125 in). Par paires : course du poussoir et recul maximal de la porte-culasse à ce point (mm) ; au-delà de 7,1, le
        /// poussoir bute sur une porte-culasse en place.
        /// </summary>
        public static readonly double[] AssistPlungerMm = { 0, 5.0, 5.15, 5.2, 5.3, 5.65, 6.15, 6.6, 7.1, 7.22 }, AssistCarrierMm = { 50, 50, 2.85, 2.2, 2.0, 1.5, 1.0, 0.5, 0, -0.115 };
        public static readonly double SerrationPitch = 0.125 * In;
        int _assistTooth = -1;
        // Dent acier contre acier : une main qui pousse contre une porte-culasse bloquée (en place ou retenue) ne doit pas enfoncer
        // le poussoir petit à petit (le solveur laisse une main qui force un contact gagner un peu à chaque pas). On ramène donc le
        // poussoir au contact de la dent.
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
            return k >= 0 && k <= 7 ? k : -1;      // huit crans (mesuré : z -143,75 à -121,25 mm sur le flanc droit de la porte-culasse)
        }
        /// <summary>Main sur le poussoir : l'enfonce jusqu'à Target (m), ou non.</summary>
        public HandDrive AssistHand => _assistHand;
        public readonly Contact Pawl;
        /// <summary>
        /// Porte-culasse ramenée doucement à la main avec une cartouche : elle s'arrête avant la batterie, car l'épaulement de la
        /// cartouche qui se loge et les tenons qui se verrouillent demandent plus que les 5,6 lb du ressort une fois sa vitesse
        /// épuisée (lâchée, elle passe sur son élan : 36 N sur 0,43 mm, c'est 0,015 J de ses 4). Agit de la fin de la partie droite
        /// de la came à 1,5 mm de recul, la zone que l'assistance atteint. 36 N (estimé).
        /// </summary>
        public const double SeatDrag = 36, CarrierFriction = 3;
        public static readonly double SeatDragTo = 0.0015;
        /// <summary>Verrouillée : porte-culasse dans la partie droite de la came, le chien peut faire partir le coup.</summary>
        public bool InBattery => Carrier.X < LockedBelow;
        /// <summary>Image de replay (M16Instruments.Show) : pièces libres à leur position, chambre, cartouche en cours d'alimentation et nombre de cartouches.</summary>
        public void ShowFrame(double carrier, double carrierV, double handle, double hammer, double trigger, double cover, Chamber chamber, bool feeding, double feedT, bool caseOnBolt, bool caseLive, int magRounds, bool magSeated)
        {
            ShowBodies(b => b == Carrier ? carrier : b == ChargingHandle ? handle : b == Hammer ? hammer : b == TriggerShoe ? trigger : b == Cover ? cover : b.X, b => b == Carrier ? carrierV : 0, chamber);
            var br = Breech; br.Feeding = feeding; br.FeedT = feedT; br.CaseOnBolt = caseOnBolt; br.CaseLive = caseLive;
            // Douille telle que l'éjecteur la tient, contre les parois (un replay ne garde pas la rotation).
            CaseTurn = caseOnBolt ? Math.Min(CaseLeavesAt, deg(Interp(CaseWallMm, CaseWallDeg, FaceBack / Mm))) : 0; CaseSpin = 0;
            StepSearAndCam();
            if (Mag.Count != magRounds) Mag.Set(magRounds, null, Mag.Fault);
            Mag.Seated = magSeated;
        }

        /// <summary>
        /// Gravité dans le repère du fusil (X à droite, Y en haut, Z vers la bouche), m/s2 : le rig la met à jour à chaque image selon
        /// la tenue de l'arme. Le levier d'armement libre et le couvre-culasse ouvert y sont sensibles.
        /// </summary>
        public double GravX, GravY = -9.81, GravZ;

        // Couvre-culasse
        /// <summary>Butée d'ouverture du couvre-culasse contre le flanc de la carcasse inférieure, 0,5° avant le contact des meshes (185,0, mesuré).</summary>
        public const double CoverOpenDeg = 184.5;
        /// <summary>Course à laquelle la porte-culasse rencontre le logement du verrou du couvre-culasse en reculant, m (mesuré).</summary>
        public const double CoverKickAt = 0.0136;
        /// <summary>
        /// Couvre-culasse 8448785 : 3,130 x 0,790 in en tôle d'acier de 0,025 in, soit 8 g ; 10 g avec charnière, verrou et logement
        /// (estimé). Inertie d'une plaque de 20 mm de large autour de son axe : m w^2 / 3.
        /// </summary>
        public const double CoverMass = 0.010, CoverInertia = CoverMass * 0.020 * 0.020 / 3;
        /// <summary>Raideur du ressort de couvre-culasse, N m/rad : E d^4 / (64 D n), E 207 GPa, d 0,022 in, D 0,157 in (DI 0,135 + d), n 29,75.</summary>
        public static readonly double CoverSpringRate = 207e9 * Math.Pow(0.022 * In, 4) / (64 * 0.157 * In * 29.75);
        /// <summary>Milieu du couvre-culasse depuis sa charnière, fermé, repère du fusil (X, Y), m : volet à x 12,60, y 1,57 mm, axe à x 16,711, y -6,825 (mesuré).</summary>
        public const double CoverArmX = -0.004108, CoverArmY = 0.008394;
        // Couple du poids du couvre-culasse autour de son axe : son milieu part vers l'extérieur et le bas (rotation autour de -Z,
        // l'axe du rig), d'où la gravité projetée sur ce mouvement, fois le bras.
        double CoverWeight()
        {
            double c = Math.Cos(Cover.X), s = Math.Sin(Cover.X);
            double dx = -CoverArmX * s + CoverArmY * c, dy = -CoverArmX * c - CoverArmY * s;      // d(arm)/d(angle)
            return CoverMass * (GravX * dx + GravY * dy);
        }
        /// <summary>Ouverture du couvre-culasse, degrés.</summary>
        public double CoverDeg => ToDeg(Cover.X);
        /// <summary>Une main sur le levier d'armement presse son verrou.</summary>
        public bool HandleLatchPressed => _handleHand.Holding;

        /// <summary>Angle du chien dans le repère du modèle, degrés (armé 0, + vers l'avant) : la rotation appliquée par le rig.</summary>
        public double HammerModelDeg => ToDeg(Hammer.X) + Lower.HammerOnPinDeg;
        /// <summary>Rotation de la détente dans le repère du modèle, degrés (+ bec vers le haut).</summary>
        public double TriggerModelDeg => ToDeg(TriggerShoe.X / TriggerArm);
        /// <summary>Recul de la culasse avec la porte-culasse, m (0 tant que la porte-culasse ne fait que la tourner).</summary>
        public double BoltBack => Math.Max(0, Carrier.X - BoltPickUp);
        /// <summary>Arrêtoir de culasse levé (il retient la porte-culasse, ou glisse dessous prêt à le faire).</summary>
        public bool CatchUp => BoltCatch.Armed;
        /// <summary>Gâchette auto en position de prendre le chien (AUTO, ou BURST sur le A2).</summary>
        public bool AutoSearSet => FullOn();

        bool FullOn() => CurrentMode.Kind == FireModeKind.Auto || CurrentMode.Kind == FireModeKind.Burst;
        // SEMI : le disconnecteur prend toujours le chien. BURST (A2) : seulement sur le cran profond de la came. AUTO (A3) : jamais.
        bool DisconnectorOn() => CurrentMode.Kind == FireModeKind.Semi || (CurrentMode.Kind == FireModeKind.Burst && Cam == 0);
        protected override double RestAt(Body b) => b == Hammer ? OnSear : base.RestAt(b);
        protected override object SaveExtra() => Cam;
        protected override void LoadExtra(object extra) { if (extra is int c) Cam = c; }
        /// <summary>
        /// SAFE seulement chien armé (TM 23&P p. 206, étape 16 : « with the hammer down the selector will not go to SAFE ») : la came
        /// du sélecteur rencontre la queue de détente, qu'un chien abattu laisse relevée.
        /// </summary>
        public override int Mode
        {
            get => base.Mode;
            set { if (value >= 0 && value < FireModes.Length && FireModes[value].Kind == FireModeKind.Safe && (Hammer != null && Hammer.X > OnSear + deg(3) || !Has("selector"))) return; base.Mode = value; }
        }
        /// <summary>SAFE seulement avec le sélecteur en place : c'est son méplat qui bloque la queue de détente.</summary>
        public override bool Safe => base.Safe && Has("selector");
    }
}

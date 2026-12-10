using System;
using Lockwork.Sim;
using Lockwork.Sim.Kit;
using static Lockwork.Sim.Kit.U;

namespace Lockwork.M590
{
    /// <summary>
    /// Mécanisme du M590A1, sur l'archétype PumpShotgun du kit avec les cotes relevées sur le modèle. La pompe est menée par la main :
    /// ses 12 premiers mm ne déplacent que la glissière de culasse, dont le bossage quitte le verrou, qui bascule de 8° hors de
    /// l'extension de canon ; ensuite la culasse recule avec elle sur 80 mm. La tête de culasse puis la glissière repoussent le chien
    /// au-delà de la gâchette ; les extracteurs amènent l'étui sur l'éjecteur fixe à 67 mm ; l'élévateur descend, l'arrêtoir de
    /// cartouche en laisse passer une, et en fin de course l'élévateur la relève devant la tête de culasse. En avant, la culasse la
    /// pousse en chambre et le bossage remonte le verrou dans le canon.
    /// Chien armé, le verrou de pompe bloque la pompe fermée ; l'ergot de la biellette du chien qui tombe écarte le levier, tout
    /// comme un doigt sur le levier derrière le pontet. La sûreté de poignée bloque la détente via le connecteur. Après un tir, le
    /// disconnecteur tient la détente écartée de la gâchette jusqu'à ce qu'on la relâche : pompé détente tenue, le chien reste armé.
    /// Angle du chien : celui du modèle, en degrés depuis sa pose de construction vers le percuteur (repos de l'export à 0 ; la
    /// glissière le repousse à 23, la gâchette le tient à 26,25, il touche la tête du percuteur à 91).
    /// </summary>
    public sealed class M590Action : ActionSim
    {
        public readonly Body Forend, Bolt, BoltLock, Elevator, Hammer, TriggerShoe;
        public readonly Barrel Bore;
        /// <summary>Sept cartouches M162 dans le tube (TM 9-1005-338 p. 18 et tableau 1 : 7 dans le magasin, 8 avec une chambrée).</summary>
        public readonly TubeMagazine Tube = new TubeMagazine(7);
        public readonly Catch ActionLock, FullCock, TangSafety;

        // Pompe (glissière de manœuvre et ses barres), en m depuis la position fermée.
        /// <summary>Course de 92 mm, dont les 12 premiers sont le jeu de la glissière de culasse avant de libérer le verrou.</summary>
        public new const double Stroke = 0.092;
        public const double UnlockTravel = 0.012;
        /// <summary>Course de la culasse, 80 mm.</summary>
        public const double BoltStroke = Stroke - UnlockTravel;
        /// <summary>Le crochet du verrou de pompe rencontre l'extrémité de la barre gauche après 1,25 mm (relevé sur le modèle).</summary>
        public const double LockAt = 0.00125;
        /// <summary>Le verrou de culasse bascule de 2 mm de course de la pompe jusqu'à ses 8° à 12 mm (le bossage quitte son pied ; début estimé, fin relevée).</summary>
        public static readonly double LockTilt = deg(8);

        // Culasse, en m depuis la batterie.
        /// <summary>La tête de culasse rencontre le culot de la cartouche relevée par l'élévateur (x -83,4 mm, contre la face du boîtier de détente) à 67,4 mm (relevé).</summary>
        public const double StripAt = 0.0674;
        /// <summary>
        /// L'étui tiré, tenu par les extracteurs, rencontre l'éjecteur à 67,75 mm (relevé). À ce point, le bras de l'élévateur a
        /// commencé à descendre et laisse l'étui pivoter autour de la griffe droite ; il est forcé jusqu'à sa libération à 13,5°
        /// avant 72,75 mm.
        /// </summary>
        public const double EjectAt = 0.06775;
        public new const double ChamberAt = 0.0008;
        public const double ExtractAt = 0.0005;

        // Élévateur : rad, 0 en haut (pose pompe fermée, sous la glissière de culasse), + vers le bas ; la carcasse l'arrête à 15,1°.
        /// <summary>Descente de 13,6° en fin de course : le haut du berceau 0,3 mm sous une cartouche libérée du tube (pivot en x -155,3, z -1,4).</summary>
        public static readonly double ElevatorDown = deg(13.6);
        /// <summary>
        /// Commande de l'élévateur, comme sur l'arme réelle (US 11,598,596 : pas de ressort, l'élévateur lourd à l'avant repose sur la
        /// glissière de culasse). Une partie large de la glissière tient l'avant des bras levé sur les 37 premiers mm, les cames avant
        /// tiennent le genou ensuite, et en fin de course elles le laissent descendre pendant que les cames arrière lèvent son coin
        /// arrière (relevé tous les 0,5 mm dans les deux sens : à moins de 1,0° de cette loi partout). En haut jusqu'à 80 mm de
        /// course, puis descente régulière (raccords de 0,5 mm) jusqu'à 13,6° à 90,5 mm, où l'arrêtoir libère une cartouche ; à
        /// l'inverse en revenant, si bien que la cartouche est relevée à 80 mm, avant que la tête de culasse n'atteigne son culot à 79,4.
        /// </summary>
        public const double CamFrom = 0.080, CamTo = 0.0905, CamBlend = 0.0005, ReleaseAt = 0.0905;
        /// <summary>Angle de l'élévateur donné par la came pour une course s de la pompe, rad.</summary>
        public static double CamAngle(double s)
        {
            if (s <= CamFrom) return 0;
            if (s >= CamTo) return ElevatorDown;
            double len = CamTo - CamFrom, u = s - CamFrom, v = ElevatorDown / (len - CamBlend);
            if (u < CamBlend) return 0.5 * v / CamBlend * u * u;
            if (u > len - CamBlend) return ElevatorDown - 0.5 * v / CamBlend * (len - u) * (len - u);
            return v * (u - 0.5 * CamBlend);
        }
        /// <summary>Course de la pompe à laquelle la came place l'élévateur à un angle donné (inverse de CamAngle), m.</summary>
        public static double CamTravel(double angle)
        {
            if (angle <= 0) return CamFrom;
            if (angle >= ElevatorDown) return CamTo;
            double len = CamTo - CamFrom, v = ElevatorDown / (len - CamBlend), a0 = 0.5 * v * CamBlend;
            if (angle < a0) return CamFrom + Math.Sqrt(2 * angle * CamBlend / v);
            if (angle > ElevatorDown - a0) return CamTo - Math.Sqrt(2 * (ElevatorDown - angle) * CamBlend / v);
            return CamFrom + angle / v + 0.5 * CamBlend;
        }

        // Deux cartouches dans le mécanisme. L'alimentation est poussée : la tête de culasse ne fait que pousser la cartouche, les
        // extracteurs ne prennent son bourrelet qu'à la toute fin. Une cartouche à moitié engagée quand on recule la pompe reste où
        // elle est ; ce qu'elle devient quand l'élévateur descend, et ce que devient la suivante que l'arrêtoir laisse alors passer
        // dessous, est traité dans BeforeStep.
        /// <summary>
        /// Le sertissage de la cartouche relevée est à cette distance derrière l'entrée de la chambre (culot à -83,4 mm, 64,3 mm de
        /// long, entrée à -16) : les 3,1 premiers mm de poussée n'en font rien entrer.
        /// </summary>
        public const double NoseToChamber = 0.0031;
        /// <summary>
        /// Une cartouche engagée d'au moins cette longueur se coince dans la chambre (étui de 20,3 mm de travers dans une chambre de
        /// 20,6) et y reste suspendue quand l'élévateur descend ; en deçà, elle bascule et redescend avec l'élévateur. m ; estimé.
        /// </summary>
        public double ChamberHolds = 0.010;
        /// <summary>
        /// Angle de l'élévateur auquel une cartouche posée dessus touche le dessous de celle suspendue en chambre (culot 21,4 mm
        /// sous elle, à 9,3°), et auquel son propre dessous vient sur une cartouche glissée en dessous (1,5°). Estimé d'après les poses relevées.
        /// </summary>
        public static readonly double LiftStopsAt = deg(9.3), DropStopsAt = deg(1.5);
        /// <summary>
        /// Deuxième cartouche que l'arrêtoir n'a pas retenue : elle attend 3,3 mm hors du tube contre l'ogive de celle sur
        /// l'élévateur, et quand l'élévateur relève celle-ci (à partir de 9°), le ressort du magasin la pousse sous l'élévateur
        /// jusqu'à 26 mm, où son bourrelet accroche le dessous de l'élévateur. m, m/s (environ 25 N de ressort sur la colonne : estimé).
        /// </summary>
        public const double UnderOutMin = 0.0033, UnderOutMax = 0.026, UnderSpeed = 1.2;
        public static readonly double UnderFrom = deg(9);
        /// <summary>L'éjecteur a chassé l'étui à 72,75 mm de course de culasse : une course arrêtée avant n'éjecte rien.</summary>
        public const double EjectDoneAt = 0.07275;
        /// <summary>Cartouche sortie du tube sous l'élévateur, de combien (m), et son type.</summary>
        public bool ShellUnder { get; private set; }
        public double UnderOut { get; private set; }
        public RoundKind UnderKind { get; private set; }
        /// <summary>Nombre de cartouches redescendues avec l'élévateur (pompe reculée avant qu'elles soient assez engagées).</summary>
        public int FellBack;

        // Chien : rad, angle du modèle (0 à la construction, + vers le percuteur).
        public static readonly double HammerBack = deg(20), Cocked = deg(26.25), StrikeAt = deg(90.5), HammerFwd = deg(91);
        // Position la plus avancée possible du chien selon la course de la pompe (mm, degrés) : poussé par la tête de culasse, puis
        // tenu par le dessous de la glissière (relevé tous les 2 à 10 mm : libre jusqu'à 90 avant 12, 74 à 20, 23 à partir de 60).
        static readonly double[] HamS = { 12, 14, 16, 18, 20, 24, 28, 30, 32, 36, 40, 44, 48, 50, 55, 60, 92 },
            HamDeg = { 91.5, 86.5, 82.5, 78, 74, 64, 54.5, 50.5, 46.5, 40, 35, 30.5, 27.3, 26, 24.2, 23, 23 };
        /// <summary>L'ergot de la biellette du chien qui tombe atteint le doigt du verrou de pompe à 72° et a écarté le levier de la barre (3°) à 85 (relevé).</summary>
        public static readonly double TripsLock = deg(83);

        // Détente : m au doigt, 25 mm sous son axe (milieu de la lame, mesuré sur le modèle).
        /// <summary>Course de 8,75° jusqu'à la butée sur l'axe du ressort de chien, soit 3,8 mm au doigt ; la gâchette libère le chien à 6,25°, 2,7 mm (relevé).</summary>
        public const double TriggerTravel = 0.0038, Break = 0.0027, Reset = 0.0015;
        /// <summary>Poids de détente d'environ 8,5 lb (valeur usine du 590A1) ; la part du ressort au doigt est estimée.</summary>
        public const double PullLbf = 8.5;

        /// <summary>Un doigt sur le levier du verrou de pompe derrière le pontet : libère la pompe chien armé.</summary>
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
            // M162 calibre 12, chevrotine 00 : 1 325 ft/s et 11 000 psi (TM 43-0001-27 p. 2-7 et 2-9, nombre de plombs non précisé) ;
            // 9 plombs de 53,8 gr d'après la charge de 736 gr de la fiche. Âme de 18,52 mm (0,729 in), étui serti de 64,3 mm, poudre
            // environ 2 g (estimé, comme l'archétype).
            var shell = new Cartridge { Name = "12 gauge 00 buckshot M162", BulletMass = 9 * 53.8 * Gr, PowderMass = 2.0 * G, MuzzleVelocity = 1325 * 0.3048, PeakPressure = 11000 * 6894.76, Bore = 18.52 * Mm, CaseLength = 64.3 * Mm, Pellets = 9, GasFactor = 1.5 };
            Bore = AddBarrel(new Barrel(shell, 0.508));          // canon de 20 in
            Feed = Tube;

            // Pompe : tube et barres de la glissière de manœuvre (29,2 cm3 d'acier, 229 g) et garde-main polymère (environ 120 g, estimé).
            Forend = Linear("forend", 0.35, 0, Stroke); Forend.Friction = 6; Main = Forend;      // frottement de l'archétype (estimé)
            _hand = Handle(Forend, pushMax: 250, pullMax: 250);
            // Culasse (27,6 cm3 d'acier, 216 g ; environ 0,27 kg avec verrou, percuteur et extracteurs), après les 12 mm de la glissière.
            Bolt = Linear("bolt", 0.27, 0, BoltStroke).Follows(Forend, Curve.Ramp(UnlockTravel, 0, Stroke, BoltStroke)); Bolt.Requires = "bolt";
            BoltLock = Angular("bolt lock", 1e-6, 0, LockTilt).Follows(Forend, Curve.Ramp(0.002, 0, UnlockTravel, LockTilt));
            // Élévateur, mené par les barres (BeforeStep).
            Elevator = Angular("elevator", 2e-6, 0, ElevatorDown); Elevator.Requires = "elevator";

            // Chien : 2,24 cm3 d'acier (17,6 g), environ 35 mm avec biellette et poussoir : 1e-5 kg m2 (estimé). Ressort de chien
            // 0,8 N m armé, 0,45 abattu (estimé).
            Hammer = Angular("hammer", 1e-5, HammerBack, HammerFwd); Hammer.Requires = "hammer";
            Hammer.SpringToMax(0.8, 0.45, () => Has("mainspring"), () => WearHammer);
            var hs = new double[HamS.Length]; var hd = new double[HamS.Length];
            for (int i = 0; i < hs.Length; i++) { hs[i] = HamS[i] * Mm; hd[i] = deg(HamDeg[i]); }
            _onHammer = Contact("bolt and slide on the hammer", Forend, Hammer, new Curve(hs, hd), Side.Below);

            // Détente et sûreté de poignée
            TriggerShoe = TriggerOn(Linear("trigger", 0.012, 0, TriggerTravel), fingerForce: 2.5 * PullLbf * Lbf);
            TriggerShoe.Spring(0.6 * PullLbf * Lbf, 0.8 * PullLbf * Lbf, () => Has("trigger spring")); TriggerShoe.Requires = "trigger";
            TangSafety = Catch("tang safety", TriggerShoe, 0.0004, +1, () => Safe);
            FullCock = Catch("sear", Hammer, Cocked, +1, SearIn);
            ActionLock = Catch("action lock", Forend, LockAt, +1, () => Has("action lock") && !LeverPressed && Hammer.X < TripsLock);

            Strike("firing pin", Hammer, StrikeAt, +1, minSpeed: IgniteSpeed, canFire: () => Forend.X < 0.0004 && Has("bolt lock") && Has("barrel"), needs: "firing pin");
            var b = AddBreech(new BreechFeed(Bolt) { StripAt = StripAt, ChamberAt = ChamberAt, ExtractAt = ExtractAt, EjectAt = EjectAt, Lifter = Elevator, LifterUp = deg(0.5), LifterUpDir = -1, NeedsExtractor = "extractors", NeedsEjector = "ejector" });
            // L'arrêtoir et l'interrupteur laissent passer la dernière cartouche sur l'élévateur, une fois celui-ci en bas et la tête
            // de culasse derrière l'emplacement de la cartouche.
            Gate("cartridge stop", Forend, ReleaseAt, +1, v => { if (!b.OnLifter && Tube.Count > 0 && Has("cartridge stop") && Has("magazine spring") && Elevator.X > ElevatorDown - deg(1)) b.LoadLifter(Tube.Release().Value); });
            OnShot += () => _needReset = true;
            OnStrike += (id, speed) => { if (id == "firing pin") { LastStrikeSpeed = speed; LastStrikeEnergy = 0.5 * Hammer.Mass * speed * speed; } };
            foreach (var p in new[] { "bolt", "bolt lock", "barrel", "firing pin", "extractors", "ejector", "hammer", "mainspring", "sear", "sear spring", "disconnector", "trigger", "trigger spring",
                                      "action lock", "elevator", "cartridge stop", "magazine spring", "tang safety" }) Part(p);
            Build();
            Hammer.X = Cocked; base.Mode = 0;
        }

        /// <summary>Vitesse minimale du chien au percuteur pour la mise à feu, rad/s : comme l'AKM, environ un cinquième d'un coup complet (estimé ; le chien arrive vers 300 rad/s).</summary>
        public const double IgniteSpeed = 60;
        /// <summary>Dernier coup du chien sur le percuteur, rad/s et J.</summary>
        public double LastStrikeSpeed, LastStrikeEnergy;

        // L'ergot de la détente tire le disconnecteur, dont la patte tire la branche de la gâchette : elle libère le chien après le
        // départ, sauf en SAFE ou après un tir tant que la détente n'a pas été relâchée. Sans disconnecteur, la détente n'agit sur
        // rien ; sans gâchette ou sans son ressort, rien ne retient le chien.
        bool SearOut() => !Safe && TriggerShoe.X >= Break && Has("trigger") && Has("disconnector") && (WearDisconnector || !_needReset);
        bool SearIn() => Has("sear") && Has("sear spring") && !SearOut();
        /// <summary>SAFE seulement avec le bloc de la sûreté en place.</summary>
        public override bool Safe => base.Safe && Has("tang safety");

        Contact _onHammer;
        protected override void BeforeStep(double h)
        {
            // Disconnecteur : écarté de la gâchette par la glissière dès que la pompe quitte sa position, et après un tir ; il revient
            // une fois la détente relâchée pompe fermée (pompé détente tenue, le chien reste armé : pas de slam-fire).
            if (Forend.X > 0.002) _needReset = true; else if (TriggerShoe.X < Reset) _needReset = false;
            // Élévateur placé par les tenons des barres dans sa rainure de came (sans glissière de manœuvre, rien ne le mène : il reste où il est).
            if (Has("elevator") && Has("bolt")) { Elevator.X = CamAngle(Forend.X); Elevator.V = 0; }
            // Un chien plus avancé que ce que permettent la culasse et sa glissière ne peut venir que d'un saut : le démontage abat le
            // chien boîtier de détente posé, remet la pompe directement aux encoches de la carcasse, et le boîtier revient chien
            // abattu. Le contact n'agit que sur des corps qui se touchent : il laissait le chien là et la première manœuvre après le
            // remontage ne l'armait pas. On le place donc là où la culasse le tient.
            if (Has("hammer") && Has("bolt") && _onHammer.Gap < -deg(2)) { Hammer.X = _onHammer.Map.At(Forend.X); Hammer.V = 0; }
            TwoShells(h);
        }

        // Effet de deux cartouches dans le mécanisme, à chaque pas :
        // - une cartouche lâchée par la culasse trop peu engagée en chambre redescend avec l'élévateur et s'y repose ; l'arrêtoir
        //   n'en laisse alors plus passer ;
        // - une cartouche assez engagée reste suspendue en chambre. Pompe reculée à fond, la suivante passe dessous sur l'élévateur :
        //   double alimentation. En revenant, l'élévateur relève celle-ci contre la cartouche suspendue et s'arrête, la pompe aussi ;
        // - une cartouche glissée hors du tube sous l'élévateur (LetUnder) l'empêche de descendre : la pompe s'arrête avant la fin
        //   de sa course, trop tôt pour éjecter l'étui ou prendre une autre cartouche.
        void TwoShells(double h)
        {
            var br = Breech;
            if (br.Feeding && !br.OnLifter && Elevator.X > deg(0.5) && InChamber < ChamberHolds)
            {
                var k = br.FeedKind; br.Feeding = false; br.FeedT = 0; br.LoadLifter(k); FellBack++;
            }
            double min = 0, max = Stroke; bool noEject = false;
            if (br.Feeding && br.OnLifter)
            {
                double stop = CamTravel(LiftStopsAt);
                if (Forend.X >= stop - 1e-6) min = stop;
            }
            if (ShellUnder)
            {
                // Élévateur en bas et vide : la cartouche sort dessus, comme elle aurait dû.
                if (!br.OnLifter && Elevator.X > ElevatorDown - deg(1) && UnderOut <= UnderOutMin + 1e-6) { ShellUnder = false; UnderOut = 0; br.LoadLifter(UnderKind); }
                else
                {
                    double want = UnderOutMin + (UnderOutMax - UnderOutMin) * Clamp01((UnderFrom - Elevator.X) / (UnderFrom - DropStopsAt));
                    if (want > UnderOut) UnderOut = Math.Min(want, UnderOut + UnderSpeed * h);
                    double g = (UnderOut - UnderOutMin) / (UnderOutMax - UnderOutMin);
                    if (g > 0.02)
                    {
                        double stop = CamTravel(UnderFrom - (UnderFrom - DropStopsAt) * g);
                        if (Forend.X <= stop + 2e-4) { max = stop; noEject = stop - UnlockTravel < EjectDoneAt; }
                    }
                }
            }
            Forend.Min = min; Forend.Max = max;
            br.EjectAt = noEject ? 1 : EjectAt;
        }
        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        /// <summary>Longueur engagée en chambre de la cartouche que pousse la culasse, m (négatif : sertissage pas encore à l'entrée ; 0 si aucune).</summary>
        public double InChamber => Breech.Feeding ? Breech.FeedT * (StripAt - ChamberAt) - NoseToChamber : 0;
        /// <summary>Une cartouche est suspendue en chambre, lâchée par la culasse, et une autre est posée sur l'élévateur en dessous.</summary>
        public bool IsDoubleFed => Breech.Feeding && Breech.OnLifter;
        /// <summary>La pompe est bloquée par deux cartouches : en avançant sur une double alimentation, ou en reculant sur une cartouche sous l'élévateur.</summary>
        public bool LiftStopped => IsDoubleFed && Forend.Min > 0;
        public bool DropStopped => ShellUnder && Forend.Max < Stroke;
        /// <summary>L'arrêtoir laisse passer une deuxième cartouche derrière celle de l'élévateur (arrêtoir usé ou grippé : double alimentation par le tube). Faux s'il y en a déjà une dehors.</summary>
        public bool LetUnder(RoundKind k = RoundKind.Good)
        {
            if (ShellUnder) return false;
            ShellUnder = true; UnderKind = k; UnderOut = UnderOutMin; return true;
        }
        /// <summary>Cartouche sous l'élévateur repoussée au pouce dans le tube au-delà de l'arrêtoir, ou (outOfThePort) retirée par la fenêtre de chargement.</summary>
        public bool ClearUnder(bool outOfThePort)
        {
            if (!ShellUnder) return false;
            ShellUnder = false; UnderOut = 0;
            if (!outOfThePort) Tube.Rounds.Add(UnderKind);
            return true;
        }
        /// <summary>Retire par la fenêtre d'éjection la cartouche suspendue en chambre. Renvoie son type, ou null s'il n'y en a pas.</summary>
        public RoundKind? TakeHanging()
        {
            if (!Breech.Feeding) return null;
            var k = Breech.FeedKind; Breech.Feeding = false; Breech.FeedT = 0; return k;
        }
        /// <summary>La cartouche de l'élévateur peut être repoussée dans le tube : seulement élévateur en bas, quand elle est alignée avec le tube.</summary>
        public bool LiftedBackToTube => Breech.OnLifter && !Tube.Full && Has("cartridge stop") && Elevator.X > ElevatorDown - deg(1.5);
        public bool PushLiftedBack()
        {
            if (!LiftedBackToTube) return false;
            Breech.OnLifter = false; Tube.Load(Breech.LifterKind); return true;
        }
        /// <summary>Départ d'un exercice de dégagement : une cartouche suspendue avec cette longueur engagée en chambre, comme après une course avant interrompue.</summary>
        public void SetHanging(double inChamber, RoundKind k = RoundKind.Good)
        {
            ClearChamberOnly();
            Breech.CaseOnBolt = false; Breech.Feeding = true; Breech.FeedKind = k;
            Breech.FeedT = Clamp01((inChamber + NoseToChamber) / (StripAt - ChamberAt));
        }
        void ClearChamberOnly() { bool on = Breech.OnLifter; var k = Breech.LifterKind; ClearChamber(); if (on) Breech.LoadLifter(k); }
        protected override double RestAt(Body b) => b == Hammer ? Cocked : b == Forend ? 0 : base.RestAt(b);
        sealed class Extra { public bool NeedReset, Under; public double UnderOut; public RoundKind UnderKind; }
        protected override object SaveExtra() => new Extra { NeedReset = _needReset, Under = ShellUnder, UnderOut = UnderOut, UnderKind = UnderKind };
        protected override void LoadExtra(object extra)
        {
            var e = extra as Extra;
            _needReset = e != null && e.NeedReset; ShellUnder = e != null && e.Under; UnderOut = e != null ? e.UnderOut : 0; UnderKind = e != null ? e.UnderKind : RoundKind.Good;
        }

        // Chargement à la main
        /// <summary>Cartouche poussée au pouce dans le tube par la fenêtre de chargement, pompe fermée ou ouverte.</summary>
        public bool LoadTube(RoundKind k = RoundKind.Good) => Has("cartridge stop") && Tube.Load(k);
        /// <summary>Le tube peut prendre une cartouche maintenant (de la place, et la fenêtre pas masquée par une cartouche posée sur l'élévateur).</summary>
        public bool TubeTakes => !Tube.Full && Has("cartridge stop") && !ShellUnder && !(Breech.OnLifter && Elevator.X > deg(1));
        /// <summary>
        /// Cartouche posée sur l'élévateur par la fenêtre d'éjection, mécanisme ouvert (manuel du 500, p. 9 : la cartouche peut être
        /// introduite directement en chambre ou posée sur l'élévateur) : pompe ouverte au-delà du point où la tête de culasse dégage
        /// l'élévateur, rien dessus, chambre vide.
        /// </summary>
        public bool PlaceOnElevator(RoundKind k = RoundKind.Good)
        {
            return Forend.X >= StripAt + UnlockTravel + 0.002 && !Breech.OnLifter && !Breech.Feeding && Breech.LoadLifter(k);
        }
        /// <summary>Pas sous une cartouche suspendue en chambre : elle occupe la fenêtre.</summary>
        public bool ElevatorTakes => Forend.X >= StripAt + UnlockTravel + 0.002 && !Breech.OnLifter && !Breech.CaseOnBolt && !Breech.Feeding && Has("elevator");

        // Mesures (M590Instruments), comme sur le M1911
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
        /// <summary>Image de replay : pièces libres à leur position, chambre et nombre de cartouches du tube.</summary>
        public void ShowFrame(double forend, double forendV, double hammer, double trigger, Chamber chamber, int tube)
        {
            ShowBodies(x => x == Forend ? forend : x == Hammer ? hammer : x == TriggerShoe ? trigger : x.X, x => x == Forend ? forendV : 0, chamber);
            if (Tube.Count != tube) Tube.Set(tube, null, Tube.Fault);
        }
        /// <summary>Au repos : fermé, chien armé, en SAFE.</summary>
        public override void AtRest() { Forend.Min = 0; Forend.Max = Stroke; ShellUnder = false; UnderOut = 0; base.AtRest(); Hammer.X = Cocked; _needReset = false; base.Mode = 0; }

        // État lu par le rig et les commandes
        public double HammerDeg => ToDeg(Hammer.X);
        public double ElevatorDeg => ToDeg(Elevator.X);
        public double BoltLockDeg => ToDeg(BoltLock.X);
        /// <summary>Rotation du levier du verrou de pompe, degrés : pressé par un doigt, tourné par l'ergot de la biellette du chien qui tombe (de 72 à 90° du chien : 0 à 4), ou abaissé par la barre.</summary>
        public double LockLeverDeg
        {
            get
            {
                double h = HammerDeg, byHammer = h <= 72 ? 0 : Math.Min(4.0, (h - 72) / 18.0 * 4.0);
                double byBar = Forend.X > LockAt ? 3.5 : 0;
                return Math.Max(LeverPressed ? 4.0 : 0, Math.Max(byHammer, byBar));
            }
        }
        /// <summary>Cartouche sur l'élévateur, relevée (la came le tient en haut).</summary>
        public bool Lifted => Breech.OnLifter && Elevator.X < deg(1);
        /// <summary>Le disconnecteur est écarté de la gâchette (la pompe a bougé, ou un tir, et la détente pas encore relâchée pompe fermée).</summary>
        public bool Disconnected => _needReset;
        public bool ForendHeld => _hand != null && _hand.Holding;
    }
}

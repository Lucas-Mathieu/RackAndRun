using System;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// Trajet d'une cartouche avec une culasse alternative (culasse, glissière, porte-culasse) : arrachée de l'alimentation à l'avancée,
    /// poussée en chambre, extraite à l'ouverture, renvoyée par l'éjecteur. Les positions sont le X de la culasse, son recul depuis la fermeture.
    /// <list type="bullet">
    /// <item>Alimentation poussée (AKM, M16, la plupart des semi-automatiques) : si la culasse recule avant que l'extracteur ait pris
    /// le bourrelet, la cartouche reste où elle est.</item>
    /// <item>Alimentation contrôlée (Kar98k, la griffe prend le bourrelet dès les lèvres) : la cartouche recule avec la culasse et sort
    /// par l'éjecteur, intacte.</item>
    /// <item>Avec élévateur (pompe, levier) : la cartouche doit être sur l'élévateur (LoadLifter) et celui-ci levé
    /// pour que la culasse la prenne.</item>
    /// </list>
    /// Revolvers et armes à bascule n'ont pas ce genre de culasse : leurs chambres se chargent et se vident directement.
    /// </summary>
    public sealed class BreechFeed
    {
        public readonly Body Bolt;
        /// <summary>En avançant au-delà, la culasse rencontre le culot de la cartouche du haut et la sort des lèvres.</summary>
        public double StripAt;
        /// <summary>Cartouche en chambre quand la culasse arrive ici (extracteur sur le bourrelet, verrouillage imminent).</summary>
        public double ChamberAt;
        /// <summary>En reculant au-delà (déverrouillée), l'extracteur tire ce qui est en chambre.</summary>
        public double ExtractAt;
        /// <summary>Le culot rencontre l'éjecteur ici en reculant, et la douille est éjectée.</summary>
        public double EjectAt;
        public bool Controlled;
        /// <summary>Chambre servie par la culasse (0 sauf arme particulière).</summary>
        public int Chamber;
        /// <summary>
        /// Part de FeedT au-delà de laquelle une cartouche poussée a quitté les lèvres : un chargeur retiré avant l'emporte avec lui.
        /// </summary>
        public double LipsLetGo = 0.78;
        /// <summary>
        /// Élévateur sur lequel la cartouche doit être, levé, pour que la culasse la prenne ; null si elle se sert directement
        /// dans un boîtier ou une bande.
        /// </summary>
        public Body Lifter; public double LifterUp; public int LifterUpDir = 1;
        // Pièces nécessaires, nommées comme dans l'arme.
        public string Needs = "bolt", NeedsExtractor = "extractor";
        /// <summary>
        /// Éjecteur (nom côté arme). Sans lui, la douille extraite reste sur la tranche de culasse, passe la fenêtre et revient
        /// en chambre à la fermeture. Null : toujours présent.
        /// </summary>
        public string NeedsEjector;

        // Incidents dus à un chargeur défectueux ou à une course trop lente.
        /// <summary>
        /// Ressort de chargeur fatigué (MagKind.WeakSpring), passé la moitié : temps nécessaire, en s, pour remonter la cartouche suivante
        /// après le passage de la culasse. Une culasse qui revient plus tôt (au tir) passe dessus et ferme à vide ; à la main, elle a le temps.
        /// </summary>
        public double WeakSpringRise = 0.12;
        /// <summary>
        /// Double alimentation (MagKind.BentLips, une cartouche sur deux) : la seconde monte avec la première et les deux se coincent.
        /// La culasse s'arrête à cette part du trajet entre StripAt et ChamberAt.
        /// </summary>
        public double JamT = 0.35;
        /// <summary>
        /// Cheminée : une douille éjectée plus lentement que StovepipeSpeed, par une course qui repart à moins de StovepipeTurn
        /// derrière l'éjecteur, se dresse dans la fenêtre et arrête la culasse à StovepipeAt. Ramenée de StovepipeClear en arrière,
        /// elle tombe. NaN : l'arme n'en fait pas.
        /// </summary>
        public double StovepipeAt = double.NaN, StovepipeSpeed = 0.7, StovepipeTurn = 0.006, StovepipeClear = 0.015;
        /// <summary>
        /// Main qui manœuvre la culasse (pas de cheminée dans ce cas, le geste fait basculer la douille dehors) ;
        /// null : main posée directement sur le corps de la culasse.
        /// </summary>
        public Func<bool> HandOn;
        public bool Jammed, Stovepipe; public RoundKind StoveKind;
        /// <summary>
        /// Butée avant externe optionnelle (m) pour les incidents de Rack &amp; Run (hors batterie, double alimentation, tube bloqué).
        /// </summary>
        public double ExternalMin;
        public double JamX => StripAt - JamT * (StripAt - ChamberAt);
        double _backPast = -1, _ejectV, _ejectMax, _min0 = double.NaN; bool _ejecting, _ejectLive, _stoveHit; RoundKind _ejectKind;
        bool StoveOn => !double.IsNaN(StovepipeAt);
        bool Racking => HandOn != null ? HandOn() : Bolt.Hand != null && Bolt.Hand.Holding;
        // Butée avant de la culasse quand un enrayage ou une cheminée l'arrête avant la fermeture (à chaque pas, avant le solveur).
        internal void Floor()
        {
            if (double.IsNaN(_min0)) _min0 = Bolt.Min;
            double f = Jammed ? Math.Max(_min0, JamX) : Stovepipe ? Math.Max(_min0, StovepipeAt) : _min0;
            Bolt.Min = Math.Max(f, ExternalMin);
        }

        // Position des cartouches
        /// <summary>Cartouche en route de l'alimentation vers la chambre : FeedT vaut 0 aux lèvres, 1 en chambre.</summary>
        public bool Feeding; public double FeedT; public RoundKind FeedKind;
        /// <summary>Extraite, tenue sur la tranche de culasse.</summary>
        public bool CaseOnBolt, CaseLive; public RoundKind CaseKind;
        /// <summary>Cartouche sur l'élévateur.</summary>
        public bool OnLifter; public RoundKind LifterKind;
        bool _torn;

        public BreechFeed(Body bolt) { Bolt = bolt; }

        public bool LifterIsUp => Lifter == null || (LifterUpDir > 0 ? Lifter.X >= LifterUp : Lifter.X <= LifterUp);
        /// <summary>L'arrêtoir du tube lâche une cartouche sur l'élévateur (false s'il y en a déjà une).</summary>
        public bool LoadLifter(RoundKind k) { if (OnLifter) return false; OnLifter = true; LifterKind = k; return true; }

        internal void Cross(ActionSim sim, double a, double b, double speed)
        {
            if (!sim.Has(Needs)) return;
            ref var slot = ref sim.ChamberRef(Chamber);
            // Recul : l'extracteur tire ce qui est en chambre, l'éjecteur le renvoie.
            if (b <= ExtractAt) _torn = false;
            if (b > ExtractAt && !slot.Empty && !CaseOnBolt && !_torn && sim.Has(NeedsExtractor))
            {
                if (slot.Stuck) { _torn = true; sim.CaseTorn(); }      // douille gonflée : la griffe arrache le bourrelet, la douille reste
                // Griffe usée : elle glisse sur le bourrelet d'une douille tirée quand la culasse recule vite ; à la main, elle tient.
                else if (sim.WearExtractor && slot.State == Sim.Chamber.Spent && speed > 2.0) { _torn = true; sim.ExtractorSlips++; }
                else { CaseOnBolt = true; CaseLive = slot.State == Sim.Chamber.Live; CaseKind = slot.Kind; slot = default; sim.Extracted(CaseLive); }
            }
            // Course trop courte : l'éjecteur n'a pas été atteint, la douille retourne en chambre.
            if (CaseOnBolt && b <= ExtractAt && slot.Empty) { CaseOnBolt = false; slot.State = CaseLive ? Sim.Chamber.Live : Sim.Chamber.Spent; slot.Kind = CaseKind; }
            if (CaseOnBolt && a < EjectAt && b >= EjectAt && sim.Has(NeedsEjector))
            {
                CaseOnBolt = false;
                // Lente et sans main : on saura si elle sort quand la course s'inversera (cheminée).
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
            // Arrêtée sur la douille puis ramenée en arrière : la douille tombe.
            if (Stovepipe && b <= StovepipeAt + 1e-5) _stoveHit = true;
            if (Stovepipe && _stoveHit && b > StovepipeAt + StovepipeClear) { Stovepipe = false; _stoveHit = false; sim.StoveCleared(StoveKind, speed); }
            // Recul au-delà de la cartouche du haut : la pile commence à remonter.
            if (a < StripAt && b >= StripAt) _backPast = sim.Time;
            // Cartouche en route
            if (Feeding)
            {
                double t = Clamp((StripAt - b) / (StripAt - ChamberAt));
                if (Controlled)
                {
                    FeedT = t;
                    // Tenue par la griffe, elle recule avec la culasse et sort intacte par l'éjecteur.
                    if (b > StripAt) { Feeding = false; FeedT = 0; CaseOnBolt = true; CaseLive = true; CaseKind = FeedKind; if (a < EjectAt && b >= EjectAt) { CaseOnBolt = false; sim.Ejected(true, FeedKind, speed); } }
                }
                else if (t > FeedT) FeedT = t;
                if (Feeding && FeedT >= 1 && b <= ChamberAt && slot.Empty) { Feeding = false; FeedT = 1; slot.State = Sim.Chamber.Live; slot.Kind = FeedKind; sim.Chambered(); }
                // Alimentation poussée, sans chargeur dessous, culasse repartie en arrière : elle tombe par le puits.
                else if (Feeding && !Controlled && (sim.Feed == null || !sim.Feed.Seated) && Lifter == null && t < FeedT - 0.12) { Feeding = false; FeedT = 0; sim.Dropped(FeedKind); }
            }
            // Avancée au-delà de la cartouche du haut : la culasse la prend.
            if (!Feeding && !CaseOnBolt && slot.Empty && a >= StripAt && b < StripAt)
            {
                bool got = false; RoundKind k = RoundKind.Good;
                if (Lifter != null) { if (OnLifter && LifterIsUp) { got = true; k = LifterKind; OnLifter = false; } }
                else if (sim.Feed != null && sim.Feed.Ready && sim.FeedMayGive())
                {
                    var f = sim.Feed;
                    // Ressort faible, passé la moitié : la cartouche n'est pas encore remontée quand la culasse revient au tir, elle passe dessus.
                    if (f.Fault == MagKind.WeakSpring && f.Count <= f.Capacity / 2 && _backPast >= 0 && sim.Time - _backPast < WeakSpringRise) sim.Misfed();
                    else
                    {
                        got = true; k = f.Take();
                        // Lèvre tordue : quand la cartouche part de ce côté, la suivante monte avec et les deux se coincent.
                        if (f.Fault == MagKind.BentLips && f.Count >= 1 && (f.Count + 1) % 2 == 0 && !Controlled) { Jammed = true; sim.DoubleFed(); }
                    }
                }
                if (got) { Feeding = true; FeedT = 0; FeedKind = k; sim.FeedStarted(); }
            }
        }

        // Retrait du chargeur : une cartouche poussée encore dans les lèvres part avec lui. La renvoie s'il y en a une.
        internal RoundKind? OffWithMagazine()
        {
            // La seconde cartouche d'une double alimentation n'a jamais quitté le chargeur : elle part avec, et l'enrayage aussi.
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
    /// Ce qui frappe l'amorce : chien sur le percuteur, percuteur lancé, percuteur fixe d'une culasse ouverte. Quand son corps passe At
    /// dans le sens Dir assez vite et que CanFire est vrai (verrouillé, en batterie, percuteur libre), la chambre part ; trop lent,
    /// il marque seulement l'amorce ; hors batterie, il claque à vide.
    /// </summary>
    public sealed class Striker
    {
        public readonly string Id; public readonly Body Body; public readonly double At; public readonly int Dir;
        /// <summary>Vitesse (m/s ou rad/s) sous laquelle rien ne part : frappe trop légère.</summary>
        public double MinSpeed;
        /// <summary>Au-dessus, une frappe sans départ s'entend quand même.</summary>
        public double ClickSpeed;
        /// <summary>Culasse verrouillée et accès à l'amorce dégagé (percuteur présent, sûreté de percuteur effacée).</summary>
        public Func<bool> CanFire;
        /// <summary>Chambre mise à feu (celle sous le chien d'un revolver...) ; null : la chambre de tir.</summary>
        public Func<int> ChamberOf;
        public string Needs;
        public Striker(string id, Body body, double at, int dir, double minSpeed) { Id = id; Body = body; At = at; Dir = dir >= 0 ? 1 : -1; MinSpeed = minSpeed; ClickSpeed = minSpeed * 0.2; }
        internal double Was;
        public double LastSpeed;
    }
}

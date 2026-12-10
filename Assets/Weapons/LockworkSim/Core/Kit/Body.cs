using System;
using System.Collections.Generic;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// Pièce mobile à un degré de liberté : elle coulisse (m) ou pivote (rad). Soit libre, avec sa masse, ses forces et ses butées,
    /// soit suiveuse : sa position est une Curve de celle d'un autre corps (culasse tournée par la came du porte-culasse, canon
    /// emmené par la glissière). La masse et les forces d'un suiveur agissent sur son entraîneur via la pente de la courbe, donc
    /// le rapport d'une came est ressenti tel quel : une glissière qui traîne un canon verrouillé est plus lourde jusqu'à l'arrêt du canon.
    /// Masse en kg (coulisse) ou kg m2 (pivot), forces en N ou N m. X = 0 est la position de repos sauf indication de l'arme.
    /// </summary>
    public sealed class Body : IMember
    {
        public string Id { get; }
        public MemberKind Kind { get; }
        public double X { get; set; }
        public double V { get; set; }
        public double Min { get; set; }
        public double Max { get; set; }
        public double Mass;
        /// <summary>Frottement sec, N ou N m : retient le corps immobile sous cette force, et le freine d'autant quand il bouge.</summary>
        public double Friction;
        /// <summary>Part de la vitesse conservée au rebond sur chaque butée.</summary>
        public double BounceMin, BounceMax;
        /// <summary>Pièce (nom côté arme) sans laquelle ce corps est absent : il ne bouge plus et rien ne le ressent.</summary>
        public string Requires;

        // Suiveur
        public Body Driver { get; private set; }
        public Curve Map { get; private set; }
        public bool IsFollower => Driver != null;

        readonly List<Func<double>> _forces = new List<Func<double>>();
        internal HandDrive Hand;

        public Body(string id, MemberKind kind, double mass, double min, double max)
        {
            Id = id; Kind = kind; Mass = mass; Min = min; Max = max;
        }

        /// <summary>
        /// Fait suivre un autre corps : X = map(driver.X). Les butées propres ne bornent plus que ce que donne la courbe
        /// (elles repoussent l'entraîneur).
        /// </summary>
        public Body Follows(Body driver, Curve map)
        {
            if (driver == this) throw new ArgumentException(Id + " can't follow itself");
            for (var d = driver; d != null; d = d.Driver) if (d == this) throw new ArgumentException(Id + " would follow itself through " + driver.Id);
            Driver = driver; Map = map; return this;
        }

        /// <summary>Ajoute une force (N ou N m, positive vers +X), relue à chaque pas.</summary>
        public Body Force(Func<double> f) { _forces.Add(f); return this; }

        /// <summary>
        /// Ressort qui pousse vers Min : f0 à Min, f1 à Max, linéaire entre les deux et au-delà. Ressort récupérateur, ressort de chien
        /// (en couple), ressort de détente. Actif seulement si present() (pièce montée), multiplié par scale() (ressort usé ou coupé).
        /// </summary>
        public Body Spring(double f0, double f1, Func<bool> present = null, Func<double> scale = null)
        {
            // Mesuré depuis la butée d'origine : un enrayage déplace Min un moment (BreechFeed.Floor), pas l'appui du ressort.
            double span = Max - Min, rate = span > 0 ? (f1 - f0) / span : 0, min0 = Min;
            _forces.Add(() => present != null && !present() ? 0 : -(f0 + rate * (X - min0)) * (scale != null ? scale() : 1));
            return this;
        }

        /// <summary>Ressort qui pousse vers Max (chien dont le repos est en avant, mesuré depuis la position armée à Min).</summary>
        public Body SpringToMax(double fAtMin, double fAtMax, Func<bool> present = null, Func<double> scale = null)
        {
            double span = Max - Min, rate = span > 0 ? (fAtMax - fAtMin) / span : 0, min0 = Min;
            _forces.Add(() => present != null && !present() ? 0 : (fAtMin + rate * (X - min0)) * (scale != null ? scale() : 1));
            return this;
        }

        /// <summary>
        /// Crans : attirent le corps avec la force donnée dans un rayon reach (clics d'un sélecteur, crans de barillet sous le pouce).
        /// L'attraction décroît linéairement jusqu'à zéro au bord du rayon.
        /// </summary>
        public Body Detents(double[] at, double force, double reach)
        {
            var a = (double[])at.Clone();
            _forces.Add(() =>
            {
                double best = double.MaxValue, d0 = 0;
                foreach (var p in a) { double d = p - X; if (Math.Abs(d) < best) { best = Math.Abs(d); d0 = d; } }
                if (best >= reach || best < 1e-9) return 0;
                return Math.Sign(d0) * force * (1 - best / reach) * Math.Min(1, best / (reach * 0.1));
            });
            return this;
        }

        internal double SumForces()
        {
            double f = 0; for (int i = 0; i < _forces.Count; i++) f += _forces[i]();
            return f;
        }

        // Valeurs de travail du solveur
        internal int Root = -1;          // corps libre qui le porte (lui-même s'il est libre)
        internal double Ratio = 1;       // dX / d(X de la racine)
        internal double VIn;             // vitesse du pas avant l'effet des contacts
        internal bool Gone;              // pièce retirée
        internal readonly double[] HitAt = { -1, -1 };     // dernier instant d'appui sur chaque butée
        public override string ToString() => Id + " " + X.ToString("0.#####") + (Kind == MemberKind.Angular ? " rad" : " m");
    }

    /// <summary>
    /// Main posée sur un corps (IHandDrive), vue par le solveur comme un moteur : elle mène le corps vers Target à Rate fois la distance
    /// (MaxSpeed au plus), avec la force nécessaire jusqu'à PullMax vers +X et PushMax dans l'autre sens. Une main a donc la même force
    /// quel que soit le poids de la pièce, et reste stable.
    /// </summary>
    public sealed class HandDrive : IHandDrive
    {
        bool _holding;
        public bool Holding { get => _holding; set { _holding = value; if (!value) Force = 0; } }
        public double Target { get; set; }
        public double Force { get; internal set; }
        public double PushMax { get; set; }
        public double PullMax { get; set; }
        /// <summary>En 1/s : vitesse à laquelle elle réduit l'écart avec Target.</summary>
        public double Rate = 150;
        /// <summary>Vitesse maximale imposée au corps, m/s ou rad/s.</summary>
        public double MaxSpeed = 4;
        /// <summary>
        /// Un corps qui s'éloigne plus vite que ça de la cible alors que la main donne déjà tout ce qu'elle peut échappe aux doigts.
        /// </summary>
        public double TearSpeed = 1.5;
        public event Action Knocked;
        public int TimesKnocked;

        public HandDrive(double pushMax, double pullMax) { PushMax = pushMax; PullMax = pullMax; }

        internal double WantSpeed(Body b) { double v = Rate * (Target - b.X); return v > MaxSpeed ? MaxSpeed : v < -MaxSpeed ? -MaxSpeed : v; }
        // Après le pas : force exercée, et le corps a-t-il échappé à la main.
        internal void After(Body b, double force, bool saturated)
        {
            Force = force;
            if (saturated && Math.Abs(b.V) > TearSpeed && Math.Sign(b.V) != Math.Sign(Target - b.X)) { _holding = false; Force = 0; TimesKnocked++; Knocked?.Invoke(); }
        }
    }
}

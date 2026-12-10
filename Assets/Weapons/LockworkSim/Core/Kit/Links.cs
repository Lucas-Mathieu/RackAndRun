using System;

namespace Lockwork.Sim.Kit
{
    // Côté de la courbe où un corps doit rester.
    public enum Side : sbyte { Below = -1, Above = 1 }

    /// <summary>
    /// Appui à sens unique d'un corps sur un autre : B reste sous (ou sur) une courbe de la position de A. Glissière qui arme le chien,
    /// queue de porte-culasse qui l'arrête, élévateur qui retient une culasse sur chargeur vide... Au contact, les deux bougent ensemble
    /// et chacun ressent la masse et les forces de l'autre (c'est le ressort du chien qui rend l'armement dur) ; séparés, chacun va de son côté.
    /// Actif seulement si When (quand il est donné) est vrai et que les deux corps sont présents.
    /// </summary>
    public sealed class Contact
    {
        public readonly string Id; public readonly Body A, B; public readonly Curve Map; public readonly Side Side;
        public Func<bool> When;
        // Part de la vitesse de rapprochement rendue au choc (0 : ils restent collés).
        public double Bounce;
        public Contact(string id, Body a, Body b, Curve map, Side side) { Id = id; A = a; B = b; Map = map; Side = side; }
        /// <summary>
        /// Décalage ajouté à la courbe (unités de B), relu à chaque pas : main de revolver sur la dent de rochet courante,
        /// griffe d'alimentation sur le maillon suivant.
        /// </summary>
        public Func<double> Shift;
        double F => Map.At(A.X) + (Shift != null ? Shift() : 0);
        /// <summary>Distance de B à la courbe (négative : au-delà).</summary>
        public double Gap => Side == Side.Below ? F - B.X : B.X - F;
        internal bool Touching;
    }

    /// <summary>
    /// Gâchette, cran, verrou : empêche un corps de dépasser une position dans un sens tant que son bec est levé (Engaged), à condition
    /// que le corps soit du bon côté quand le bec monte ; sinon le bec frotte sur le flanc puis tombe en place quand le corps passe.
    /// L'ordre dans lequel le chien rencontre gâchette, déconnecteur et gâchette auto découle donc des positions, comme sur les vraies pièces.
    /// Arrêtoir de culasse, cran de demi-armé, verrou de pompe, sûreté de poignée : même principe.
    /// </summary>
    public sealed class Catch
    {
        public readonly string Id; public readonly Body Body;
        // Position de retenue ; une arme peut la déplacer (arrêtoir de barillet sur le cran suivant).
        public double At;
        /// <summary>Sens de retenue : +1 empêche de monter au-delà de At (le corps reste dessous), -1 de descendre.</summary>
        public readonly int Holds;
        public Func<bool> Engaged;
        public Catch(string id, Body body, double at, int holds, Func<bool> engaged) { Id = id; Body = body; At = at; Holds = holds >= 0 ? 1 : -1; Engaged = engaged; }
        /// <summary>Bec levé devant le corps : il sera retenu en arrivant.</summary>
        public bool Armed { get; internal set; }
        /// <summary>Le corps est en appui dessus.</summary>
        public bool Holding { get; internal set; }
        public double Gap => Holds > 0 ? At - Body.X : Body.X - At;
        /// <summary>
        /// Dépassement toléré pour que le corps soit pris quand le bec monte (pièce laissée un poil hors de son logement par
        /// le frottement), en m ou rad.
        /// </summary>
        public double Slack = 5e-5;
        public int TimesCaught;
    }

    /// <summary>
    /// Position sur la course d'un corps qui déclenche une action au passage (Dir +1 : X croissant ; -1 : décroissant ; 0 : les deux).
    /// </summary>
    public sealed class Gate
    {
        public readonly string Id; public readonly Body Body; public readonly double At; public readonly int Dir;
        /// <summary>Appelé avec la vitesse du corps au passage (toujours positive).</summary>
        public readonly Action<double> Crossed;
        public Func<bool> When;
        public Gate(string id, Body body, double at, int dir, Action<double> crossed) { Id = id; Body = body; At = at; Dir = dir; Crossed = crossed; }
        internal double Was;
    }
}

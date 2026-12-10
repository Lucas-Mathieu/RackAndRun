using System;

namespace Lockwork.Sim
{
    /// <summary>
    /// Cartouche, avec ce dont la culasse et le banc ont besoin. Valeurs tirées des sources de l'arme (table de munitions du manuel,
    /// normes C.I.P. ou SAAMI) ; MuzzleVelocity est mesurée avec le canon de cette arme, pas un canon d'essai de catalogue.
    /// </summary>
    public sealed class Cartridge
    {
        public string Name;
        /// <summary>Balle (ou charge de plombs) et poudre, kg.</summary>
        public double BulletMass, PowderMass;
        /// <summary>m/s en sortie du canon de cette arme.</summary>
        public double MuzzleVelocity;
        /// <summary>Pression maximale nominale en chambre, Pa (le pic de la courbe ; sa forme est celle de la simulation).</summary>
        public double PeakPressure;
        /// <summary>Calibre de l'âme, m (section et inertie de rotation).</summary>
        public double Bore;
        /// <summary>
        /// Longueur de douille, m. Une douille à bourrelet s'appuie sur son bourrelet et ne passe pas derrière celui de la cartouche
        /// du dessus (7,62x54R des PKM et SVD).
        /// </summary>
        public double CaseLength; public bool Rimmed;
        /// <summary>Plombs par cartouche de chasse (0 pour une balle).</summary>
        public int Pellets;
        /// <summary>
        /// Vitesse des gaz en sortie de bouche rapportée à celle de la balle (facteur de la formule de recul : environ 1,5 pour
        /// pistolets et fusils à pompe, 1,75 pour les fusils). Lu seulement par le recul et la culasse non calée.
        /// </summary>
        public double GasFactor = 1.75;
        public double BoreArea => Math.PI * Bore * Bore / 4;
    }
}

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// Canon et coup en cours. La balle accélère de façon constante (assez juste pour l'afficher et caler les gaz) : elle reste 2L/v
    /// dans l'âme et passe un évent à x au bout de 2L/v fois racine de x/L.
    /// La courbe de pression a la forme de celle de l'AKM, mise à l'échelle de la cartouche.
    /// </summary>
    public sealed class Barrel
    {
        public readonly Cartridge Round;
        /// <summary>De l'entrée de chambre à la bouche, m.</summary>
        public double BoreLength;
        /// <summary>Pas des rayures, m pour un tour (0 : canon lisse).</summary>
        public double Twist;
        /// <summary>Position de l'évent de gaz le long de l'âme, m (0 : aucun).</summary>
        public double GasPortAt;
        public Barrel(Cartridge round, double boreLength) { Round = round; BoreLength = boreLength; }

        // Dernier coup
        /// <summary>Secondes depuis le dernier tir ; très grand avant le premier.</summary>
        public double SinceShot = 1e9;
        /// <summary>Position de la balle dans l'âme, m ; -1 s'il n'y en a pas.</summary>
        public double BulletX = -1;
        /// <summary>Part des gaz donnée par le dernier coup (moins pour une charge faible).</summary>
        public double ShotGas = 1;

        public double TimeInBore => 2 * BoreLength / Round.MuzzleVelocity;
        public double Acceleration => Round.MuzzleVelocity * Round.MuzzleVelocity / (2 * BoreLength);
        public double PortTime => GasPortAt > 0 ? TimeInBore * Math.Sqrt(GasPortAt / BoreLength) : 0;
        public double BulletSpeed => BulletX < 0 ? 0 : Round.MuzzleVelocity * Math.Min(1, SinceShot / TimeInBore);
        public double BulletSpin => Twist > 0 ? BulletSpeed / Twist : 0;

        /// <summary>Pression en chambre 0..1 : monte pendant la combustion, baisse quand la balle avance, s'éteint après sa sortie.</summary>
        public double PressureShare
        {
            get
            {
                double t = SinceShot; if (t > 0.03) return 0;
                double exit = TimeInBore;
                if (t < 0.00025) return t / 0.00025;
                if (t < exit) return 1 - 0.75 * (t - 0.00025) / (exit - 0.00025);
                return 0.25 * Math.Exp(-(t - exit) / 0.0011);
            }
        }
        public double Pressure => PressureShare * Round.PeakPressure * ShotGas;

        /// <summary>
        /// Poussée du coup sur la culasse, N, t secondes après le départ : la balle et la moitié de la poudre qui accélèrent dans l'âme,
        /// puis le jet de gaz en bouche. L'intégrale donne l'impulsion de recul m v + m_p v GasFactor. C'est ce que ressentent
        /// une culasse non calée, un canon à recul et l'épaule du tireur.
        /// </summary>
        public double BreechForce(double t)
        {
            if (t < 0 || t > 0.03) return 0;
            var c = Round; double exit = TimeInBore;
            if (t < exit) return (c.BulletMass + c.PowderMass / 2) * Acceleration * ShotGas;
            double jet = c.PowderMass * c.MuzzleVelocity * (c.GasFactor - 0.5) * ShotGas, tau = JetTime;
            return jet / tau * Math.Exp(-(t - exit) / tau);
        }
        /// <summary>Constante de temps du jet de gaz en bouche, s.</summary>
        public double JetTime = 0.0006;

        internal void Fire(double gas) { SinceShot = 0; BulletX = 0; ShotGas = gas; }
        // Avance la balle ; true au pas où elle sort de la bouche.
        internal bool Step(double h)
        {
            if (SinceShot < 1e8) SinceShot += h;
            if (BulletX < -0.5) return false;
            double tExit = TimeInBore;
            if (SinceShot >= tExit) { BulletX = -1; return true; }
            BulletX = BoreLength * (SinceShot / tExit) * (SinceShot / tExit);
            return false;
        }
    }

    /// <summary>Une chambre et son contenu.</summary>
    public struct ChamberSlot
    {
        public Chamber State; public RoundKind Kind;
        /// <summary>Douille gonflée dans la chambre, l'extracteur en arrachera le bourrelet. Posé par le tir d'une cartouche Stuck.</summary>
        public bool Stuck;
        public bool Empty => State == Chamber.Empty;
    }
}

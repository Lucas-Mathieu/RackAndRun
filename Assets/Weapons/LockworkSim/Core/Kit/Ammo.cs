using System;

namespace Lockwork.Sim
{
    /// <summary>
    /// A cartridge, as the action and the bench's panel need it. Figures come from the weapon's own sources (its manual's ammunition table, the C.I.P. or
    /// SAAMI rating); MuzzleVelocity is out of this weapon's barrel, not a catalogue's test barrel.
    /// </summary>
    public sealed class Cartridge
    {
        public string Name;
        /// <summary>Bullet (or shot charge) and powder, kg.</summary>
        public double BulletMass, PowderMass;
        /// <summary>m/s from this weapon's barrel.</summary>
        public double MuzzleVelocity;
        /// <summary>The rated maximum chamber pressure, Pa (the curve's peak; its shape is the kit's).</summary>
        public double PeakPressure;
        /// <summary>Bore diameter, m (for the bore area and the spin's inertia).</summary>
        public double Bore;
        /// <summary>Case length, m; rimmed cases headspace on the rim and can't be pushed past the rim of the one above (the PKM's and SVD's 7.62x54R).</summary>
        public double CaseLength; public bool Rimmed;
        /// <summary>Pellets in a shotshell (0 for a bullet).</summary>
        public int Pellets;
        /// <summary>
        /// The powder gas's speed as it leaves the muzzle over the bullet's (the recoil formula's factor: about 1.5 for pistols and shotguns, 1.75 for rifles).
        /// Only the recoil and blowback drives read it.
        /// </summary>
        public double GasFactor = 1.75;
        public double BoreArea => Math.PI * Bore * Bore / 4;
    }
}

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// A barrel and the shot in it. The bullet runs at constant acceleration (near enough to show it and time the gas), so it is in the bore for 2L/v and
    /// passes a port at x after 2L/v times the square root of x/L. The pressure curve has the AKM's shape (Mechanism.BorePressure), scaled to the cartridge.
    /// </summary>
    public sealed class Barrel
    {
        public readonly Cartridge Round;
        /// <summary>From the chamber mouth to the muzzle, m.</summary>
        public double BoreLength;
        /// <summary>Distance for one turn of the rifling, m (0: smooth).</summary>
        public double Twist;
        /// <summary>Where the gas port is along the bore, m (0: none).</summary>
        public double GasPortAt;
        public Barrel(Cartridge round, double boreLength) { Round = round; BoreLength = boreLength; }

        // ---- the last shot
        /// <summary>Seconds since this barrel last fired; very large before.</summary>
        public double SinceShot = 1e9;
        /// <summary>The bullet's way along the bore, m; -1 when none is in it.</summary>
        public double BulletX = -1;
        /// <summary>Share of the gas the last shot gave (a weak charge gives less).</summary>
        public double ShotGas = 1;

        public double TimeInBore => 2 * BoreLength / Round.MuzzleVelocity;
        public double Acceleration => Round.MuzzleVelocity * Round.MuzzleVelocity / (2 * BoreLength);
        public double PortTime => GasPortAt > 0 ? TimeInBore * Math.Sqrt(GasPortAt / BoreLength) : 0;
        public double BulletSpeed => BulletX < 0 ? 0 : Round.MuzzleVelocity * Math.Min(1, SinceShot / TimeInBore);
        public double BulletSpin => Twist > 0 ? BulletSpeed / Twist : 0;

        /// <summary>Chamber pressure 0..1: climbs as the powder burns, falls as the bullet runs, and dies away after it leaves.</summary>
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
        /// What the shot pushes back on the breech (and so on whatever holds it), N, t seconds after it: the bullet and half the powder accelerating down the
        /// bore, then the gas jet leaving the muzzle. Integrates to the recoil impulse m v + m_p v GasFactor. What a blowback bolt, a recoiling barrel and the
        /// shooter's shoulder feel.
        /// </summary>
        public double BreechForce(double t)
        {
            if (t < 0 || t > 0.03) return 0;
            var c = Round; double exit = TimeInBore;
            if (t < exit) return (c.BulletMass + c.PowderMass / 2) * Acceleration * ShotGas;
            double jet = c.PowderMass * c.MuzzleVelocity * (c.GasFactor - 0.5) * ShotGas, tau = JetTime;
            return jet / tau * Math.Exp(-(t - exit) / tau);
        }
        /// <summary>How long the muzzle's gas jet lasts (its time constant), s.</summary>
        public double JetTime = 0.0006;

        internal void Fire(double gas) { SinceShot = 0; BulletX = 0; ShotGas = gas; }
        /// <summary>Runs the bullet; true on the step it leaves the muzzle.</summary>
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

    /// <summary>A chamber and what is in it.</summary>
    public struct ChamberSlot
    {
        public Chamber State; public RoundKind Kind;
        /// <summary>A case swollen into it: the extractor tears off its rim. Set by a Stuck round's shot.</summary>
        public bool Stuck;
        public bool Empty => State == Chamber.Empty;
    }
}

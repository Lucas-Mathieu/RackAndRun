using System;
using System.Collections.Generic;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// One moving part with one degree of freedom: it slides (m) or turns (rad). Either free, with its own mass, forces and limits, or a follower: its place
    /// is a Curve of another body's (a bolt turned by its carrier's cam, a barrel carried by its slide until its link pulls it down, a lifter swung by a lever).
    /// A follower's mass and forces act on the body it follows through the curve's slope, so a cam's ratio is felt as it really is: a roller-delayed bolt head
    /// drives its heavy carrier four times faster than itself, a slide that drags a locked barrel is heavier until the barrel stops.
    /// <para>Mass is kg on a sliding body and kg m2 on a turning one. Forces are N, or N m. X = 0 is where it rests unless the weapon says otherwise.</para>
    /// </summary>
    public sealed class Body : IMember
    {
        public string Id { get; }
        public MemberKind Kind { get; }
        public double X { get; set; }
        public double V { get; set; }
        public double Min { get; set; }
        public double Max { get; set; }
        /// <summary>kg, or kg m2.</summary>
        public double Mass;
        /// <summary>Dry friction, N or N m: it holds the body still against less than this, and slows it by this when it moves.</summary>
        public double Friction;
        /// <summary>How much of its speed it keeps, bouncing back off each end of its travel.</summary>
        public double BounceMin, BounceMax;
        /// <summary>The part (in the weapon's words) without which this body isn't there: it then doesn't move, and nothing it touches feels it.</summary>
        public string Requires;

        // ---- a follower
        public Body Driver { get; private set; }
        public Curve Map { get; private set; }
        public bool IsFollower => Driver != null;

        readonly List<Func<double>> _forces = new List<Func<double>>();
        internal HandDrive Hand;

        public Body(string id, MemberKind kind, double mass, double min, double max)
        {
            Id = id; Kind = kind; Mass = mass; Min = min; Max = max;
        }

        /// <summary>Makes this body follow another: X = map(driver.X). Its own limits then only bound what the curve gives (they push back on the driver).</summary>
        public Body Follows(Body driver, Curve map)
        {
            if (driver == this) throw new ArgumentException(Id + " can't follow itself");
            for (var d = driver; d != null; d = d.Driver) if (d == this) throw new ArgumentException(Id + " would follow itself through " + driver.Id);
            Driver = driver; Map = map; return this;
        }

        /// <summary>Adds a force (N or N m, positive along +X), read every step.</summary>
        public Body Force(Func<double> f) { _forces.Add(f); return this; }

        /// <summary>
        /// A spring pushing it toward Min: f0 at Min, f1 at Max (straight between, and on at the same rate past them). A recoil spring, a hammer's mainspring
        /// (as a torque), a trigger's return spring. Only while present() (its part in), times scale() (a worn or cut spring).
        /// </summary>
        public Body Spring(double f0, double f1, Func<bool> present = null, Func<double> scale = null)
        {
            // (2026-11-30) from the limit as built: a jam or a stovepipe moves Min for a while (BreechFeed.Floor), not the spring's seat
            double span = Max - Min, rate = span > 0 ? (f1 - f0) / span : 0, min0 = Min;
            _forces.Add(() => present != null && !present() ? 0 : -(f0 + rate * (X - min0)) * (scale != null ? scale() : 1));
            return this;
        }

        /// <summary>A spring pushing it toward Max instead (a hammer whose rest is its forward end, measured from the cocked end at Min).</summary>
        public Body SpringToMax(double fAtMin, double fAtMax, Func<bool> present = null, Func<double> scale = null)
        {
            double span = Max - Min, rate = span > 0 ? (fAtMax - fAtMin) / span : 0, min0 = Min;
            _forces.Add(() => present != null && !present() ? 0 : (fAtMin + rate * (X - min0)) * (scale != null ? scale() : 1));
            return this;
        }

        /// <summary>
        /// Detents: notches at the given places that pull it in with the given force within half a notch's reach (a selector's clicks, a cylinder's bolt notches as felt
        /// by a thumb, a sight's ramp). The pull falls off linearly to nothing at the reach.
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

        // ---- the solver's working values
        internal int Root = -1;          // index of the free body it rides on (itself if free)
        internal double Ratio = 1;       // dX / d(root X)
        internal double VIn;             // its speed this step before anything it touches had its say
        internal bool Gone;              // its part is out
        internal readonly double[] HitAt = { -1, -1 };     // when it last bore on each end
        public override string ToString() => Id + " " + X.ToString("0.#####") + (Kind == MemberKind.Angular ? " rad" : " m");
    }

    /// <summary>
    /// A hand on a body (IHandDrive). The solver meets it as a motor: it drives the body toward Target at up to Rate times the distance (no faster than MaxSpeed),
    /// with as much force as it takes up to PullMax along +X and PushMax against it. So a hand is as strong as it is, whatever the body weighs, and stays steady.
    /// </summary>
    public sealed class HandDrive : IHandDrive
    {
        bool _holding;
        public bool Holding { get => _holding; set { _holding = value; if (!value) Force = 0; } }
        public double Target { get; set; }
        public double Force { get; internal set; }
        public double PushMax { get; set; }
        public double PullMax { get; set; }
        /// <summary>1/s: how fast it closes the distance to Target.</summary>
        public double Rate = 150;
        /// <summary>The fastest it moves the body, m/s or rad/s.</summary>
        public double MaxSpeed = 4;
        /// <summary>A body moving faster than this away from where the hand wants it, with the hand already giving all it has, tears out of the fingers.</summary>
        public double TearSpeed = 1.5;
        public event Action Knocked;
        public int TimesKnocked;

        public HandDrive(double pushMax, double pullMax) { PushMax = pushMax; PullMax = pullMax; }

        internal double WantSpeed(Body b) { double v = Rate * (Target - b.X); return v > MaxSpeed ? MaxSpeed : v < -MaxSpeed ? -MaxSpeed : v; }
        /// <summary>After the step: what it pushed with, and whether the body got away from it.</summary>
        internal void After(Body b, double force, bool saturated)
        {
            Force = force;
            if (saturated && Math.Abs(b.V) > TearSpeed && Math.Sign(b.V) != Math.Sign(Target - b.X)) { _holding = false; Force = 0; TimesKnocked++; Knocked?.Invoke(); }
        }
    }
}

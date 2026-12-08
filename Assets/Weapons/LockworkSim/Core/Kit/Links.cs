using System;

namespace Lockwork.Sim.Kit
{
    /// <summary>Which side of a curve a body has to stay on.</summary>
    public enum Side : sbyte { Below = -1, Above = 1 }

    /// <summary>
    /// One body bearing on another, one way only: B stays Below (or Above) a curve of A's place. A slide riding over a hammer and cocking it, a carrier's tail
    /// stopping a hammer, a revolver's hand turning the cylinder's ratchet, a trigger's bar pushing a striker back, a follower stopping a bolt that would close on
    /// an empty magazine. While they touch they move as one and each feels the other's mass and forces (a hammer's spring is what makes cocking it hard);
    /// apart, each goes its own way. Active only while When (if given) is true and both bodies are there.
    /// </summary>
    public sealed class Contact
    {
        public readonly string Id; public readonly Body A, B; public readonly Curve Map; public readonly Side Side;
        public Func<bool> When;
        /// <summary>How much of the closing speed comes back as they part on impact (0: they stay together).</summary>
        public double Bounce;
        public Contact(string id, Body a, Body b, Curve map, Side side) { Id = id; A = a; B = b; Map = map; Side = side; }
        /// <summary>
        /// Added to the curve (in B's units), read every step: a revolver's hand that works on whichever ratchet tooth it is on (the cylinder's index times its
        /// pitch), a feed pawl on the next link.
        /// </summary>
        public Func<double> Shift;
        double F => Map.At(A.X) + (Shift != null ? Shift() : 0);
        /// <summary>How far B is clear of the curve (negative: past it).</summary>
        public double Gap => Side == Side.Below ? F - B.X : B.X - F;
        internal bool Touching;
    }

    /// <summary>
    /// A sear, a notch, a latch: it holds a body from going past a place in one direction while its nose is up (Engaged), and only if the body was on the
    /// holding side when the nose came up, or got there after; a nose that rises against the body's flank rides on it until the body passes and then drops in.
    /// So the order a hammer meets its trigger's hook, its disconnector and its auto-sear comes out of where they are and when each is up, as on the real parts.
    /// A slide stop, a bolt catch, an open-bolt sear, a cylinder stop, a pump's action lock, a half-cock notch, a grip safety's block: all the same thing.
    /// </summary>
    public sealed class Catch
    {
        public readonly string Id; public readonly Body Body;
        /// <summary>Where it holds; a weapon may move it (a cylinder stop on the next notch).</summary>
        public double At;
        /// <summary>The way it stops the body from going: +1 holds it from moving up past At (the body stays at or below), -1 from moving down past it.</summary>
        public readonly int Holds;
        /// <summary>Whether its nose is up now.</summary>
        public Func<bool> Engaged;
        public Catch(string id, Body body, double at, int holds, Func<bool> engaged) { Id = id; Body = body; At = at; Holds = holds >= 0 ? 1 : -1; Engaged = engaged; }
        /// <summary>The nose is up in front of the body: it will be held when it gets there.</summary>
        public bool Armed { get; internal set; }
        /// <summary>The body is on it now.</summary>
        public bool Holding { get; internal set; }
        public double Gap => Holds > 0 ? At - Body.X : Body.X - At;
        /// <summary>How far past its place the body may be and still be taken when the nose comes up (a part left a hair off its seat by friction), m or rad.</summary>
        public double Slack = 5e-5;
        public int TimesCaught;
    }

    /// <summary>A place on a body's travel that does something when the body crosses it one way (Dir +1: as X rises; -1: as it falls; 0: either).</summary>
    public sealed class Gate
    {
        public readonly string Id; public readonly Body Body; public readonly double At; public readonly int Dir;
        /// <summary>Called with the body's speed at the crossing (always positive).</summary>
        public readonly Action<double> Crossed;
        public Func<bool> When;
        public Gate(string id, Body body, double at, int dir, Action<double> crossed) { Id = id; Body = body; At = at; Dir = dir; Crossed = crossed; }
        internal double Was;
    }
}

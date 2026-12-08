using System;
using System.Collections.Generic;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// Where rounds wait before the breech takes them: a box (detachable or fixed), a tube, a belt. The breech takes the top one (Take) when the feed has one
    /// Ready; a revolver or a single-shot has none (its chambers are loaded straight).
    /// </summary>
    public abstract class Feed
    {
        public abstract FeedKind Kind { get; }
        public int Capacity;
        /// <summary>Rounds by kind, bottom (or last to feed) first; the top one is the last.</summary>
        public readonly List<RoundKind> Rounds = new List<RoundKind>();
        public int Count => Rounds.Count;
        public bool Empty => Rounds.Count == 0;
        public bool Full => Rounds.Count >= Capacity;
        public MagKind Fault;
        /// <summary>Whether it is in the weapon (a fixed box or tube always is).</summary>
        public bool Seated = true;
        public virtual bool Detachable => false;
        /// <summary>The top round is where the breech can take it.</summary>
        public virtual bool Ready => Seated && Rounds.Count > 0;
        /// <summary>Takes the top round off. Call only when Ready.</summary>
        public virtual RoundKind Take() { var k = Rounds[Rounds.Count - 1]; Rounds.RemoveAt(Rounds.Count - 1); return k; }
        /// <summary>Pushes one round in on top (thumbed into a box or a tube); false if full.</summary>
        public virtual bool Load(RoundKind k = RoundKind.Good) { if (Full) return false; Rounds.Add(k); return true; }
        /// <summary>Puts the whole content: a magazine's count and kinds (bottom first; any it's short of are good ones at the bottom).</summary>
        public void Set(int count, IList<RoundKind> kinds, MagKind fault)
        {
            Rounds.Clear(); if (kinds != null) Rounds.AddRange(kinds);
            while (Rounds.Count < count) Rounds.Insert(0, RoundKind.Good);
            while (Rounds.Count > Math.Max(0, count)) Rounds.RemoveAt(0);
            Fault = fault;
        }
    }

    /// <summary>
    /// A box magazine: single or double stack, detachable or fixed in the weapon (an internal box loaded from the top, by single rounds or a stripper clip).
    /// A drum and a pan feed the same way. Its follower, once the last round is gone, is what lifts a slide stop or a bolt catch, or (a Mauser's) blocks the bolt.
    /// </summary>
    public sealed class BoxMagazine : Feed
    {
        readonly bool _detachable; readonly FeedKind _kind;
        public BoxMagazine(int capacity, bool detachable = true, FeedKind kind = FeedKind.DetachableBox) { Capacity = capacity; _detachable = detachable; _kind = detachable ? kind : FeedKind.InternalBox; }
        public override FeedKind Kind => _kind;
        public override bool Detachable => _detachable;
        /// <summary>The empty follower is up under the breech (seated and empty).</summary>
        public bool FollowerUp => Seated && Rounds.Count == 0;
        /// <summary>A stripper clip pushed down into it: as many as fit go in, the rest stay on the clip. Returns how many went in.</summary>
        public int LoadClip(int rounds, RoundKind kind = RoundKind.Good) { int n = 0; while (n < rounds && Load(kind)) n++; return n; }
    }

    /// <summary>
    /// A tube under the barrel. Shells go in from the back past the elevator (or a loading gate) and come out the same way, one at a time when the action lets
    /// one go: a cartridge stop or interrupter holds the column and releases the rearmost shell onto the lifter as the bolt passes (Release). Ready is
    /// therefore about the lifter, not the tube: the breech takes from the lifter (BreechFeed.Lifter).
    /// </summary>
    public sealed class TubeMagazine : Feed
    {
        public TubeMagazine(int capacity) { Capacity = capacity; }
        public override FeedKind Kind => FeedKind.Tube;
        /// <summary>The breech never takes straight from a tube.</summary>
        public override bool Ready => false;
        /// <summary>The stop lets the rearmost shell out (onto the lifter or carrier). Returns it, or null when empty.</summary>
        public RoundKind? Release() { if (Rounds.Count == 0) return null; return Take(); }
    }

    /// <summary>
    /// A belt: its rounds go by link. A feed pawl, worked by the bolt or the operating rod, moves the belt one link a cycle (Advance) and puts a round at the
    /// feed position, where the breech takes it; a two-stage feed (PKM) draws it back out of the link first, which is a Gate on the bolt in the weapon's own
    /// class. Taking the belt out (Seated false) leaves what is on the tray.
    /// </summary>
    public sealed class Belt : Feed
    {
        public Belt(int length) { Capacity = length; }
        public override FeedKind Kind => FeedKind.Belt;
        public override bool Detachable => true;
        /// <summary>A round sits at the feed position.</summary>
        public bool Positioned;
        public override bool Ready => Seated && Positioned;
        /// <summary>The pawl moves the belt one link: the next round comes to the feed position. False if none was left.</summary>
        public bool Advance() { if (!Seated || Positioned || Rounds.Count == 0) return false; Positioned = true; return true; }
        public override RoundKind Take() { Positioned = false; return base.Take(); }
    }
}

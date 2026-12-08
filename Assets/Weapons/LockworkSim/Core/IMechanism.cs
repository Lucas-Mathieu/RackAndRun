using System;
using System.Collections.Generic;

namespace Lockwork.Sim
{
    /// <summary>A moving part of an action as the game sees it: travel along a line (m) or about an axis (rad), and how fast.</summary>
    public enum MemberKind : byte { Linear, Angular }

    /// <summary>
    /// One moving part of an action, read only: a carrier, slide, bolt, bolt handle, pump, lever, hammer, trigger, cylinder, hinge, selector. The rig
    /// poses parts from these, the sounds and the panels read them, and the controls drive them through IMechanism.Hand.
    /// </summary>
    public interface IMember
    {
        string Id { get; }
        MemberKind Kind { get; }
        /// <summary>Where it is: metres along its travel, or radians about its axis, from its rest.</summary>
        double X { get; }
        double V { get; }
        double Min { get; }
        double Max { get; }
    }

    /// <summary>
    /// A hand on a member: while Holding it pulls the member toward Target (in the member's own units) through a stiff spring, as hard as a hand can, and
    /// lets go when the action tears it away (Knocked). Force is what it pushes with now (positive along the member's travel).
    /// </summary>
    public interface IHandDrive
    {
        bool Holding { get; set; }
        double Target { get; set; }
        double Force { get; }
        /// <summary>The most it pushes against the member's travel, and pulls along it (N, or N m on an angular member).</summary>
        double PushMax { get; set; }
        double PullMax { get; set; }
        event Action Knocked;
    }

    /// <summary>Which end of its travel a member struck.</summary>
    public enum MemberEnd : byte { Min, Max }

    /// <summary>
    /// What the game reads of a weapon's action, whatever the weapon. Everything else (an AKM's retarder, an M16A2's burst cam, a revolver's hand)
    /// stays on the weapon's own mechanism class, read only by that weapon's own controls and views. A weapon gives one through WeaponDef.NewMechanism:
    /// an ActionSim built from the kit's parts (Assets/Lockwork/Scripts/Sim/Kit), or a hand-written class such as the AKM's (its AkmAction wraps the
    /// tuned Mechanism, which stays as it is: the frozen traces guard it).
    /// <para>Units: metres, seconds, radians, newtons. S is the main moving part's travel back from battery: the AKM's carrier, a pistol's slide, a pump
    /// gun's fore-end, a turn bolt's travel. A revolver or a break action has none moving at the shot: S is 0 there, and its members say the rest.</para>
    /// (2026-11-26: widened from the AKM-shaped first cut so that a pump, a lever, a bolt, a revolver, a break action, an open-bolt gun and a belt-fed
    /// one are all read the same way.)
    /// </summary>
    public interface IMechanism
    {
        ActionTraits Traits { get; }
        /// <summary>The action's own clock, s.</summary>
        double Time { get; }
        /// <summary>Runs the action dt seconds of its own time. Takes small steps inside when anything is fast.</summary>
        void Advance(double dt);

        // ---- the main moving part
        double S { get; }
        double V { get; }
        /// <summary>The main moving part's full travel, m.</summary>
        double Stroke { get; }
        /// <summary>Its id among Members (what the hand that works the action takes).</summary>
        string MainMember { get; }

        // ---- every moving part
        IReadOnlyList<IMember> Members { get; }
        /// <summary>A member by id, or null.</summary>
        IMember Member(string id);
        /// <summary>A hand's drive on a member, or null if no hand works that one.</summary>
        IHandDrive Hand(string memberId);

        // ---- trigger and selector
        /// <summary>The finger on the trigger, 0 (off it) to 1 (pulled through).</summary>
        double TriggerInput { get; set; }
        IReadOnlyList<FireMode> Modes { get; }
        /// <summary>The selector's position, an index into Modes; setting it puts the selector there.</summary>
        int Mode { get; set; }
        /// <summary>Nothing can fire now (the selector, a thumb safety, a tang safety, a grip safety not pressed).</summary>
        bool Safe { get; }

        // ---- ammunition
        /// <summary>The chamber in line with the bore and the firing pin: the only one on most weapons, the one under the hammer on a revolver.</summary>
        Chamber Chamber { get; }
        int ChamberCount { get; }
        Chamber ChamberAt(int i);
        RoundKind KindAt(int i);
        /// <summary>Puts a live round straight into the firing chamber, for tests and drills.</summary>
        void DebugChamber(RoundKind kind = RoundKind.Good);
        /// <summary>What waits to feed: a box, a tube, a belt; FeedKind.Cylinder or None when the chambers are all there is.</summary>
        FeedKind FeedKind { get; }
        int MagRounds { get; }
        bool MagSeated { get; }
        int MagCapacity { get; }
        /// <summary>A magazine (or belt) put in: its count, its rounds' kinds bottom first, its fault.</summary>
        void SetMagazine(int rounds, IList<RoundKind> kinds, MagKind fault);
        /// <summary>The magazine taken off; what it holds now.</summary>
        int TakeMagazine();
        /// <summary>The magazine's rounds now, bottom first.</summary>
        List<RoundKind> KindsNow();

        // ---- the shot
        int ShotsFired { get; }
        /// <summary>Seconds since the last shot (very large before the first).</summary>
        double TimeSinceShot { get; }
        double BulletSpeed { get; }
        /// <summary>The bullet's way down the bore from the chamber mouth, m; negative when none is in it.</summary>
        double BulletX { get; }
        double ChamberPressure { get; }
        double MuzzleVelocity { get; }
        /// <summary>The cartridge it fires (bullet and powder masses, rated pressure, bore): what the panels and the ballistics read.</summary>
        Cartridge Round { get; }
        /// <summary>The barrel the last shot left by (0 on one barrel).</summary>
        int LastBarrel { get; }

        // ---- parts taken out: the action works as far as what is left lets it
        /// <summary>A part (in the weapon's own words: "bolt", "recoil spring", "extractor") put in or taken out.</summary>
        void SetPartPresent(string key, bool present);
        bool PartPresent(string key);
        /// <summary>What is missing, as the panel and the log say it ("" when it's whole).</summary>
        string Missing();

        // ---- whole state
        /// <summary>As a weapon just put together: home, cocked or not as it rests, on SAFE, nothing chambered. The magazine and the counts are kept.</summary>
        void AtRest();
        /// <summary>The whole state, for putting it back after a replay or a preview has shown other states.</summary>
        object Snapshot();
        void Restore(object snapshot);

        // ---- events: the world turns them into sound, flash, brass, bullets and kick
        event Action OnShot;
        event Action OnBulletExit;
        /// <summary>A case or round thrown out (true: live).</summary>
        event Action<bool> OnEject;
        /// <summary>A click: struck and nothing went off.</summary>
        event Action OnDry;
        event Action OnFeedStart;
        event Action OnChambered;
        /// <summary>A member struck an end of its travel: its id, the speed (m/s or rad/s), which end.</summary>
        event Action<string, double, MemberEnd> OnImpact;
        /// <summary>A catch took a member (a hammer cocked onto its sear, a slide caught open): the catch's id.</summary>
        event Action<string> OnCaught;
    }
}

namespace Lockwork.Sim
{
    /// <summary>An IMember read through functions: how a hand-written mechanism (the AKM's) shows its own fields as members without changing them.</summary>
    public sealed class MemberView : IMember
    {
        readonly Func<double> _x, _v;
        public string Id { get; }
        public MemberKind Kind { get; }
        public double Min { get; }
        public double Max { get; }
        public double X => _x();
        public double V => _v != null ? _v() : 0;
        public MemberView(string id, MemberKind kind, double min, double max, Func<double> x, Func<double> v = null) { Id = id; Kind = kind; Min = min; Max = max; _x = x; _v = v; }
    }
}

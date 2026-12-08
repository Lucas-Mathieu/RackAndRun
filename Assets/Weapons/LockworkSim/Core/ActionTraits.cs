using System;

namespace Lockwork.Sim
{
    // ---------------------------------------------------------------------------------------------------------------------------------------------
    // (2026-11-26: "lay the foundation of the implementation of other weapons ... allow for all kind of weapons (manual, self loading, closed bolt,
    // open bolt, lever action, bolt action, pump action....)") What a weapon's action is, in words the game can read: the wrist menu, the cards, the
    // tutor and the lore say "open bolt", "short recoil" or "double action" from these, and the tests check every weapon against them.
    // They only describe the action. How it behaves comes from the parts it is made of (an ActionSim's bodies, links, catches and drives, or a
    // hand-written mechanism such as the AKM's). docs/ACTION_MODEL.md maps every weapon on the wish list to these words and to the kit's parts.
    // ---------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>What works the action between shots.</summary>
    public enum Operation : byte
    {
        /// <summary>The shooter's hand: bolt, lever, pump, break, revolver, falling block, trapdoor.</summary>
        Manual,
        /// <summary>The case pushes the breech back, held only by its mass and spring (STEN, Uzi, Makarov, Scorpion EVO).</summary>
        Blowback,
        /// <summary>Blowback slowed by a mechanism (Delay says which): rollers (MP5, G3), a lever (FAMAS), a toggle, friction (Thompson's Blish lock), gas (P7, Alien).</summary>
        DelayedBlowback,
        /// <summary>Barrel and breech recoil locked together a short way, then part (1911, Glock, Beretta 92, Luger, MG 42).</summary>
        ShortRecoil,
        /// <summary>Barrel and breech recoil locked together the whole stroke; the barrel returns first (Auto-5, Chauchat).</summary>
        LongRecoil,
        /// <summary>Gas drives a piston fixed to the carrier, the whole stroke (AKM, StG 44, PKM, M240, Lewis, FG 42).</summary>
        GasLongStroke,
        /// <summary>Gas kicks a piston or tappet a short way, which throws the carrier (FN FAL, SVD, SCAR, MP7, M60, Benelli M4).</summary>
        GasShortStroke,
        /// <summary>Gas is led into the carrier, which is its own piston (M16 / M4: Stoner's internal expansion).</summary>
        GasDirect,
    }

    /// <summary>What slows a delayed blowback, or delays the unlock of a locked breech.</summary>
    public enum Delay : byte { None, Roller, Lever, Toggle, Friction, Gas, Hesitation }

    /// <summary>How the breech is opened and closed by hand, on a manual weapon (and on every self-loader, to load it).</summary>
    public enum ManualAction : byte
    {
        None,
        /// <summary>Lift and pull: the bolt turns to unlock (Kar98k).</summary>
        TurnBolt,
        /// <summary>Pull straight back: the bolt turns or tilts by a cam inside.</summary>
        StraightPull,
        /// <summary>A lever under the grip moves the bolt (Winchester 1894, Martini-Henry's block).</summary>
        Lever,
        /// <summary>The fore-end slides to work the bolt (Mossberg 590, KSG).</summary>
        Pump,
        /// <summary>The barrels hinge open (Superposed, Remington derringer).</summary>
        Break,
        /// <summary>A cylinder: the trigger or hammer turns it (S&amp;W Model 29, Colt SAA, LeMat).</summary>
        Revolver,
        /// <summary>A block slides or pivots down in a mortise (Martini-Henry).</summary>
        FallingBlock,
        /// <summary>A hinged breechblock lifts up and forward (Springfield 1884).</summary>
        Trapdoor,
        /// <summary>Charging handle, slide or carrier: only to load and clear a self-loader.</summary>
        Charging,
    }

    /// <summary>How the breech is held shut at the shot.</summary>
    public enum Locking : byte
    {
        /// <summary>Nothing locks it (blowback, delayed blowback).</summary>
        Unlocked,
        RotatingBolt, TiltingBolt,
        /// <summary>Browning's tilting barrel, with a link (1911) or a cam (Glock).</summary>
        TiltingBarrel,
        /// <summary>A block under the barrel drops to free it (Beretta 92, Walther P38).</summary>
        FallingLockingBlock,
        Roller, Toggle,
        /// <summary>A block moving across the bolt's path: lever and pump guns (1894, 590).</summary>
        VerticalBlock,
        /// <summary>Lugs on a turning bolt into the receiver ring (Kar98k).</summary>
        FrontLugs,
        /// <summary>A bolt under the barrels' lumps (break actions).</summary>
        Underbolt,
        /// <summary>A cylinder held to the frame: nothing moves at the shot.</summary>
        Cylinder,
        /// <summary>A falling or hinged block behind the case (Martini-Henry, trapdoor).</summary>
        Block,
        /// <summary>A lever that tilts to lock (FN MAG, M240).</summary>
        TiltingLever,
    }

    /// <summary>Where the breech waits for the trigger.</summary>
    public enum FiresFrom : byte
    {
        /// <summary>Closed: a round chambered, the bolt home; a hammer or striker fires it.</summary>
        ClosedBolt,
        /// <summary>Open: the bolt held back; the trigger lets it run forward, strip, chamber and fire (STEN, MG 42, PKM, M249).</summary>
        OpenBolt,
    }

    /// <summary>What strikes the primer.</summary>
    public enum Ignition : byte
    {
        /// <summary>A hammer on a firing pin (AKM, M16, 1911, 590, revolvers).</summary>
        Hammer,
        /// <summary>A spring-driven striker (Glock, Kar98k, Luger, Martini-Henry).</summary>
        Striker,
        /// <summary>A fixed pin on the bolt face: the primer goes off as the bolt closes (open-bolt guns; Uzi's advanced primer ignition).</summary>
        FixedPin,
        /// <summary>An outside hammer on a pin through a hinged or falling block (Springfield 1884 trapdoor, Colt SAA's hammer nose).</summary>
        ExternalHammer,
    }

    /// <summary>How the trigger works the hammer or striker.</summary>
    public enum TriggerAction : byte
    {
        /// <summary>The trigger only releases a hammer or striker cocked by the action or the thumb.</summary>
        SingleAction,
        /// <summary>The trigger cocks and releases, every shot.</summary>
        DoubleAction,
        /// <summary>Double action from the hammer down, single after (Beretta 92, Makarov, Model 29).</summary>
        DoubleSingle,
        /// <summary>The action half-cocks a striker, the trigger finishes it (Glock's Safe Action).</summary>
        Precocked,
        /// <summary>Two stages: a long take-up, then a firm break (Kar98k, most military bolt guns).</summary>
        TwoStage,
        /// <summary>A short pull fires one, a long pull fires on (P90, Steyr AUG): the finger is the selector.</summary>
        Progressive,
        /// <summary>The shooter squeezes a cocking lever in the grip; the trigger fires (HK P7).</summary>
        Squeeze,
    }

    /// <summary>Where the rounds wait.</summary>
    public enum FeedKind : byte
    {
        None,
        /// <summary>A box that comes off (AKM, M16, Glock, STEN, FAL, Thompson's stick).</summary>
        DetachableBox,
        /// <summary>A box in the stock or receiver, loaded from the top (Kar98k, Winchester-style boxes, Mosin).</summary>
        InternalBox,
        /// <summary>A tube under the barrel (Mossberg 590, Winchester 1894, Auto-5, Benelli M4, KSG's two).</summary>
        Tube,
        Drum, Pan,
        /// <summary>A linked or non-disintegrating belt (MG 42, PKM, M240, M60, M249).</summary>
        Belt,
        /// <summary>The cylinder's chambers are the magazine (revolvers).</summary>
        Cylinder,
        /// <summary>A round at a time into the chamber (Martini-Henry, trapdoor, break actions).</summary>
        SingleShot,
        /// <summary>A box over the barrel with rounds turned 90 degrees as they feed (P90).</summary>
        Horizontal,
    }

    /// <summary>Ways of filling it.</summary>
    [Flags]
    public enum Loading : ushort
    {
        None = 0,
        /// <summary>Change the box.</summary>
        Magazine = 1,
        /// <summary>Thumb rounds in one at a time (into a box, a tube, a gate, a chamber).</summary>
        Single = 2,
        /// <summary>A stripper clip pushed down into the magazine, the clip left in its guide (Kar98k, SKS).</summary>
        StripperClip = 4,
        /// <summary>A clip that goes in with the rounds (M1 Garand, Mannlicher).</summary>
        EnBloc = 8,
        /// <summary>One at a time past a loading gate, the cylinder turned by hand (Colt SAA, 1894's side gate).</summary>
        Gate = 16,
        /// <summary>All at once into a swung-out cylinder (speed loader, moon clip).</summary>
        SpeedLoader = 32,
        /// <summary>A belt laid on the feed tray, the cover shut on it.</summary>
        Belt = 64,
    }

    /// <summary>How a case leaves.</summary>
    public enum Ejection : byte
    {
        /// <summary>Thrown out of a port on the side (to the right, unless Left).</summary>
        Side,
        /// <summary>Out through the bottom (P90, Kel-Tec RDB, Ithaca 37).</summary>
        Down,
        /// <summary>Up out of the top (Winchester 1894's early receivers).</summary>
        Up,
        /// <summary>Led forward through a chute (FN F2000).</summary>
        Forward,
        /// <summary>A star pushes all of them out of a swung-out cylinder (S&amp;W Model 29).</summary>
        Star,
        /// <summary>A rod pushes one at a time out past the gate (Colt SAA).</summary>
        Rod,
        /// <summary>Extractors lift them as the action opens, the hand takes them (break actions without ejectors).</summary>
        Extractor,
        /// <summary>Kicked clear as a break action opens (selective ejectors).</summary>
        Ejector,
        /// <summary>Out of the side, to the left.</summary>
        Left,
    }

    /// <summary>The rifle's layout: whether the action is behind the grip.</summary>
    public enum Layout : byte { Conventional, Bullpup }

    /// <summary>
    /// The words for one weapon's action. Descriptive only (see the note at the top of this file); a weapon's tests check that its parts behave as its
    /// traits say (an OpenBolt gun's bolt waits back, a ShortRecoil barrel moves with the slide, and so on).
    /// </summary>
    public sealed class ActionTraits
    {
        public Operation Operation;
        public Delay Delay;
        public ManualAction Manual;
        public Locking Locking;
        /// <summary>Where it fires from in each fire mode that fires; a mixed gun (FG 42: closed on semi, open on auto) says it per mode in FireMode.OpenBolt.</summary>
        public FiresFrom FiresFrom;
        public Ignition Ignition;
        public TriggerAction Trigger;
        public FeedKind Feed;
        public Loading Loading;
        public Ejection Ejection;
        public Layout Layout;
        public int Barrels = 1, Chambers = 1;
        /// <summary>A short line for the cards: "gas, long-stroke piston, rotating bolt, closed bolt".</summary>
        public string Summary;

        public bool SelfLoading => Operation != Operation.Manual;
        public override string ToString() => Summary ?? (Operation + ", " + Locking + ", " + FiresFrom + ", " + Ignition + ", " + Feed);
    }

    /// <summary>What the trigger does in one selector position.</summary>
    public enum FireModeKind : byte
    {
        /// <summary>Nothing fires.</summary>
        Safe,
        /// <summary>One shot a pull.</summary>
        Semi,
        /// <summary>A fixed number a pull (Burst says how many); an M16A2's cam doesn't reset when the pull is cut short.</summary>
        Burst,
        /// <summary>While the trigger is held.</summary>
        Auto,
        /// <summary>A manual gun's only "mode": fire, then work the action.</summary>
        Single,
        /// <summary>Not a firing position: the selector where it frees a part for the strip (the AKM's lever turned past SAFE, the Kar98k's flag upright).</summary>
        Strip,
    }

    /// <summary>One selector position, as the game shows it.</summary>
    public readonly struct FireMode
    {
        public readonly string Name; public readonly FireModeKind Kind; public readonly int Burst; public readonly bool OpenBolt;
        public FireMode(string name, FireModeKind kind, int burst = 0, bool openBolt = false) { Name = name; Kind = kind; Burst = burst; OpenBolt = openBolt; }
        public bool Fires => Kind != FireModeKind.Safe && Kind != FireModeKind.Strip;
        public override string ToString() => Name;
    }
}

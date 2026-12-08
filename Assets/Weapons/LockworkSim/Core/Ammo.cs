namespace Lockwork.Sim
{
    // The states of a round and a magazine, the same for every weapon (they were in the AKM's Mechanism.cs)
    public enum Chamber { Empty, Live, Spent }
    /// <summary>
    /// A round's defect, if it has one. They're put there on purpose (the bench's marked rounds, the clearing drills), never by chance. Dud: a primer that won't fire, struck or not.
    /// Weak: a light charge, too little gas to work the action. Stuck: a case that swells hard into the chamber when fired, so the extractor tears off its rim. Hang: a slow primer, the shot
    /// coming late after the hammer falls.
    /// </summary>
    public enum RoundKind : byte { Good, Dud, Weak, Stuck, Hang }
    /// <summary>A magazine's fault, put there on purpose. BentLips: one lip opened up, so whenever the top round is on that side the next one comes up with it. WeakSpring: past half empty
    /// the stack can't rise in the time a firing bolt gives it.</summary>
    public enum MagKind : byte { Good, BentLips, WeakSpring }
}

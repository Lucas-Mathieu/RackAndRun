using System;
using System.Collections.Generic;

namespace Lockwork.Sim.Kit
{
    /// <summary>
    /// Réserve de cartouches avant la culasse : boîtier (amovible ou fixe), tube, bande. La culasse prend celle du haut (Take)
    /// quand l'alimentation est Ready. Revolver et arme à un coup n'en ont pas (chargement direct en chambre).
    /// </summary>
    public abstract class Feed
    {
        public abstract FeedKind Kind { get; }
        public int Capacity;
        /// <summary>Cartouches par type, du bas (dernière à monter) vers le haut : celle du haut est la dernière de la liste.</summary>
        public readonly List<RoundKind> Rounds = new List<RoundKind>();
        public int Count => Rounds.Count;
        public bool Empty => Rounds.Count == 0;
        public bool Full => Rounds.Count >= Capacity;
        public MagKind Fault;
        /// <summary>En place dans l'arme (toujours vrai pour un boîtier fixe ou un tube).</summary>
        public bool Seated = true;
        public virtual bool Detachable => false;
        /// <summary>La cartouche du haut est à portée de la culasse.</summary>
        public virtual bool Ready => Seated && Rounds.Count > 0;
        /// <summary>Retire la cartouche du haut. À n'appeler que si Ready.</summary>
        public virtual RoundKind Take() { var k = Rounds[Rounds.Count - 1]; Rounds.RemoveAt(Rounds.Count - 1); return k; }
        /// <summary>Ajoute une cartouche sur le dessus (au pouce) ; false si plein.</summary>
        public virtual bool Load(RoundKind k = RoundKind.Good) { if (Full) return false; Rounds.Add(k); return true; }
        /// <summary>Remplace tout le contenu (types du bas vers le haut ; celles qui manquent sont des bonnes, ajoutées en bas).</summary>
        public void Set(int count, IList<RoundKind> kinds, MagKind fault)
        {
            Rounds.Clear(); if (kinds != null) Rounds.AddRange(kinds);
            while (Rounds.Count < count) Rounds.Insert(0, RoundKind.Good);
            while (Rounds.Count > Math.Max(0, count)) Rounds.RemoveAt(0);
            Fault = fault;
        }
    }

    /// <summary>
    /// Chargeur à boîtier, une ou deux rangées, amovible ou fixe (rempli par le haut, au coup par coup ou à la lame-chargeur).
    /// Une fois vide, son élévateur soulève l'arrêtoir de culasse (ou, sur un Mauser, bloque la culasse).
    /// </summary>
    public sealed class BoxMagazine : Feed
    {
        readonly bool _detachable; readonly FeedKind _kind;
        public BoxMagazine(int capacity, bool detachable = true, FeedKind kind = FeedKind.DetachableBox) { Capacity = capacity; _detachable = detachable; _kind = detachable ? kind : FeedKind.InternalBox; }
        public override FeedKind Kind => _kind;
        public override bool Detachable => _detachable;
        /// <summary>Élévateur vide remonté sous la culasse (chargeur en place et vide).</summary>
        public bool FollowerUp => Seated && Rounds.Count == 0;
        /// <summary>Lame-chargeur enfoncée : entre ce qui tient, le reste reste sur la lame. Renvoie le nombre entré.</summary>
        public int LoadClip(int rounds, RoundKind kind = RoundKind.Good) { int n = 0; while (n < rounds && Load(kind)) n++; return n; }
    }

    /// <summary>
    /// Tube sous le canon. Les cartouches entrent par l'arrière et ressortent par le même chemin, une à la fois : un arrêtoir retient
    /// la colonne et lâche la dernière sur l'élévateur au passage de la culasse (Release). La culasse prend donc sur l'élévateur
    /// (BreechFeed.Lifter), jamais directement dans le tube.
    /// </summary>
    public sealed class TubeMagazine : Feed
    {
        public TubeMagazine(int capacity) { Capacity = capacity; }
        public override FeedKind Kind => FeedKind.Tube;
        public override bool Ready => false;
        /// <summary>L'arrêtoir lâche la cartouche arrière sur l'élévateur. La renvoie, ou null si le tube est vide.</summary>
        public RoundKind? Release() { if (Rounds.Count == 0) return null; return Take(); }
    }

    /// <summary>
    /// Bande à maillons. Une griffe, entraînée par la culasse ou la tige de manœuvre, avance la bande d'un maillon par cycle (Advance)
    /// et présente une cartouche à la culasse ; une alimentation en deux temps (PKM) se fait par une Gate dans la classe de l'arme.
    /// Retirer la bande (Seated false) laisse ce qui est sur le plateau.
    /// </summary>
    public sealed class Belt : Feed
    {
        public Belt(int length) { Capacity = length; }
        public override FeedKind Kind => FeedKind.Belt;
        public override bool Detachable => true;
        // Une cartouche est en position d'alimentation.
        public bool Positioned;
        public override bool Ready => Seated && Positioned;
        /// <summary>Avance la bande d'un maillon. False s'il ne restait rien.</summary>
        public bool Advance() { if (!Seated || Positioned || Rounds.Count == 0) return false; Positioned = true; return true; }
        public override RoundKind Take() { Positioned = false; return base.Take(); }
    }
}

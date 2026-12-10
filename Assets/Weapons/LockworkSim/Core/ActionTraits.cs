using System;

namespace Lockwork.Sim
{
    // Description du mécanisme d'une arme en termes lisibles par le jeu (« culasse ouverte », « court recul », « double action »),
    // et vérifiée par les tests de chaque arme. Purement descriptif : le comportement vient des pièces (corps, liaisons, arrêts
    // d'un ActionSim, ou mécanisme écrit à la main comme celui de l'AKM).

    /// <summary>Ce qui manœuvre la culasse entre deux coups.</summary>
    public enum Operation : byte
    {
        // La main du tireur : verrou, levier, pompe, bascule, revolver, bloc tombant, trappe.
        Manual,
        // La douille repousse la culasse, retenue seulement par sa masse et son ressort (STEN, Uzi, Makarov).
        Blowback,
        // Culasse non calée retardée par un mécanisme (voir Delay) : galets (MP5, G3), levier (FAMAS), genouillère, frottement, gaz (P7).
        DelayedBlowback,
        // Canon et culasse reculent verrouillés sur une courte distance, puis se séparent (1911, Glock, Beretta 92, MG 42).
        ShortRecoil,
        // Canon et culasse reculent verrouillés sur toute la course ; le canon revient en premier (Auto-5, Chauchat).
        LongRecoil,
        // Les gaz poussent un piston solidaire du porte-culasse sur toute la course (AKM, PKM, M240).
        GasLongStroke,
        // Les gaz frappent un piston sur une courte course, qui lance le porte-culasse (FAL, SVD, SCAR, Benelli M4).
        GasShortStroke,
        // Les gaz entrent dans le porte-culasse, qui sert lui-même de piston (M16 / M4, système Stoner).
        GasDirect,
    }

    /// <summary>Ce qui freine une culasse non calée, ou retarde le déverrouillage d'une culasse verrouillée.</summary>
    public enum Delay : byte { None, Roller, Lever, Toggle, Friction, Gas, Hesitation }

    /// <summary>Manœuvre manuelle de la culasse, sur une arme manuelle (et sur tout semi-automatique, pour le charger).</summary>
    public enum ManualAction : byte
    {
        None,
        // Lever et tirer : la culasse tourne pour se déverrouiller (Kar98k).
        TurnBolt,
        // Tirer droit : une came intérieure fait tourner ou basculer la culasse.
        StraightPull,
        // Un levier sous la poignée manœuvre la culasse (Winchester 1894).
        Lever,
        // Le garde-main coulisse pour manœuvrer la culasse (Mossberg 590, KSG).
        Pump,
        // Les canons basculent sur une charnière.
        Break,
        // Barillet tourné par la détente ou le chien (S&W Model 29, Colt SAA).
        Revolver,
        // Un bloc descend ou pivote dans une mortaise (Martini-Henry).
        FallingBlock,
        // Un bloc à charnière se lève vers l'avant (Springfield 1884).
        Trapdoor,
        // Levier d'armement, glissière ou porte-culasse : seulement pour charger et dégager un semi-automatique.
        Charging,
    }

    /// <summary>Ce qui tient la culasse fermée au départ du coup.</summary>
    public enum Locking : byte
    {
        // Rien ne la verrouille (culasse non calée, retardée ou non).
        Unlocked,
        RotatingBolt, TiltingBolt,
        // Canon basculant Browning, avec biellette (1911) ou came (Glock).
        TiltingBarrel,
        // Un bloc sous le canon descend pour le libérer (Beretta 92, Walther P38).
        FallingLockingBlock,
        Roller, Toggle,
        // Un bloc qui coupe le trajet de la culasse : armes à levier et à pompe (1894, 590).
        VerticalBlock,
        // Tenons d'une culasse rotative dans le boîtier (Kar98k).
        FrontLugs,
        // Verrou sous les crochets des canons (armes à bascule).
        Underbolt,
        // Barillet tenu par la carcasse : rien ne bouge au tir.
        Cylinder,
        // Bloc tombant ou à charnière derrière la douille (Martini-Henry, trapdoor).
        Block,
        // Levier qui bascule pour verrouiller (FN MAG, M240).
        TiltingLever,
    }

    /// <summary>Position de la culasse en attente du tir.</summary>
    public enum FiresFrom : byte
    {
        // Fermée : cartouche en chambre, culasse en place ; un chien ou un percuteur met à feu.
        ClosedBolt,
        // Ouverte : culasse retenue en arrière ; la détente la libère, elle alimente, chambre et tire (STEN, MG 42, PKM, M249).
        OpenBolt,
    }

    /// <summary>Ce qui frappe l'amorce.</summary>
    public enum Ignition : byte
    {
        // Chien sur un percuteur (AKM, M16, 1911, 590, revolvers).
        Hammer,
        // Percuteur lancé par ressort (Glock, Kar98k, Luger).
        Striker,
        // Percuteur fixe sur la tranche de culasse : l'amorce part à la fermeture (armes à culasse ouverte, Uzi).
        FixedPin,
        // Chien extérieur sur un percuteur traversant un bloc (Springfield 1884, Colt SAA).
        ExternalHammer,
    }

    /// <summary>Action de la détente sur le chien ou le percuteur.</summary>
    public enum TriggerAction : byte
    {
        // La détente libère seulement un chien ou un percuteur déjà armé.
        SingleAction,
        // La détente arme et libère, à chaque coup.
        DoubleAction,
        // Double action chien abattu, simple ensuite (Beretta 92, Makarov, Model 29).
        DoubleSingle,
        // Le mécanisme pré-arme le percuteur, la détente finit le travail (Safe Action du Glock).
        Precocked,
        // Deux temps : longue course d'approche puis départ franc (Kar98k).
        TwoStage,
        // Appui court : un coup ; appui long : rafale (P90, Steyr AUG). Le doigt fait office de sélecteur.
        Progressive,
        // Le tireur serre un levier d'armement dans la poignée, la détente tire (HK P7).
        Squeeze,
    }

    /// <summary>Où attendent les cartouches.</summary>
    public enum FeedKind : byte
    {
        None,
        // Chargeur amovible (AKM, M16, Glock, STEN, FAL).
        DetachableBox,
        // Boîtier fixe, rempli par le haut (Kar98k, Mosin).
        InternalBox,
        // Tube sous le canon (Mossberg 590, Winchester 1894, Benelli M4).
        Tube,
        Drum, Pan,
        // Bande à maillons détachables ou non (MG 42, PKM, M240, M249).
        Belt,
        // Les chambres du barillet servent de magasin (revolvers).
        Cylinder,
        // Une cartouche à la fois en chambre (Martini-Henry, armes à bascule).
        SingleShot,
        // Boîtier au-dessus du canon, cartouches tournées de 90 degrés à l'alimentation (P90).
        Horizontal,
    }

    /// <summary>Façons de remplir l'arme.</summary>
    [Flags]
    public enum Loading : ushort
    {
        None = 0,
        // Changer de chargeur.
        Magazine = 1,
        // Cartouche par cartouche au pouce (boîtier, tube, portière, chambre).
        Single = 2,
        // Lame-chargeur enfoncée dans le magasin, la lame restant dans son guide (Kar98k, SKS).
        StripperClip = 4,
        // Clip qui entre avec les cartouches (M1 Garand).
        EnBloc = 8,
        // Une à une par une portière, barillet tourné à la main (Colt SAA, portière latérale de la 1894).
        Gate = 16,
        // Toutes d'un coup dans un barillet basculé (speed loader, moon clip).
        SpeedLoader = 32,
        // Bande posée sur le plateau, couvercle refermé dessus.
        Belt = 64,
    }

    /// <summary>Sortie de la douille.</summary>
    public enum Ejection : byte
    {
        // Par une fenêtre latérale (à droite, sauf Left).
        Side,
        // Par le dessous (P90, Ithaca 37).
        Down,
        // Par le dessus (premières Winchester 1894).
        Up,
        // Vers l'avant par un conduit (FN F2000).
        Forward,
        // Une étoile les pousse toutes hors du barillet basculé (S&W Model 29).
        Star,
        // Une baguette les pousse une à une par la portière (Colt SAA).
        Rod,
        // Les extracteurs les soulèvent à l'ouverture, la main les retire (bascule sans éjecteurs).
        Extractor,
        // Projetées à l'ouverture d'une arme à bascule (éjecteurs sélectifs).
        Ejector,
        // Par le côté, à gauche.
        Left,
    }

    /// <summary>Architecture : mécanisme devant ou derrière la poignée.</summary>
    public enum Layout : byte { Conventional, Bullpup }

    /// <summary>
    /// Caractéristiques du mécanisme d'une arme. Purement descriptif ; les tests de l'arme vérifient que ses pièces s'y conforment
    /// (culasse en arrière pour un OpenBolt, canon qui suit la glissière pour un ShortRecoil, etc.).
    /// </summary>
    public sealed class ActionTraits
    {
        public Operation Operation;
        public Delay Delay;
        public ManualAction Manual;
        public Locking Locking;
        /// <summary>
        /// Position de tir par défaut ; une arme mixte (FG 42 : fermée en semi, ouverte en auto) le précise par mode dans FireMode.OpenBolt.
        /// </summary>
        public FiresFrom FiresFrom;
        public Ignition Ignition;
        public TriggerAction Trigger;
        public FeedKind Feed;
        public Loading Loading;
        public Ejection Ejection;
        public Layout Layout;
        public int Barrels = 1, Chambers = 1;
        /// <summary>Ligne courte pour les fiches : "gas, long-stroke piston, rotating bolt, closed bolt".</summary>
        public string Summary;

        public bool SelfLoading => Operation != Operation.Manual;
        public override string ToString() => Summary ?? (Operation + ", " + Locking + ", " + FiresFrom + ", " + Ignition + ", " + Feed);
    }

    /// <summary>Effet de la détente pour une position du sélecteur.</summary>
    public enum FireModeKind : byte
    {
        // Aucun tir.
        Safe,
        // Un coup par appui.
        Semi,
        // Nombre fixe de coups par appui (voir Burst) ; la came du M16A2 ne se réarme pas si l'appui est interrompu.
        Burst,
        // Tant que la détente est tenue.
        Auto,
        // Seul « mode » d'une arme manuelle : tirer, puis manœuvrer.
        Single,
        // Pas une position de tir : le sélecteur libère une pièce pour le démontage (levier de l'AKM au-delà de SAFE).
        Strip,
    }

    /// <summary>Une position du sélecteur, telle qu'affichée.</summary>
    public readonly struct FireMode
    {
        public readonly string Name; public readonly FireModeKind Kind; public readonly int Burst; public readonly bool OpenBolt;
        public FireMode(string name, FireModeKind kind, int burst = 0, bool openBolt = false) { Name = name; Kind = kind; Burst = burst; OpenBolt = openBolt; }
        public bool Fires => Kind != FireModeKind.Safe && Kind != FireModeKind.Strip;
        public override string ToString() => Name;
    }
}

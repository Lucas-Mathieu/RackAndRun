using System;
using System.Collections.Generic;

namespace Lockwork.Sim
{
    /// <summary>Type de course d'une pièce mobile : le long d'une ligne (m) ou autour d'un axe (rad).</summary>
    public enum MemberKind : byte { Linear, Angular }

    /// <summary>
    /// Pièce mobile d'un mécanisme, en lecture seule : porte-culasse, glissière, levier d'armement, pompe, chien, détente, sélecteur...
    /// Le rig s'en sert pour poser les pièces, les sons et les panneaux la lisent, les commandes la pilotent via IMechanism.Hand.
    /// </summary>
    public interface IMember
    {
        string Id { get; }
        MemberKind Kind { get; }
        /// <summary>Position depuis le repos : mètres le long de la course, ou radians autour de l'axe.</summary>
        double X { get; }
        double V { get; }
        double Min { get; }
        double Max { get; }
    }

    /// <summary>
    /// Main posée sur une pièce : tant que Holding est vrai, elle tire la pièce vers Target (unités de la pièce) via un ressort raide,
    /// aussi fort qu'une main le peut, et lâche quand le mécanisme l'arrache (Knocked).
    /// Force est la poussée actuelle (positive dans le sens de la course).
    /// </summary>
    public interface IHandDrive
    {
        bool Holding { get; set; }
        double Target { get; set; }
        double Force { get; }
        /// <summary>Poussée maximale contre la course, et traction maximale dans son sens (N, ou N m pour une pièce qui pivote).</summary>
        double PushMax { get; set; }
        double PullMax { get; set; }
        event Action Knocked;
    }

    // Butée de course heurtée par une pièce.
    public enum MemberEnd : byte { Min, Max }

    /// <summary>
    /// Ce que le jeu lit du mécanisme d'une arme, quelle qu'elle soit. Le reste (came de rafale, main de revolver...) reste dans la classe
    /// propre à l'arme. Une arme le fournit via WeaponDef.NewMechanism : un ActionSim monté à partir des pièces du kit, ou une classe écrite
    /// à la main comme celle de l'AKM.
    /// Unités : mètres, secondes, radians, newtons. S est le recul de la pièce principale depuis la fermeture (porte-culasse, glissière,
    /// pompe...). Sur un revolver ou une arme à bascule, rien ne bouge au tir : S vaut 0 et ce sont les autres pièces qui renseignent.
    /// </summary>
    public interface IMechanism
    {
        ActionTraits Traits { get; }
        /// <summary>Horloge propre du mécanisme, s.</summary>
        double Time { get; }
        /// <summary>Fait avancer le mécanisme de dt secondes, en sous-pas plus fins quand une pièce va vite.</summary>
        void Advance(double dt);

        // Pièce principale
        double S { get; }
        double V { get; }
        /// <summary>Course complète de la pièce principale, m.</summary>
        double Stroke { get; }
        /// <summary>Son id dans Members (la pièce que saisit la main pour manœuvrer).</summary>
        string MainMember { get; }

        // Toutes les pièces mobiles
        IReadOnlyList<IMember> Members { get; }
        /// <summary>Pièce par id, ou null.</summary>
        IMember Member(string id);
        /// <summary>Main sur une pièce, ou null si aucune main ne la manœuvre.</summary>
        IHandDrive Hand(string memberId);

        // Détente et sélecteur
        /// <summary>Doigt sur la détente, de 0 (lâchée) à 1 (pressée à fond).</summary>
        double TriggerInput { get; set; }
        IReadOnlyList<FireMode> Modes { get; }
        /// <summary>Position du sélecteur, index dans Modes ; l'écrire déplace le sélecteur.</summary>
        int Mode { get; set; }
        /// <summary>Aucun tir possible (sélecteur, sûreté manuelle, sûreté de poignée non pressée).</summary>
        bool Safe { get; }

        // Munitions
        /// <summary>Chambre alignée avec l'âme et le percuteur : la seule sur la plupart des armes, celle sous le chien sur un revolver.</summary>
        Chamber Chamber { get; }
        int ChamberCount { get; }
        Chamber ChamberAt(int i);
        RoundKind KindAt(int i);
        /// <summary>Met directement une cartouche en chambre de tir, pour les tests et les exercices.</summary>
        void DebugChamber(RoundKind kind = RoundKind.Good);
        /// <summary>Alimentation : boîtier, tube, bande ; FeedKind.Cylinder ou None quand il n'y a que les chambres.</summary>
        FeedKind FeedKind { get; }
        int MagRounds { get; }
        bool MagSeated { get; }
        int MagCapacity { get; }
        /// <summary>Insère un chargeur (ou une bande) : nombre de cartouches, types du bas vers le haut, défaut.</summary>
        void SetMagazine(int rounds, IList<RoundKind> kinds, MagKind fault);
        /// <summary>Retire le chargeur ; renvoie ce qu'il contient.</summary>
        int TakeMagazine();
        /// <summary>Cartouches actuelles du chargeur, du bas vers le haut.</summary>
        List<RoundKind> KindsNow();

        // Tir
        int ShotsFired { get; }
        /// <summary>Secondes depuis le dernier tir (très grand avant le premier).</summary>
        double TimeSinceShot { get; }
        double BulletSpeed { get; }
        /// <summary>Position de la balle dans l'âme depuis l'entrée de chambre, m ; négative s'il n'y en a pas.</summary>
        double BulletX { get; }
        double ChamberPressure { get; }
        double MuzzleVelocity { get; }
        /// <summary>Cartouche tirée (masses, pression nominale, calibre), lue par les panneaux et la balistique.</summary>
        Cartridge Round { get; }
        /// <summary>Canon du dernier coup (0 s'il n'y en a qu'un).</summary>
        int LastBarrel { get; }

        // Pièces retirées : le mécanisme fonctionne autant que ce qui reste le permet.
        /// <summary>Monte ou retire une pièce (nom côté arme : "bolt", "recoil spring", "extractor").</summary>
        void SetPartPresent(string key, bool present);
        bool PartPresent(string key);
        /// <summary>Pièces manquantes, telles qu'affichées ("" si l'arme est complète).</summary>
        string Missing();

        // État complet
        /// <summary>
        /// Comme une arme qu'on vient de remonter : fermée, armée ou non selon son repos, en sûreté, chambre vide.
        /// Le chargeur et les compteurs sont conservés.
        /// </summary>
        void AtRest();
        /// <summary>État complet, pour le restaurer après un replay ou un aperçu.</summary>
        object Snapshot();
        void Restore(object snapshot);

        // Événements : le monde en tire sons, flamme, douilles, balles et recul.
        event Action OnShot;
        event Action OnBulletExit;
        /// <summary>Douille ou cartouche éjectée (true : cartouche intacte).</summary>
        event Action<bool> OnEject;
        /// <summary>Clic : frappe sans départ.</summary>
        event Action OnDry;
        event Action OnFeedStart;
        event Action OnChambered;
        /// <summary>Une pièce a heurté une butée : son id, la vitesse (m/s ou rad/s), la butée.</summary>
        event Action<string, double, MemberEnd> OnImpact;
        /// <summary>Un arrêt a retenu une pièce (chien armé sur sa gâchette, glissière bloquée ouverte) : id de l'arrêt.</summary>
        event Action<string> OnCaught;
    }
}

namespace Lockwork.Sim
{
    /// <summary>IMember lu par des fonctions : permet à un mécanisme écrit à la main d'exposer ses champs comme des pièces.</summary>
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

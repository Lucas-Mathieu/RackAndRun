using System;

namespace Lockwork.M16A3
{
    /// <summary>
    /// Position des gaz de poudre du M16 à chaque instant d'un tir, pour la vue des gaz (M16GasView) et les jets des évents
    /// (M16Instruments.GasVents). Emprunt direct : passé l'évent du canon sous le guidon, le gaz monte dans le tube, revient jusqu'à
    /// la clé de la porte-culasse, descend dans la chambre entre les segments de la culasse et l'alésage de la porte-culasse, qui
    /// s'agrandit à mesure que celle-ci recule. Après environ 6 mm, les deux évents de la porte-culasse passent derrière les segments
    /// et la chambre se vide par la fenêtre d'éjection ; à 18,4 mm, la clé quitte le bout du tube.
    /// Cotes mesurées sur l'export, repère de l'arme en mètres : x à droite, y vers le haut, z vers la bouche (porte-culasse en place).
    /// </summary>
    public static class M16Gas
    {
        // Canon
        /// <summary>Collet de la douille chambrée (douille M855 de 44,7 mm) et bouche du canon ; le compensateur continue jusqu'à 538,67 mm.</summary>
        public const double BoreFrom = 0.0448, BoreTo = 0.50841, CompensatorFront = 0.53867;
        // Évent du canon et canal du guidon
        /// <summary>Évent du canon : ouvert vers le haut entre z 333,5 et 335,5 mm (diamètre 2) ; le canal du guidon au-dessus, jusqu'à y 18,18, à travers le fond du tube.</summary>
        public const double PortZ = 0.3345, PortWidth = 0.002, PortFromY = 0.0028, PortToY = 0.01818;
        // Tube d'emprunt (diamètre extérieur 4,6, intérieur 3,0 à 3,1)
        /// <summary>
        /// Axe de l'alésage du tube : y 15,92 de l'avant (z 349,94) jusqu'à z 107,4, coudé vers le haut entre 107,4 et 72,4 jusqu'à
        /// y 19,90, puis droit jusqu'à son extrémité dans la clé (z -35,13).
        /// </summary>
        public const double TubeFrontZ = 0.34994, TubeLowY = 0.01592, TubeBendFront = 0.1074, TubeBendRear = 0.0724, TubeHighY = 0.0199, TubeRearZ = -0.03513, TubeBore = 0.0031;
        // Clé et porte-culasse (décalées de la course S de la porte-culasse)
        /// <summary>
        /// Alésage de la clé : de l'avant (z -16,74) jusqu'au fond percé à z -47,0, sur y 19,75 ; puis le canal descend en biais vers
        /// le pied de la clé (y 10,68), au-dessus de l'orifice de la porte-culasse (z -51,0 à -55,5) qui mène à son alésage (r 6,3).
        /// </summary>
        public const double KeyFrontZ = -0.01674, KeyBoreEndZ = -0.0470, KeyBoreY = 0.01975, KeyFootY = 0.01068, KeyPortZ = -0.05325, KeyPortWidth = 0.0045;
        /// <summary>
        /// Chambre : entre la queue de la culasse (r 3,3) et l'alésage de la porte-culasse (r 6,3), de la face arrière du dernier
        /// segment (z -49,52) au fond de l'alésage (z -56,0).
        /// </summary>
        public const double ChamberInR = 0.0033, ChamberOutR = 0.0063, RingFace = -0.04952, CarrierStep = -0.0560;
        /// <summary>Les deux évents de la porte-culasse, côté droit à 0 et 45° vers le haut, diamètre 1,5, centrés à z -43,25, de r 6,3 au flanc (environ r 10).</summary>
        public const double VentZ = -0.04325, VentHalf = 0.00075, VentOutR = 0.0100;
        public static readonly double[] VentDeg = { 0, 45 };
        /// <summary>Course de la porte-culasse à laquelle les bords arrière (5,5 mm) puis avant (7,0) des évents passent la face des segments : la chambre s'ouvre.</summary>
        public const double VentOpens = VentZ - VentHalf - RingFace, VentOpen = VentZ + VentHalf - RingFace;
        /// <summary>Course de la porte-culasse à laquelle la clé quitte le bout du tube (18,4 mm).</summary>
        public const double KeyOff = KeyFrontZ - TubeRearZ;

        /// <summary>État des gaz à un instant. Les parts vont de 0 à 1 le long de chaque passage ; les pressions sont des parts de leur pic.</summary>
        public struct State
        {
            /// <summary>Canon : du collet de la douille au culot de la balle (1 : la bouche), et sa pression (Barrel.PressureShare).</summary>
            public double Bore, BorePress;
            /// <summary>Évent et canal jusqu'au tube (0 ou 1), remplissage du tube de l'évent à la clé, et leur pression.</summary>
            public double Port, Tube, TubePress;
            /// <summary>Clé et chambre : remplie (0 ou 1), longueur de la chambre (m), son avant et son arrière (z), et leur pression (celle de la poussée).</summary>
            public double Chamber, ChamberLength, ChamberFront, ChamberBack, ChamberPress;
            /// <summary>Évents : ouverture (0 à 1) et pression du jet ; clé sortie du tube.</summary>
            public double Vent, VentPress; public bool KeyOff;
            /// <summary>Secondes depuis la sortie de la balle (négatif : encore dans le canon, ou pas de tir).</summary>
            public double SinceExit;
        }

        /// <summary>Ouverture des évents pour une course s de la porte-culasse, par rapport aux segments (une fois entraînée, la culasse suit la porte-culasse et ils restent ouverts).</summary>
        public static double VentShare(double s, double boltBack)
        {
            double rel = s - boltBack;      // course de la porte-culasse par rapport à la culasse
            return Math.Max(0, Math.Min(1, (rel - VentOpens) / (VentOpen - VentOpens)));
        }

        public static State Of(M16Action a)
        {
            var st = new State(); var b = a.Bore; double t = b.SinceShot;
            double s = a.Carrier.X, back = a.BoltBack;
            st.ChamberFront = RingFace - back; st.ChamberBack = CarrierStep - s; st.ChamberLength = st.ChamberFront - st.ChamberBack;
            st.Vent = VentShare(s, back); st.KeyOff = s > KeyOff;
            st.SinceExit = b.BulletX < 0 && t < 0.05 ? t - b.TimeInBore : -1;
            if (t > 0.05) return st;
            bool inBore = b.BulletX >= 0;
            st.BorePress = b.PressureShare;
            st.Bore = inBore ? Math.Min(1, b.BulletX / b.BoreLength) : 1;
            // L'évent est alimenté dès que la balle l'a dépassé, tant que le canon a de la pression.
            double sincePort = t - b.PortTime;
            if (sincePort < 0 || !a.PartPresent("gas tube")) return st;
            st.Port = 1;
            // Le tube se remplit de l'évent à la clé pendant le délai de poussée (la poussée commence quand le gaz atteint la clé).
            st.Tube = Math.Min(1, sincePort / GasDelayOrMin);
            // Dans le tube : pression du canon derrière la balle jusqu'au début de la poussée, puis celle de la poussée.
            double push = Math.Max(0, Math.Min(1.2, a.GasShare));
            st.TubePress = sincePort < M16Action.GasDelay ? 0.6 * st.BorePress : Math.Max(push, 0.3 * st.BorePress);
            if (st.Tube >= 1)
            {
                st.Chamber = 1; st.ChamberPress = push;
                st.VentPress = push * st.Vent;
            }
            return st;
        }
        const double GasDelayOrMin = M16Action.GasDelay > 1e-5 ? M16Action.GasDelay : 1e-5;
    }
}

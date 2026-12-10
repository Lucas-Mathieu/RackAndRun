using System;

namespace Lockwork.Glock17
{
    /// <summary>
    /// Cotes du G17 et cinématique partagée par son mécanisme et son rig, dans le repère du modèle (Glock17.blend) : mm, +X vers
    /// la bouche, +Y à gauche du tireur, +Z vers le haut, Z 0 sur l'axe de l'âme en batterie, tête de culasse à X -4,20.
    /// Le jeu utilise le repère de l'export (x = -Y, y = Z, z = X, en mètres). C'est une symétrie : une rotation de t autour d'un
    /// axe w du modèle devient une rotation de t autour de -M(w) dans Unity (voir UnityAxis).
    /// </summary>
    public static class G17Geometry
    {
        /// <summary>Tête de culasse en batterie, mm.</summary>
        public const double BreechX = -4.20;

        // Canon
        /// <summary>Recul du canon avec la glissière avant que la came ne l'abaisse et ne le libère, mm (butée arrière à 4,6).</summary>
        public const double BarrelBack = 4.2;
        /// <summary>Alésage de bouche de la glissière, autour duquel pivote l'avant du canon : X 105,2 moins la course de la glissière, mm.</summary>
        public const double PivotX = 105.2;
        /// <summary>
        /// Basculement du canon (culasse vers le bas, degrés) selon la course de la glissière (mm). Jusqu'à 4,2 mm, le canon est tenu
        /// par sa came (il peut descendre dès 1,7, la came le force dès 1,9). Au-delà, poses vérifiées sans collision avec le bloc de
        /// verrouillage, la carcasse et la glissière : l'angle croît à mesure que la glissière recule le long du canon. La table
        /// dépasse la course de 46,0 mm.
        /// </summary>
        public static readonly double[] TiltS = { 0, 1.6, 2.0, 2.4, 2.8, 3.2, 3.6, 4.0, 4.2, 4.4, 6.0, 10.0, 25.0, 40.65, 46.7, 46.82 },
            TiltDeg = { 0, 0.07, 0.29, 0.51, 0.73, 0.96, 1.19, 1.42, 1.53, 1.60, 1.65, 1.72, 2.00, 2.45, 2.55, 2.55 };
        /// <summary>Pose du canon pour une course s de la glissière (mm) : recul (mm) et basculement (degrés) autour de l'alésage de bouche en pivotX.</summary>
        public static void BarrelPose(double sMm, out double backMm, out double tiltDeg, out double pivotX)
        {
            backMm = Math.Max(0, Math.Min(BarrelBack, sMm)); tiltDeg = Interp(TiltS, TiltDeg, sMm); pivotX = PivotX - Math.Max(0, sMm);
        }
        /// <summary>Position d'un point du canon (x, z en mm, en batterie) pour une course s de la glissière.</summary>
        public static void BarrelPoint(double sMm, double x, double z, out double xo, out double zo)
        {
            BarrelPose(sMm, out double back, out double tilt, out double px);
            double a = -tilt * Math.PI / 180, dx = x - back - px;
            xo = px + dx * Math.Cos(a) + z * Math.Sin(a); zo = -dx * Math.Sin(a) + z * Math.Cos(a);
        }

        // Détente, barre de détente et percuteur
        /// <summary>Axe de la goupille de détente (X, Z) autour duquel tourne la détente, mm.</summary>
        public const double PinX = 6.962, PinZ = -22.199;
        /// <summary>Point d'appui du doigt sur la queue de détente (son milieu), mm.</summary>
        public const double PadX = 12.32, PadZ = -43.20;
        /// <summary>De la goupille au point d'appui, mm.</summary>
        public static readonly double PadArm = Math.Sqrt((PadX - PinX) * (PadX - PinX) + (PadZ - PinZ) * (PadZ - PinZ));
        // Détente, barre et sécurité de percuteur suivent les tables de l'export (RigData.Fcg* : 53 lignes, queue de détente de 0 à
        // 13,0 mm par pas de 0,25), relevées sur les meshes avec un arc de rivet rigide. Un nouvel export les régénère.
        /// <summary>
        /// Bras de levier auquel on mesure la course de la queue de détente, mm (27,6) : bas sur la queue, là où les 12,5 mm du manuel
        /// jusqu'au départ font tourner la détente des 25,9° des meshes. Au point d'appui (21,7), le départ serait à 33°.
        /// </summary>
        public const double ShoeArm = RigData.ShoeArmMm;
        /// <summary>Rotation autour de la goupille à laquelle la queue de détente bute dans la carcasse, degrés (27,37).</summary>
        public const double TriggerStopDeg = RigData.TriggerStopDeg;
        /// <summary>Course de la queue de détente jusqu'à la butée, m (13,18 mm).</summary>
        public const double StopTravel = TriggerStopDeg * Math.PI / 180 * ShoeArm * 0.001;
        /// <summary>Rivet de la barre dans la détente, et face de gâchette de la barre sur l'ergot du percuteur, mm.</summary>
        public const double RivetX = 3.828, RivetZ = -33.148, SearX = -62.25, SearZ = -7.10;
        /// <summary>Rotation de la détente (rad, positive quand la queue recule : R_y du modèle) pour la course de la queue (m), linéaire au bras ShoeArm.</summary>
        public static double TriggerTurn(double shoeM) => shoeM * 1000 / ShoeArm;
        // Colonne des tables de détente à la course de la queue (mm), interpolée. Au-delà de la dernière ligne (13,0, butée à 13,18),
        // le dernier pas est prolongé.
        static double Fcg(float[] col, double shoeMm)
        {
            var x = RigData.FcgShoeMm; int n = x.Length, i = 1; double s = Math.Max(0, shoeMm);
            while (i < n - 1 && s > x[i]) i++;
            return col[i - 1] + (col[i] - col[i - 1]) * (s - x[i - 1]) / (x[i] - x[i - 1]);
        }
        /// <summary>Déplacement de l'avant de la barre (son rivet) pour la course de la queue : recul (+, mm) et montée (+, mm).</summary>
        public static void BarFront(double shoeM, out double backMm, out double upMm)
        {
            backMm = Fcg(RigData.FcgRivetBackMm, shoeM * 1000); upMm = Fcg(RigData.FcgRivetUpMm, shoeM * 1000);
        }
        // Face de gâchette après déplacement du rivet (recul, montée) et rotation de la barre (rad) : son recul (mm) et sa hauteur (Z modèle).
        static void SearAt(double rb, double ru, double tilt, out double backMm, out double z)
        {
            double nrx = RivetX - rb, nrz = RivetZ + ru, dx = SearX - RivetX, dz = SearZ - RivetZ, c = Math.Cos(tilt), s = Math.Sin(tilt);
            backMm = SearX - (nrx + dx * c + dz * s); z = nrz - dx * s + dz * c;
        }
        // Rotation de la barre autour du rivet déplacé qui place sa face de gâchette à la hauteur z.
        static double TiltForSearAt(double ru, double z)
        {
            double nrz = RivetZ + ru, A = SearZ - RivetZ, B = -(SearX - RivetX), d = Math.Atan2(B, A);
            return d - Math.Acos(Math.Max(-1, Math.Min(1, (z - nrz) / Math.Sqrt(A * A + B * B))));
        }
        /// <summary>
        /// Hors de l'ergot, l'arrière de la barre ne peut pas monter au-dessus de l'épaulement du boîtier qui le retient : hauteur de
        /// sa face de gâchette au repos détente morte, Z modèle.
        /// </summary>
        public static readonly double ShelfZ = ShelfHeight();
        static double ShelfHeight()
        {
            BarFront(RigData.DeadRestShoeMm * 0.001, out double rb, out double ru);
            SearAt(rb, ru, RigData.DeadRestTiltDeg * Math.PI / 180, out _, out double z); return z;
        }
        /// <summary>
        /// La barre est une pièce rigide accrochée au rivet de la détente : le rivet suit l'arc de la détente et la barre pivote autour
        /// (FcgBarTiltDeg : la croix reste à hauteur sur l'ergot, puis s'abaisse quand la queue de la barre rencontre la lèvre du
        /// connecteur). Hors de l'ergot (coup parti), elle est retenue plus bas, sous l'épaulement (ShelfZ). Sorties : rotation autour
        /// du rivet (rad, R_y du modèle, négative : arrière vers le bas) et recul de la face de gâchette, mm.
        /// </summary>
        public static void BarPose(double shoeM, bool onLug, out double tilt, out double searBackMm)
        {
            BarFront(shoeM, out double rb, out double ru);
            tilt = Fcg(RigData.FcgBarTiltDeg, shoeM * 1000) * Math.PI / 180;
            if (!onLug) tilt = Math.Min(tilt, TiltForSearAt(ru, ShelfZ));
            SearAt(rb, ru, tilt, out searBackMm, out _);
        }
        /// <summary>
        /// Point d'accroche de l'appui du ressort de détente sur la barre, mm (modèle). L'appui suit la barre rigidement, mais seul
        /// son X compte : il glisse le long de sa tige.
        /// </summary>
        public const double HookX = -46.45, HookZ = -12.85;
        /// <summary>
        /// Recul de l'appui du ressort de détente le long de sa tige pour la course de la queue, mm : l'accroche suit la barre, sur
        /// l'ergot ou retenue sous l'épaulement. La colonne FcgBearingMm de l'export date d'avant l'abaissement de l'accroche de
        /// 0,55 mm (0,034 d'écart au plus) : on calcule depuis l'accroche tant qu'elle n'est pas régénérée.
        /// </summary>
        public static double BearingBackMm(double shoeM, bool onLug) => HookBack(shoeM, onLug);
        static double HookBack(double shoeM, bool onLug)
        {
            BarFront(shoeM, out double rb, out _); BarPose(shoeM, onLug, out double t, out _);
            double dx = HookX - RivetX, dz = HookZ - RivetZ;
            return rb - (dx * Math.Cos(t) + dz * Math.Sin(t) - dx);
        }
        /// <summary>Recul de l'arrière de la barre (face de gâchette, la croix) sur l'ergot, mm : c'est ce qui arme le percuteur.</summary>
        public static double BarBack(double shoeM) { BarPose(shoeM, true, out _, out double b); return b; }

        /// <summary>
        /// Garde jusqu'au point dur (la queue de la barre touche la lèvre du connecteur : 10,58 mm au bras ShoeArm) et départ (la
        /// gâchette quitte l'ergot : 12,44 mm), en m. Valeurs des meshes, pour que le point dur et le coup tombent là où les pièces se
        /// touchent. Le manuel (ARM1992 p. 10 : garde 10,0, départ à 12,5) place le point dur 0,58 plus tôt et le départ 0,06 plus tard.
        /// </summary>
        public const double Slack = RigData.TriggerWallDeg * Math.PI / 180 * ShoeArm * 0.001, Break = RigData.BarReleaseShoeMm * 0.001;
        /// <summary>Pré-armement : ergot du percuteur retenu par la gâchette de la barre, en arrière de sa position de frappe, mm.</summary>
        public const double PreCockedMm = RigData.StrikerFiredMm;
        /// <summary>Armement complet au départ : pré-armement plus recul de l'arrière de la barre, mm.</summary>
        public static readonly double FullMm = PreCockedMm + BarBack(Break);

        /// <summary>
        /// Hauteur de l'aileron de la barre sous le pied de la sécurité de percuteur, mm, selon la course de la queue de détente (m)
        /// et celle de la glissière (mm, + vers l'arrière, - en avant de sa position, hors rails au démontage). Grille de l'export sur
        /// meshes rigides : glissière tous les 0,25 mm de -10 à +12, rien en dehors. La sécurité retombe sur son ressort quand le pied
        /// quitte l'aileron au retrait de la glissière.
        /// Sur l'ergot : RigData.FinLiftMm (crête de 2,451 sous le pied entre 1 et 3 mm de recul, détente en butée). Hors de l'ergot
        /// (coup parti) : lignes propres à la détente relâchée de sa butée vers le repos (RigData.FinAfterLiftMm, la barre tenue basse
        /// par la lèvre du connecteur puis par l'ergot du percuteur), et RigData.FinDeadLiftMm au repos détente morte. Au-delà de
        /// 12,99 mm, la pose de la barre est la même sur l'ergot ou non.
        /// </summary>
        public static double FinLift(double shoeM, bool onLug, double sMm)
        {
            double sh = Math.Max(0, shoeM * 1000); var a = RigData.FinAfterShoeMm;
            if (onLug || sh > a[a.Length - 1]) return FinRow(RigData.FinShoeMm, RigData.FinLiftMm, sh, sMm);
            if (sh <= Math.Max(a[0], RigData.DeadRestShoeMm)) return FinCol(RigData.FinDeadLiftMm, 0, sMm);
            return FinRow(a, RigData.FinAfterLiftMm, sh, sMm);
        }
        // Hauteur de l'aileron interpolée entre les deux lignes de la table (x croissant) qui encadrent la course de la queue (mm).
        static double FinRow(float[] x, float[] lift, double shMm, double sMm)
        {
            int n = x.Length, w = RigData.FinSlideMm.Length, i = 1;
            double sh = Math.Min(Math.Max(x[0], shMm), x[n - 1]);
            while (i < n - 1 && sh > x[i]) i++;
            double lo = FinCol(lift, (i - 1) * w, sMm), hi = FinCol(lift, i * w, sMm);
            return lo + (hi - lo) * (sh - x[i - 1]) / (x[i] - x[i - 1]);
        }
        // Une ligne de la grille (à partir de off) à la course de la glissière (mm), interpolée ; zéro hors de la grille.
        static double FinCol(float[] t, int off, double sMm)
        {
            var x = RigData.FinSlideMm; int n = x.Length;
            if (!(sMm >= x[0] && sMm <= x[n - 1])) return 0;
            double step = (x[n - 1] - x[0]) / (n - 1), f = (sMm - x[0]) / step; int i = Math.Min(n - 2, (int)f);
            return t[off + i] + (t[off + i + 1] - t[off + i]) * (f - i);
        }
        /// <summary>
        /// Levée de la sécurité de percuteur par la lèvre droite du chargeur quand la glissière recule au-dessus, mm : nulle, le pied
        /// (bas à -7,05) passe au-dessus de la lèvre abaissée (-7,45). Gardée comme point d'entrée pour le mécanisme.
        /// </summary>
        public static double FpsLipLift(double sMm) => 0;
        /// <summary>Levée maximale de la sécurité de percuteur sur l'aileron, mm (crête de la grille, 2,451). Au démontage, on la laisse retomber jusque-là (plus 0,2).</summary>
        public static readonly double FpsMostLiftMm = MostLift();
        static double MostLift() { double m = 0; foreach (var v in RigData.FinLiftMm) m = Math.Max(m, v); foreach (var v in RigData.FinDeadLiftMm) m = Math.Max(m, v); return m; }
        /// <summary>Levée nécessaire pour que le bloc du percuteur passe sous la tête du poussoir, mm (bord bas de la tête à +0,60, haut du bloc à +2,20).</summary>
        public const double FpsNeeded = 1.6;

        // Ensemble ressort récupérateur
        /// <summary>
        /// Longueurs en batterie et à spires jointives des deux ressorts, mm. Extérieur : 20,0 jointif, 30,93 de course. Intérieur,
        /// de la collerette de la tige à la lèvre arrière du manchon : 14,18 jointif, le manchon parcourt 15,07 avant de buter.
        /// Ensemble : 46,0, la glissière s'arrête sur l'ensemble comprimé (Fikus et al. 2016, Problemy Mechatroniki 7(4) 23-32,
        /// fig. 2b : film rapide d'un G17, 7 tirs culminant entre 45,3 et 47,0 mm, puis butée franche).
        /// </summary>
        public const double OuterSolid = 20.0, OuterLong = OuterSolid + RigData.SlideFullMm - RigData.RsaSleeveStackedMm, InnerSolid = 14.18, InnerLong = InnerSolid + RigData.RsaSleeveStackedMm;
        /// <summary>
        /// Les deux ressorts sont en série via le tube flottant : l'extérieur prend k_int / (k_int + k_ext) de la course, avec k en
        /// d^4 / (D^3 n) (intérieur : fil de 1,05 sur 7,65, 13 spires ; extérieur : 1,25 sur 11,9, 16 spires), soit 0,70. L'extérieur
        /// devient jointif le premier (à 44,5 mm), l'intérieur prend les 1,6 derniers mm jusqu'à 46,0, la course complète.
        /// </summary>
        public static readonly double OuterShare = InnerK / (InnerK + OuterK);
        static double InnerK => Math.Pow(1.05, 4) / (Math.Pow(8.70 - 1.05, 3) * 13);
        static double OuterK => Math.Pow(1.25, 4) / (Math.Pow(13.15 - 1.25, 3) * 16);
        /// <summary>Compression de chaque ressort pour une course s de la glissière (mm) : l'extérieur jusqu'à jointif, puis l'intérieur prend le reste.</summary>
        public static void RecoilSprings(double sMm, out double outerMm, out double innerMm)
        {
            double s = Math.Max(0, sMm), o = Math.Min(OuterLong - OuterSolid, s * OuterShare);
            outerMm = o; innerMm = Math.Min(InnerLong - InnerSolid, s - o);
        }

        // Cartouche du dessus du chargeur et alimentation
        /// <summary>Culot et axe de la cartouche du dessus, glissière en arrière, mm (3,61 sous les lèvres, chargeur de 117,0).</summary>
        public const double TopHeadX = -40.66, TopAxisZ = -11.557;
        /// <summary>Point où les lèvres libèrent le culot, mm (estimé le long de l'axe de l'âme).</summary>
        public const double LipsEndX = -27.5;
        // Rampe d'alimentation et fond de chambre en batterie, puis fond de l'âme : X, Z en mm.
        static readonly double[] RampX = { -2.90, 1.60, 14.95, 40.0 }, RampZ = { -10.30, -4.95, -4.95, -4.43 };
        // Dessous de la cartouche au contact de la rampe : distance depuis le culot (mm) et rayon (C.I.P. 9x19 : collet de 9,65 à
        // 19,02, balle de 9,03 ; ogive jusqu'à la pointe à 29,56, estimée d'après son profil).
        static readonly double[] ProbeAlong = { 19.0, 22.0, 25.0, 27.0, 28.5, 29.4 }, ProbeR = { 4.83, 4.515, 4.0, 3.2, 2.2, 1.0 };
        /// <summary>
        /// Cartouche entre les lèvres et la chambre, culot contre la tête de culasse, pour une course s de la glissière (mm) : hauteur
        /// du culot (mm, Z modèle) et relevé de l'ogive (degrés). Le culot reste bas dans les lèvres puis monte vers l'axe de la
        /// chambre en les quittant. L'ogive monte sur la rampe du plus petit angle qui garde le dessous de la cartouche au-dessus de
        /// la rampe, du fond de chambre et de l'âme, là où se trouve le canon à cette course.
        /// </summary>
        public static void FeedPose(double sMm, out double headX, out double headZ, out double riseDeg)
        {
            headX = BreechX - sMm;
            // Axe de la chambre au niveau du culot, selon la position du canon.
            BarrelPoint(sMm, BreechX, 0, out double ax0, out double az0); BarrelPoint(sMm, 100, 0, out double ax1, out double az1);
            double slope = (az1 - az0) / (ax1 - ax0), zc = az0 + (headX - ax0) * slope;
            double home = BreechX - BarrelBack, u = Clamp01((headX - LipsEndX) / (home - LipsEndX));
            headZ = TopAxisZ + (zc - TopAxisZ) * (u * u * (3 - 2 * u));
            var fx = new double[RampX.Length]; var fz = new double[RampX.Length];
            for (int i = 0; i < fx.Length; i++) BarrelPoint(sMm, RampX[i], RampZ[i], out fx[i], out fz[i]);
            double bore = Math.Atan(slope) * 180 / Math.PI;
            riseDeg = 35;
            for (double a = 0; a <= 35; a += 0.05)
            {
                double c = Math.Cos(a * Math.PI / 180), si = Math.Sin(a * Math.PI / 180); bool ok = true;
                for (int k = 0; k < ProbeAlong.Length && ok; k++)
                {
                    double px = headX + ProbeAlong[k] * c + ProbeR[k] * si, pz = headZ + ProbeAlong[k] * si - ProbeR[k] * c;
                    if (px >= fx[0] && pz < Interp(fx, fz, px) - 1e-6) ok = false;
                }
                if (ok) { riseDeg = a; break; }
            }
            // Une fois chambrée, la cartouche est alignée sur l'âme.
            if (u >= 1) riseDeg = Math.Max(riseDeg, bore);
        }
        /// <summary>Point le plus bas du dessous de la cartouche par rapport à la rampe, au fond de chambre et à l'âme, pour une course s (mm ; négatif : interpénétration). Pour les tests.</summary>
        public static double FeedClearance(double sMm)
        {
            FeedPose(sMm, out double hx, out double hz, out double rise);
            var fx = new double[RampX.Length]; var fz = new double[RampX.Length];
            for (int i = 0; i < fx.Length; i++) BarrelPoint(sMm, RampX[i], RampZ[i], out fx[i], out fz[i]);
            double c = Math.Cos(rise * Math.PI / 180), si = Math.Sin(rise * Math.PI / 180), least = double.MaxValue;
            for (int k = 0; k < ProbeAlong.Length; k++)
            {
                double px = hx + ProbeAlong[k] * c + ProbeR[k] * si, pz = hz + ProbeAlong[k] * si - ProbeR[k] * c;
                if (px >= fx[0]) least = Math.Min(least, pz - Interp(fx, fz, px));
            }
            return least;
        }

        // Douille tirée, griffe de l'extracteur et éjecteur fixe
        /// <summary>Griffe de l'extracteur sur le bourrelet (Y, Z en mm) : son crochet à r 4,5 dans la gorge.</summary>
        public const double ClawY = -3.58, ClawZ = 2.73;
        /// <summary>
        /// Point où l'éjecteur prend le bourrelet, mm : l'arête intérieure de son sommet. Placé à sa hauteur réelle, car la tête de la
        /// douille descend avec la culasse du canon (CaseDropMm) au lieu de rester sur l'axe de l'âme.
        /// </summary>
        public const double EjectorY = 3.23, EjectorZ = -5.10;
        /// <summary>
        /// Tête de la douille extraite sous l'axe de l'âme (mm) et inclinaison de son collet vers le bas (degrés). La tête descend
        /// avec la culasse du canon en glissant le long de la griffe, environ 1,5 sous l'âme. Ainsi placée, la douille rencontre
        /// l'éjecteur à 32,1 mm de course ; sur l'axe de l'âme, elle ne le toucherait jamais.
        /// </summary>
        public const double CaseDropMm = 1.5, CaseNoseDownDeg = 4.8;
        /// <summary>De la griffe au contact de l'éjecteur, mm.</summary>
        public static readonly double EjectorArm = Math.Sqrt((EjectorY - ClawY) * (EjectorY - ClawY) + (EjectorZ - ClawZ) * (EjectorZ - ClawZ));
        /// <summary>Course de la glissière à laquelle le bourrelet touche l'éjecteur, mm (mesurée sur les meshes).</summary>
        public const double EjectorAtMm = 32.1;
        /// <summary>
        /// Axe de rotation de la douille quand l'éjecteur retient son bord gauche et que la griffe tire le droit (repère modèle,
        /// unitaire) : perpendiculaire à l'âme et au bras, pour que le collet parte à droite et vers le haut par la fenêtre.
        /// </summary>
        public static readonly double[] CaseAxis = { 0, (EjectorZ - ClawZ) / EjectorArm, -(EjectorY - ClawY) / EjectorArm };
        /// <summary>Rotation de la douille à laquelle le bourrelet échappe au crochet, degrés (estimé : crochet de 0,9 de profondeur sur un bourrelet de 1,27 ; 18,7 sur le M16).</summary>
        public const double CaseLeavesDeg = 20.0;
        /// <summary>Centre de masse de la douille depuis le culot, mm (estimé : culot épais, paroi fine sur 19,02), et sa masse, kg (douille C.I.P. : environ 4,0 g).</summary>
        public const double CaseCentreMm = 7.5, CaseMass = 0.0040;
        /// <summary>Course à laquelle le bourrelet quitte la griffe : contact éjecteur maintenu pendant que la griffe continue de reculer, mm.</summary>
        public static readonly double CaseLeavesAtMm = EjectorAtMm + EjectorArm * Math.Sin(CaseLeavesDeg * Math.PI / 180);
        /// <summary>Rotation de la douille autour de la griffe pour une course s (rad) : nulle avant l'éjecteur, puis à mesure que la griffe le dépasse.</summary>
        public static double CaseTurn(double sMm) => sMm <= EjectorAtMm ? 0 : Math.Asin(Math.Min(1, (sMm - EjectorAtMm) / EjectorArm));
        /// <summary>
        /// Vitesse du centre de la douille quand le bourrelet quitte la griffe (repère modèle, m/s), la glissière reculant à v (m/s) :
        /// vitesse de la glissière plus rotation autour de la griffe (rad/s : v sur le bras de levier à cet instant).
        /// </summary>
        public static void CaseThrow(double v, out double spin, out double vx, out double vy, out double vz)
        {
            double th = CaseLeavesDeg * Math.PI / 180; spin = Math.Max(0, v) / (EjectorArm * 0.001 * Math.Cos(th));
            // Centre de la douille vu de la griffe avant rotation : culot CaseDropMm sous l'âme, axe incliné de CaseNoseDownDeg.
            double tilt = CaseNoseDownDeg * Math.PI / 180;
            var r = Rot(CaseAxis, th, new[] { CaseCentreMm * Math.Cos(tilt) * 0.001, -ClawY * 0.001, (-CaseDropMm - CaseCentreMm * Math.Sin(tilt) - ClawZ) * 0.001 });
            double[] w = CaseAxis;
            vx = spin * (w[1] * r[2] - w[2] * r[1]) - Math.Max(0, v); vy = spin * (w[2] * r[0] - w[0] * r[2]); vz = spin * (w[0] * r[1] - w[1] * r[0]);
        }

        // Commandes
        /// <summary>Arrêtoir de glissière : relevé de 2,77° autour de la goupille de détente, dans l'encoche de la glissière.</summary>
        public const double StopUpDeg = RigData.StopUpDeg;
        /// <summary>
        /// Verrou de démontage : 2,85 mm de descente dans le plan de sa fente, incliné de 15,85° (bas vers l'arrière). LockDown donne
        /// cette direction en X, Z du modèle.
        /// </summary>
        public const double LockDownMm = RigData.LockDownMm;
        public static readonly double[] LockDown = { -Math.Sin(15.85 * Math.PI / 180), -Math.Cos(15.85 * Math.PI / 180) };
        /// <summary>Le verrou de démontage libère le canon à partir de 2,0 mm de descente (à 1,0, il bloque encore).</summary>
        public const double LockFreesMm = 2.0;
        /// <summary>Arrêtoir de chargeur : poussé depuis la gauche, il se déplace de 2,2 mm vers la droite ; sa dent libère le chargeur dès 0,83.</summary>
        public const double CatchTravelMm = RigData.CatchPressedMm, CatchClearsMm = 0.83;

        // Repères et petits calculs
        /// <summary>Point ou direction du modèle (mm) dans le repère du jeu (m).</summary>
        public static void ToUnity(double x, double y, double z, out double ux, out double uy, out double uz) { ux = -y * 0.001; uy = z * 0.001; uz = x * 0.001; }
        /// <summary>Axe du modèle tel qu'AngleAxis l'attend pour la même rotation (le changement de repère est une symétrie).</summary>
        public static void UnityAxis(double[] w, out double ux, out double uy, out double uz) { ux = w[1]; uy = -w[2]; uz = -w[0]; }
        /// <summary>v tourné de ang (rad) autour de l'axe unitaire a (sens direct).</summary>
        public static double[] Rot(double[] a, double ang, double[] v)
        {
            double co = Math.Cos(ang), si = Math.Sin(ang), d = a[0] * v[0] + a[1] * v[1] + a[2] * v[2];
            double cx = a[1] * v[2] - a[2] * v[1], cy = a[2] * v[0] - a[0] * v[2], cz = a[0] * v[1] - a[1] * v[0];
            return new[] { v[0] * co + cx * si + a[0] * d * (1 - co), v[1] * co + cy * si + a[1] * d * (1 - co), v[2] * co + cz * si + a[2] * d * (1 - co) };
        }
        public static double Interp(double[] xs, double[] ys, double x)
        {
            int n = xs.Length; if (x <= xs[0]) return ys[0]; if (x >= xs[n - 1]) return ys[n - 1];
            int i = 1; while (xs[i] < x) i++;
            double t = (x - xs[i - 1]) / (xs[i] - xs[i - 1]); return ys[i - 1] + (ys[i] - ys[i - 1]) * t;
        }
        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}

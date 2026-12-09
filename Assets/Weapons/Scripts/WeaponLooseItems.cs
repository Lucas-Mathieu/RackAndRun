using System;
using System.Collections.Generic;
using UnityEngine;

namespace RackRun.Weapons
{
    /// <summary>
    /// Réglages des objets tenus hors de l'arme : chargeur de rechange et cartouches à la main.
    /// Les distances sont en mètres dans le repère de l'arme.
    /// </summary>
    [Serializable]
    public struct LooseItemSettings
    {
        [Tooltip("Accélération de la chute du chargeur éjecté (m/s²). Plus bas que la pesanteur réelle pour rester lisible.")]
        public float FallGravity;

        [Tooltip("Durée de l'arrivée d'un objet neuf depuis le coin bas gauche (secondes).")]
        public float ArriveDuration;

        [Tooltip("Marge entre l'objet au repos et le bord de la vue.")]
        public float CornerMargin;

        [Tooltip("Distance à laquelle le puits de chargeur / la fenêtre de chargement capte l'objet porté.")]
        public float CaptureRadius;

        [Tooltip("Nombre de cartouches libres présentées à côté du fusil à pompe.")]
        public int SpareRoundCount;

        [Tooltip("Décalage vers le flanc droit de l'arme (côté caméra) d'un objet libre, pour qu'il passe devant l'arme quand on le porte.")]
        public float LiftTowardViewer;

        [Tooltip("Profondeur (m) sur laquelle le puits recentre progressivement le chargeur qui y entre. À l'ouverture il suit encore le pointeur de côté, au-delà il est dans l'axe.")]
        public float WellFunnelDepth;

        [Tooltip("Vitesse à laquelle le chargeur guidé rejoint sa position dans le puits (1/s). Plus bas = plus souple.")]
        public float WellGuideSharpness;

        /// <summary>Profondeur d'entonnoir utilisable, même si un prefab ancien a désérialisé la valeur à zéro.</summary>
        public float FunnelDepth => WellFunnelDepth > 0.001f ? WellFunnelDepth : 0.03f;

        /// <summary>Vitesse de guidage utilisable, même si un prefab ancien a désérialisé la valeur à zéro.</summary>
        public float GuideSharpness => WellGuideSharpness > 0.5f ? WellGuideSharpness : 18f;

        public static LooseItemSettings Default => new LooseItemSettings
        {
            FallGravity = 7.5f,
            ArriveDuration = 0.36f,
            CornerMargin = 0.016f,
            CaptureRadius = 0.035f,
            SpareRoundCount = 4,
            LiftTowardViewer = 0.04f,
            WellFunnelDepth = 0.03f,
            WellGuideSharpness = 18f
        };
    }

    /// <summary>
    /// Réglages de l'effort requis pour verrouiller un chargeur contre une culasse fermée :
    /// le joueur peut pousser loin, pousser vite, ou combiner les deux.
    /// </summary>
    [Serializable]
    public struct ClosedBoltInsertSettings
    {
        [Tooltip("Course supplémentaire (mm, repère de l'arme) à pousser après la butée culasse fermée pour verrouiller lentement.")]
        [Min(5f)] public float PushDistanceMm;

        [Tooltip("Vitesse de poussée vers le haut (m/s, repère de l'arme) qui suffit à verrouiller d'un geste vif.")]
        [Min(0.1f)] public float SlamSpeedMps;

        [Tooltip("Dépassement minimal (mm) au-delà de la butée même lors d'un geste très rapide, pour sentir le contact.")]
        [Min(1f)] public float MinOverTravelMm;

        [Tooltip("Durée (secondes) pendant laquelle l'élan d'une poussée rapide reste conservé au contact de la culasse.")]
        [Range(0.02f, 0.30f)] public float MomentumDecaySeconds;

        public static ClosedBoltInsertSettings Default => new ClosedBoltInsertSettings
        {
            PushDistanceMm = 260f,
            SlamSpeedMps = 4.20f,
            MinOverTravelMm = 32f,
            MomentumDecaySeconds = 0.07f
        };

        /// <summary>Repli sûr si un prefab ancien a désérialisé la struct à zéro.</summary>
        public ClosedBoltInsertSettings Sanitized()
        {
            if (PushDistanceMm <= 0f || SlamSpeedMps <= 0f || MinOverTravelMm <= 0f || MomentumDecaySeconds <= 0f)
                return Default;
            return this;
        }
    }

    /// <summary>
    /// Suit l'élan vertical du curseur pendant l'insertion d'un chargeur et calcule l'effort cumulé
    /// (distance poussée au-delà de la butée + vitesse soutenue) contre une culasse fermée.
    /// </summary>
    public struct ClosedBoltPushTracker
    {
        const float SpeedSmoothSeconds = 0.045f; // lisse les pics sur une seule frame à haut FPS

        float _prevUp;
        bool _hasPrev;
        float _smoothSpeedUp;
        float _peakSpeedUp;

        public void Reset()
        {
            _prevUp = 0f;
            _hasPrev = false;
            _smoothSpeedUp = 0f;
            _peakSpeedUp = 0f;
        }

        public void Sample(float totalMetersUp, float dt, in ClosedBoltInsertSettings rawSettings)
        {
            if (!_hasPrev)
            {
                _prevUp = totalMetersUp;
                _hasPrev = true;
                return;
            }
            float delta = totalMetersUp - _prevUp;
            _prevUp = totalMetersUp;
            if (dt <= 1e-5f) return;

            if (delta < -0.0005f)
            {
                // Redescendre casse l'élan accumulé vers le haut
                _smoothSpeedUp = 0f;
                _peakSpeedUp = 0f;
                return;
            }

            var s = rawSettings.Sanitized();
            float instSpeed = Mathf.Max(0f, delta / dt);
            // Vitesse lissée sur ~45 ms : évite qu'un simple pic souris sur 1 frame ne suffise
            float alpha = 1f - Mathf.Exp(-dt / SpeedSmoothSeconds);
            _smoothSpeedUp = Mathf.Lerp(_smoothSpeedUp, instSpeed, alpha);

            float decaySec = Mathf.Clamp(s.MomentumDecaySeconds, 0.02f, 0.30f);
            _peakSpeedUp = Mathf.Max(_peakSpeedUp * Mathf.Exp(-dt / decaySec), _smoothSpeedUp);
        }

        /// <summary>
        /// Effort cumulé (0..1+) à partir du dépassement <paramref name="overMeters"/> au-delà de la butée
        /// et de l'élan accumulé. Atteint 1 en poussant loin, vite, ou en combinant les deux.
        /// </summary>
        public float EvaluateEffort(float overMeters, in ClosedBoltInsertSettings rawSettings)
        {
            var s = rawSettings.Sanitized();
            float distReq = Mathf.Max(0.005f, s.PushDistanceMm * 0.001f);
            float slamSpeed = Mathf.Max(0.1f, s.SlamSpeedMps);
            float minOver = Mathf.Max(0.001f, s.MinOverTravelMm * 0.001f);
            float over = Mathf.Max(0f, overMeters);

            float distPart = over / distReq;
            float speedGate = Mathf.Clamp01(over / minOver);
            float speedPart = (_peakSpeedUp / slamSpeed) * speedGate;
            return distPart + speedPart;
        }
    }

    /// <summary>
    /// Emplacements d'un chargeur libre dans la vue, exprimés comme <see cref="LooseMagazine.Offset"/> :
    /// décalage par rapport à la position « sorti, à l'entrée du puits ».
    /// </summary>
    public struct MagazineSpots
    {
        /// <summary>Distance sous le bas de l'écran à laquelle un objet est considéré comme sorti du champ.</summary>
        public const float OffScreenMargin = 0.03f;

        /// <summary>Emplacement d'attente, en bas à gauche de la vue.</summary>
        public Vector3 Rest;

        /// <summary>Point de départ hors champ d'un chargeur qui arrive (et point de sortie d'un chargeur qu'on range).</summary>
        public Vector3 Entry;

        /// <summary>Hauteur sous laquelle le chargeur a entièrement quitté l'écran.</summary>
        public float ExitY;

        /// <summary>
        /// <paramref name="view"/> : rectangle visible dans le plan latéral (x = Z local, y = Y local).
        /// <paramref name="hiddenBelowY"/> : hauteur sous laquelle plus rien n'est visible (bas de l'écran).
        /// <paramref name="magazineAtWell"/> : emprise du chargeur à l'entrée du puits, dans le même plan.
        /// </summary>
        public static MagazineSpots Compute(Rect view, float hiddenBelowY, Rect magazineAtWell, LooseItemSettings settings)
        {
            float margin = Mathf.Max(0f, settings.CornerMargin);
            float restY = view.yMin + margin - magazineAtWell.yMin;
            float restZ = view.xMin + margin - magazineAtWell.xMin;

            // Le coin bas gauche peut être déjà occupé par le chargeur tenu sous le puits (pistolet : le puits est
            // lui-même en bas à gauche). Le chargeur de rechange attend alors juste à droite du puits.
            bool besideWell = restZ + magazineAtWell.width + margin > 0f && restY + magazineAtWell.height + margin > 0f;
            if (besideWell) restZ = magazineAtWell.width + margin;

            var spots = new MagazineSpots();
            spots.Rest = new Vector3(0f, restY, restZ);
            // Le haut du chargeur doit passer sous le bas de l'écran, avec une marge pour la perspective
            spots.ExitY = Mathf.Min(hiddenBelowY, view.yMin) - OffScreenMargin - magazineAtWell.yMax;
            // Un chargeur neuf part de sous l'écran, un peu à gauche de son emplacement
            spots.Entry = new Vector3(0f, spots.ExitY, restZ - magazineAtWell.width * 0.5f);
            return spots;
        }

        /// <summary>
        /// Le chargeur porté est-il dans l'axe du puits ? Vrai à n'importe quelle hauteur de la course d'insertion.
        /// <paramref name="rise"/> : hauteur atteinte sur la course. <paramref name="residual"/> : ce qui dépasse de
        /// l'axe au moment de la capture, à résorber ensuite en douceur.
        /// </summary>
        public static bool TestCapture(Vector3 offset, Vector3 railAxis, float railLength, float captureRadius, out float rise, out Vector3 residual)
        {
            Vector3 axis = new Vector3(0f, railAxis.y, railAxis.z).normalized;
            Vector3 inPlane = new Vector3(0f, offset.y, offset.z);
            float along = Vector3.Dot(inPlane, axis);
            Vector3 aside = inPlane - axis * along;

            float radius = Mathf.Max(0.005f, captureRadius);
            rise = Mathf.Clamp(along, 0f, railLength);
            residual = inPlane - axis * rise;
            return aside.magnitude <= radius && along >= -radius && along <= railLength + radius;
        }

        /// <summary>
        /// Le chargeur porté entre-t-il dans le puits ? Il n'est capté qu'au moment où son sommet franchit l'ouverture
        /// du puits (hauteur <paramref name="entryRise"/> sur la course), en venant d'en dessous et à peu près dans
        /// l'axe. Sous l'ouverture il reste libre ; glissé par le côté au-dessus de l'ouverture, il n'est jamais capté.
        /// <paramref name="previous"/> : position du chargeur à la frame précédente (même convention que
        /// <paramref name="offset"/>). <paramref name="residual"/> : écart latéral à l'axe au moment de la capture,
        /// résorbé ensuite progressivement à mesure que le chargeur s'enfonce.
        /// </summary>
        public static bool TestCapture(Vector3 previous, Vector3 offset, Vector3 railAxis, float railLength, float entryRise,
            float captureRadius, out float rise, out Vector3 residual)
        {
            rise = 0f;
            residual = Vector3.zero;
            Vector3 axis = new Vector3(0f, railAxis.y, railAxis.z).normalized;
            float radius = Mathf.Max(0.005f, captureRadius);
            float mouth = Mathf.Clamp(entryRise, 0f, railLength);

            Vector3 prevPlane = new Vector3(0f, previous.y, previous.z);
            Vector3 curPlane = new Vector3(0f, offset.y, offset.z);
            float alongPrev = Vector3.Dot(prevPlane, axis);
            float along = Vector3.Dot(curPlane, axis);

            // Il faut franchir l'ouverture de bas en haut pendant cette frame
            if (alongPrev >= mouth || along < mouth || along > railLength + radius) return false;

            // Position au moment du franchissement : elle doit être dans l'axe du puits (à la tolérance près)
            float t = (mouth - alongPrev) / Mathf.Max(1e-6f, along - alongPrev);
            Vector3 atMouth = Vector3.Lerp(prevPlane, curPlane, t);
            Vector3 asideAtMouth = atMouth - axis * Vector3.Dot(atMouth, axis);
            if (asideAtMouth.magnitude > radius) return false;

            rise = Mathf.Clamp(along, mouth, railLength);
            Vector3 aside = curPlane - axis * along;
            residual = Vector3.ClampMagnitude(aside, radius);
            return true;
        }
    }

    /// <summary>
    /// Chargeur de l'arme quand il est sorti. Un chargeur vide éjecté tombe et sort de l'écran. Un chargeur qui
    /// contient encore des cartouches ne tombe pas : il reste en main sous le puits et peut être remis tel quel.
    /// Dans les deux cas un chargeur plein est proposé à côté (voir <see cref="SpareMagazine"/>).
    /// Rien n'est automatique : c'est le joueur qui porte le chargeur jusqu'au puits.
    /// </summary>
    public sealed class LooseMagazine
    {
        public enum Phase
        {
            None,       // chargeur dans l'arme
            Falling,    // chargeur vide éjecté, en chute
            Gone,       // tombé hors de l'écran : il n'y a plus rien à saisir
            Arriving,   // glisse vers son emplacement d'attente
            Waiting,    // posé en bas de la vue, prêt à être saisi
            Carried,    // tenu par le joueur, libre dans le plan
            Returning,  // lâché loin de l'arme : retourne à son emplacement (ou sous le puits)
            OnRail,     // engagé dans le puits : il s'enfonce le long du puits, recentré progressivement
            UnderWell   // tenu juste sous le puits, sans y être engagé (libre)
        }

        public Phase Current { get; private set; }

        /// <summary>
        /// Décalage par rapport à la position « sorti, à l'entrée du puits », dans le repère de l'arme.
        /// Y et Z : plan latéral. X : écart vers le flanc droit (côté caméra), pour passer devant l'arme.
        /// </summary>
        public Vector3 Offset { get; private set; }

        /// <summary>Le chargeur n'est pas guidé par le puits.</summary>
        public bool IsFree => Current != Phase.None && Current != Phase.OnRail;

        /// <summary>Le chargeur est sorti de l'arme et encore à l'écran.</summary>
        public bool IsVisibleOut => Current != Phase.None && Current != Phase.Gone;

        public bool CanGrab => Current == Phase.Arriving || Current == Phase.Waiting || Current == Phase.Returning
            || Current == Phase.OnRail || Current == Phase.UnderWell;

        /// <summary>Le chargeur est sous le puits (posé, ou saisi à cet endroit et pas encore éloigné).</summary>
        public bool HeldUnderWell => Current == Phase.UnderWell || (Current == Phase.Carried && _grabbedUnderWell);

        LooseItemSettings _settings = LooseItemSettings.Default;
        MagazineSpots _spots;
        Vector3 _velocity, _from, _grabOffset;
        Vector3 _railAside0, _railTarget;   // écart latéral à la capture, et cible actuelle du guidage dans le puits
        float _railPlay;                    // jeu latéral que les parois du puits laissent à la profondeur actuelle
        float _t, _lift;
        bool _returnToWell, _grabbedUnderWell;

        /// <summary>À appeler chaque frame tant que le chargeur est sorti (voir <see cref="MagazineSpots.Compute"/>).</summary>
        public void Configure(Rect view, float hiddenBelowY, Rect magazineAtWell, LooseItemSettings settings)
        {
            _settings = settings;
            _spots = MagazineSpots.Compute(view, hiddenBelowY, magazineAtWell, settings);
        }

        /// <summary>Chargeur vide éjecté : il tombe hors de l'écran.</summary>
        public void Eject(bool keepOffset = false)
        {
            Current = Phase.Falling;
            if (!keepOffset)
            {
                Offset = Vector3.zero;
                _lift = 0f;
            }
            _velocity = new Vector3(0f, -0.35f, -0.04f);
        }

        /// <summary>Le chargeur est de nouveau dans l'arme.</summary>
        public void Seat()
        {
            Current = Phase.None;
            Offset = Vector3.zero;
            _lift = 0f;
        }

        /// <summary>
        /// Le chargeur pend juste sous le puits, sans y être engagé (chargeur non vide retiré, état imposé). Il est
        /// libre : il faut le remonter jusqu'à l'ouverture pour qu'il entre.
        /// </summary>
        public void HoldAtWell()
        {
            if (Current == Phase.OnRail || Current == Phase.None)
            {
                // Sorti du puits par le bas : il garde son léger écart et se recale en douceur (voir Tick)
                Offset = new Vector3(_lift, Offset.y, Offset.z);
            }
            else
            {
                Offset = Vector3.zero;
                _lift = 0f;
            }
            Current = Phase.UnderWell;
            _grabbedUnderWell = false;
        }

        /// <summary>Le chargeur est encore engagé dans le puits (on vient de le décrocher en tirant dessus).</summary>
        public void HoldInWell()
        {
            Current = Phase.OnRail;
            Offset = Vector3.zero;
            _lift = 0f;
            _railAside0 = _railTarget = Vector3.zero;
            _railPlay = 0f;
        }

        /// <summary>
        /// Un autre chargeur (le chargeur de rechange) vient d'entrer dans l'axe du puits : celui-ci prend sa place.
        /// <paramref name="residual"/> : ce qui dépasse encore de l'axe, <paramref name="lift"/> : son écart vers la caméra.
        /// </summary>
        public void TakeOver(Vector3 residual, float lift)
        {
            Current = Phase.OnRail;
            _lift = Mathf.Max(0f, lift);
            Offset = new Vector3(_lift, residual.y, residual.z);
            _railAside0 = _railTarget = new Vector3(0f, residual.y, residual.z);
            _railPlay = Mathf.Max(0.005f, _settings.CaptureRadius);
        }

        public bool TryGrab()
        {
            if (!CanGrab) return false;
            if (Current != Phase.OnRail)
            {
                _grabbedUnderWell = Current == Phase.UnderWell;
                _grabOffset = Offset;
                Current = Phase.Carried;
            }
            return true;
        }

        /// <summary>
        /// Déplace le chargeur porté. <paramref name="localDelta"/> : déplacement du pointeur depuis la saisie, dans
        /// le repère de l'arme. <paramref name="railAxis"/> : sens d'insertion. <paramref name="railLength"/> : course
        /// entre l'entrée du puits et la position engagée. Renvoie vrai à l'instant où le chargeur entre dans l'axe du
        /// puits par son ouverture (pas par le côté) ; <paramref name="rise"/> donne alors sa hauteur sur la course.
        /// </summary>
        public bool Carry(Vector3 localDelta, Vector3 railAxis, float railLength, float entryRise, out float rise)
        {
            rise = 0f;
            if (Current != Phase.Carried) return false;
            Vector3 previous = Offset;
            Offset = new Vector3(_lift, _grabOffset.y + localDelta.y, _grabOffset.z + localDelta.z);
            // Éloigné de sa place sous le puits : un clic ne le remettra plus d'office
            if (_grabbedUnderWell && new Vector2(localDelta.y, localDelta.z).sqrMagnitude > 0.012f * 0.012f)
                _grabbedUnderWell = false;

            if (!MagazineSpots.TestCapture(previous, Offset, railAxis, railLength, entryRise, _settings.CaptureRadius, out rise, out Vector3 residual))
            {
                rise = 0f;
                return false;
            }
            // L'écart à l'axe se résorbe à mesure que le chargeur s'enfonce (voir Guide)
            Offset = new Vector3(_lift, residual.y, residual.z);
            _railAside0 = _railTarget = new Vector3(0f, residual.y, residual.z);
            _railPlay = Mathf.Max(0.005f, _settings.CaptureRadius);
            Current = Phase.OnRail;
            _grabbedUnderWell = false;
            return true;
        }

        /// <summary>
        /// Guidage souple dans le puits : <paramref name="pointerAside"/> est l'écart latéral du pointeur depuis la
        /// capture, <paramref name="depthIn"/> la profondeur du chargeur au-delà de l'ouverture. À l'ouverture le
        /// chargeur suit encore le pointeur de côté ; plus il s'enfonce, plus le puits le ramène dans l'axe.
        /// </summary>
        public void Guide(Vector3 pointerAside, float depthIn)
        {
            if (Current != Phase.OnRail) return;
            float radius = Mathf.Max(0.005f, _settings.CaptureRadius);
            float play = radius * (1f - Mathf.Clamp01(depthIn / _settings.FunnelDepth));
            Vector3 wanted = _railAside0 + new Vector3(0f, pointerAside.y, pointerAside.z);
            // Le jeu permis se referme avec la profondeur ; l'écart initial lui-même s'efface aussi
            _railTarget = Vector3.ClampMagnitude(wanted, play);
            _railPlay = play;
        }

        /// <summary>
        /// Le joueur écarte le chargeur du puits : il redevient libre sans à-coup.
        /// <paramref name="riseOffset"/> : sa position sur la course d'insertion au moment où il quitte l'axe.
        /// </summary>
        public void LeaveWell(Vector3 localDelta, Vector3 riseOffset)
        {
            if (Current != Phase.OnRail) return;
            Offset += new Vector3(0f, riseOffset.y, riseOffset.z);
            _grabOffset = Offset - new Vector3(0f, localDelta.y, localDelta.z);
            Current = Phase.Carried;
        }

        /// <summary>
        /// Le joueur lâche le chargeur loin du puits. Il rejoint son emplacement d'attente en bas de la vue, ou
        /// revient sous le puits si <paramref name="backToWell"/> (l'emplacement est pris par le chargeur de rechange).
        /// </summary>
        public void Release(bool backToWell = false)
        {
            if (Current != Phase.Carried && Current != Phase.OnRail && Current != Phase.UnderWell) return;
            _grabbedUnderWell = false;
            _from = Offset;
            _t = 0f;
            _returnToWell = backToWell;
            Current = Phase.Returning;
        }

        public void Tick(float dt)
        {
            // Hors de l'axe du puits, le chargeur est tenu devant l'arme (côté caméra)
            bool inFront = Current == Phase.Arriving || Current == Phase.Waiting || Current == Phase.Carried
                || (Current == Phase.Returning && !_returnToWell);
            _lift = Mathf.MoveTowards(_lift, inFront ? Mathf.Max(0f, _settings.LiftTowardViewer) : 0f, 0.5f * dt);

            Vector3 plane = new Vector3(0f, Offset.y, Offset.z);
            switch (Current)
            {
                case Phase.None:
                    plane = Vector3.zero;
                    break;

                case Phase.Falling:
                    _velocity.y -= Mathf.Max(0.5f, _settings.FallGravity) * dt;
                    plane += _velocity * dt;
                    if (plane.y <= _spots.ExitY)
                    {
                        plane.y = _spots.ExitY;
                        Current = Phase.Gone;
                    }
                    break;

                case Phase.Gone:
                    // Reste sous l'écran, même si la vue change
                    plane.y = Mathf.Min(plane.y, _spots.ExitY);
                    break;

                case Phase.Arriving:
                case Phase.Returning:
                    _t += dt / Mathf.Max(0.05f, _settings.ArriveDuration);
                    float eased = 1f - (1f - Mathf.Clamp01(_t)) * (1f - Mathf.Clamp01(_t));
                    bool toWell = Current == Phase.Returning && _returnToWell;
                    plane = Vector3.Lerp(new Vector3(0f, _from.y, _from.z), toWell ? Vector3.zero : _spots.Rest, eased);
                    if (_t >= 1f) Current = toWell ? Phase.UnderWell : Phase.Waiting;
                    break;

                case Phase.Waiting:
                    // La vue peut bouger (changement d'arme, recul) : le chargeur reste collé à son emplacement
                    plane = _spots.Rest;
                    break;

                case Phase.OnRail:
                    // Rejoint en douceur la position voulue par le guidage (pas de recalage sec)
                    plane = Vector3.Lerp(plane, _railTarget, 1f - Mathf.Exp(-_settings.GuideSharpness * dt));
                    // Les parois du puits sont rigides : le lissage ne doit jamais laisser le chargeur plus écarté que le
                    // jeu permis à sa profondeur. Sinon, poussé vite, il est déjà enfoncé mais encore décalé, et il suit
                    // les petits écarts du pointeur de gauche à droite à travers les parois.
                    plane = Vector3.ClampMagnitude(plane, _railPlay);
                    break;

                case Phase.UnderWell:
                    plane = Vector3.Lerp(plane, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
                    break;
            }
            Offset = new Vector3(_lift, plane.y, plane.z);
        }
    }

    /// <summary>
    /// Chargeur de rechange : une copie visuelle, pleine, du chargeur de l'arme. Il apparaît en bas de la vue à
    /// chaque fois que le chargeur de l'arme est sorti, que celui-ci soit tombé (vide) ou resté en main sous le puits.
    /// Quand le joueur le porte dans l'axe du puits, l'arme le prend comme nouveau chargeur ; la copie prend alors
    /// l'apparence de l'ancien chargeur et tombe hors de l'écran.
    /// </summary>
    public sealed class SpareMagazine
    {
        public enum Phase
        {
            Hidden,     // pas de chargeur de rechange à l'écran
            Arriving,   // glisse depuis le bas de l'écran
            Waiting,    // posé en bas de la vue, prêt à être saisi
            Carried,    // tenu par le joueur
            Returning,  // lâché loin du puits : retourne à son emplacement
            Leaving,    // le chargeur de l'arme a été remis : le chargeur de rechange est rangé
            Discarded   // montre l'ancien chargeur, chassé par le neuf, en chute
        }

        /// <summary>Racine de la copie (même hiérarchie et mêmes noms que le chargeur de l'arme).</summary>
        public Transform Root { get; private set; }

        public Phase Current { get; private set; } = Phase.Hidden;

        /// <summary>Même convention que <see cref="LooseMagazine.Offset"/>.</summary>
        public Vector3 Offset { get; private set; }

        public bool CanGrab => Current == Phase.Arriving || Current == Phase.Waiting || Current == Phase.Returning;

        /// <summary>Un chargeur plein est à l'écran (ou va arriver) et attend d'être pris.</summary>
        public bool IsOffered => _pending || CanGrab || Current == Phase.Carried;

        sealed class Node
        {
            public Transform Source, Copy;
            public Vector3 FullPos, FullScale;
            public Quaternion FullRot;
            public bool FullActive;
            public MeshFilter SourceFilter, CopyFilter;
            public Mesh FullMesh, Snapshot;         // maillage déformé à l'exécution (ressort) : copie figée
            public SkinnedMeshRenderer SourceSkin, CopySkin;
            public float[] FullWeights;
        }

        readonly List<Node> _nodes = new List<Node>();
        LooseItemSettings _settings = LooseItemSettings.Default;
        MagazineSpots _spots;
        Vector3 _velocity, _from, _grab;
        float _t, _lift, _delay;
        bool _pending, _showsFull = true;

        /// <summary>
        /// Copie <paramref name="source"/> tel qu'il est posé à cet instant : l'appeler quand le chargeur de l'arme
        /// montre un chargeur plein. <paramref name="deformedParts"/> : pièces dont le maillage est déformé à
        /// l'exécution (ressort), qui doivent garder leur propre copie du maillage.
        /// </summary>
        public static SpareMagazine Create(Transform source, params Transform[] deformedParts)
        {
            if (!source) return null;
            var sourceNodes = source.GetComponentsInChildren<Transform>(true);
            var copyRoot = UnityEngine.Object.Instantiate(source.gameObject, source.parent);
            // Même nom que l'original : la coupe et les rayons X retrouvent leurs règles par nom de pièce
            copyRoot.name = source.name;
            var copyNodes = copyRoot.GetComponentsInChildren<Transform>(true);

            var spare = new SpareMagazine { Root = copyRoot.transform };
            int count = Mathf.Min(sourceNodes.Length, copyNodes.Length);
            for (int i = 0; i < count; i++)
            {
                var node = new Node
                {
                    Source = sourceNodes[i],
                    Copy = copyNodes[i],
                    FullPos = copyNodes[i].localPosition,
                    FullRot = copyNodes[i].localRotation,
                    FullScale = copyNodes[i].localScale,
                    FullActive = i == 0 || copyNodes[i].gameObject.activeSelf,
                    SourceSkin = sourceNodes[i].GetComponent<SkinnedMeshRenderer>(),
                    CopySkin = copyNodes[i].GetComponent<SkinnedMeshRenderer>()
                };

                if (deformedParts != null && Array.IndexOf(deformedParts, sourceNodes[i]) >= 0)
                {
                    node.SourceFilter = sourceNodes[i].GetComponent<MeshFilter>();
                    node.CopyFilter = copyNodes[i].GetComponent<MeshFilter>();
                    if (node.SourceFilter && node.CopyFilter && node.SourceFilter.sharedMesh)
                    {
                        node.FullMesh = UnityEngine.Object.Instantiate(node.SourceFilter.sharedMesh);
                        node.CopyFilter.sharedMesh = node.FullMesh;
                    }
                }

                if (node.CopySkin && node.CopySkin.sharedMesh)
                {
                    node.FullWeights = new float[node.CopySkin.sharedMesh.blendShapeCount];
                    for (int w = 0; w < node.FullWeights.Length; w++) node.FullWeights[w] = node.CopySkin.GetBlendShapeWeight(w);
                }
                spare._nodes.Add(node);
            }
            copyRoot.SetActive(false);
            return spare;
        }

        /// <summary>Pièce de la copie qui correspond à <paramref name="sourcePart"/> dans le chargeur de l'arme.</summary>
        public Transform Find(Transform sourcePart)
        {
            if (!sourcePart) return null;
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i].Source == sourcePart) return _nodes[i].Copy;
            return null;
        }

        /// <summary>À appeler chaque frame (voir <see cref="MagazineSpots.Compute"/>).</summary>
        public void Configure(Rect view, float hiddenBelowY, Rect magazineAtWell, LooseItemSettings settings)
        {
            _settings = settings;
            _spots = MagazineSpots.Compute(view, hiddenBelowY, magazineAtWell, settings);
        }

        /// <summary>Le chargeur de l'arme est sorti : propose un chargeur plein. Sans effet s'il est déjà proposé.</summary>
        public void Present(float delay)
        {
            if (IsOffered) return;
            if (Current == Phase.Leaving)
            {
                // Rangement interrompu : il revient à son emplacement
                _from = Offset;
                _t = 0f;
                Current = Phase.Returning;
                return;
            }
            _pending = true;
            _delay = Mathf.Max(0f, delay);
        }

        /// <summary>Le chargeur de l'arme est de nouveau en place : le chargeur de rechange est rangé hors de l'écran.</summary>
        public void Dismiss()
        {
            _pending = false;
            if (!CanGrab) return;
            _from = Offset;
            _t = 0f;
            Current = Phase.Leaving;
        }

        public void Hide()
        {
            _pending = false;
            Current = Phase.Hidden;
        }

        public bool TryGrab()
        {
            if (!CanGrab) return false;
            _grab = Offset;
            Current = Phase.Carried;
            return true;
        }

        /// <summary>
        /// Déplace le chargeur porté. Renvoie vrai quand il entre dans le puits par son ouverture (voir
        /// <see cref="MagazineSpots.TestCapture"/>) : c'est alors à l'arme de le prendre comme nouveau chargeur.
        /// </summary>
        public bool Carry(Vector3 localDelta, Vector3 railAxis, float railLength, float entryRise, out float rise, out Vector3 residual)
        {
            rise = 0f;
            residual = Vector3.zero;
            if (Current != Phase.Carried) return false;
            Vector3 previous = Offset;
            Offset = new Vector3(_lift, _grab.y + localDelta.y, _grab.z + localDelta.z);
            return MagazineSpots.TestCapture(previous, Offset, railAxis, railLength, entryRise, _settings.CaptureRadius, out rise, out residual);
        }

        /// <summary>Lâché loin du puits : retourne à son emplacement.</summary>
        public void Release()
        {
            if (Current != Phase.Carried) return;
            _from = Offset;
            _t = 0f;
            Current = Phase.Returning;
        }

        /// <summary>
        /// La copie prend l'apparence actuelle du chargeur de l'arme (l'ancien chargeur, avec ce qu'il lui reste)
        /// à la position <paramref name="offset"/>, puis tombe hors de l'écran.
        /// </summary>
        public void DiscardAs(Vector3 offset)
        {
            _pending = false;
            CopyLook();
            _lift = Mathf.Max(0f, offset.x);
            Offset = new Vector3(_lift, offset.y, offset.z);
            _velocity = new Vector3(0f, -0.35f, -0.04f);
            Current = Phase.Discarded;
        }

        /// <summary>
        /// Avance l'animation et pose la copie. <paramref name="wellMouthInWeapon"/> : position du chargeur sorti,
        /// à l'entrée du puits ; <paramref name="rotationInWeapon"/> : son orientation (repère de l'arme).
        /// </summary>
        public void Tick(float dt, Transform weapon, Vector3 wellMouthInWeapon, Quaternion rotationInWeapon)
        {
            bool inFront = Current == Phase.Arriving || Current == Phase.Waiting || Current == Phase.Carried
                || Current == Phase.Returning || Current == Phase.Leaving;
            _lift = Mathf.MoveTowards(_lift, inFront ? Mathf.Max(0f, _settings.LiftTowardViewer) : 0f, 0.5f * dt);

            Vector3 plane = new Vector3(0f, Offset.y, Offset.z);
            switch (Current)
            {
                case Phase.Hidden:
                    if (!_pending) break;
                    _delay -= dt;
                    if (_delay > 0f) break;
                    _pending = false;
                    ShowFull();
                    plane = _spots.Entry;
                    _from = _spots.Entry;
                    _t = 0f;
                    // Hors champ : le chargeur est déjà devant l'arme quand il entre dans l'écran
                    _lift = Mathf.Max(0f, _settings.LiftTowardViewer);
                    Current = Phase.Arriving;
                    break;

                case Phase.Arriving:
                case Phase.Returning:
                case Phase.Leaving:
                    _t += dt / Mathf.Max(0.05f, _settings.ArriveDuration);
                    float eased = 1f - (1f - Mathf.Clamp01(_t)) * (1f - Mathf.Clamp01(_t));
                    bool leaving = Current == Phase.Leaving;
                    plane = Vector3.Lerp(new Vector3(0f, _from.y, _from.z), leaving ? _spots.Entry : _spots.Rest, eased);
                    if (_t >= 1f) Current = leaving ? Phase.Hidden : Phase.Waiting;
                    break;

                case Phase.Waiting:
                    plane = _spots.Rest;
                    break;

                case Phase.Discarded:
                    _velocity.y -= Mathf.Max(0.5f, _settings.FallGravity) * dt;
                    plane += _velocity * dt;
                    if (plane.y <= _spots.ExitY) Current = Phase.Hidden;
                    break;
            }
            Offset = new Vector3(_lift, plane.y, plane.z);

            if (!Root) return;
            bool visible = Current != Phase.Hidden;
            if (Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
            if (!visible || !weapon) return;
            Root.position = weapon.TransformPoint(wellMouthInWeapon + Offset);
            Root.rotation = weapon.rotation * rotationInWeapon;
        }

        /// <summary>Remet la copie dans son apparence de chargeur plein.</summary>
        void ShowFull()
        {
            if (_showsFull) return;
            _showsFull = true;
            for (int i = 0; i < _nodes.Count; i++)
            {
                var n = _nodes[i];
                if (!n.Copy) continue;
                if (i > 0)
                {
                    n.Copy.localPosition = n.FullPos;
                    n.Copy.localRotation = n.FullRot;
                    n.Copy.localScale = n.FullScale;
                    if (n.Copy.gameObject.activeSelf != n.FullActive) n.Copy.gameObject.SetActive(n.FullActive);
                }
                if (n.CopyFilter && n.FullMesh) n.CopyFilter.sharedMesh = n.FullMesh;
                if (n.CopySkin && n.FullWeights != null)
                    for (int w = 0; w < n.FullWeights.Length; w++) n.CopySkin.SetBlendShapeWeight(w, n.FullWeights[w]);
            }
        }

        /// <summary>Recopie sur la copie la pose actuelle du contenu du chargeur de l'arme (cartouches, planchette, ressort).</summary>
        void CopyLook()
        {
            _showsFull = false;
            for (int i = 0; i < _nodes.Count; i++)
            {
                var n = _nodes[i];
                if (!n.Copy || !n.Source) continue;
                if (i > 0)
                {
                    n.Copy.localPosition = n.Source.localPosition;
                    n.Copy.localRotation = n.Source.localRotation;
                    n.Copy.localScale = n.Source.localScale;
                    bool active = n.Source.gameObject.activeSelf;
                    if (n.Copy.gameObject.activeSelf != active) n.Copy.gameObject.SetActive(active);
                }
                if (n.CopyFilter && n.SourceFilter && n.SourceFilter.sharedMesh)
                {
                    if (n.Snapshot) UnityEngine.Object.Destroy(n.Snapshot);
                    n.Snapshot = UnityEngine.Object.Instantiate(n.SourceFilter.sharedMesh);
                    n.CopyFilter.sharedMesh = n.Snapshot;
                }
                if (n.CopySkin && n.SourceSkin && n.FullWeights != null)
                    for (int w = 0; w < n.FullWeights.Length; w++) n.CopySkin.SetBlendShapeWeight(w, n.SourceSkin.GetBlendShapeWeight(w));
            }
        }
    }

    /// <summary>
    /// Cartouche tenue hors de l'arme (fusil à pompe) : elle attend dans le coin bas gauche de la vue,
    /// le joueur la porte jusqu'à la fenêtre de chargement, puis une autre la remplace.
    /// </summary>
    public sealed class LooseRound
    {
        // Held : l'arme la tient et la déplace elle-même (insertion dans le tube ou par la fenêtre d'éjection)
        public enum Phase { Hidden, Arriving, Waiting, Carried, Returning, Held }

        public readonly Transform Visual;
        public readonly WeaponControlZone Zone;

        public Phase Current { get; private set; } = Phase.Hidden;

        /// <summary>Position de la cartouche dans le repère de l'arme.</summary>
        public Vector3 Position { get; private set; }

        /// <summary>Orientation de la cartouche dans le repère de l'arme (à plat, culot en arrière, hors insertion).</summary>
        public Quaternion Rotation { get; private set; } = Quaternion.identity;

        public bool CanGrab => Current == Phase.Arriving || Current == Phase.Waiting || Current == Phase.Returning;

        Vector3 _from, _grab;
        Quaternion _fromRot = Quaternion.identity;
        float _t, _delay;

        public LooseRound(Transform visual, WeaponControlZone zone)
        {
            Visual = visual;
            Zone = zone;
        }

        /// <summary>Fait arriver une cartouche neuve depuis le coin, après un délai.</summary>
        public void Present(float delay)
        {
            _delay = Mathf.Max(0f, delay);
            _t = 0f;
            Rotation = Quaternion.identity;
            Current = Phase.Hidden;
        }

        public bool TryGrab()
        {
            if (!CanGrab) return false;
            _grab = Position;
            Current = Phase.Carried;
            return true;
        }

        public void Carry(Vector3 localDelta)
        {
            if (Current != Phase.Carried) return;
            Position = _grab + new Vector3(0f, localDelta.y, localDelta.z);
        }

        public void Release()
        {
            if (Current != Phase.Carried && Current != Phase.Held) return;
            _from = Position;
            _fromRot = Rotation;
            _t = 0f;
            Current = Phase.Returning;
        }

        /// <summary>L'arme prend la main sur la cartouche : elle la place elle-même, à chaque image.</summary>
        public void Hold(Vector3 position, Quaternion rotation)
        {
            if (Current != Phase.Carried && Current != Phase.Held) return;
            Position = position;
            Rotation = rotation;
            Current = Phase.Held;
        }

        /// <summary>
        /// Rend la cartouche tenue au pointeur. <paramref name="localDelta"/> est le déplacement cumulé depuis la
        /// saisie, comme pour <see cref="Carry"/>. Elle repart de <paramref name="at"/> (là où le pointeur l'aurait
        /// menée), ou de là où elle est si rien n'est donné.
        /// </summary>
        public void Regrab(Vector3 localDelta, Vector3? at = null)
        {
            if (Current != Phase.Held) return;
            if (at.HasValue) Position = at.Value;
            _grab = Position - new Vector3(0f, localDelta.y, localDelta.z);
            Rotation = Quaternion.identity;
            Current = Phase.Carried;
        }

        /// <summary><paramref name="rest"/> : emplacement d'attente, <paramref name="entry"/> : point de départ hors champ.</summary>
        public void Tick(float dt, Vector3 rest, Vector3 entry, float arriveDuration)
        {
            switch (Current)
            {
                case Phase.Hidden:
                    _delay -= dt;
                    if (_delay <= 0f)
                    {
                        _from = entry;
                        Position = entry;
                        _t = 0f;
                        Current = Phase.Arriving;
                    }
                    break;

                case Phase.Arriving:
                case Phase.Returning:
                    _t += dt / Mathf.Max(0.05f, arriveDuration);
                    float eased = 1f - (1f - Mathf.Clamp01(_t)) * (1f - Mathf.Clamp01(_t));
                    Position = Vector3.Lerp(_from, rest, eased);
                    Rotation = Current == Phase.Returning ? Quaternion.Slerp(_fromRot, Quaternion.identity, eased) : Quaternion.identity;
                    if (_t >= 1f) Current = Phase.Waiting;
                    break;

                case Phase.Waiting:
                    Position = rest;
                    Rotation = Quaternion.identity;
                    break;
            }

            if (!Visual) return;
            bool visible = Current != Phase.Hidden;
            if (Visual.gameObject.activeSelf != visible) Visual.gameObject.SetActive(visible);
            if (visible)
            {
                Visual.localPosition = Position;
                Visual.localRotation = Rotation;
            }
        }
    }
}

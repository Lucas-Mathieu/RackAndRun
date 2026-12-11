using System;
using System.Collections.Generic;
using Lockwork.M590;
using Lockwork.Sim;
using UnityEngine;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Mossberg 590A1 interactif, piloté par M590Action, M590Rig et M590RigFx de Lockwork : pompe, sûreté de queue,
    /// levier de déverrouillage, écorché, incidents dynamiques et scénarisés dégagés à la main dans le boîtier.
    /// Jusqu'à trois cartouches peuvent s'y trouver en même temps, chacune avec son visuel : celle de la chambre
    /// (en alimentation, chambrée ou tirée par l'extracteur), celle de l'élévateur et celle qu'un arrêtoir défaillant
    /// laisse filer sous l'élévateur.
    /// </summary>
    public sealed class M590InteractiveWeapon : RackRunWeapon
    {
        // Peu de coups par rechargement : risque par tir plus élevé pour qu'il s'enraye aussi souvent que les autres.
        public M590InteractiveWeapon() : base(MalfunctionSettings.WithRisk(0.017f, 0.25f)) { }

        M590Action _a;

        // Fente de la pompe : on voit les cartouches du tube sans perdre la pompe de vue.
        [Header("Pompe : fente de coupe")]
        [Tooltip("Hauteur de la fente (mm), centrée sur l'axe du tube (23 mm = tout le diamètre du tube).")]
        [SerializeField, Range(4f, 23f)] private float _pumpSlotHeightMm = 12f;
        float _lastPumpSlotHeightMm = -1f;

        [Header("Chargement")]
        [Tooltip("Recul maximal de la pompe (mm) pour pousser une cartouche dans le tube. Au-delà, la fenêtre de chargement est fermée et seule la fenêtre d'éjection accepte une cartouche.")]
        [SerializeField, Range(0f, 30f)] private float _tubeLoadMaxPumpTravelMm = 5f;
        [Tooltip("Part de la cartouche (0 à 1) à pousser dans le tube avant que l'arrêtoir la prenne et finisse seul.")]
        [SerializeField, Range(0.1f, 1f)] private float _tubePushCommit = 0.4f;
        [Tooltip("Durée (s) de la fin de poussée, une fois la cartouche prise par l'arrêtoir.")]
        [SerializeField, Range(0.02f, 0.3f)] private float _tubePushFinishTime = 0.07f;
        [Tooltip("Durée (s) du retour de la cartouche repoussée par le ressort si on la lâche trop tôt.")]
        [SerializeField, Range(0.02f, 0.3f)] private float _tubeSpringBackTime = 0.09f;
        [Tooltip("Longueur du rail (mm) avant l'entrée du tube : il part de sous la fenêtre de chargement et monte en biais jusqu'à l'entrée.")]
        [SerializeField, Range(0f, 80f)] private float _tubeRailLeadMm = 40f;
        [Tooltip("Inclinaison du rail (°) : la cartouche monte vers l'entrée du tube, ogive vers le haut.")]
        [SerializeField, Range(0f, 45f)] private float _tubeRailAngleDeg = 25f;
        [Tooltip("Enfoncement (mm) sur lequel la cartouche se redresse dans l'axe du tube une fois l'ogive entrée.")]
        [SerializeField, Range(5f, 60f)] private float _tubeAlignMm = 25f;
        [Tooltip("Marge (mm) ajoutée à la zone de capture pour décrocher la cartouche du rail. Plus large que la capture pour éviter les oscillations.")]
        [SerializeField, Range(5f, 60f)] private float _tubeRailLeaveMm = 30f;
        [Tooltip("Durée (s) du trajet d'une cartouche glissée par la fenêtre d'éjection jusqu'à l'élévateur.")]
        [SerializeField, Range(0.05f, 0.5f)] private float _chamberInsertTime = 0.16f;

        [Header("Alimentation : cartouche lâchée par la culasse")]
        [Tooltip("Engagement dans la chambre (mm) à partir duquel la cartouche y reste coincée quand on ramène la pompe. En dessous, elle redescend avec l'élévateur. Restée dans la chambre, elle provoque une double alimentation si la pompe revient à fond.")]
        [SerializeField, Range(2f, 40f)] private float _chamberHoldInsertMm = 10f;
        [Tooltip("Jeu (mm) entre l'étui et la chambre : règle de combien la cartouche lâchée par la culasse pique du culot.")]
        [SerializeField, Range(0.1f, 1.5f)] private float _chamberClearanceMm = 0.45f;
        [Tooltip("Course de culasse (mm) sur laquelle la cartouche quitte l'élévateur et s'aligne sur la chambre. Petit = à-coup visible en pompant lentement.")]
        [SerializeField, Range(1f, 20f)] private float _stripSettleMm = 8f;
        [Tooltip("Durée (s) de la retombée sur l'élévateur d'une cartouche pas assez engagée dans la chambre.")]
        [SerializeField, Range(0.03f, 0.4f)] private float _fallBackTime = 0.12f;

        [Header("Sûreté : halo")]
        [Tooltip("Entoure le bouton de sûreté d'un halo à la couleur de l'état (vert en sûreté, rouge en feu). La sûreté garde sa taille et son orientation.")]
        [SerializeField] private bool _safetyGlow = true;
        [SerializeField] private Color _safetySafeColor = new Color(0.16f, 0.72f, 0.34f, 1f);
        [SerializeField] private Color _safetyFireColor = new Color(0.90f, 0.13f, 0.10f, 1f);

        PartRest[] _slide, _bolt, _safety, _shell;
        PartRest _firingPin, _fpCollar, _lock, _hammer, _guide, _plunger, _mainspring;
        PartRest _sear, _searSpring, _trigger, _tstop, _disc, _conn, _lever, _elev, _follower, _magSpring;
        PartRest _detentBall, _detentSpring, _exRH, _exLH, _exSpringRHp, _exSpringLHp, _trigSpring, _leverSpring;
        Transform[] _tubeShells;
        MeshRenderer[] _shellR;

        // Deuxième cartouche sortie du tube sous l'élévateur (double alimentation du tube)
        GameObject _wedgedTubeShell;
        // Cartouche posée sur l'élévateur : un visuel à elle, celle de la chambre peut être présente en même temps
        GameObject _liftShell;

        TwoEndSpringMesh _magSpringMesh, _mainspringMesh, _fpSpringMesh, _detentSpringMesh, _exSpringRH, _exSpringLH, _trigSpringMesh;
        TorsionSpringMesh _searTorsion, _leverTorsion;

        float _safeT;
        float _struck;
        float _leverHoldTimer;
        float _letBack = -1f;
        float _loadPush = -1f;
        bool _wasOnLift;
        bool _suppressLoadPush;   // la cartouche a été poussée à la main : la pile est déjà à sa place

        // Insertion d'une cartouche libre : poussée dans le tube, ou posée sur l'élévateur par la fenêtre d'éjection
        enum InsertKind { None, TubePush, TubeFinish, TubeSpringBack, ToElevator }
        InsertKind _insert;
        LooseRound _insertRound;
        // Rail du tube : abscisse du culot le long de l'axe du tube, 0 au début de la course libre
        float _railP, _railTarget;
        Vector3 _railFreeAtCapture, _railDeltaAtCapture;
        float _tubePushU;   // part de la cartouche entrée dans le tube (0..1), lue par PoseTube
        float _insertT;
        Vector3 _insertFrom;
        bool TubeInserting => _insert == InsertKind.TubePush || _insert == InsertKind.TubeFinish || _insert == InsertKind.TubeSpringBack;
        int _lastTube = -1;
        float _pumpDragStartX;
        float _pumpStrokePeakX;
        bool _pumpStrokeActive;

        // Retombée sur l'élévateur d'une cartouche lâchée par la culasse (-1 = aucune en cours)
        float _fallBack = -1f;
        int _seenFellBack;
        Vector3 _lastFedPos, _fallFromPos;
        Quaternion _lastFedRot = Quaternion.identity, _fallFromRot = Quaternion.identity;
        // Part de la cartouche sortie sous l'élévateur encore dans le tube : elle y tient la pile en avant
        float _stackExtra;

        // Incidents
        bool _stovepipeActive;
        // La pompe est revenue buter sur la douille coincée. Sans cette étape, le coup de pompe qui a pincé la douille
        // passerait les 72 mm et résoudrait la cheminée tout seul.
        bool _stovepipeSettled;
        // Une cartouche est sortie du tube sous l'élévateur (état lu dans la simulation)
        bool TubeJam => _a != null && _a.ShellUnder;
        int _seenDuds;
        MalfunctionType _pendingDynamic = MalfunctionType.None;
        bool _pendingDynamicArmed;

        // Dégagement à la main : douille en cheminée, cartouche restée dans la chambre, sur l'élévateur ou sous l'élévateur
        bool _draggingJammed;
        WeaponControlZone _jamDragZone;
        Vector3 _jamDragOffset;

        // Éjection de l'étui en deux temps, reprise de M590RigFx (Lockwork)
        bool _ejecting, _ejLive;
        float _ejMax, _ejV;
        GameObject _sillHull;
        float _flyS, _flyV, _flyYaw, _flyTurn0, _flyBmm;
        Vector3 _flyPos0, _flyCom0, _flyWay;
        Quaternion _flyRot0;
        const float RimSlips = 13.5f;
        const float HullCentre = 0.0223f;
        const float LiveCentre = 0.0422f;
        static readonly float[] PushMmFired = { 16.5f, 21f, 24.25f, 24.5f };
        static readonly float[] PushFired = { 0f, 1.2f, 1.7f, 2.0f };
        static readonly float[] LevelMmFired = { 0f, 0.25f, 24f, 24.25f };
        static readonly float[] LevelFired = { 0f, -0.25f, -0.25f, -0.5f };
        static readonly float[] LevelMmLive = { 0f, 0.25f };
        static readonly float[] LevelLive = { 0f, -0.25f };
        float ExitOut => _ejLive ? 24f : 32f;
        float ExitMinSpeed => _ejLive ? 0.35f : 0.45f;
        float HullCom => _ejLive ? LiveCentre : HullCentre;

        WeaponControlZone _pumpZone;
        WeaponControlZone _safetyZone;
        WeaponControlZone _actionLockZone;
        WeaponControlZone _loadPortZone;
        WeaponControlZone _jammedShellZone;
        WeaponControlZone _liftShellZone;
        WeaponControlZone _wedgedShellZone;

        // Cartouches libres : le joueur les porte une à une jusqu'à la fenêtre de chargement
        readonly List<Transform> _looseShellVisuals = new List<Transform>();
        readonly List<LooseRound> _looseRounds = new List<LooseRound>();
        LooseRound _carriedRound;
        static readonly Vector3 EjectPortTarget = B(-55f, 0f, 2f);    // fenêtre d'éjection, culasse ouverte
        const float LooseShellLength = 0.0645f;
        const float LooseShellRadius = 0.0115f;
        const float LooseShellPitch = 0.028f;
        const float JamPushIntoTube = 0.022f;  // poussée vers l'avant qui renvoie une cartouche dans le tube
        const float JamPullOut = 0.024f;       // traction vers le bas qui sort une cartouche par la fenêtre de chargement

        static readonly Vector3 Back = Vector3.back;
        static readonly Vector3 Head = B(-16, 0, 0);
        static readonly Vector3 TubeHead = B(-15.8f, 0, -28);
        // Fente de la pompe devant le tube magasin (hauteurs dans le repère de l'arme) : le diamètre d'une cartouche
        const float TubeSlotYMin = -0.0395f;
        const float TubeSlotYMax = -0.0165f;
        static readonly Vector3 ToFire = BDir(0.97992f, 0, 0.19937f) * 0.0075f;
        static readonly Vector3 StrutRear = B(-158, 6, -24);
        static readonly Vector3 TrigPin = B(-152.5f, 0, -28);
        static readonly Vector3 TriggerSpringFace = B(-158.53f, 0, -35.4f);
        static readonly Vector3 SearPinAt = B(-90.4f, 0, -37.09f);
        static readonly Vector3 LeverPinAt = B(-136.5f, 10.6f, -34f);
        static readonly Vector3 DetentAxis = BDir(-0.108f, -0.841f, 0.53f);
        static readonly Vector3 PinRH = B(-25.5f, -9.45f, 1.0f);
        static readonly Vector3 PinLH = B(-25.5f, 9.45f, 1.0f);
        static readonly Vector3 HullAxis = new Vector3(0.110f, 0.994f, 0f).normalized;

        const float Pitch = 0.0647f;
        const float ClawRide = 4.2f;
        const float ExtractorSpringArm = 0.00155f;
        const float EjectorMeets = 67.75f;
        const float EjectorArm = 20.22f;
        const float LetBackTime = 0.05f;
        const double StovepipeBoltMin = 0.044;       // culasse bloquée à 44 mm en arrière (pompe à 56 mm)
        const float ChamberMouthMm = -16f;           // entrée de la chambre le long du canon (repère du modèle, mm)
        const float LiftedHeadMm = -83.4f;           // culot de la cartouche posée sur l'élévateur
        const float BoltLetGoMm = 3f;                // recul de la culasse sur lequel la cartouche lâchée prend son appui

        static readonly float[] TrigDeg = { 0, 1.2f, 6.25f, 8.75f };
        static readonly float[] SearDeg = { 0, 0, 14.25f, 21f };
        static readonly float[] DetentT = { 0, 0.25f, 0.5f, 0.75f, 6.75f, 7f, 7.25f, 7.5f };
        static readonly float[] DetentDown = { 0, 0.74f, 0.84f, 0.9f, 0.9f, 0.86f, 0.8f, 0 };
        static readonly float[] LiftDeg = { 0, 1.36f, 2.72f, 4.08f, 5.44f, 6.8f, 8.16f, 9.52f, 10.88f, 12.24f, 13.6f };
        static readonly float[] LiftHeadZ = { -7.88f, -10.41f, -12.93f, -15.41f, -17.9f, -20.35f, -21.92f, -23.53f, -25.7f, -27.84f, -30.25f };
        static readonly float[] LiftPitch = { 5.5f, 5.5f, 5.5f, 5.5f, 5.5f, 5.5f, 4f, 2.5f, 2f, 1.5f, 1.5f };
        static readonly float[] FeedB = { 0.8f, 2, 4, 6, 8, 12, 16, 20, 24, 28, 32, 36, 40, 44, 48, 52, 56, 60, 64, 67.4f };
        static readonly float[] FeedHeadZ = { -0.14f, -0.14f, -0.14f, -0.16f, -0.16f, -0.19f, -0.2f, -0.22f, -0.49f, -0.53f, -0.6f, -0.64f, -0.69f, -0.74f, -0.78f, -0.83f, -0.94f, -1.71f, -5.26f, -5.35f };
        static readonly float[] FeedPitch = { 0, 0, 0, 0, 0, 0, 0, 0, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.75f, 1.5f, 1.5f };
        static readonly float[] HullWallMm = { 66.8f, 68.8f, 69.2f, 69.8f, 70.2f, 70.8f };
        static readonly float[] HullWallDeg = { 6, 6, 7, 9, 11, 14 };

        static readonly MalfunctionType[] M590Malfunctions =
        {
            MalfunctionType.ShortStroke,
            MalfunctionType.Dud,
            MalfunctionType.Stovepipe,
            MalfunctionType.DoubleFeed,
            MalfunctionType.TubeDoubleFeed
        };

        static Vector3 B(float x, float y, float z) => new Vector3(-y, z, x) * 0.001f;
        static Vector3 BDir(float x, float y, float z) => new Vector3(-y, z, x).normalized;

        protected override float RecoilBackImpulse => 0.022f;
        protected override float RecoilPitchImpulse => 1.35f;
        protected override float RecoilBoltKickScale => 0.0010f;

        // Sons propres au M590A1 (Lockwork, M590Weapon.Sounds) : coup de calibre 12, pompe et clic à vide.
        // La sûreté de queue de détente claque comme un cran (Lockwork : Sfx.Id.Detent).
        static readonly Dictionary<WeaponSfxId, string> SoundStems = new Dictionary<WeaponSfxId, string>
        {
            { WeaponSfxId.Shot, "m590_shot" },
            { WeaponSfxId.CarrierRear, "m590_pump_back" },
            { WeaponSfxId.CarrierHome, "m590_pump_home" },
            { WeaponSfxId.Dry, "m590_dry" },
            { WeaponSfxId.Selector, "detent" },
        };
        protected override IReadOnlyDictionary<WeaponSfxId, string> WeaponSoundStems => SoundStems;
        protected override float DefaultRearLoudSpeed => 2f;
        protected override float DefaultHomeLoudSpeed => 2f;
        public override WeaponVisualState GetVisualState()
        {
            float pump = _a != null && M590Action.Stroke > 1e-6
                ? Mathf.Clamp01((float)(_a.Forend.X / M590Action.Stroke))
                : 0f;
            bool loading = _carriedRound != null || TubeInserting || _insert == InsertKind.ToElevator;
            float loadProgress = TubeInserting ? Mathf.Clamp01(_tubePushU)
                : _insert == InsertKind.ToElevator ? Mathf.Clamp01(_insertT)
                : (_carriedRound != null ? 0.25f : 0f);

            WeaponHandActivity activity = WeaponHandActivity.None;
            if (_draggingJammed) activity = WeaponHandActivity.JamClear;
            else if (_pumpStrokeActive) activity = WeaponHandActivity.Slide;
            else if (loading) activity = WeaponHandActivity.ShellLoad;
            else if (_leverHoldTimer > 0f) activity = WeaponHandActivity.BoltCatch;

            return new WeaponVisualState
            {
                SlideProgress = pump,
                MagazineInWeapon = true,
                MagazineInsertProgress = 1f,
                LoadingShell = loading,
                ShellLoadProgress = loadProgress,
                HandActivity = activity,
                Malfunction = ActiveMalfunction
            };
        }

        public override MalfunctionType[] SupportedMalfunctions => M590Malfunctions;

        public override string AmmoLabel
        {
            get
            {
                if (_a == null) return "";
                string ch = _a.Chamber == Chamber.Live ? "CHAMBRÉE" : _a.Chamber == Chamber.Spent ? "DOUILLE" : "VIDE";
                return $"Chambre : {ch}  |  Tube : {_a.Tube.Count}/7";
            }
        }

        public override string ActionStateLabel
        {
            get
            {
                if (_a == null) return "";
                if (ActiveMalfunction != MalfunctionType.None) return $"INCIDENT : {GetMalfunctionShortName(ActiveMalfunction).ToUpperInvariant()}";
                if (_a.Forend.X > 0.005) return $"POMPE OUVERTE ({_a.Forend.X * 1000:F0} mm)";
                if (_a.ActionLock != null && _a.Hammer.X < M590Action.TripsLock && !_a.LeverPressed) return "VERROUILLÉE (ARMÉ)";
                return "DÉVERROUILLÉE (PRÊT À POMPER)";
            }
        }

        // Entraînement : tube plein, nouvelle cartouche en chambre et chien armé, sans avoir à pomper.
        protected override void RefillPracticeAmmo()
        {
            if (_a.Forend.X > 0.002 || _a.ShellUnder) return;
            if (_a.Tube.Count < _a.Tube.Capacity) _a.Tube.Set(_a.Tube.Capacity, null, MagKind.Good);
            if (_a.Chamber != Chamber.Live)
            {
                _a.DebugChamber(RoundKind.Good);
                _a.Hammer.X = M590Action.Cocked;
            }
        }

        protected override void InitWeapon()
        {
            _a = new M590Action();
            Action = _a;

            _a.Tube.Set(7, null, MagKind.Good);
            _a.DebugChamber(RoundKind.Good);
            _a.Mode = 0; // sûreté
            _a.ChamberHolds = _chamberHoldInsertMm * 0.001;

            _slide = GetParts("ActionSlide", "Forend", "ActionSlideNut", "AntiRattleSpring", "BoltSlide");
            _bolt = GetParts("Bolt", "BoltLockPin", "FiringPinCollar", "FiringPinSpring", "FiringPinRetPin", "ExtractorRH", "ExtractorLH", "ExtractorPinRH", "ExtractorPinLH", "ExtractorSpringRH", "ExtractorSpringLH");
            _safety = GetParts("SafetyButton", "SafetyDetentPlate", "SafetyScrew", "SafetyBlock");
            _shell = GetParts("Shell_0_Head", "Shell_0_Hull");

            _firingPin = GetPart("FiringPin");
            _fpCollar = GetPart("FiringPinCollar");
            _lock = GetPart("BoltLock");
            _hammer = GetPart("Hammer");
            _guide = GetPart("MainspringGuide");
            _plunger = GetPart("MainspringPlunger");
            _mainspring = GetPart("Mainspring");
            _sear = GetPart("Sear");
            _searSpring = GetPart("SearSpring");
            _trigger = GetPart("Trigger");
            _tstop = GetPart("TriggerStop");
            _disc = GetPart("Disconnector");
            _conn = GetPart("Connector");
            _lever = GetPart("ActionLockLever");
            _elev = GetPart("Elevator");
            _follower = GetPart("MagazineFollower");
            _magSpring = GetPart("MagazineSpring");
            _detentBall = GetPart("SafetyDetentBall");
            _detentSpring = GetPart("SafetyDetentSpring");
            _exRH = GetPart("ExtractorRH");
            _exLH = GetPart("ExtractorLH");
            _exSpringRHp = GetPart("ExtractorSpringRH");
            _exSpringLHp = GetPart("ExtractorSpringLH");
            _trigSpring = GetPart("TriggerSpring");
            _leverSpring = GetPart("ActionLockHammerSpring");

            var sr = new List<MeshRenderer>();
            for (int i = 0; i < _shell.Length; i++)
            {
                var mr = _shell[i].T.GetComponent<MeshRenderer>();
                if (mr) sr.Add(mr);
            }
            _shellR = sr.ToArray();

            BuildTubeShells();

            // Visuels des cartouches en plus de celle de la chambre : sous l'élévateur, et sur l'élévateur
            if (_shell.Length > 0)
            {
                _wedgedTubeShell = CloneShellVisual(true);
                _wedgedTubeShell.name = "WedgedTubeShell";
                _wedgedTubeShell.transform.SetParent(transform, false);
                _wedgedTubeShell.SetActive(false);

                _liftShell = CloneShellVisual(true);
                _liftShell.name = "LiftShell";
                _liftShell.transform.SetParent(transform, false);
                _liftShell.SetActive(false);
            }

            BuildLooseShellVisuals();

            _magSpringMesh = TwoEndSpringMesh.Create(_magSpring?.T, transform, Vector3.forward);
            _mainspringMesh = TwoEndSpringMesh.Create(_mainspring?.T, transform, Vector3.forward);
            _fpSpringMesh = TwoEndSpringMesh.Create(GetPart("FiringPinSpring")?.T, transform, Vector3.forward);
            _detentSpringMesh = TwoEndSpringMesh.Create(_detentSpring?.T, transform, DetentAxis);
            _exSpringRH = TwoEndSpringMesh.Create(_exSpringRHp?.T, transform, Vector3.forward);
            _exSpringLH = TwoEndSpringMesh.Create(_exSpringLHp?.T, transform, Vector3.forward);
            _trigSpringMesh = TwoEndSpringMesh.Create(_trigSpring?.T, transform, Vector3.forward);
            _searTorsion = TorsionSpringMesh.CreatePinSplit(_searSpring?.T, transform, SearPinAt, Vector3.right, true);
            _leverTorsion = TorsionSpringMesh.CreatePinSplit(_leverSpring?.T, transform, LeverPinAt, Vector3.right, false);

            var fx = gameObject.AddComponent<WeaponBallisticsFx>();
            fx.Init(this, WeaponBallisticsFx.WeaponStyle.M590);
        }

        protected override void HookActionEvents()
        {
            base.HookActionEvents();
            if (_a == null) return;
            _a.OnDry += () =>
            {
                if (_a.Duds > _seenDuds)
                {
                    _seenDuds = _a.Duds;
                    ReportMalfunction(MalfunctionType.Dud, "DÉFAUT DE PERCUSSION (Cartouche cal. 12)", "Actionnez la pompe vers l'arrière puis l'avant pour éjecter la cartouche");
                }
            };
            _a.OnChambered += () =>
            {
                if (_pendingDynamic == MalfunctionType.Dud && _pendingDynamicArmed)
                {
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    _a.DebugChamber(RoundKind.Dud);
                }
                if (ActiveMalfunction == MalfunctionType.ShortStroke)
                    ClearReportedMalfunction("Cartouche chambrée !");
            };
        }

        // Cartouches libres présentées dans le coin de la vue (elles reviennent à mesure qu'on les charge).
        void BuildLooseShellVisuals()
        {
            _looseShellVisuals.Clear();
            if (_shell.Length == 0) return;
            int count = Mathf.Clamp(LooseItems.SpareRoundCount, 0, 8);
            for (int i = 0; i < count; i++)
            {
                var go = CloneShellVisual(true);
                go.name = $"LooseShell_{i}";
                go.transform.SetParent(transform, false);
                go.SetActive(false);
                _looseShellVisuals.Add(go.transform);
            }
        }

        void BuildTubeShells()
        {
            var existing = transform.Find("TubeShells");
            if (existing) Destroy(existing.gameObject);

            if (_shell.Length == 0) return;
            var holder = new GameObject("TubeShells").transform;
            holder.SetParent(transform, false);
            _tubeShells = new Transform[7];
            for (int s = 0; s < 7; s++)
            {
                var sh = new GameObject($"TubeShell_{s}").transform;
                sh.SetParent(holder, false);
                for (int i = 0; i < _shell.Length; i++)
                {
                    var srcF = _shell[i].T.GetComponent<MeshFilter>();
                    var srcR = _shell[i].T.GetComponent<MeshRenderer>();
                    if (!srcF || !srcF.sharedMesh || !srcR) continue;
                    var partGo = new GameObject(_shell[i].T.name);
                    partGo.transform.SetParent(sh, false);
                    partGo.transform.localPosition = _shell[i].Pos - Head;
                    partGo.transform.localRotation = _shell[i].Rot;
                    partGo.AddComponent<MeshFilter>().sharedMesh = srcF.sharedMesh;
                    partGo.AddComponent<MeshRenderer>().sharedMaterials = srcR.sharedMaterials;
                }
                _tubeShells[s] = sh;
            }
        }

        protected override HashSet<string> GetOuterPartNames()
        {
            return new HashSet<string>(StringComparer.Ordinal)
            {
                "Receiver", "Barrel", "MagazineTube", "Forend", "ActionSlideNut", "AntiRattleSpring", "Stock", "RecoilPad", "TriggerHousing", "Bolt"
            };
        }

        /// <summary>
        /// Écorché ciblé : fenêtres arrondies sur le boîtier, la carcasse de détente, la chambre et le tube magasin.
        /// Crosse, culasse et canon devant la chambre restent pleins.
        /// La pompe (Forend / ActionSlide) reçoit une fente le long du tube : sans elle, elle cache presque toutes
        /// les cartouches. La fente est fixe dans le repère de l'arme et la pompe coulisse par-dessus. Centrée sur l'axe
        /// du tube et moins haute que lui, elle laisse pleins le dessus et le dessous de la pompe, qui reste lisible.
        /// </summary>
        protected override Dictionary<string, CutawayRule> GetCutawayRules()
        {
            float hz = Head.z;
            Vector4 pumpWin = PumpSlotWindow();
            Color steelRim = new Color(0.84f, 0.88f, 0.93f, 1f);
            Color polyRim = new Color(0.68f, 0.73f, 0.79f, 1f);
            Color chamberRim = new Color(0.92f, 0.82f, 0.64f, 1f);
            return new Dictionary<string, CutawayRule>(StringComparer.Ordinal)
            {
                // Le dessus du boîtier reste plein : la hausse y est posée. Le pontet reste plein sous le mécanisme de détente.
                { "Receiver", CutawayRule.RoundedWindow(hz - 0.172f, hz + 0.012f, -0.052f, 0.0135f, cornerRadiusMm: 12f, rimMm: 1.8f, rimColor: steelRim) },
                { "TriggerHousing", CutawayRule.RoundedWindow(hz - 0.168f, hz - 0.042f, -0.0445f, -0.016f, cornerRadiusMm: 8f, rimMm: 1.5f, rimColor: polyRim) },
                { "Barrel", CutawayRule.RoundedWindow(hz - 0.022f, hz + 0.070f, -0.024f, 0.030f, cornerRadiusMm: 7f, rimMm: 1.6f, rimColor: chamberRim) },
                { "MagazineTube", CutawayRule.RoundedWindow(hz + 0.005f, hz + 0.495f, -0.046f, -0.012f, cornerRadiusMm: 7f, rimMm: 1.5f, rimColor: steelRim) },
                // Fente centrée sur l'axe du tube : le dessus et le dessous de la pompe restent pleins
                { "Forend", CutawayRule.RoundedWindow(pumpWin.x, pumpWin.y, pumpWin.z, pumpWin.w, cornerRadiusMm: 6f, rimMm: 1.5f, rimColor: polyRim) },
                { "ActionSlide", CutawayRule.RoundedWindow(pumpWin.x, pumpWin.y, pumpWin.z, pumpWin.w, cornerRadiusMm: 6f, rimMm: 1.2f, rimColor: steelRim) },
                { "ActionSlideNut", CutawayRule.RoundedWindow(pumpWin.x, pumpWin.y, pumpWin.z, pumpWin.w, cornerRadiusMm: 6f, rimMm: 1.2f, rimColor: steelRim) }
            };
        }

        Vector4 PumpSlotWindow()
        {
            float hz = Head.z;
            float slotMid = 0.5f * (TubeSlotYMin + TubeSlotYMax);
            float slotHalf = 0.0005f * Mathf.Clamp(_pumpSlotHeightMm, 4f, (TubeSlotYMax - TubeSlotYMin) * 1000f);
            return new Vector4(hz + 0.005f, hz + 0.495f, slotMid - slotHalf, slotMid + slotHalf);
        }

        protected override void BuildControlZones()
        {
            Controls.Clear();

            var trig = new WeaponControlZone { Id = "trigger", Label = "Détente (Maintenir Clic G pour tirer)", Kind = ControlKind.Trigger, ScreenPickRadiusPx = 28f };
            if (_trigger != null && _trigger.T) trig.Parts.Add(_trigger.T);
            Controls.Add(trig);

            _pumpZone = new WeaponControlZone { Id = "forend", Label = "Garde-main / Pompe (Glisser vers l'arrière et l'avant)", Kind = ControlKind.SlideDrag, ScreenPickRadiusPx = 42f };
            var f = GetPart("Forend");
            if (f != null && f.T) _pumpZone.Parts.Add(f.T);
            Controls.Add(_pumpZone);

            _safetyZone = new WeaponControlZone { Id = "safety", Label = "Sûreté [SÛRETÉ] (Cliquer pour basculer)", Kind = ControlKind.Selector, ScreenPickRadiusPx = 30f };
            var sb = GetPart("SafetyButton");
            if (sb != null && sb.T) _safetyZone.Parts.Add(sb.T);
            Controls.Add(_safetyZone);

            _actionLockZone = new WeaponControlZone
            {
                Id = "action_lock",
                Label = "Levier de déverrouillage (Cliquer pour débloquer la pompe)",
                Kind = ControlKind.ActionLock,
                ScreenPickRadiusPx = 28f,
                ClickThroughReceiver = true,
                GlowThroughReceiver = true,
                IsInteractable = false,
                GlowColor = new Color(1.0f, 0.72f, 0.15f, 0.90f)
            };
            if (_lever != null && _lever.T) _actionLockZone.Parts.Add(_lever.T);
            Controls.Add(_actionLockZone);

            _loadPortZone = new WeaponControlZone
            {
                Id = "load_port",
                Label = "Fenêtre de chargement (Glissez-y une cartouche libre)",
                Kind = ControlKind.MagRelease,
                LocalFallbackCenter = B(-48f, 0f, -34f),
                ScreenPickRadiusPx = 34f
            };
            if (_elev != null && _elev.T) _loadPortZone.Parts.Add(_elev.T);
            Controls.Add(_loadPortZone);

            // Une zone par cartouche qu'on peut saisir dans le boîtier : le geste n'est pas le même pour chacune
            _jammedShellZone = MakeJamZone("jammed_shell", 38f);
            for (int i = 0; i < _shell.Length; i++) if (_shell[i].T) _jammedShellZone.Parts.Add(_shell[i].T);
            _liftShellZone = MakeJamZone("lifted_shell", 26f);
            AddChildren(_liftShellZone, _liftShell);
            _wedgedShellZone = MakeJamZone("wedged_shell", 30f);
            AddChildren(_wedgedShellZone, _wedgedTubeShell);

            _looseRounds.Clear();
            for (int i = 0; i < _looseShellVisuals.Count; i++)
            {
                var visual = _looseShellVisuals[i];
                var zone = new WeaponControlZone
                {
                    Id = $"loose_shell_{i}",
                    Label = "Cartouche cal. 12 (Glisser jusqu'à la fenêtre de chargement)",
                    Kind = ControlKind.LooseRoundDrag,
                    ScreenPickRadiusPx = 30f
                };
                // Les maillages sont sur les enfants (culot, étui) : ce sont eux qui sont visés et surlignés
                for (int c = 0; c < visual.childCount; c++) zone.Parts.Add(visual.GetChild(c));
                Controls.Add(zone);

                var round = new LooseRound(visual, zone);
                round.Present(0.15f + i * 0.07f);
                _looseRounds.Add(round);
            }
        }

        WeaponControlZone MakeJamZone(string id, float pickRadiusPx)
        {
            var zone = new WeaponControlZone
            {
                Id = id,
                Label = "Cartouche cal. 12 coincée (Glisser pour dégager !)",
                Kind = ControlKind.JammedRoundDrag,
                ScreenPickRadiusPx = pickRadiusPx,
                ClickThroughReceiver = true,
                IsInteractable = false
            };
            Controls.Add(zone);
            return zone;
        }

        // Les maillages d'un visuel cloné sont sur ses enfants (culot, étui) : ce sont eux qui sont visés et surlignés.
        static void AddChildren(WeaponControlZone zone, GameObject visual)
        {
            if (!visual) return;
            for (int c = 0; c < visual.transform.childCount; c++) zone.Parts.Add(visual.transform.GetChild(c));
        }

        // Cartouches libres

        public override void BeginLooseRoundDrag(WeaponControlZone zone)
        {
            base.BeginLooseRoundDrag(zone);
            _carriedRound = null;
            for (int i = 0; i < _looseRounds.Count; i++)
            {
                if (_looseRounds[i].Zone != zone) continue;
                if (_looseRounds[i].TryGrab()) _carriedRound = _looseRounds[i];
                break;
            }
        }

        public override void UpdateLooseRoundDrag(WeaponControlZone zone, Vector3 localDeltaMeters)
        {
            var round = _carriedRound;
            if (round == null || round.Zone != zone || _a == null) return;

            // Sur le rail du tube : seule la composante le long du tube compte, c'est le joueur qui pousse
            if (_insert == InsertKind.TubePush && round == _insertRound)
            {
                // Position que la cartouche aurait sans le rail : sert à décider si le joueur l'en arrache
                Vector3 free = _railFreeAtCapture + (localDeltaMeters - _railDeltaAtCapture);
                Vector3 off = free - TubeRailStart;
                off.x = 0f;
                Vector3 dir = TubeEntryDir;
                float onRail = Vector3.Dot(off, dir);
                float aside = (off - dir * onRail).magnitude;
                float leave = RailCaptureRadius + _tubeRailLeaveMm * 0.001f;
                if (aside > leave || onRail < -leave || !TubeLoadable || TubeJam)
                {
                    // Décrochée : elle revient sous le pointeur, hors de la zone de capture (pas de raccroche immédiate)
                    EndInsertion();
                    round.Regrab(localDeltaMeters, free);
                    return;
                }
                _railTarget = Mathf.Clamp(onRail, 0f, TubeRailLength);
                if (TubePushU(_railTarget) >= _tubePushCommit)
                {
                    // L'arrêtoir de cartouche la prend : elle finit d'entrer seule, le joueur peut lâcher
                    _insert = InsertKind.TubeFinish;
                    _carriedRound = null;
                }
                return;
            }

            round.Carry(localDeltaMeters);
            if (round.Current != LooseRound.Phase.Carried || TubeJam || _insert != InsertKind.None) return;

            // Pompe en avant : le tube, par son rail sous la fenêtre de chargement
            if (TubeLoadable && MagazineSpots.TestCapture(round.Position - TubeRailStart, TubeEntryDir, TubeRailLead, RailCaptureRadius, out float along, out _))
            {
                // Accrochée dans l'axe du tube, à l'endroit où elle a été présentée (ogive au plus contre l'entrée)
                _insert = InsertKind.TubePush;
                _insertRound = round;
                _railFreeAtCapture = round.Position;
                _railDeltaAtCapture = localDeltaMeters;
                _railP = _railTarget = along;
                _tubePushU = 0f;
                round.Hold(round.Position, Quaternion.identity);
                return;
            }

            // Pompe en arrière : la chambre, en lâchant la cartouche dans la fenêtre d'éjection (pas de rail).
            // Par le côté ou le dessus seulement, jamais à travers le boîtier depuis la fenêtre du dessous.
            Vector3 centre = round.Position + Vector3.forward * (LooseShellLength * 0.5f);
            float radius = Mathf.Max(0.01f, LooseItems.CaptureRadius);
            bool atEjectPort = SidePlaneDistance(centre, EjectPortTarget) <= radius && centre.y >= EjectPortTarget.y - LooseShellRadius;
            if (atEjectPort && _a.ElevatorTakes)
            {
                // Lâchée dans la fenêtre d'éjection : elle tombe sur l'élévateur
                _insert = InsertKind.ToElevator;
                _insertRound = round;
                _insertT = 0f;
                _insertFrom = round.Position;
                round.Hold(round.Position, Quaternion.identity);
                _carriedRound = null;
            }
        }

        public override void EndLooseRoundDrag(WeaponControlZone zone)
        {
            base.EndLooseRoundDrag(zone);
            if (_carriedRound != null)
            {
                if (_insert == InsertKind.TubePush && _carriedRound == _insertRound)
                {
                    // Ogive déjà dans le tube : le ressort du magasin la repousse dehors. Sinon elle quitte simplement le rail.
                    if (_railP > TubeRailLead + 0.0005f) _insert = InsertKind.TubeSpringBack;
                    else
                    {
                        _carriedRound.Release();
                        EndInsertion();
                    }
                }
                else _carriedRound.Release();
            }
            _carriedRound = null;
        }

        void EndInsertion()
        {
            _insert = InsertKind.None;
            _insertRound = null;
            _tubePushU = 0f;
        }

        // Rail du tube.
        // Comme au vrai : la cartouche est présentée sous la boîte de culasse, ogive vers le haut, et monte en biais
        // jusqu'à l'entrée du tube. L'ogive entrée, elle se redresse dans l'axe du tube pendant que le pouce la pousse.
        // p : avancée de l'ogive le long du rail, 0 au bas du rail, TubeRailLead à l'entrée du tube, TubeRailLength
        // cartouche entièrement dans le tube.
        float TubeRailLead => _tubeRailLeadMm * 0.001f;
        float TubeRailLength => TubeRailLead + Pitch;
        // Axe de la cartouche sur la partie inclinée du rail (du culot vers l'ogive, ogive vers le haut)
        Vector3 TubeEntryDir => Quaternion.AngleAxis(-_tubeRailAngleDeg, Vector3.right) * Vector3.forward;
        // Culot au bas du rail : la cartouche est entièrement sous la fenêtre de chargement
        Vector3 TubeRailStart => TubeHead - TubeEntryDir * TubeRailLength;
        float RailCaptureRadius => Mathf.Max(0.005f, LooseItems.CaptureRadius);
        // Part de la cartouche entrée dans le tube pour une avancée p sur le rail
        float TubePushU(float p) => Mathf.Clamp01((p - TubeRailLead) / Pitch);

        // Culot et orientation de la cartouche à l'avancée p. viewerX : sa profondeur tenue en main, devant l'arme.
        // Elle y reste jusqu'à l'entrée du tube puis rejoint le plan de l'arme en se redressant, sans traverser
        // la boîte de culasse ni l'élévateur.
        void TubeRailPose(float p, float viewerX, out Vector3 rim, out Quaternion rot)
        {
            float d = Mathf.Clamp(p, 0f, TubeRailLength) - TubeRailLead; // enfoncement de l'ogive dans le tube
            float align = d <= 0f ? 0f : Mathf.SmoothStep(0f, 1f, d / Mathf.Max(0.001f, _tubeAlignMm * 0.001f));
            Vector3 nose = d <= 0f ? TubeHead + TubeEntryDir * d : TubeHead + Vector3.forward * d;
            rot = Quaternion.AngleAxis(-_tubeRailAngleDeg * (1f - align), Vector3.right);
            rim = nose - rot * Vector3.forward * Pitch;
            rim.x = Mathf.Lerp(viewerX, TubeHead.x, align);
        }

        // Avance l'insertion en cours. Appelé à chaque image, avant le placement des cartouches libres.
        void StepInsertion(float dt)
        {
            if (_insert == InsertKind.None) return;
            var round = _insertRound;
            if (round == null || round.Current != LooseRound.Phase.Held || _a == null)
            {
                EndInsertion();
                return;
            }
            // Double alimentation pendant l'insertion : la cartouche est rendue
            if (TubeJam)
            {
                if (_carriedRound == round) _carriedRound = null;
                round.Release();
                EndInsertion();
                return;
            }

            float follow = 1f - Mathf.Exp(-dt * 32f);
            switch (_insert)
            {
                case InsertKind.TubePush:
                {
                    _railP = Mathf.Lerp(_railP, _railTarget, follow);
                    _tubePushU = TubePushU(_railP);
                    // La cartouche rejoint le rail en douceur à l'accrochage, puis le suit
                    TubeRailPose(_railP, _railFreeAtCapture.x, out var rim, out var rot);
                    round.Hold(Vector3.Lerp(round.Position, rim, follow), Quaternion.Slerp(round.Rotation, rot, follow));
                }
                    break;

                case InsertKind.TubeFinish:
                {
                    _railP = Mathf.MoveTowards(_railP, TubeRailLength, dt * Pitch / Mathf.Max(0.01f, _tubePushFinishTime));
                    _tubePushU = TubePushU(_railP);
                    TubeRailPose(_railP, _railFreeAtCapture.x, out var rim, out var rot);
                    float k = Mathf.Max(follow, _tubePushU);
                    round.Hold(Vector3.Lerp(round.Position, rim, k), Quaternion.Slerp(round.Rotation, rot, k));
                    if (_railP >= TubeRailLength)
                    {
                        // La pile a déjà été repoussée d'un pas par la cartouche : pas de seconde glissade
                        _suppressLoadPush = true;
                        if (TubeLoadable && _a.LoadTube())
                        {
                            round.Present(0.22f); // elle est dans l'arme : une autre arrive du coin
                        }
                        else
                        {
                            _suppressLoadPush = false;
                            round.Release();
                        }
                        EndInsertion();
                        // Le tube a été placé plus tôt dans l'image : sans ça, la cartouche disparaît une image
                        PoseTube();
                    }
                    break;
                }

                case InsertKind.TubeSpringBack:
                {
                    _railP = Mathf.MoveTowards(_railP, TubeRailLead, dt * Pitch / Mathf.Max(0.01f, _tubeSpringBackTime));
                    _tubePushU = TubePushU(_railP);
                    TubeRailPose(_railP, _railFreeAtCapture.x, out var rim, out var rot);
                    round.Hold(rim, rot);
                    if (_railP <= TubeRailLead)
                    {
                        round.Release();
                        EndInsertion();
                    }
                    break;
                }

                case InsertKind.ToElevator:
                {
                    // Place sur l'élévateur, suivie pendant le trajet (la pompe peut bouger)
                    float deg = Mathf.Abs((float)_a.ElevatorDeg);
                    ShellAt(-83.4f, LerpTbl(LiftDeg, LiftHeadZ, deg), LerpTbl(LiftDeg, LiftPitch, deg), out var to, out var toRot);
                    _insertT += dt / Mathf.Max(0.01f, _chamberInsertTime);
                    float t = Mathf.Clamp01(_insertT);
                    // Elle passe au-dessus du bord de la fenêtre puis descend dans le boîtier
                    Vector3 over = new Vector3(to.x, Mathf.Max(_insertFrom.y, to.y) + 0.02f, Mathf.Lerp(_insertFrom.z, to.z, 0.5f));
                    Vector3 a = Vector3.Lerp(_insertFrom, over, t), b = Vector3.Lerp(over, to, t);
                    Vector3 at = Vector3.Lerp(a, b, t);
                    // Devant l'arme jusqu'au bout du trajet, pour ne pas traverser le flanc de la boîte de culasse
                    at.x = Mathf.Lerp(_insertFrom.x, to.x, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, t)));
                    round.Hold(at, Quaternion.Slerp(Quaternion.identity, toRot, t * t));
                    if (_insertT >= 1f)
                    {
                        if (_a.ElevatorTakes && _a.PlaceOnElevator())
                        {
                            PlaySfx(WeaponSfxId.RoundClick, 0.5f);
                            round.Present(0.22f);
                        }
                        else round.Release();
                        EndInsertion();
                    }
                    break;
                }
            }
        }

        // Le tube peut recevoir une cartouche : il reste de la place et la pompe est en avant. Pompe en arrière,
        // l'élévateur est baissé devant le tube : rien n'y entre, on ne peut que charger la chambre.
        bool TubeLoadable => _a != null && _a.TubeTakes && _a.Forend.X <= _tubeLoadMaxPumpTravelMm * 0.001f;

        static float SidePlaneDistance(Vector3 a, Vector3 b)
        {
            float dy = a.y - b.y, dz = a.z - b.z;
            return Mathf.Sqrt(dy * dy + dz * dz);
        }

        void PoseLooseRounds()
        {
            if (_looseRounds.Count == 0) return;
            StepInsertion(Time.deltaTime);
            float margin = Mathf.Max(0f, LooseItems.CornerMargin);
            // Sans cadrage (caméra libre de la vitrine) : sous l'arrière du boîtier
            Rect fallbackView = new Rect(-0.24f, -0.20f, 0.6f, 0.4f);
            Rect view = GetViewArea(fallbackView);
            // Les cartouches neuves partent de sous l'écran
            float entryY = GetViewHiddenBelow(fallbackView) - MagazineSpots.OffScreenMargin - LooseShellRadius;
            bool blocked = _a == null || TubeJam;
            bool pumpForward = _a != null && _a.Forend.X <= _tubeLoadMaxPumpTravelMm * 0.001f;
            string label = TubeJam ? "Cartouche cal. 12 (Dégagez d'abord la cartouche sortie sous l'élévateur)"
                : !blocked && TubeLoadable ? "Cartouche cal. 12 (Glisser sous la fenêtre de chargement puis la pousser dans le tube)"
                : !blocked && _a.ElevatorTakes ? "Cartouche cal. 12 (Pompe en arrière : glisser jusqu'à la fenêtre d'éjection)"
                : pumpForward ? "Cartouche cal. 12 (Magasin plein : tirez ou actionnez la pompe)"
                : "Cartouche cal. 12 (Pompe ouverte : le tube est fermé)";

            for (int i = 0; i < _looseRounds.Count; i++)
            {
                var round = _looseRounds[i];
                // Empilées à plat dans le coin bas gauche, culot à gauche
                Vector3 rest = new Vector3(
                    LooseItems.LiftTowardViewer,
                    view.yMin + margin + LooseShellRadius + i * LooseShellPitch,
                    view.xMin + margin);
                Vector3 entry = new Vector3(rest.x, entryY, rest.z - LooseShellLength * 0.5f);
                round.Tick(Time.deltaTime, rest, entry, LooseItems.ArriveDuration);
                // Tenue par l'arme (insertion), la cartouche recule avec elle
                if (round.Current != LooseRound.Phase.Held) IgnoreRecoil(round.Visual);
                round.Zone.IsInteractable = round.CanGrab;
                round.Zone.Label = label;
            }
        }

        // Tirage des incidents dynamiques à chaque tir

        protected override void OnShotForDynamicRisk()
        {
            if (_a == null) return;
            if (ActiveMalfunction != MalfunctionType.None || _pendingDynamic != MalfunctionType.None) return;
            if (!RollDynamicMalfunction()) return;

            float r = UnityEngine.Random.value;
            // Double alimentation par le tube volontairement rare (~10 %) : c'est l'incident le plus long à résoudre.
            if (r < 0.48f)
            {
                _pendingDynamic = MalfunctionType.Stovepipe;
                _pendingDynamicArmed = true;
            }
            else if (r < 0.90f && _a.Tube.Count > 0)
            {
                _pendingDynamic = MalfunctionType.Dud;
                _pendingDynamicArmed = true;
            }
            else if (_a.Tube.Count >= 2)
            {
                _pendingDynamic = MalfunctionType.TubeDoubleFeed;
                _pendingDynamicArmed = true;
            }
            else
            {
                _pendingDynamic = MalfunctionType.Stovepipe;
                _pendingDynamicArmed = true;
            }
        }

        // Incidents scénarisés ou de test

        public override void TriggerMalfunction(MalfunctionType type, bool fromDynamicRoll = false)
        {
            if (_a == null) return;
            if (type != ActiveMalfunction) ResetJamFlagsForInject();

            switch (type)
            {
                case MalfunctionType.ShortStroke:
                    if (_a.Tube.Count == 0) _a.Tube.Set(5, null, MagKind.Good);
                    _a.ClearChamber();
                    _a.Forend.X = 0; _a.Forend.V = 0;
                    _a.Hammer.X = M590Action.Cocked;
                    if (_a.Mode == 0) _a.Mode = 1;
                    ReportMalfunction(
                        MalfunctionType.ShortStroke,
                        "POMPAGE INCOMPLET (Chambre vide !)",
                        "Pompe refermée avant la butée ! Déverrouillez le levier (ou percutez) puis pompez À FOND",
                        lowerRisk: true);
                    break;

                case MalfunctionType.Dud:
                    _a.Forend.X = 0; _a.Forend.V = 0;
                    _a.DebugChamber(RoundKind.Dud);
                    _a.Hammer.X = M590Action.Cocked;
                    if (_a.Mode == 0) _a.Mode = 1;
                    ReportMalfunction(
                        MalfunctionType.Dud,
                        "DÉFAUT DE PERCUSSION (Cartouche cal. 12)",
                        "Appuyez sur la détente (débloque la pompe), puis pompez pour éjecter la cartouche",
                        lowerRisk: true);
                    break;

                case MalfunctionType.Stovepipe:
                    _stovepipeActive = true;
                    _stovepipeSettled = false;
                    _jamDragOffset = Vector3.zero;
                    _a.ClearChamber();
                    _a.Breech.ExternalMin = StovepipeBoltMin;
                    double needForend = M590Action.UnlockTravel + StovepipeBoltMin;
                    if (_a.Forend.X < needForend) { _a.Forend.X = needForend; _a.Forend.V = 0; }
                    ReportMalfunction(
                        MalfunctionType.Stovepipe,
                        "CHEMINÉE (Douille cal. 12 coincée dans la fenêtre)",
                        "Tirez la pompe franchement en arrière (ou glissez la douille rouge hors de la fenêtre)",
                        lowerRisk: true);
                    break;

                case MalfunctionType.DoubleFeed:
                    // Comme après un aller de pompe arrêté à mi-course puis un retour à fond : une cartouche reste
                    // engagée dans la chambre, l'arrêtoir en lâche une autre sur l'élévateur
                    if (!_a.Breech.OnLifter && _a.Tube.Count == 0) _a.Tube.Set(5, null, MagKind.Good);
                    _a.SetHanging(0.030);
                    if (!_a.Breech.OnLifter) _a.Breech.LoadLifter(_a.Tube.Release().Value);
                    double liftStop = M590Action.CamTravel(M590Action.LiftStopsAt);
                    if (_a.Forend.X < liftStop) { _a.Forend.X = liftStop; _a.Forend.V = 0; }
                    ReportDoubleFeed(lowerRisk: true);
                    break;

                case MalfunctionType.TubeDoubleFeed:
                    if (_a.Tube.Count < 2) _a.Tube.Set(5, null, MagKind.Good);
                    ActivateTubeDoubleFeedInternal(lowerRisk: true);
                    break;
            }
        }

        void ResetJamFlagsForInject()
        {
            _stovepipeActive = false;
            _pendingDynamic = MalfunctionType.None;
            _pendingDynamicArmed = false;
            StopJamDrag();
            if (_a == null || _a.Breech == null) return;
            _a.Breech.ExternalMin = 0;
            // Les cartouches en trop retournent dans le tube : le nouvel incident part d'une arme saine
            if (_a.ShellUnder) _a.ClearUnder(outOfThePort: false);
            RoundKind? hanging = _a.TakeHanging();
            if (hanging.HasValue && !_a.Tube.Full) _a.Tube.Rounds.Add(hanging.Value);
            if (_a.Breech.OnLifter && !_a.Tube.Full)
            {
                _a.Breech.OnLifter = false;
                _a.Tube.Load(_a.Breech.LifterKind);
            }
        }

        // L'arrêtoir de cartouche lâche une cartouche de trop. Pompe en arrière, elle attend derrière celle de
        // l'élévateur et glisse dessous quand la pompe repart ; pompe en avant, elle sort aussitôt sous l'élévateur
        // relevé. La culasse se referme normalement : c'est au coup suivant que la pompe ne revient plus à fond.
        void ActivateTubeDoubleFeedInternal(bool lowerRisk)
        {
            if (_a == null || _a.Breech == null || _a.ShellUnder) return;
            StopJamDrag();
            bool elevatorDown = _a.Elevator.X > M590Action.UnderFrom;
            if (elevatorDown && !_a.Breech.OnLifter && !_a.Breech.Feeding && _a.Tube.Count > 1)
                _a.Breech.LoadLifter(_a.Tube.Release().Value);
            if (_a.Tube.Count == 0) return;
            _a.LetUnder(_a.Tube.Release().Value);
            ReportMalfunction(
                MalfunctionType.TubeDoubleFeed,
                "DOUBLE ALIMENTATION TUBE (l'arrêtoir a lâché une cartouche de trop)",
                TubeJamHint(),
                lowerRisk: lowerRisk);
        }

        bool WedgedUnderElevator => TubeJam && _a.UnderOut > 0.5 * (M590Action.UnderOutMin + M590Action.UnderOutMax);

        string TubeJamHint()
        {
            return WedgedUnderElevator
                ? "Cartouche sous l'élévateur : la pompe ne revient plus à fond. Repoussez-la vers l'AVANT dans le tube (ou tirez-la vers le BAS)"
                : "Une 2e cartouche suit la première : elle glissera sous l'élévateur dès que la pompe repartira vers l'avant";
        }

        void ReportDoubleFeed(bool lowerRisk)
        {
            ReportMalfunction(
                MalfunctionType.DoubleFeed,
                "DOUBLE ALIMENTATION (deux cartouches dans le boîtier)",
                DoubleFeedHint(),
                lowerRisk: lowerRisk);
        }

        string DoubleFeedHint()
        {
            return _a != null && _a.LiftedBackToTube
                ? "Retirez la cartouche de la chambre (glissez-la vers l'ARRIÈRE), ou repoussez celle de l'élévateur vers l'AVANT dans le tube"
                : "Retirez la cartouche de la chambre (glissez-la vers l'ARRIÈRE), ou tirez la pompe à fond pour repousser l'autre dans le tube";
        }

        // Pompe

        public override void BeginSlideDrag()
        {
            base.BeginSlideDrag();
            _pumpDragStartX = (float)_a.Forend.X;
            var h = _a.Hand("forend");
            if (h != null)
            {
                h.Holding = true;
                h.Target = _a.Forend.X;
            }
        }

        public override void UpdateSlideDrag(float metersBack)
        {
            var h = _a.Hand("forend");
            if (h == null) return;
            h.Holding = true;
            h.Target = Math.Max(0.0, Math.Min(M590Action.Stroke, _pumpDragStartX + metersBack));
        }

        public override void EndSlideDrag()
        {
            base.EndSlideDrag();
            var h = _a.Hand("forend");
            if (h != null) h.Holding = false;
        }

        // Douille ou cartouche coincée, dégagée à la main (cheminée, doubles alimentations)

        public override void BeginJammedRoundDrag(WeaponControlZone zone)
        {
            base.BeginJammedRoundDrag(zone);
            _draggingJammed = true;
            _jamDragZone = zone;
            _jamDragOffset = Vector3.zero;
        }

        public override void UpdateJammedRoundDrag(WeaponControlZone zone, Vector3 localDeltaMeters)
        {
            if (!_draggingJammed || zone != _jamDragZone || _a == null || _a.Breech == null) return;

            if (zone == _jammedShellZone)
            {
                if (_stovepipeActive)
                {
                    _jamDragOffset = Vector3.ClampMagnitude(localDeltaMeters, 0.055f);
                    if (localDeltaMeters.magnitude > 0.024f)
                    {
                        ClearStovepipeVisual(localDeltaMeters);
                    }
                }
                else if (_a.IsDoubleFed) DragHangingShell(localDeltaMeters);
            }
            else if (zone == _liftShellZone) DragLiftedShell(localDeltaMeters);
            else if (zone == _wedgedShellZone) DragWedgedShell(localDeltaMeters);
        }

        public override void EndJammedRoundDrag(WeaponControlZone zone)
        {
            base.EndJammedRoundDrag(zone);
            StopJamDrag();
        }

        void StopJamDrag()
        {
            _draggingJammed = false;
            _jamDragZone = null;
            _jamDragOffset = Vector3.zero;
        }

        // Déplacement donné par la main à la cartouche de zone (nul si ce n'est pas elle qu'on tient)
        Vector3 JamDragOffsetFor(WeaponControlZone zone)
        {
            return _draggingJammed && zone != null && _jamDragZone == zone ? _jamDragOffset : Vector3.zero;
        }

        // Double alimentation : la cartouche restée dans la chambre. Elle ne peut que reculer dans l'axe du canon
        // tant que son ogive y est engagée, puis elle sort par la fenêtre d'éjection.
        void DragHangingShell(Vector3 delta)
        {
            float inChamber = Mathf.Max(0f, (float)_a.InChamber);
            // Elle ne recule pas plus loin que la tête de culasse
            float room = Mathf.Max(0.004f, (float)_a.Bolt.X - FedBoltPlace() - 0.001f);
            float need = Mathf.Min(inChamber + 0.006f, room);
            float back = Mathf.Clamp(-delta.z, 0f, room);
            float free = Mathf.Clamp01((back - inChamber) / 0.006f);
            _jamDragOffset = new Vector3(0f, Mathf.Clamp(delta.y, 0f, 0.03f) * free, -back);
            if (back < need) return;

            Vector3 at = _lastFedPos + _jamDragOffset;
            Quaternion rot = _lastFedRot;
            StopJamDrag();
            if (_a.TakeHanging() == null) return;
            PlaySfx(WeaponSfxId.RoundClick, 0.5f);
            SpawnFlyingCase(CloneShellVisual(true), at, rot, new Vector3(0.9f, 0.5f, -0.4f), new Vector3(2f, 5f, 3f), Vector3.forward * LiveCentre, live: true);
        }

        // Double alimentation : la cartouche de l'élévateur. Élévateur baissé, elle est dans l'axe du tube : on l'y
        // repousse au-delà de l'arrêtoir, comme au chargement.
        void DragLiftedShell(Vector3 delta)
        {
            if (!_a.IsDoubleFed || !_a.LiftedBackToTube)
            {
                _jamDragOffset = Vector3.zero;
                return;
            }
            float push = Mathf.Clamp(delta.z, 0f, 0.05f);
            _jamDragOffset = new Vector3(0f, 0f, push);
            if (push < JamPushIntoTube) return;

            StopJamDrag();
            if (!_a.PushLiftedBack()) return;
            CommitIntoTube(TubeHead.z - B(LiftedHeadMm, 0f, 0f).z - push);
        }

        // Double alimentation du tube : la cartouche sortie sous l'élévateur. On la repousse dans le tube par la
        // fenêtre de chargement (l'élévateur est relevé, comme pour charger), ou on la sort par le bas.
        void DragWedgedShell(Vector3 delta)
        {
            if (!TubeJam) return;
            float outNow = (float)_a.UnderOut;
            Vector3 clamped = new Vector3(0f, Mathf.Clamp(delta.y, -0.055f, 0.004f), Mathf.Clamp(delta.z, -0.006f, outNow));
            _jamDragOffset = clamped;

            if (clamped.z >= Mathf.Min(JamPushIntoTube, outNow - 0.002f))
            {
                float left = outNow - clamped.z;
                StopJamDrag();
                if (!_a.ClearUnder(outOfThePort: false)) return;
                CommitIntoTube(left);
                ClearReportedMalfunction("Cartouche repoussée dans le tube — pompe libérée !");
            }
            else if (clamped.y < -JamPullOut)
            {
                WedgedShellPose(outNow, out Vector3 at, out Quaternion rot);
                StopJamDrag();
                if (!_a.ClearUnder(outOfThePort: true)) return;
                PlaySfx(WeaponSfxId.RoundClick, 0.5f);
                SpawnFlyingCase(CloneShellVisual(true), at + clamped, rot, new Vector3(0.4f, -0.8f, -0.2f), new Vector3(3f, 2f, 5f), Vector3.forward * LiveCentre, live: true);
                ClearReportedMalfunction("Cartouche dégagée par le bas — pompe libérée !");
            }
        }

        // Une cartouche tenue à la main vient d'entrer dans le tube, son culot encore à headBehindMouth mètres
        // en arrière de l'entrée : la pile finit sa glissade depuis là, sans à-coup.
        void CommitIntoTube(float headBehindMouth)
        {
            float y = 1f - Mathf.Clamp01(headBehindMouth / Pitch);
            // Réciproque de SmoothStep : là où en est la glissade de la pile (StackBehind) pour ce reste de course
            float u = 0.5f - Mathf.Sin(Mathf.Asin(1f - 2f * y) / 3f);
            _loadPushSeed = Mathf.Clamp01(u) * LoadPushTime;
            _stackExtra = 0f;
        }

        void ClearStovepipeVisual(Vector3 pullDirLocal)
        {
            StopJamDrag();
            _stovepipeActive = false;
            if (_a != null && _a.Breech != null) _a.Breech.ExternalMin = 0;
            PlaySfx(WeaponSfxId.Case, 0.45f);
            var go = CloneShellVisual(false);
            Vector3 vel = pullDirLocal.sqrMagnitude > 1e-4f
                ? pullDirLocal.normalized * 1.4f + new Vector3(0.9f, 0.5f, 0f)
                : new Vector3(1.6f, 0.8f, -0.6f);
            SpawnFlyingCase(go, Head + Back * (float)_a.Bolt.X + pullDirLocal, Quaternion.AngleAxis(-65f, Vector3.right), vel, new Vector3(4f, 6f, 3f), Vector3.forward * HullCentre, live: false);
            ClearReportedMalfunction("Cheminée résolue !");
        }

        public override void OnControlClick(WeaponControlZone zone)
        {
            if (zone == null || _a == null) return;
            switch (zone.Kind)
            {
                case ControlKind.Selector:
                    CycleSelector();
                    break;
                case ControlKind.ActionLock:
                    _leverHoldTimer = 2.5f;
                    PlaySfx(WeaponSfxId.Detent, 0.25f);
                    break;
                case ControlKind.MagRelease:
                    // Plus de chargement d'un clic : le joueur porte une cartouche libre jusqu'à la fenêtre
                    break;
            }
        }

        /// <summary>Charge une cartouche sans geste du joueur. Raccourci de test, aucune commande du jeu n'y mène.</summary>
        public override void ToggleMagazineOrLoad()
        {
            if (_a == null || TubeJam) return;
            // Même règle que pour une cartouche portée : tube si la pompe est en avant, chambre si elle est en arrière
            if (TubeLoadable && _a.LoadTube()) return;
            if (_a.ElevatorTakes) _a.PlaceOnElevator();
        }

        protected override void BeforeSim(float dt)
        {
            if (_a == null) return;

            // Réglable en jeu : en dessous de cet engagement, la cartouche lâchée redescend avec l'élévateur
            _a.ChamberHolds = _chamberHoldInsertMm * 0.001;

            // Les doubles alimentations arrêtent la pompe dans la simulation elle-même (M590Action.TwoShells)
            if (_a.Breech != null)
                _a.Breech.ExternalMin = _stovepipeActive ? StovepipeBoltMin : 0.0;

            // Cheminée ou double alimentation du tube en attente : déclenchée au bon point de la course de pompe du joueur
            if (_pendingDynamicArmed)
            {
                if (_pendingDynamic == MalfunctionType.Stovepipe && _a.Bolt.X >= M590Action.EjectAt - 0.004)
                {
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    _stovepipeActive = true;
                    _stovepipeSettled = false;
                    _a.Breech.ExternalMin = StovepipeBoltMin;
                    ReportMalfunction(MalfunctionType.Stovepipe, "CHEMINÉE (Douille cal. 12 coincée dans la fenêtre)", "Tirez la pompe franchement en arrière (ou glissez la douille rouge hors de la fenêtre)", lowerRisk: true);
                }
                else if (_pendingDynamic == MalfunctionType.TubeDoubleFeed && _a.Forend.X >= M590Action.ReleaseAt - 0.002
                         && _a.Breech.OnLifter && !_a.Breech.Feeding && _a.Tube.Count >= 1)
                {
                    // L'arrêtoir vient de lâcher une cartouche sur l'élévateur : il en laisse filer une seconde
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    ActivateTubeDoubleFeedInternal(lowerRisk: true);
                }
            }

            if (_leverHoldTimer > 0f)
            {
                _leverHoldTimer -= Time.deltaTime;
                if (_a.Forend.X > 0.005) _leverHoldTimer = 0f;
            }
            _a.LeverPressed = _leverHoldTimer > 0f;

            if (_safetyZone != null)
            {
                _safetyZone.Label = $"Sûreté [{ModeLabel}] (Cliquer pour basculer)";
                // Halo à la couleur de l'état sur le bouton lui-même
                Color glow = _a.Safe ? _safetySafeColor : _safetyFireColor;
                glow.a = 0.90f;
                _safetyZone.GlowThroughReceiver = _safetyGlow;
                _safetyZone.GlowColor = glow;
                // Halo coupé depuis l'Inspector : il n'est plus rafraîchi, on l'éteint
                if (!_safetyGlow && Cutaway != null)
                    for (int i = 0; i < _safetyZone.Parts.Count; i++)
                        Cutaway.SetThroughReceiverGlow(_safetyZone.Parts[i], false, Color.clear);
            }

            if (_actionLockZone != null)
            {
                bool lockedCocked = _a.Forend.X < 0.004 && _a.Hammer.X < M590Action.TripsLock && !_a.LeverPressed;
                _actionLockZone.IsInteractable = lockedCocked;

                // Pas de surbrillance quand l'arme est prête à tirer sans incident : le déverrouillage reste cliquable,
                // mais le halo ne signale que les cas où il faut vraiment y passer (chambre vide ou douille, incident).
                bool readyToFire = _a.Chamber == Chamber.Live && ActiveMalfunction == MalfunctionType.None;
                bool glow = lockedCocked && !readyToFire;
                _actionLockZone.GlowThroughReceiver = glow;
                // Halo coupé : il n'est plus rafraîchi, on l'éteint
                if (!glow && Cutaway != null)
                    for (int i = 0; i < _actionLockZone.Parts.Count; i++)
                        Cutaway.SetThroughReceiverGlow(_actionLockZone.Parts[i], false, Color.clear);
            }

            if (_loadPortZone != null)
            {
                _loadPortZone.IsInteractable = !TubeJam && (TubeLoadable || _a.ElevatorTakes);
                _loadPortZone.Label = TubeLoadable
                    ? $"Fenêtre de chargement ({_a.Tube.Count}/7) — Glissez-y une cartouche libre"
                    : _a.ElevatorTakes ? "Fenêtre d'éjection — Glissez-y une cartouche libre pour la poser sur l'élévateur"
                    : _a.TubeTakes ? "Pompe ouverte — le tube est fermé" : "Magasin plein (7/7)";
            }

            bool doubleFed = _a.IsDoubleFed;
            if (_jammedShellZone != null)
            {
                _jammedShellZone.IsInteractable = _stovepipeActive || doubleFed;
                _jammedShellZone.Label = _stovepipeActive
                    ? "Douille cal. 12 en cheminée (Glisser hors de la fenêtre !)"
                    : "Cartouche restée dans la chambre (Glisser vers l'ARRIÈRE pour la retirer)";
            }
            if (_liftShellZone != null)
            {
                _liftShellZone.IsInteractable = doubleFed && _a.LiftedBackToTube;
                _liftShellZone.Label = "Cartouche sur l'élévateur (Glisser vers l'AVANT pour la repousser dans le tube)";
            }
            if (_wedgedShellZone != null)
            {
                _wedgedShellZone.IsInteractable = WedgedUnderElevator;
                _wedgedShellZone.Label = "Cartouche sous l'élévateur (Glisser vers l'AVANT dans le tube ou vers le BAS !)";
            }
        }

        protected override void UpdateMalfunctionState(float dt)
        {
            if (_a == null || _a.Breech == null) return;

            // Pompage incomplet : la pompe est revenue en avant sans avoir atteint le point de libération de l'arrêtoir
            if (_a.Forend.X > 0.025)
            {
                _pumpStrokeActive = true;
                if ((float)_a.Forend.X > _pumpStrokePeakX) _pumpStrokePeakX = (float)_a.Forend.X;
            }
            else if (_pumpStrokeActive && _a.Forend.X < 0.003)
            {
                bool shortStroked = _pumpStrokePeakX < (float)M590Action.ReleaseAt - 0.002f
                                    && _a.Chamber == Chamber.Empty
                                    && _a.Tube.Count > 0
                                    && ActiveMalfunction == MalfunctionType.None;
                _pumpStrokeActive = false;
                _pumpStrokePeakX = 0f;
                if (shortStroked)
                {
                    ReportMalfunction(
                        MalfunctionType.ShortStroke,
                        "POMPAGE INCOMPLET (Chambre vide !)",
                        "Pompe pas tirée jusqu'en butée ! Déverrouillez le levier (ou percutez) puis pompez À FOND",
                        lowerRisk: false);
                }
            }

            // Double alimentation née du geste du joueur : une cartouche est restée dans la chambre et la pompe,
            // ramenée à fond, en a fait lâcher une autre sur l'élévateur
            if (_a.IsDoubleFed && (ActiveMalfunction == MalfunctionType.None || ActiveMalfunction == MalfunctionType.ShortStroke))
                ReportDoubleFeed(lowerRisk: false);

            // Résolution des incidents par les gestes du joueur
            if (ActiveMalfunction == MalfunctionType.Dud)
            {
                bool stillDud = _a.Chamber == Chamber.Live && _a.KindAt(0) == RoundKind.Dud;
                if (!stillDud && !_a.Breech.CaseOnBolt)
                    ClearReportedMalfunction("Cartouche défectueuse éjectée !");
            }
            else if (ActiveMalfunction == MalfunctionType.Stovepipe)
            {
                if (_stovepipeActive && _a.Bolt.X <= StovepipeBoltMin + 0.003)
                    _stovepipeSettled = true;

                if (!_stovepipeActive)
                {
                    ClearReportedMalfunction("Cheminée résolue !");
                }
                else if (_stovepipeSettled && _a.Bolt.X >= 0.072)
                {
                    // Pompe ramenée franchement au-delà de la fenêtre : la douille pincée tombe
                    ClearStovepipeVisual(Vector3.zero);
                }
            }
            else if (ActiveMalfunction == MalfunctionType.ShortStroke)
            {
                if (_a.Chamber == Chamber.Live)
                    ClearReportedMalfunction("Pompage complet — cartouche chambrée !");
                else
                {
                    bool lockedCocked = _a.Forend.X < 0.004 && _a.Hammer.X < M590Action.TripsLock && !_a.LeverPressed;
                    IncidentHint = lockedCocked
                        ? "Étape 1/2 : Cliquez sur le levier de déverrouillage derrière le pontet"
                        : "Étape 2/2 : Tirez la pompe À FOND en arrière (92 mm) puis refermez";
                }
            }
            else if (ActiveMalfunction == MalfunctionType.DoubleFeed)
            {
                if (!_a.IsDoubleFed)
                    ClearReportedMalfunction("Double alimentation résolue — pompe libérée !");
                else
                    IncidentHint = DoubleFeedHint();
            }
            else if (ActiveMalfunction == MalfunctionType.TubeDoubleFeed)
            {
                if (!TubeJam)
                    ClearReportedMalfunction("Double alimentation résolue !");
                else
                    IncidentHint = TubeJamHint();
            }
        }

        protected override void CollectFixHighlightParts(List<Transform> targets)
        {
            if (_a == null) return;
            switch (ActiveMalfunction)
            {
                case MalfunctionType.ShortStroke:
                    bool lockedCocked = _a.Forend.X < 0.004 && _a.Hammer.X < M590Action.TripsLock && !_a.LeverPressed;
                    if (lockedCocked && _lever != null && _lever.T)
                        targets.Add(_lever.T);
                    else if (_pumpZone != null)
                        targets.AddRange(_pumpZone.Parts);
                    break;

                case MalfunctionType.Dud:
                    bool dudLocked = _a.Forend.X < 0.004 && _a.Hammer.X < M590Action.TripsLock && !_a.LeverPressed;
                    if (dudLocked && _trigger != null && _trigger.T)
                        targets.Add(_trigger.T);
                    else if (_pumpZone != null)
                        targets.AddRange(_pumpZone.Parts);
                    break;

                case MalfunctionType.Stovepipe:
                    for (int i = 0; i < _shell.Length; i++) if (_shell[i].T) targets.Add(_shell[i].T);
                    if (_pumpZone != null) targets.AddRange(_pumpZone.Parts);
                    break;

                case MalfunctionType.DoubleFeed:
                    for (int i = 0; i < _shell.Length; i++) if (_shell[i].T) targets.Add(_shell[i].T);
                    if (_a.LiftedBackToTube && _liftShell) targets.Add(_liftShell.transform);
                    else if (!_a.LiftedBackToTube && _pumpZone != null) targets.AddRange(_pumpZone.Parts);
                    break;

                case MalfunctionType.TubeDoubleFeed:
                    if (_wedgedTubeShell) targets.Add(_wedgedTubeShell.transform);
                    break;
            }
        }

        protected override void PoseRig(float dt)
        {
            if (_a == null) return;
            float s = (float)_a.Forend.X;
            float b = (float)_a.Bolt.X;

            for (int i = 0; i < _slide.Length; i++) SetPose(_slide[i], _slide[i].Pos + Back * s, _slide[i].Rot);
            if (Cutaway != null && _slide != null && !Mathf.Approximately(_lastPumpSlotHeightMm, _pumpSlotHeightMm))
            {
                _lastPumpSlotHeightMm = _pumpSlotHeightMm;
                Vector4 pumpWin = PumpSlotWindow();
                for (int i = 0; i < _slide.Length; i++)
                    if (_slide[i] != null) Cutaway.SetPartWindow(_slide[i].T, pumpWin);
            }
            for (int i = 0; i < _bolt.Length; i++) SetPose(_bolt[i], _bolt[i].Pos + Back * b, _bolt[i].Rot);

            if (_lock != null) SetPose(_lock, _lock.Pos + Back * b, Quaternion.AngleAxis((float)_a.BoltLockDeg, Vector3.right) * _lock.Rot);

            float hdeg = (float)_a.HammerDeg;
            _struck = s < 0.0004f && hdeg > 88f ? Mathf.Clamp01((hdeg - 88f) / 3f) * 0.0015f : 0f;
            if (_firingPin != null) SetPose(_firingPin, _firingPin.Pos + Back * b - Back * _struck, _firingPin.Rot);
            if (_fpCollar != null) SetPose(_fpCollar, _fpCollar.Pos + Back * b - Back * _struck, _fpCollar.Rot);
            _fpSpringMesh?.SetEnds(_struck, 0f);

            var hq = Quaternion.AngleAxis(hdeg, Vector3.right);
            if (_hammer != null) SetPose(_hammer, _hammer.Pos, hq * _hammer.Rot);
            if (_guide != null && _hammer != null)
            {
                Vector3 pin = _hammer.Pos + hq * (_guide.Pos - _hammer.Pos);
                float d = Vector3.SignedAngle(new Vector3(0, _guide.Pos.y - StrutRear.y, _guide.Pos.z - StrutRear.z), new Vector3(0, pin.y - StrutRear.y, pin.z - StrutRear.z), Vector3.right);
                SetPose(_guide, pin, Quaternion.AngleAxis(d, Vector3.right) * _guide.Rot);
                float fwd = pin.z - _guide.Pos.z;
                if (_plunger != null) SetPose(_plunger, _plunger.Pos + Vector3.forward * fwd, _plunger.Rot);
                _mainspringMesh?.SetEnds(0f, fwd);
            }

            float td = (float)(_a.TriggerShoe.X / M590Action.TriggerTravel * 8.75);
            var tq = Quaternion.AngleAxis(td, Vector3.right);
            if (_trigger != null) SetPose(_trigger, _trigger.Pos, tq * _trigger.Rot);
            if (_tstop != null) SetPose(_tstop, TrigPin + tq * (_tstop.Pos - TrigPin), tq * _tstop.Rot);
            if (_disc != null) SetPose(_disc, _disc.Pos + Back * (0.00012f * td), _disc.Rot);
            if (_conn != null) SetPose(_conn, _conn.Pos + Vector3.up * (Mathf.Sin(td * Mathf.Deg2Rad) * 0.0317f), _conn.Rot);

            float sd = _a.Disconnected ? 0f : LerpTbl(TrigDeg, SearDeg, td);
            if (_sear != null) SetPose(_sear, _sear.Pos, Quaternion.AngleAxis(sd, Vector3.right) * _sear.Rot);

            float lv = Mathf.Max((float)_a.LockLeverDeg, _leverHoldTimer > 0f ? 6f : 0f);
            if (_lever != null) SetPose(_lever, _lever.Pos, Quaternion.AngleAxis(lv, Vector3.right) * _lever.Rot);

            if (_trigSpringMesh != null)
            {
                Vector3 c2 = TrigPin + tq * (TriggerSpringFace - TrigPin);
                _trigSpringMesh.SetEnds(0f, c2.z - TriggerSpringFace.z);
            }
            _searTorsion?.Twist(sd);
            _leverTorsion?.Twist(lv);

            if (_elev != null) SetPose(_elev, _elev.Pos, Quaternion.AngleAxis((float)_a.ElevatorDeg, Vector3.right) * _elev.Rot);

            _safeT = Mathf.MoveTowards(_safeT, _a.Safe ? 0f : 1f, 12f * Time.deltaTime);
            for (int i = 0; i < _safety.Length; i++) SetPose(_safety[i], _safety[i].Pos + ToFire * _safeT, _safety[i].Rot);
            float down = LerpTbl(DetentT, DetentDown, _safeT * 7.5f) * 0.001f;
            if (_detentBall != null) SetPose(_detentBall, _detentBall.Pos - DetentAxis * down, _detentBall.Rot);
            _detentSpringMesh?.SetEnds(0f, -down);

            float ride = 0f;
            var br = _a.Breech;
            if (_a.Chamber != Chamber.Empty && !br.CaseOnBolt && b > M590Action.ExtractAt && b < M590Action.ChamberAt)
                ride = ClawRide * Mathf.Clamp01((float)((M590Action.ChamberAt - b) / (M590Action.ChamberAt - M590Action.ExtractAt)));
            PoseClaw(_exRH, PinRH, ride, b);
            PoseClaw(_exLH, PinLH, -ride, b);
            float press = ExtractorSpringArm * Mathf.Sin(ride * Mathf.Deg2Rad);
            _exSpringRH?.SetEnds(0f, -press);
            _exSpringLH?.SetEnds(0f, -press);

            StepLetBack(dt);
            StepHull(dt);
            StepStack(Time.deltaTime);
            PoseTube();
            PoseLooseRounds();
            PoseChamberShell(b);
            PoseLiftShell(Time.deltaTime);
            PoseWedgedTubeShell();
        }

        // Cartouche sortie de outOfTube mètres sous l'élévateur, dans l'axe du tube, culot en arrière. L'ogive reste
        // dans le tube : elle ne peut que piquer du culot de quelques degrés à mesure qu'elle sort, jusqu'à ce que son
        // bourrelet accroche le dessous de l'élévateur.
        static void WedgedShellPose(float outOfTube, out Vector3 pos, out Quaternion rot)
        {
            float f = Mathf.InverseLerp((float)M590Action.UnderOutMin, (float)M590Action.UnderOutMax, outOfTube);
            pos = TubeHead + Back * outOfTube + Vector3.down * (0.0015f * f);
            rot = Quaternion.AngleAxis(-3f * f, Vector3.right);
        }

        void PoseWedgedTubeShell()
        {
            if (!_wedgedTubeShell) return;
            bool on = TubeJam;
            if (_wedgedTubeShell.activeSelf != on) _wedgedTubeShell.SetActive(on);
            if (!on) return;

            WedgedShellPose((float)_a.UnderOut, out Vector3 p, out Quaternion r);
            _wedgedTubeShell.transform.localPosition = p + JamDragOffsetFor(_wedgedShellZone);
            _wedgedTubeShell.transform.localRotation = r;
        }

        // Cartouche posée sur l'élévateur : elle le suit dans sa course. Elle a son propre visuel, celle de la
        // chambre pouvant être présente en même temps (double alimentation, douille encore sur la tête de culasse).
        void PoseLiftShell(float dt)
        {
            if (!_liftShell) return;
            var br = _a.Breech;

            // Une cartouche pas assez engagée dans la chambre vient de redescendre avec l'élévateur : elle part de là où elle était
            if (_a.FellBack != _seenFellBack)
            {
                _seenFellBack = _a.FellBack;
                _fallBack = 0f;
                _fallFromPos = _lastFedPos;
                _fallFromRot = _lastFedRot;
            }

            bool on = br.OnLifter;
            if (_liftShell.activeSelf != on) _liftShell.SetActive(on);
            if (!on)
            {
                _fallBack = -1f;
                return;
            }

            float deg = Mathf.Abs((float)_a.ElevatorDeg);
            ShellAt(LiftedHeadMm, LerpTbl(LiftDeg, LiftHeadZ, deg), LerpTbl(LiftDeg, LiftPitch, deg), out Vector3 at, out Quaternion rot);
            if (_letBack >= 0f)
            {
                // Lâchée par l'arrêtoir : elle sort du tube dans son axe puis se pose sur l'élévateur
                float u = Mathf.Clamp01(_letBack / LetBackTime);
                float x = u * u;
                float drop = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, x));
                Vector3 along = Vector3.Lerp(TubeHead, at, x);
                along.y = Mathf.Lerp(TubeHead.y, at.y, drop);
                at = along;
                rot = Quaternion.Slerp(Quaternion.identity, rot, drop);
            }
            if (_fallBack >= 0f)
            {
                _fallBack += dt / Mathf.Max(0.02f, _fallBackTime);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_fallBack));
                at = Vector3.Lerp(_fallFromPos, at, e);
                rot = Quaternion.Slerp(_fallFromRot, rot, e);
                if (_fallBack >= 1f) _fallBack = -1f;
            }

            // Repoussée à la main vers le tube : elle se met dans son axe en y entrant
            float push = JamDragOffsetFor(_liftShellZone).z;
            if (push > 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, push / 0.02f);
                at.y = Mathf.Lerp(at.y, TubeHead.y, k);
                rot = Quaternion.Slerp(rot, Quaternion.identity, k);
                at += Vector3.forward * push;
            }
            _liftShell.transform.localPosition = at;
            _liftShell.transform.localRotation = rot;
        }

        void PoseClaw(PartRest p, Vector3 pin, float deg, float b)
        {
            if (p == null) return;
            var q = Quaternion.AngleAxis(deg, Vector3.up);
            Vector3 at = pin + Back * b;
            Vector3 pos = p.Pos + Back * b;
            SetPose(p, at + q * (pos - at), q * p.Rot);
        }

        void StepLetBack(float dt)
        {
            bool on = _a.Breech.OnLifter;
            int n = _a.Tube.Count;
            if (on && !_wasOnLift && _lastTube >= 0 && n == _lastTube - 1) _letBack = 0f;
            else if (_letBack >= 0f)
            {
                _letBack += dt;
                if (_letBack > LetBackTime || !on) _letBack = -1f;
            }
            if (_lastTube >= 0 && n == _lastTube + 1)
            {
                if (_suppressLoadPush) _loadPush = -1f;
                else _loadPush = _loadPushSeed;
                _suppressLoadPush = false;
                _loadPushSeed = 0f;
            }
            else if (_loadPush >= 0f)
            {
                _loadPush += dt;
                if (_loadPush > LoadPushTime) _loadPush = -1f;
            }
            _wasOnLift = on;
            _lastTube = n;
        }

        const float LoadPushTime = 0.11f;   // glissade de la pile quand une cartouche entre dans le tube
        float _loadPushSeed;                // avance déjà prise par une cartouche repoussée à la main

        // La cartouche sortie sous l'élévateur a encore son ogive dans le tube : elle y tient la pile en avant de ce
        // qu'il en reste dedans. Sortie par le bas, le ressort ramène la pile contre l'arrêtoir.
        void StepStack(float dt)
        {
            bool under = TubeJam;
            float target = 0f;
            if (under)
            {
                float outNow = (float)_a.UnderOut - Mathf.Max(0f, JamDragOffsetFor(_wedgedShellZone).z);
                target = 1f - Mathf.Clamp01(outNow / Pitch);
            }
            // Tant qu'elle est là, la pile la suit ; une fois sortie par le bas, la pile revient en glissant
            _stackExtra = under ? target : Mathf.MoveTowards(_stackExtra, 0f, dt / 0.05f);
        }

        float StackBehind
        {
            get
            {
                float b = _letBack < 0f ? 0f : 1f - Mathf.Clamp01(_letBack / LetBackTime) * Mathf.Clamp01(_letBack / LetBackTime);
                if (_loadPush >= 0f)
                {
                    float u = Mathf.Clamp01(_loadPush / LoadPushTime);
                    b -= (1f - Mathf.SmoothStep(0f, 1f, u));
                }
                return b;
            }
        }

        void PoseTube()
        {
            int n = _a.Tube.Count;
            // Une cartouche en cours de poussée repousse la pile (et le transporteur) devant son ogive
            float behind = StackBehind + (TubeInserting ? _tubePushU : 0f) + _stackExtra;
            // Celle de l'élévateur repoussée à la main : son ogive atteint l'entrée du tube puis pousse la pile
            float liftPush = JamDragOffsetFor(_liftShellZone).z;
            if (liftPush > 0f) behind += Mathf.Max(0f, liftPush - (float)M590Action.UnderOutMin) / Pitch;
            if (_tubeShells != null)
            {
                for (int i = 0; i < _tubeShells.Length; i++)
                {
                    var t = _tubeShells[i];
                    if (!t) continue;
                    bool on = i < n;
                    if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                    if (on)
                    {
                        t.localPosition = TubeHead + Vector3.forward * (Pitch * (i + behind));
                        t.localRotation = Quaternion.identity;
                    }
                }
            }

            if (_follower != null)
            {
                float nb = n + behind;
                float rearNow = nb > 0f ? -15.8f + nb * 64.7f + 0.8f : -11f;
                if (nb > 0f && nb < 1f) rearNow = Mathf.Lerp(-11f, -15.8f + 64.7f + 0.8f, nb);
                float dz = (rearNow - 437.9f) * 0.001f;
                SetPose(_follower, _follower.Pos + Vector3.forward * dz, _follower.Rot);
                _magSpringMesh?.SetEnds(dz, 0f);
            }
        }

        // Cartouche de la chambre : en cours d'alimentation, chambrée, tenue par l'extracteur sur la tête de culasse,
        // ou douille en cheminée. Celle de l'élévateur a son propre visuel (PoseLiftShell).
        void PoseChamberShell(float b)
        {
            if (_shell.Length == 0) return;
            var br = _a.Breech;
            bool fed = br.Feeding;
            bool onFace = br.CaseOnBolt || _ejecting;
            bool show = _stovepipeActive || fed || onFace || _a.Chamber != Chamber.Empty;
            for (int i = 0; i < _shellR.Length; i++)
                if (_shellR[i].enabled != show) _shellR[i].enabled = show;
            if (!show) return;

            Vector3 at;
            Quaternion rot;
            float bmm = b * 1000f;
            if (_stovepipeActive)
            {
                at = Head + Back * b + new Vector3(0.012f, 0.004f, 0f) + JamDragOffsetFor(_jammedShellZone);
                rot = Quaternion.AngleAxis(58f, Vector3.up) * Quaternion.AngleAxis(-35f, Vector3.right);
            }
            else if (onFace)
            {
                HullPose(bmm, HullTurn(bmm), out at, out rot);
            }
            else if (fed)
            {
                FedShellPose(bmm, out at, out rot);
                // Retenues pour la suite : retombée sur l'élévateur, ou sortie à la main
                _lastFedPos = at;
                _lastFedRot = rot;
                at += JamDragOffsetFor(_jammedShellZone);
            }
            else
            {
                at = Head;
                rot = Quaternion.identity;
            }
            for (int i = 0; i < _shell.Length; i++)
                SetPose(_shell[i], at + rot * (_shell[i].Pos - Head), rot * _shell[i].Rot);
        }

        // Recul de culasse (m) auquel sa tête touche le culot de la cartouche en cours d'alimentation
        float FedBoltPlace()
        {
            return (float)(M590Action.StripAt + (M590Action.ChamberAt - M590Action.StripAt) * _a.Breech.FeedT);
        }

        // Cartouche poussée vers la chambre, là où la culasse l'a menée : elle ne revient pas avec elle, l'extracteur
        // ne prend le bourrelet qu'en fin de course. boltMm : recul actuel de la culasse.
        // Au départ, le culot quitte l'élévateur et la cartouche s'aligne sur la chambre en quelques millimètres de course,
        // sans à-coup même en pompant lentement. Lâchée par la culasse, elle pique du culot jusqu'à reposer sur
        // l'élévateur s'il est encore relevé, sinon jusqu'à se coincer dans la chambre (d'autant moins qu'elle y est
        // engagée profond).
        void FedShellPose(float boltMm, out Vector3 at, out Quaternion rot)
        {
            float fedBmm = FedBoltPlace() * 1000f;
            ShellAt(ChamberMouthMm - fedBmm, LerpTbl(FeedB, FeedHeadZ, fedBmm), LerpTbl(FeedB, FeedPitch, fedBmm), out at, out rot);
            float top = FeedB[FeedB.Length - 1];
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((top - fedBmm) / Mathf.Max(0.5f, _stripSettleMm)));
            if (u < 1f)
            {
                ShellAt(ChamberMouthMm - fedBmm, LiftHeadZ[0], LiftPitch[0], out var p0, out var r0);
                at = Vector3.Lerp(p0, at, u);
                rot = Quaternion.Slerp(r0, rot, u);
            }

            // La culasse a reculé : plus rien ne tient le culot à hauteur
            float letGo = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((boltMm - fedBmm) / BoltLetGoMm));
            if (letGo <= 0f || fedBmm < 1f) return;

            float headZ = at.y * 1000f;                                              // hauteur du culot (mm)
            float inChamber = Mathf.Max(0.3f, (float)_a.InChamber * 1000f);          // longueur engagée dans la chambre (mm)
            float elevDeg = Mathf.Abs((float)_a.ElevatorDeg);
            // Appui sur l'élévateur : le culot ne descend pas sous la place qu'il y aurait
            float rest = Mathf.Asin(Mathf.Clamp01((headZ - LerpTbl(LiftDeg, LiftHeadZ, elevDeg)) / fedBmm)) * Mathf.Rad2Deg;
            // Coincement dans la chambre : le jeu de l'étui sur la longueur engagée
            float bind = Mathf.Atan2(Mathf.Max(0.05f, _chamberClearanceMm), inChamber) * Mathf.Rad2Deg;
            float droop = Mathf.Min(rest, bind) * letGo;
            if (droop <= 0.01f) return;

            // Elle pivote sur l'entrée de la chambre : ogive tenue, culot vers le bas
            Vector3 mouth = B(ChamberMouthMm, 0f, 0f);
            Quaternion q = Quaternion.AngleAxis(-droop, Vector3.right);
            at = mouth + q * (at - mouth);
            rot = q * rot;
        }

        static void ShellAt(float x, float z, float pitch, out Vector3 pos, out Quaternion rot)
        {
            rot = Quaternion.AngleAxis(-pitch, Vector3.right);
            pos = B(x, 0, z);
        }

        static float HullTurn(float bmm)
        {
            float u = (bmm - EjectorMeets) / EjectorArm;
            if (u <= 0f) return 0f;
            float need = Mathf.Asin(Mathf.Min(1f, u)) * Mathf.Rad2Deg;
            return Mathf.Min(need, LerpTbl(HullWallMm, HullWallDeg, bmm));
        }

        static void HullPose(float bmm, float turn, out Vector3 pos, out Quaternion rot)
        {
            Vector3 head = Head + Back * (bmm * 0.001f);
            Vector3 claw = B(-15.2f - bmm, -10.4f, 1.7f);
            rot = Quaternion.AngleAxis(turn, HullAxis);
            pos = claw + rot * (head - claw);
        }

        GameObject CloneShellVisual(bool live)
        {
            var rootGo = new GameObject(live ? "Ejected_12ga_Live" : "Ejected_12ga_Hull");
            for (int i = 0; i < _shell.Length; i++)
            {
                var srcF = _shell[i].T.GetComponent<MeshFilter>();
                var srcR = _shell[i].T.GetComponent<MeshRenderer>();
                if (!srcF || !srcF.sharedMesh || !srcR) continue;
                var partGo = new GameObject(_shell[i].T.name);
                partGo.transform.SetParent(rootGo.transform, false);
                partGo.transform.localPosition = _shell[i].Pos - Head;
                partGo.transform.localRotation = _shell[i].Rot;
                partGo.AddComponent<MeshFilter>().sharedMesh = srcF.sharedMesh;
                partGo.AddComponent<MeshRenderer>().sharedMaterials = srcR.sharedMaterials;
            }
            return rootGo;
        }

        protected override void SpawnEjectedVisual(bool live)
        {
            if (_shell.Length == 0 || _stovepipeActive) return;
            if (_ejecting) ReleaseHull();
            if (_sillHull) LetFlyHull();
            _ejecting = true;
            _ejLive = live;
            _ejMax = (float)_a.Bolt.X * 1000f;
            _ejV = Mathf.Max(0f, (float)_a.Bolt.V);
            StepHull(0f);
        }

        void StepHull(float dt)
        {
            if (_sillHull) { StepExitHull(dt); return; }
            if (!_ejecting) return;
            float bmm = (float)_a.Bolt.X * 1000f;
            bool slipped = HullTurn(bmm) >= RimSlips - 1e-3f || bmm >= (float)M590Action.BoltStroke * 1000f - 0.05f;
            bool back = bmm < _ejMax - 0.3f || _a.Breech.OnLifter || _a.Breech.Feeding;
            _ejMax = Mathf.Max(_ejMax, bmm);
            if (!back) _ejV = Mathf.Max(0f, (float)_a.Bolt.V);
            if (slipped || back) ReleaseHull();
        }

        void ReleaseHull()
        {
            _ejecting = false;
            float now = Mathf.Min((float)_a.Bolt.X * 1000f, _ejMax);
            float bmm = now;
            float turn = HullTurn(bmm);
            float slipAt = EjectorMeets + EjectorArm * Mathf.Sin(RimSlips * Mathf.Deg2Rad);
            float late = 0f;
            if (turn >= RimSlips - 1e-3f && now > slipAt)
            {
                bmm = slipAt;
                turn = RimSlips;
                late = now - slipAt;
            }
            HullPose(bmm, turn, out var pos, out var rot);
            _sillHull = CloneShellVisual(_ejLive);
            _sillHull.transform.SetPositionAndRotation(transform.TransformPoint(pos), transform.rotation * rot);
            for (int i = 0; i < _shellR.Length; i++) _shellR[i].enabled = false;

            _flyV = Mathf.Max(ExitMinSpeed, _ejV);
            _flyBmm = bmm;
            _flyTurn0 = turn;
            _flyS = 0f;
            if (turn >= RimSlips - 1e-3f)
            {
                BeginExitHull(bmm, turn);
                _flyS = late;
            }
            StepExitHull(0f);
        }

        void BeginExitHull(float bmm, float turn)
        {
            HullPose(bmm, turn, out _flyPos0, out _flyRot0);
            _flyCom0 = _flyPos0 + _flyRot0 * (Vector3.forward * HullCom);
            Vector3 claw = B(-15.2f - bmm, -10.4f, 1.7f);
            float spin = 1f / (EjectorArm * 0.001f * Mathf.Max(0.2f, Mathf.Cos(turn * Mathf.Deg2Rad)));
            Vector3 way = Back + Vector3.Cross(HullAxis * spin, _flyCom0 - claw);
            _flyWay = new Vector3(way.x, 0f, way.z);
            _flyYaw = HullAxis.y * spin;
            _flyTurn0 = -1f;
        }

        void StepExitHull(float dt)
        {
            if (!_sillHull) return;
            _flyS += _flyV * 1000f * dt;
            Vector3 pos;
            Quaternion rot;
            if (_flyTurn0 >= 0f)
            {
                float u0 = EjectorMeets + EjectorArm * Mathf.Sin(_flyTurn0 * Mathf.Deg2Rad);
                float u = u0 + _flyS;
                float turn = Mathf.Min(RimSlips, Mathf.Asin(Mathf.Clamp01((u - EjectorMeets) / EjectorArm)) * Mathf.Rad2Deg);
                HullPose(_flyBmm, turn, out pos, out rot);
                if (turn >= RimSlips - 1e-3f) { BeginExitHull(_flyBmm, RimSlips); _flyS = 0f; }
            }
            else
            {
                float sm = Mathf.Min(_flyS, ExitOut);
                rot = Quaternion.AngleAxis(_flyYaw * sm * 0.001f * Mathf.Rad2Deg, Vector3.up) * _flyRot0;
                float lev = _ejLive ? LerpTbl(LevelMmLive, LevelLive, sm) : LerpTbl(LevelMmFired, LevelFired, sm);
                Vector3 nose = rot * Vector3.forward;
                rot = Quaternion.AngleAxis(lev, Vector3.Cross(Vector3.up, nose).normalized) * rot;
                float push = _ejLive ? 0f : LerpTbl(PushMmFired, PushFired, sm) * 0.001f;
                Vector3 com = _flyCom0 + _flyWay * (sm * 0.001f) + Vector3.forward * push;
                pos = com - rot * (Vector3.forward * HullCom);
            }
            _sillHull.transform.SetPositionAndRotation(transform.TransformPoint(pos), transform.rotation * rot);
            if (_flyTurn0 < 0f && _flyS >= ExitOut) LetFlyHull();
        }

        void LetFlyHull()
        {
            var go = _sillHull;
            _sillHull = null;
            if (!go) return;
            if (_flyTurn0 >= 0f) BeginExitHull(_flyBmm, RimSlips);
            Vector3 localPos = transform.InverseTransformPoint(go.transform.position);
            Quaternion localRot = Quaternion.Inverse(transform.rotation) * go.transform.rotation;
            Vector3 localVel = _flyWay * _flyV;
            Vector3 localSpin = Vector3.up * (_flyYaw * _flyV);
            SpawnFlyingCase(go, localPos, localRot, localVel, localSpin, Vector3.forward * HullCom, _ejLive);
        }

        static float LerpTbl(float[] xs, float[] ys, float x)
        {
            if (x <= xs[0]) return ys[0];
            int n = xs.Length;
            if (x >= xs[n - 1]) return ys[n - 1];
            int i = 1;
            while (xs[i] < x) i++;
            return Mathf.Lerp(ys[i - 1], ys[i], (x - xs[i - 1]) / (xs[i] - xs[i - 1]));
        }
    }
}

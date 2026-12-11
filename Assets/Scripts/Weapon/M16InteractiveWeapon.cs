using System;
using System.Collections.Generic;
using Lockwork.M16A3;
using Lockwork.Sim;
using UnityEngine;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// M16A3 (sûreté / coup par coup / rafale libre) et M16A2 (rafale de 3) interactifs, pilotés par le M16Action de Lockwork.
    /// Le cache-poussière ne se referme jamais seul (risque passif tant qu'il est ouvert), le chargeur se pousse ou se tape
    /// sous culasse fermée et les incidents se dégagent à la main dans la chambre écorchée.
    /// </summary>
    public sealed class M16InteractiveWeapon : RackRunWeapon
    {
        // Tir automatique, 30 coups : risque par tir faible, sinon il s'enraye à chaque chargeur.
        public M16InteractiveWeapon() : base(MalfunctionSettings.WithRisk(0.0018f, 0.13f)) { }

        public bool IsA2;

        // Bande de coupe du cache-poussière ouvert : montre le haut du chargeur sans faire disparaître tout le clapet.
        [Header("Cache-poussière : bande de coupe")]
        [Tooltip("Largeur (mm) de la bande invisible verticale découpée dans le cache-poussière ouvert (79 mm = toute la largeur du clapet).")]
        [SerializeField, Range(10f, 64f)] private float _dustCoverSlotWidthMm = 36f;

        [Header("Aide au clic : arrêtoir / verrou de chargeur")]
        [Tooltip("Rayon de marge (px) du bouton favorisé (arrêtoir si chargeur garni, verrou de chargeur si chargeur vide).")]
        [SerializeField, Range(4f, 28f)] private float _favoredButtonPickRadiusPx = 14f;
        [Tooltip("Rayon de marge (px) de l'autre bouton lorsqu'ils sont tous les deux actifs.")]
        [SerializeField, Range(2f, 24f)] private float _otherButtonPickRadiusPx = 10f;
        [Tooltip("Avance (px) donnée au bouton favorisé à la jonction entre les deux.")]
        [SerializeField, Range(0f, 10f)] private float _favoredButtonBiasPx = 3f;

        [Header("Finition du porte-culasse")]
        [Tooltip("Porte-culasse et culasse en acier phosphaté : gris mat, plus clair et moins réfléchissant que la carcasse " +
                 "en aluminium anodisé noir. On voit d'un coup d'œil si la culasse est ouverte.")]
        [SerializeField] private bool _phosphateBoltCarrier = true;
        [Tooltip("Éclaircissement de la couleur de base du groupe culasse (multiplicateur linéaire, 1 = texture d'origine).")]
        [SerializeField, Range(1f, 3f)] private float _phosphateBrightness = 1.7f;
        [Tooltip("Teinte du phosphate (gris légèrement chaud).")]
        [SerializeField] private Color _phosphateHue = new Color(0.98f, 0.97f, 0.93f, 1f);
        [Tooltip("Part métallique du phosphate : bas = revêtement mat, qui renvoie la lumière comme une surface grise et non comme un miroir.")]
        [SerializeField, Range(0f, 1f)] private float _phosphateMetallic = 0.3f;
        [Tooltip("Brillant du phosphate (la carcasse anodisée reste plus satinée).")]
        [SerializeField, Range(0f, 1f)] private float _phosphateSmoothness = 0.42f;

        [Header("Cache-poussière : ouverture à la main")]
        [Tooltip("Vitesse (°/s) à laquelle le doigt accompagne le clapet jusqu'en position ouverte (184,5°). 600 = environ 0,3 s.")]
        [SerializeField, Range(90f, 3000f)] private float _coverOpenSpeedDeg = 600f;

        const float DustCoverSlotCenterZ = -0.044f;
        const float DustCoverSlotYMin = -0.045f;
        const float DustCoverSlotYMax = 0.005f;
        const float DustCoverOpenCutDeg = 90f;

        M16Action _a;
        M16Lower _lower;
        bool _coverCutSynced;
        bool _coverCutActive;
        float _lastDustCoverSlotWidthMm = -1f;

        PartRest[] _carrier, _bolt, _buffer, _handle, _hammer, _trigger, _cover, _magCatch, _assist, _autoSear, _burstCam;
        PartRest _firingPin, _spring, _selector, _catch, _round, _latch, _catchSpring, _ejector, _assistSpring, _catchPlunger;
        PartRest _mag, _magFollower, _magSpring;
        Transform[] _magRounds;

        LinearSpringMesh _actionSpringMesh, _assistSpringMesh, _magCatchSpringMesh;
        LinearSpringMesh _ejectorSpringMesh, _boltCatchSpringMesh, _latchSpringMesh;
        TorsionSpringMesh _hammerSpringMesh, _triggerSpringMesh, _autoSearSpringMesh, _portCoverSpringMesh;
        CurvedMagSpringMesh _magSpringCurve;

        MeshRenderer _roundRenderer;
        MeshFilter _roundFilter;
        Mesh _roundMesh;
        Mesh _caseMesh;
        bool _shownSpent;

        // Seconde cartouche visible, coincée dans la chambre pendant une double alimentation
        GameObject _jammedRound2;
        MeshRenderer _jammedRound2R;

        Vector3 _magFollowerRestLocalPos;
        Quaternion _magFollowerRestLocalRot;
        Vector3 _ejectorInBolt;
        Quaternion _boltRestRot;

        float _selDeg = 90f;
        float _catchDeg;
        float _latchDeg;
        float _buttonTravel;
        float _releaseTimer;
        float _magReleaseGuardTimer; // évite un clic accidentel sur le verrou de chargeur juste après l'arrêtoir de culasse
        float _boltCatchGuardTimer;  // et l'inverse, juste après l'éjection du chargeur
        float _assistHoldTimer;
        bool _closingCover;
        bool _openingCover;
        float _coverActionTimer;
        double _coverOpenTarget;   // consigne d'angle du doigt pendant l'ouverture à la main (rad)
        bool _draggingHandle;
        float _handleDragStartX;
        int _prevMagCount = -1;
        float _stackHold;
        int _droppedMagRounds;

        // Glisser du chargeur, résistance sous culasse fermée, tape sur le talon
        bool _magUnseated;
        bool _draggingMag;
        bool _pullingSeatedMag;
        bool _startedPullFromSeated;
        float _magDropNow;         // descente affichée (m) : 0 engagé, 0,007 bloqué sous culasse fermée, 0,019 délogé par le recul, 0,135 sorti
        float _magDragStartDrop;
        ClosedBoltPushTracker _closedBoltPush;
        bool _hitClosedBoltWall;
        const float MagPullUnlatchMeters = 0.012f; // glisser de 12 mm vers le bas décroche le chargeur engagé sans bouton d'éjection

        // Chargeur hors de l'arme : l'ancien tombe hors champ, un plein arrive par le coin bas gauche de la vue
        readonly LooseMagazine _looseMag = new LooseMagazine();
        const int MagCapacity = 30;
        const float SpareMagDelay = 0.25f;  // délai avant l'arrivée du chargeur plein (secondes)
        SpareMagazine _spareMag;            // chargeur plein proposé à chaque fois que celui de l'arme est sorti
        WeaponControlZone _spareMagZone;
        bool _spareUsed;                    // le chargeur de rechange de cette sortie a été mis dans l'arme
        bool _spareHandoff;                 // le glisser du chargeur de rechange se poursuit sur celui de l'arme
        Rect _magRestRect;      // emprise du chargeur engagé, plan latéral de l'arme
        float _magEntryRise;    // hauteur sur la course où le chargeur atteint l'ouverture du puits
        const float MagwellLeaveMargin = 0.006f; // sous l'ouverture, marge avant que le chargeur ne quitte le puits
        float _magRailUpZero;   // course du pointeur au moment où le puits a capté le chargeur
        Vector3 _magRailDeltaZero;
        float _magUnseatedTargetDrop = UnseatedClosedBoltDrop;
        int _heldMagRounds = 30;
        const float MagDropMeters = 0.135f;
        static readonly Vector3 MagSpringRestLocalPos = new Vector3(0f, -0.0574f, 0.0316f);
        const float UnseatedClosedBoltDrop = 0.007f;
        const float UnseatedRecoilDrop = 0.019f;

        // Incidents
        bool _outOfBattery;
        bool _outOfBatterySettled;
        bool _doubleFeedActive;
        int _seenDuds;
        MalfunctionType _pendingDynamic = MalfunctionType.None;
        bool _pendingDynamicArmed;

        // Cartouche coincée tirée à la main hors de la chambre
        bool _draggingJammed;
        Vector3 _jamDragOffset;
        float _nextJamTensionSound;

        WeaponControlZone _boltCatchZone;
        WeaponControlZone _portCoverZone;
        WeaponControlZone _selectorZone;
        WeaponControlZone _magReleaseZone;
        WeaponControlZone _magBodyZone;
        WeaponControlZone _handleZone;
        WeaponControlZone _assistZone;
        WeaponControlZone _jammedRoundZone;

        static readonly Vector3 Back = Vector3.back;
        static readonly Vector3 CoverHinge = new Vector3(0.016711f, -0.006825f, 0f);
        static readonly Vector3 AssistWay = new Vector3(-0.34202f, 0f, 0.939693f);
        static readonly Vector3 MagSeat = new Vector3(0f, -0.039789f, -0.070587f);
        static readonly Vector3 CaseAxis = new Vector3((float)M16Action.CaseAxis[0], (float)M16Action.CaseAxis[1], (float)M16Action.CaseAxis[2]);
        const float RigFiringPinFired = 0.002819f;
        const float LatchReleasedDeg = 8f;
        const float LatchRideDeg = 4.6f;
        const float LatchRecess = 0.0048f;
        const double OutOfBatteryStopX = 0.0095; // 9,5 mm avant la fermeture : tenons de culasse visiblement déverrouillés

        static readonly float[] FeedT = { 0, 0.05f, 0.10f, 0.15f, 0.20f, 0.25f, 0.30f, 0.35f, 0.40f, 0.45f, 0.50f, 0.525f, 0.55f, 0.575f, 0.60f, 0.625f, 0.65f, 0.675f, 0.70f, 0.725f, 0.75f, 1f };
        static readonly float[] FeedHeadY = { -10.58f, -10.5f, -10.5f, -10.5f, -10.5f, -10.5f, -10.0f, -9.6f, -9.6f, -9.6f, -9.6f, -9.6f, -7.6f, -6.0f, -5.9f, -5.7f, -5.2f, -2.8f, -1.4f, -0.6f, 0f, 0f };
        static readonly float[] FeedTiltDeg = { 0, 1.5f, 3.5f, 6.5f, 8.5f, 9.5f, 10.5f, 11.5f, 11.5f, 12.0f, 12.5f, 12.5f, 11.5f, 9.6f, 9.0f, 9.0f, 8.6f, 4.9f, 2.6f, 1.2f, 0, 0 };
        static readonly float[] CatchDegTbl = { 0, 2, 4, 6, 8, 9, 10 };
        static readonly float[] PlungerMmTbl = { 0, 0.2f, 0.4f, 0.6f, 0.82f, 0.96f, 1.08f };
        static readonly float[] RideHammerA3 = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15, 16, 18 };
        static readonly float[] RideTriggerA3 = { 0, 0.2f, 0.3f, 0.5f, 0.6f, 0.8f, 0.9f, 1.0f, 1.2f, 1.3f, 1.4f, 1.5f, 1.6f, 1.7f, 1.8f, 1.9f, 2.0f };
        static readonly float[] RideHammerA2 = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 18 };
        static readonly float[] RideTriggerA2 = { 0, 0.2f, 0.3f, 0.5f, 0.7f, 0.8f, 1.0f, 1.1f, 1.3f, 1.4f, 1.5f, 1.7f, 1.8f, 1.9f, 2.0f, 2.1f, 2.2f, 2.3f };

        static readonly MalfunctionType[] M16Malfunctions =
        {
            MalfunctionType.UnseatedMag,
            MalfunctionType.OutOfBattery,
            MalfunctionType.Dud,
            MalfunctionType.Stovepipe,
            MalfunctionType.DoubleFeed
        };

        protected override float RecoilBackImpulse => 0.014f;
        protected override float RecoilPitchImpulse => 0.55f;
        protected override float RecoilBoltKickScale => 0.0012f;

        // Sons propres au M16 (Lockwork, M16Weapon.Sounds) : coup de 5,56, porte-culasse et sélecteur
        static readonly Dictionary<WeaponSfxId, string> SoundStems = new Dictionary<WeaponSfxId, string>
        {
            { WeaponSfxId.Shot, "m16_shot" },
            { WeaponSfxId.CarrierRear, "m16_carrier_rear" },
            { WeaponSfxId.CarrierHome, "m16_carrier_home" },
            { WeaponSfxId.Selector, "m16_selector" },
        };
        protected override IReadOnlyDictionary<WeaponSfxId, string> WeaponSoundStems => SoundStems;
        protected override float DefaultRearLoudSpeed => 3f;
        protected override float DefaultHomeLoudSpeed => 3.5f;
        public override bool IsHeldOpen => _a != null && _a.BoltCatch != null && _a.BoltCatch.Holding;
        public override WeaponVisualState GetVisualState()
        {
            float slide = _a != null && M16Action.Stroke > 1e-6
                ? Mathf.Clamp01((float)(_a.S / M16Action.Stroke))
                : 0f;
            float handle = _a != null && M16Action.Stroke > 1e-6
                ? Mathf.Clamp01((float)(_a.ChargingHandle.X / M16Action.Stroke))
                : 0f;
            var magPhase = _looseMag.Current;
            bool inWeapon = !MagOut || magPhase == LooseMagazine.Phase.OnRail;
            bool spareCarried = _spareMag != null && _spareMag.Current == SpareMagazine.Phase.Carried;
            bool heldInHand = spareCarried || (MagOut && (magPhase == LooseMagazine.Phase.UnderWell
                || magPhase == LooseMagazine.Phase.Carried || magPhase == LooseMagazine.Phase.Returning));

            WeaponHandActivity activity = WeaponHandActivity.None;
            if (_draggingJammed) activity = WeaponHandActivity.JamClear;
            else if (_draggingHandle) activity = WeaponHandActivity.ChargingHandle;
            else if (_draggingMag || spareCarried || heldInHand) activity = WeaponHandActivity.Magazine;
            else if (_assistHoldTimer > 0f) activity = WeaponHandActivity.ForwardAssist;
            else if (_releaseTimer > 0f || (_a != null && _a.CatchPressed)) activity = WeaponHandActivity.BoltCatch;
            else if (_closingCover || _openingCover) activity = WeaponHandActivity.PortCover;
            else if (MagButtonHold > 0f) activity = WeaponHandActivity.MagButton;

            return new WeaponVisualState
            {
                SlideProgress = slide,
                ChargingHandleProgress = handle,
                MagazineInWeapon = inWeapon,
                MagazineHeldInHand = heldInHand,
                MagazineInsertProgress = 1f - MagSlideT,
                MagazineUnseated = _magUnseated,
                HandActivity = activity,
                Malfunction = ActiveMalfunction
            };
        }

        public override MalfunctionType[] SupportedMalfunctions => M16Malfunctions;
        public override bool IsPassiveRiskActive => _a != null && _a.CoverDeg > 15.0;
        public override string PassiveRiskReason => "Cache-poussière OUVERT (+risque passif)";

        public override string AmmoLabel
        {
            get
            {
                if (_a == null) return "";
                string ch = _a.Chamber == Chamber.Live ? "CHAMBRÉE" : _a.Chamber == Chamber.Spent ? "DOUILLE" : "VIDE";
                int dispMag = MagOut ? _droppedMagRounds : (_magUnseated ? _heldMagRounds : _a.MagRounds);
                string tag = MagOut ? " (RETIRÉ)" : (_magUnseated ? " (MAL ENGAGÉ !)" : "");
                return $"Chambre : {ch}  |  Chargeur : {dispMag}/{_a.MagCapacity}{tag}";
            }
        }

        // Chargeur sorti au changement de niveau : il reste sorti, avec ses cartouches, sous le puits.
        protected override object SaveCarryExtra() => new[] { _droppedMagRounds, _heldMagRounds };

        protected override void LoadCarryExtra(object extra)
        {
            if (!(extra is int[] counts) || counts.Length < 2) return;
            _droppedMagRounds = counts[0];
            _heldMagRounds = counts[1];
            _magUnseated = false;
            _magDropNow = MagOut ? MagDropMeters : 0f;
        }

        protected override void InitWeapon()
        {
            _lower = IsA2 ? M16Lower.A2 : M16Lower.A3;
            _a = new M16Action(_lower);
            Action = _a;

            // État de départ : 29 au chargeur + 1 chambrée, chien armé, sélecteur sur sûreté, cache-poussière fermé
            _a.SetMagazine(29, null, MagKind.Good);
            _a.DebugChamber(RoundKind.Good);
            _a.Mode = 0; // sûreté
            _selDeg = 90f;
            _heldMagRounds = 29;

            _carrier = GetParts("BoltCarrier", "CarrierKey", "CarrierKeyScrew_0", "CarrierKeyScrew_1", "FiringPinRetainingPin");
            _bolt = GetParts("Bolt", "CamPin", "Extractor", "ExtractorPin", "ExtractorSpring", "ExtractorSpringInsert", "Ejector", "EjectorSpring", "EjectorPin", "BoltRing_0", "BoltRing_1", "BoltRing_2");
            _buffer = GetParts("Buffer", "BufferBumper", "BufferDisc_1", "BufferDisc_2", "BufferDisc_3", "BufferDisc_4", "BufferDisc_5", "BufferPin", "BufferSpacer", "BufferWeight_1", "BufferWeight_2", "BufferWeight_3", "BufferWeight_4", "BufferWeight_5");
            _handle = GetParts("ChargingHandle", "ChargingHandleLatch", "ChargingHandleLatchPin", "ChargingHandleLatchSpring");
            _cover = GetParts("PortCover", "PortCoverLatch", "PortCoverLatchPin", "PortCoverLatchSpring");
            _magCatch = GetParts("MagCatchButton", "MagCatch");
            _assist = GetParts("ForwardAssistPlunger", "ForwardAssistCap", "ForwardAssistCapPin", "ForwardAssistPawl", "ForwardAssistPawlPin", "ForwardAssistPawlDetent", "ForwardAssistPawlSpring");
            _autoSear = GetParts("AutoSear", "AutoSearBushing");
            _burstCam = GetParts("BurstCam", "ClutchSpring");
            _hammer = IsA2 ? GetParts("Hammer_A2", "HammerPinRetainer_A2") : GetParts("Hammer", "HammerPinRetainer");
            _trigger = IsA2
                ? GetParts("Trigger_A2", "DisconnectorSemi_A2", "DisconnectorBurst_A2", "DisconnectorSpringSemi_A2", "DisconnectorSpringBurst_A2")
                : GetParts("Trigger", "Disconnector", "DisconnectorSpring");

            _firingPin = GetPart("FiringPin");
            _spring = GetPart("ActionSpring");
            _selector = GetPart("Selector");
            _catch = GetPart("BoltCatch");
            _round = GetPart("Cartridge");
            _latch = GetPart("ChargingHandleLatch");
            _catchSpring = GetPart("MagCatchSpring");
            _ejector = GetPart("Ejector");
            _assistSpring = GetPart("ForwardAssistSpring");
            _catchPlunger = GetPart("BoltCatchPlunger");
            _mag = GetPart("Magazine");
            _magFollower = GetPart("MagazineFollower");
            _magSpring = GetPart("MagazineSpring");

            if (_round != null && _round.T)
            {
                _roundFilter = _round.T.GetComponent<MeshFilter>();
                _roundRenderer = _round.T.GetComponent<MeshRenderer>();
                if (_roundFilter && _roundFilter.sharedMesh)
                {
                    _roundMesh = _roundFilter.sharedMesh;
                    _caseMesh = BuildSpentCaseMesh(_roundMesh, 0.0448f);
                }

                // Seconde cartouche, affichée dans la chambre pendant une double alimentation
                _jammedRound2 = new GameObject("DoubleFeedRound2");
                _jammedRound2.transform.SetParent(transform, false);
                var mf2 = _jammedRound2.AddComponent<MeshFilter>();
                mf2.sharedMesh = _roundMesh;
                _jammedRound2R = _jammedRound2.AddComponent<MeshRenderer>();
                if (_roundRenderer) _jammedRound2R.sharedMaterials = _roundRenderer.sharedMaterials;
                _jammedRound2.SetActive(false);
            }

            if (_ejector != null && _bolt.Length > 0)
            {
                _boltRestRot = _bolt[0].Rot;
                _ejectorInBolt = Quaternion.Inverse(_bolt[0].Rot) * (_ejector.Pos - _bolt[0].Pos);
            }

            if (_mag != null && _mag.T)
            {
                if (_magFollower != null && _magFollower.T)
                {
                    if (_magFollower.T.parent != _mag.T) _magFollower.T.SetParent(_mag.T, true);
                    _magFollowerRestLocalPos = new Vector3(0f, -0.0264922f, 0.2906776f);
                    _magFollowerRestLocalRot = Quaternion.identity;
                }
                if (_magSpring != null && _magSpring.T)
                {
                    if (_magSpring.T.parent != _mag.T) _magSpring.T.SetParent(_mag.T, true);
                    // Pose de repos du modèle (ressort détendu, centré dans le corps du chargeur), repère du chargeur
                    _magSpring.T.localPosition = MagSpringRestLocalPos;
                    _magSpring.T.localRotation = Quaternion.identity;
                    _magSpring.T.localScale = Vector3.one;
                    _magSpringCurve = CurvedMagSpringMesh.Create(_magSpring.T, _mag.T);
                }
                var holder = _mag.T.Find("LoadedRounds");
                if (holder)
                {
                    var list = new List<Transform>();
                    for (int i = 0; i < holder.childCount; i++) list.Add(holder.GetChild(i));
                    list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                    _magRounds = list.ToArray();
                }
            }

            _actionSpringMesh = LinearSpringMesh.Create(_spring?.T, transform, Vector3.forward, true);
            _assistSpringMesh = LinearSpringMesh.Create(_assistSpring?.T, transform, AssistWay, true);
            _magCatchSpringMesh = LinearSpringMesh.Create(_catchSpring?.T, transform, Vector3.right, true);
            _ejectorSpringMesh = LinearSpringMesh.Create(GetPart("EjectorSpring")?.T, transform, Vector3.forward, false);
            _boltCatchSpringMesh = LinearSpringMesh.Create(GetPart("BoltCatchSpring")?.T, transform, Vector3.right, false);
            _latchSpringMesh = LinearSpringMesh.Create(GetPart("ChargingHandleLatchSpring")?.T, transform, Vector3.right, true);

            if (_hammer.Length > 0)
                _hammerSpringMesh = TorsionSpringMesh.CreateWeighted(GetPart("HammerSpring")?.T, transform, _hammer[0].Pos, Vector3.right, 0.0085f, _hammer[0].Pos + new Vector3(0f, 0.015f, -0.015f), true);
            if (_trigger.Length > 0)
                _triggerSpringMesh = TorsionSpringMesh.CreateWeighted(GetPart("TriggerSpring")?.T, transform, _trigger[0].Pos, Vector3.right, 0.0075f, _trigger[0].Pos + new Vector3(0f, 0.005f, 0.020f), true);
            if (_autoSear.Length > 0)
                _autoSearSpringMesh = TorsionSpringMesh.CreateWeighted(GetPart("AutoSearSpring")?.T, transform, _autoSear[0].Pos, Vector3.right, 0.0055f, _autoSear[0].Pos + new Vector3(0f, 0.010f, -0.005f), false);
            _portCoverSpringMesh = TorsionSpringMesh.CreateLinearZ(GetPart("PortCoverSpring")?.T, transform, CoverHinge, Back, -0.070f, -0.025f);

            var fx = gameObject.AddComponent<WeaponBallisticsFx>();
            fx.Init(this, WeaponBallisticsFx.WeaponStyle.M16);

            if (_mag != null && _mag.T)
            {
                // Chargeur libre : emprise du chargeur engagé (pose de repos)
                _magRestRect = ComputeSideRect(_mag.T, includeChildren: false);
                _magEntryRise = ComputeMagwellEntryRise(_magRestRect, GetPart(IsA2 ? "LowerReceiver_A2" : "LowerReceiver")?.T ?? GetPart("LowerReceiver")?.T, MagInsertAxisLocal, MagDropMeters);
                // Chargeur de rechange : copie du chargeur de l'arme, prise pendant qu'il est posé plein
                PoseMagazineContents(MagCapacity, 0f);
                _spareMag = SpareMagazine.Create(_mag.T, _magSpring != null ? _magSpring.T : null);
            }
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
                    ReportMalfunction(MalfunctionType.Dud, "DÉFAUT DE PERCUSSION (Cartouche défectueuse)", "Tirez le levier d'armement vers l'arrière pour éjecter la cartouche");
                }
                else if (_outOfBattery && ActiveMalfunction != MalfunctionType.OutOfBattery)
                {
                    ReportMalfunction(MalfunctionType.OutOfBattery, "DÉFAUT DE VERROUILLAGE", "Cliquez sur le poussoir d'aide à la fermeture pour verrouiller la culasse");
                }
                else if (_magUnseated && _a.Chamber == Chamber.Empty && ActiveMalfunction != MalfunctionType.UnseatedMag)
                {
                    ReportMalfunction(MalfunctionType.UnseatedMag, "CHARGEUR MAL ENGAGÉ", "Tapez / glissez le chargeur vers le haut, puis armez le levier d'armement", lowerRisk: false);
                }
            };
            _a.OnFeedStart += () =>
            {
                if (_pendingDynamic == MalfunctionType.DoubleFeed && _pendingDynamicArmed)
                {
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    ActivateDoubleFeedInternal(lowerRisk: true);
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
            };
        }

        static Mesh BuildSpentCaseMesh(Mesh src, float maxZ)
        {
            if (!src || !src.isReadable) return src;
            var verts = src.vertices;
            var norms = src.normals;
            var uvs = src.uv;
            var tris = src.triangles;
            var kept = new List<int>(tris.Length);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                if (verts[a].z <= maxZ && verts[b].z <= maxZ && verts[c].z <= maxZ)
                {
                    kept.Add(a); kept.Add(b); kept.Add(c);
                }
            }
            if (kept.Count == 0) return src;
            var m = new Mesh { name = src.name + "_SpentCase" };
            m.vertices = verts;
            if (norms != null && norms.Length == verts.Length) m.normals = norms;
            if (uvs != null && uvs.Length == verts.Length) m.uv = uvs;
            m.triangles = kept.ToArray();
            m.RecalculateBounds();
            return m;
        }

        protected override HashSet<string> GetOuterPartNames()
        {
            return new HashSet<string>(StringComparer.Ordinal)
            {
                "UpperReceiver", "LowerReceiver", "LowerReceiver_A2",
                "Barrel", "BarrelExtension", "BarrelNut", "HandguardTop", "HandguardBottom", "HandguardCap",
                "DeltaRing", "SlipRing", "WeldSpring", "SnapRing",
                "ReceiverExtension", "Buttstock", "Buttplate", "ButtstockSpacer", "PistolGrip",
                "FrontSightBase", "GasTube", "Compensator", "Magazine", "MagazineFloorplate", "BoltCarrier"
            };
        }

        /// <summary>
        /// Écorché ciblé : fenêtres arrondies sur la culasse, la chambre, la mécanique de détente et le chargeur.
        /// Poignée de transport, crosse, garde-main, poignée, organes de visée et canon devant la chambre restent pleins.
        /// </summary>
        protected override Dictionary<string, CutawayRule> GetCutawayRules()
        {
            float chZ = _round != null ? _round.Pos.z : 0f;
            Color steelRim = new Color(0.84f, 0.88f, 0.93f, 1f);
            Color chamberRim = new Color(0.92f, 0.82f, 0.64f, 1f); // liseré chaud autour de la chambre
            Color coverRim = new Color(0.68f, 0.73f, 0.79f, 1f);   // liseré gris sobre, comme la fente de la pompe du M590
            return new Dictionary<string, CutawayRule>(StringComparer.Ordinal)
            {
                // Carcasse supérieure : porte-culasse, tête de culasse, tenon de came et chambre ; la poignée de transport reste pleine
                { "UpperReceiver", CutawayRule.RoundedWindow(chZ - 0.168f, chZ + 0.064f, -0.028f, 0.032f, cornerRadiusMm: 11f, rimMm: 1.8f, rimColor: steelRim) },
                // Carcasse inférieure : chien, détente, gâchette, déconnecteur, gâchette auto et puits de chargeur
                { "LowerReceiver", CutawayRule.RoundedWindow(chZ - 0.138f, chZ + 0.048f, -0.115f, 0.012f, cornerRadiusMm: 10f, rimMm: 1.8f, rimColor: steelRim) },
                { "LowerReceiver_A2", CutawayRule.RoundedWindow(chZ - 0.138f, chZ + 0.048f, -0.115f, 0.012f, cornerRadiusMm: 10f, rimMm: 1.8f, rimColor: steelRim) },
                // Extension de canon et seulement le bout du canon côté chambre
                { "BarrelExtension", CutawayRule.FullHalf(rimMm: 1.5f, rimColor: chamberRim) },
                { "Barrel", CutawayRule.RoundedWindow(chZ - 0.016f, chZ + 0.066f, -0.022f, 0.024f, cornerRadiusMm: 6f, rimMm: 1.5f, rimColor: chamberRim) },
                // Tout ce qui recouvre la chambre côté tireur : écrou de canon, bague delta et début du garde-main.
                // Sans eux on ne voit pas si une cartouche est chambrée.
                { "BarrelNut", CutawayRule.FullHalf(rimMm: 1.4f, rimColor: steelRim) },
                { "SlipRing", CutawayRule.FullHalf(rimMm: 1.4f, rimColor: steelRim) },
                { "SlipRingRetainer", CutawayRule.FullHalf(rimMm: 1.0f, rimColor: steelRim) },
                { "SlipRingSpring", CutawayRule.FullHalf(rimMm: 1.0f, rimColor: steelRim) },
                { "HandguardTop", CutawayRule.RoundedWindow(chZ + 0.012f, chZ + 0.074f, -0.024f, 0.024f, cornerRadiusMm: 7f, rimMm: 1.5f, rimColor: steelRim) },
                { "HandguardBottom", CutawayRule.RoundedWindow(chZ + 0.012f, chZ + 0.074f, -0.024f, 0.024f, cornerRadiusMm: 7f, rimMm: 1.5f, rimColor: steelRim) },
                { "HandguardLinerTop", CutawayRule.RoundedWindow(chZ + 0.012f, chZ + 0.074f, -0.024f, 0.024f, cornerRadiusMm: 7f, rimMm: 1.2f, rimColor: steelRim) },
                { "HandguardLinerBottom", CutawayRule.RoundedWindow(chZ + 0.012f, chZ + 0.074f, -0.024f, 0.024f, cornerRadiusMm: 7f, rimMm: 1.2f, rimColor: steelRim) },
                // Corps du chargeur ouvert sur tout un flanc : les 30 cartouches et le ressort courbe restent visibles
                { "Magazine", CutawayRule.FullHalf(rimMm: 1.4f, rimColor: steelRim) },
                // Cache-poussière : ouvert, une bande verticale invisible traverse le clapet au-dessus du chargeur
                // sans prendre toute sa largeur (les côtés gauche et droit restent pleins, l'axe de charnière aussi).
                // Fermé, la coupe est suspendue dans PoseRig.
                { "PortCover", DustCoverBand(1.2f, coverRim) },
                { "PortCoverLatch", DustCoverBand(0.8f, coverRim) },
                { "PortCoverLatchPin", DustCoverBand(0.8f, coverRim) },
                { "PortCoverLatchSpring", DustCoverBand(0.8f, coverRim) }
            };
        }

        // Bande verticale invisible du cache-poussière ouvert (comme la fente horizontale de la pompe du M590).
        // La plage Y dépasse le clapet en haut et en bas : seuls deux bords verticaux droits sont tracés, sans cadre ni coins.
        Vector4 DustCoverBandWindow()
        {
            float halfW = 0.0005f * Mathf.Clamp(_dustCoverSlotWidthMm, 10f, 64f);
            return new Vector4(DustCoverSlotCenterZ - halfW, DustCoverSlotCenterZ + halfW, DustCoverSlotYMin, DustCoverSlotYMax);
        }

        CutawayRule DustCoverBand(float rimMm, Color rimColor)
        {
            Vector4 w = DustCoverBandWindow();
            return CutawayRule.RoundedWindow(w.x, w.y, w.z, w.w, cornerRadiusMm: 0f, rimMm: rimMm, rimColor: rimColor);
        }

        // Applique ou retire la finition phosphatée du groupe culasse.
        void ApplyBoltCarrierFinish()
        {
            if (Cutaway == null) return;
            var parts = new List<Transform>();
            foreach (var group in new[] { _carrier, _bolt })
                if (group != null) foreach (var p in group) if (p != null && p.T) parts.Add(p.T);

            if (_phosphateBoltCarrier)
            {
                Color hue = _phosphateHue.linear;
                var tint = new Vector4(hue.r * _phosphateBrightness, hue.g * _phosphateBrightness, hue.b * _phosphateBrightness, 1f);
                Cutaway.SetSurfaceFinish(parts, tint, _phosphateMetallic, _phosphateSmoothness);
            }
            else
            {
                // Valeurs du matériau d'origine
                Cutaway.SetSurfaceFinish(parts, Vector4.one, 1f, 1f);
            }
        }

        void OnValidate()
        {
            // Réglage en direct dans l'Inspector en Play mode
            if (Application.isPlaying) ApplyBoltCarrierFinish();
        }

        protected override void BuildControlZones()
        {
            ApplyBoltCarrierFinish();
            Controls.Clear();

            var trig = new WeaponControlZone { Id = "trigger", Label = "Détente (Maintenir Clic G pour tirer)", Kind = ControlKind.Trigger, ScreenPickRadiusPx = 28f };
            if (_trigger != null && _trigger.Length > 0 && _trigger[0].T) trig.Parts.Add(_trigger[0].T);
            Controls.Add(trig);

            _handleZone = new WeaponControlZone { Id = "handle", Label = "Levier d'armement (Glisser pour armer)", Kind = ControlKind.SlideDrag, ScreenPickRadiusPx = 34f };
            if (_handle != null) foreach (var p in _handle) if (p.T) _handleZone.Parts.Add(p.T);
            Controls.Add(_handleZone);

            _selectorZone = new WeaponControlZone { Id = "selector", Label = "Sélecteur [SÛRETÉ] (Cliquer pour changer)", Kind = ControlKind.Selector, ScreenPickRadiusPx = 26f };
            if (_selector != null && _selector.T) _selectorZone.Parts.Add(_selector.T);
            Controls.Add(_selectorZone);

            _boltCatchZone = new WeaponControlZone
            {
                Id = "bolt_catch",
                Label = "Arrêtoir de culasse (Cliquer pour relâcher la culasse)",
                Kind = ControlKind.BoltCatch,
                ScreenPickRadiusPx = _favoredButtonPickRadiusPx,
                ClickThroughReceiver = true,
                GlowThroughReceiver = true,
                IsInteractable = false,
                GlowColor = new Color(0.15f, 0.92f, 1.0f, 0.92f)
            };
            if (_catch != null && _catch.T) _boltCatchZone.Parts.Add(_catch.T);
            Controls.Add(_boltCatchZone);

            // Seulement le bouton visible sur le flanc droit : la barre MagCatch de l'autre flanc déborde juste à côté
            // de l'arrêtoir de culasse et provoquait des clics accidentels.
            _magReleaseZone = new WeaponControlZone { Id = "mag_release", Label = "Verrou de chargeur (Cliquer pour éjecter)", Kind = ControlKind.MagRelease, ScreenPickRadiusPx = 18f };
            var magBtn = GetPart("MagCatchButton");
            if (magBtn != null && magBtn.T) _magReleaseZone.Parts.Add(magBtn.T);
            else if (_magCatch != null) foreach (var p in _magCatch) if (p.T) _magReleaseZone.Parts.Add(p.T);
            Controls.Add(_magReleaseZone);

            _magBodyZone = new WeaponControlZone { Id = "mag_body", Label = "Chargeur (Glisser vers le haut / Cliquer pour TAPER)", Kind = ControlKind.MagDrag, ScreenPickRadiusPx = 34f, IsInteractable = false };
            if (_mag != null && _mag.T) _magBodyZone.Parts.Add(_mag.T);
            var fp = GetPart("MagazineFloorplate");
            if (fp != null && fp.T) _magBodyZone.Parts.Add(fp.T);
            Controls.Add(_magBodyZone);

            if (_spareMag != null)
            {
                _spareMagZone = new WeaponControlZone { Id = "spare_mag", Label = "Chargeur plein (Glisser jusqu'au puits de chargeur)", Kind = ControlKind.LooseRoundDrag, ScreenPickRadiusPx = 34f, IsInteractable = false };
                _spareMagZone.Parts.Add(_spareMag.Root);
                var spareFloorplate = fp != null ? _spareMag.Find(fp.T) : null;
                if (spareFloorplate) _spareMagZone.Parts.Add(spareFloorplate);
                Controls.Add(_spareMagZone);
            }

            _portCoverZone = new WeaponControlZone { Id = "port_cover", Label = "Cache-poussière (Cliquer pour ouvrir / fermer)", Kind = ControlKind.PortCover, ScreenPickRadiusPx = 30f, IsInteractable = true };
            if (_cover != null && _cover.Length > 0 && _cover[0].T) _portCoverZone.Parts.Add(_cover[0].T);
            Controls.Add(_portCoverZone);

            _assistZone = new WeaponControlZone { Id = "forward_assist", Label = "Poussoir d'aide à la fermeture (Cliquer pour verrouiller)", Kind = ControlKind.ForwardAssist, ScreenPickRadiusPx = 28f };
            // Toutes les pièces du poussoir (capuchon visible compris), pas seulement le piston caché dans la carcasse.
            if (_assist != null) foreach (var p in _assist) if (p.T) _assistZone.Parts.Add(p.T);
            Controls.Add(_assistZone);

            _jammedRoundZone = new WeaponControlZone
            {
                Id = "jammed_round",
                Label = "Cartouche coincée (Glisser hors de la chambre !)",
                Kind = ControlKind.JammedRoundDrag,
                ScreenPickRadiusPx = 36f,
                ClickThroughReceiver = true,
                IsInteractable = false
            };
            if (_round != null && _round.T) _jammedRoundZone.Parts.Add(_round.T);
            if (_jammedRound2) _jammedRoundZone.Parts.Add(_jammedRound2.transform);
            Controls.Add(_jammedRoundZone);
        }

        // Tirage des incidents dynamiques à chaque tir

        protected override void OnShotForDynamicRisk()
        {
            if (_a == null) return;

            // Chargeur mal engagé avec une cartouche chambrée : le coup part et le recul fait descendre le chargeur (~19 mm)
            if (_magUnseated && !MagOut)
            {
                _magUnseatedTargetDrop = UnseatedRecoilDrop;
                PlaySfx(WeaponSfxId.MagOut, 0.6f);
                ReportMalfunction(
                    MalfunctionType.UnseatedMag,
                    "CHARGEUR MAL ENGAGÉ (Délogé par le recul !)",
                    "Glissez le chargeur vers le haut ou cliquez sur le talon pour TAPER, puis armez",
                    lowerRisk: false);
                return;
            }

            if (ActiveMalfunction != MalfunctionType.None || _pendingDynamic != MalfunctionType.None) return;
            if (!RollDynamicMalfunction()) return;

            // L'incident tiré dépend de l'état de l'arme (certains demandent des cartouches au chargeur)
            float r = UnityEngine.Random.value;
            bool hasMagRounds = !MagOut && !_magUnseated && _a.MagRounds > 0;
            // Double alimentation volontairement rare (~8 %) : c'est l'incident le plus long à résoudre.
            if (r < 0.38f)
            {
                _pendingDynamic = MalfunctionType.Stovepipe;
                _pendingDynamicArmed = true;
            }
            else if (r < 0.66f && hasMagRounds)
            {
                _pendingDynamic = MalfunctionType.OutOfBattery;
                _pendingDynamicArmed = true;
            }
            else if (r < 0.92f && hasMagRounds)
            {
                _pendingDynamic = MalfunctionType.Dud;
                _pendingDynamicArmed = true;
            }
            else if (hasMagRounds && _a.MagRounds >= 2)
            {
                _pendingDynamic = MalfunctionType.DoubleFeed;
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
            // Efface l'incident précédent s'il est d'un autre type, pour ne pas cumuler deux états contradictoires
            if (type != ActiveMalfunction) ResetJamFlagsForInject();

            switch (type)
            {
                case MalfunctionType.UnseatedMag:
                    MagOut = false;
                    _magUnseated = true;
                    _magUnseatedTargetDrop = UnseatedClosedBoltDrop;
                    _magDropNow = UnseatedClosedBoltDrop;
                    _heldMagRounds = Math.Max(1, _a.MagRounds > 0 ? _a.MagRounds : 29);
                    _a.TakeMagazine(); // Feed.Seated = false : la culasse ne peut plus prendre de cartouche
                    ReportMalfunction(
                        MalfunctionType.UnseatedMag,
                        "CHARGEUR MAL ENGAGÉ",
                        _a.Chamber == Chamber.Live
                            ? "Chargeur bloqué sous la culasse fermée ! Tapez / glissez-le vers le haut avant de tirer"
                            : "Glissez le chargeur vers le haut ou cliquez sur le talon pour TAPER, puis armez",
                        lowerRisk: !fromDynamicRoll);
                    break;

                case MalfunctionType.OutOfBattery:
                    _outOfBattery = true;
                    if (_a.Chamber == Chamber.Empty) _a.DebugChamber(RoundKind.Good);
                    _a.Breech.ExternalMin = OutOfBatteryStopX;
                    if (_a.Carrier.X < OutOfBatteryStopX) { _a.Carrier.X = OutOfBatteryStopX; _a.Carrier.V = 0; }
                    if (_a.Hammer.X > _a.OnSear) _a.Hammer.X = _a.OnSear;
                    if (_a.Mode == 0) _a.Mode = 1;
                    ReportMalfunction(
                        MalfunctionType.OutOfBattery,
                        "DÉFAUT DE VERROUILLAGE (Culasse entrouverte)",
                        "Cliquez sur le poussoir d'aide à la fermeture pour verrouiller la culasse",
                        lowerRisk: true);
                    break;

                case MalfunctionType.Dud:
                    _a.Breech.ExternalMin = 0;
                    _a.Carrier.X = 0; _a.Carrier.V = 0;
                    _a.DebugChamber(RoundKind.Dud);
                    _a.Hammer.X = _a.OnSear;
                    if (_a.Mode == 0) _a.Mode = 1;
                    ReportMalfunction(
                        MalfunctionType.Dud,
                        "DÉFAUT DE PERCUSSION (Cartouche défectueuse)",
                        "Tirez le levier d'armement vers l'arrière pour éjecter la cartouche défectueuse",
                        lowerRisk: true);
                    break;

                case MalfunctionType.Stovepipe:
                    _a.Breech.ExternalMin = 0;
                    if (_a.CoverDeg < 90.0) { _a.Cover.X = 3.1; _a.Cover.V = 0; }
                    _a.SetStovepipe();
                    ReportMalfunction(
                        MalfunctionType.Stovepipe,
                        "CHEMINÉE (Défaut d'éjection)",
                        "Tirez le levier d'armement vers l'arrière (ou glissez la douille hors de la fenêtre)",
                        lowerRisk: true);
                    break;

                case MalfunctionType.DoubleFeed:
                    if (MagOut || _magUnseated || _a.MagRounds < 2)
                    {
                        MagOut = false;
                        _magUnseated = false;
                        _magDropNow = 0f;
                        _a.SetMagazine(28, null, MagKind.Good);
                        _heldMagRounds = 28;
                    }
                    if (_a.CoverDeg < 90.0) { _a.Cover.X = 3.1; _a.Cover.V = 0; }
                    ActivateDoubleFeedInternal(lowerRisk: true);
                    break;
            }
        }

        void ResetJamFlagsForInject()
        {
            _outOfBattery = false;
            _doubleFeedActive = false;
            _pendingDynamic = MalfunctionType.None;
            _pendingDynamicArmed = false;
            _draggingJammed = false;
            _jamDragOffset = Vector3.zero;
            if (_jammedRound2) _jammedRound2.SetActive(false);
            if (_a != null && _a.Breech != null)
            {
                _a.Breech.ExternalMin = 0;
                _a.Breech.Jammed = false;
                _a.Breech.Stovepipe = false;
            }
        }

        void ActivateDoubleFeedInternal(bool lowerRisk)
        {
            if (_a == null || _a.Breech == null) return;
            _doubleFeedActive = true;
            _jamDragOffset = Vector3.zero;
            _a.ClearChamber();
            _a.Breech.Feeding = true;
            _a.Breech.FeedT = 0.42;
            _a.Breech.FeedKind = RoundKind.Good;
            _a.Breech.Jammed = true;
            _a.Breech.ExternalMin = _a.Breech.JamX;
            _a.Carrier.X = Math.Max(_a.Carrier.X, _a.Breech.JamX);
            _a.Carrier.V = 0;
            if (_jammedRound2) _jammedRound2.SetActive(true);
            ReportMalfunction(
                MalfunctionType.DoubleFeed,
                "DOUBLE ALIMENTATION (Deux cartouches coincées)",
                "1) Bloquer la culasse ouverte  2) Retirer le chargeur  3) Glisser la cartouche hors de la chambre",
                lowerRisk: lowerRisk);
        }

        // Levier d'armement

        public override void BeginSlideDrag()
        {
            base.BeginSlideDrag();
            _draggingHandle = true;
            _handleDragStartX = (float)_a.ChargingHandle.X;
            var h = _a.Hand("handle");
            if (h != null)
            {
                h.Holding = true;
                h.Target = _a.ChargingHandle.X;
            }
        }

        public override void UpdateSlideDrag(float metersBack)
        {
            var h = _a.Hand("handle");
            if (h == null) return;
            h.Holding = true;
            h.Target = Math.Max(0.0, Math.Min(M16Action.Stroke + 0.004, _handleDragStartX + metersBack));
        }

        public override void EndSlideDrag()
        {
            base.EndSlideDrag();
            _draggingHandle = false;
            var h = _a.Hand("handle");
            if (h != null) h.Holding = false;
        }

        // Chargeur : glisser vers le haut, résistance sous culasse fermée, tape sur le talon

        public override void BeginMagDrag()
        {
            base.BeginMagDrag();
            _pullingSeatedMag = false;
            _startedPullFromSeated = false;
            _closedBoltPush.Reset();
            _hitClosedBoltWall = false;
            if (MagOut && !_looseMag.TryGrab()) return; // en chute : rien à saisir
            _draggingMag = true;
            _pullingSeatedMag = !MagOut && !_magUnseated;
            _startedPullFromSeated = _pullingSeatedMag;
            _magDragStartDrop = _magDropNow;
            _magRailUpZero = 0f;
            _magRailDeltaZero = Vector3.zero;
        }

        // Retire le chargeur. Pendant une double alimentation, la simulation rend au chargeur la cartouche
        // engagée dans la chambre (pour Lockwork, elle n'a pas quitté les lèvres) alors qu'ici elle reste coincée
        // et sera jetée à la main : sans ce retrait, elle existerait deux fois.
        int TakeMagazineKeepingJam()
        {
            bool jamFed = _doubleFeedActive && _a.Breech != null && _a.Breech.Feeding;
            int rounds = _a.TakeMagazine();
            if (jamFed && !_a.Breech.Feeding && rounds > 0)
            {
                _a.Feed.Rounds.RemoveAt(_a.Feed.Rounds.Count - 1);
                rounds--;
            }
            return rounds;
        }

        void UnlatchSeatedMagazineForPull()
        {
            _pullingSeatedMag = false;
            MagButtonHold = 0.14f;
            MagOut = true;
            _droppedMagRounds = TakeMagazineKeepingJam();
            _heldMagRounds = _droppedMagRounds;
            _magUnseated = false;
            _stackHold = 0f;
            if (_doubleFeedActive && _a.Breech != null)
            {
                _a.Breech.Jammed = true;
                _a.Breech.Feeding = true;
                _a.Breech.FeedT = 0.42;
                _a.Breech.ExternalMin = _a.Breech.JamX;
            }
            _looseMag.HoldInWell();
        }

        public override void UpdateMagDrag(float metersUp, Vector3 localDeltaMeters)
        {
            if (!_draggingMag || _a == null) return;

            if (_pullingSeatedMag)
            {
                float down = -metersUp;
                if (down <= 0f)
                {
                    _magDropNow = 0f;
                    return;
                }
                if (down < MagPullUnlatchMeters)
                {
                    // Légère résistance du verrou avant que le chargeur ne se décroche
                    _magDropNow = down * 0.35f;
                    return;
                }
                UnlatchSeatedMagazineForPull();
            }

            if (MagOut && _looseMag.Current == LooseMagazine.Phase.Carried)
            {
                // Chargeur libre : il suit le pointeur. Dès qu'il entre dans le puits par son ouverture (jamais par le côté),
                // le puits le guide et la poussée continue de là où il se trouve.
                if (_looseMag.Carry(localDeltaMeters, Vector3.up, MagDropMeters, _magEntryRise, out float rise))
                {
                    _magRailUpZero = metersUp;
                    _magRailDeltaZero = localDeltaMeters;
                    _magDragStartDrop = MagDropMeters - rise;
                    _closedBoltPush.Reset();
                    UpdateMagDrag(0f);
                }
                return;
            }

            float up = metersUp - _magRailUpZero;
            // On ne mesure l'élan qu'une fois dans les derniers 35 mm avant / après la butée culasse fermée
            if (_magDragStartDrop - up <= UnseatedClosedBoltDrop + 0.035f)
                _closedBoltPush.Sample(up, Time.unscaledDeltaTime, ClosedBoltInsert);
            else
                _closedBoltPush.Reset();

            Vector3 axisN = MagInsertAxisLocal.normalized;
            Vector3 sinceCapture = localDeltaMeters - _magRailDeltaZero;
            Vector3 sideways = sinceCapture - axisN * Vector3.Dot(sinceCapture, axisN);
            sideways.x = 0f;
            // Profondeur du chargeur au-delà de l'ouverture du puits (négative : il en ressort par le bas)
            float depthIn = MagDropMeters - (_magDragStartDrop - up) - _magEntryRise;
            // Redescendu sous l'ouverture : il quitte le puits et redevient libre, rien ne le retient en dessous
            bool pulledOut = depthIn < -MagwellLeaveMargin;
            // Tout juste engagé, un franc écart de côté le fait aussi ressortir ; plus enfoncé, le puits le tient
            float sideLeave = Mathf.Max(0.005f, LooseItems.CaptureRadius) + 0.02f;
            bool yankedAside = depthIn < 0.008f && sideways.magnitude > sideLeave;
            if (MagOut && _looseMag.Current == LooseMagazine.Phase.OnRail && (pulledOut || yankedAside))
            {
                Vector3 riseOffset = Vector3.up * (MagDropMeters - _magDropNow);
                _magDropNow = MagDropMeters;
                _looseMag.LeaveWell(localDeltaMeters, riseOffset);
                return;
            }
            // Guidage souple : le chargeur suit encore un peu le pointeur de côté à l'entrée, puis s'aligne
            _looseMag.Guide(sideways, depthIn);
            UpdateMagDrag(up);
        }

        public override void UpdateMagDrag(float metersUp)
        {
            if (!_draggingMag || _a == null) return;
            bool boltClosed = _a.Carrier.X < M16Action.StripAt - 0.006;

            // Culasse fermée : verrouiller le chargeur demande un effort réel (pousser loin, pousser vite, ou les deux)
            float targetDrop = _magDragStartDrop - metersUp;
            if (boltClosed && targetDrop < UnseatedClosedBoltDrop)
            {
                // Le chargeur bute sous la culasse fermée
                if (!_hitClosedBoltWall)
                {
                    _hitClosedBoltWall = true;
                    PlaySfx(WeaponSfxId.MagIn, 0.35f);
                }
                float over = UnseatedClosedBoltDrop - targetDrop;
                float effort = _closedBoltPush.EvaluateEffort(over, ClosedBoltInsert);
                if (effort >= 1f)
                {
                    SeatMagazineHome();
                    _draggingMag = false;
                    return;
                }
                _magDropNow = Mathf.Lerp(UnseatedClosedBoltDrop, 0.0025f, Mathf.Clamp01(effort));
                return;
            }
            _magDropNow = Mathf.Clamp(targetDrop, 0f, MagDropMeters);
            if (targetDrop > UnseatedClosedBoltDrop + 0.004f) _hitClosedBoltWall = false;

            // Poussé jusqu'au verrou : il s'enclenche pendant le glisser
            if (_magDropNow <= 0.0012f)
            {
                SeatMagazineHome();
                _draggingMag = false;
            }
        }

        public override void EndMagDrag(bool wasQuickClick)
        {
            base.EndMagDrag(wasQuickClick);
            bool wasDragging = _draggingMag;
            bool wasPullingSeated = _pullingSeatedMag;
            bool startedFromSeated = _startedPullFromSeated;
            _draggingMag = false;
            _pullingSeatedMag = false;
            _startedPullFromSeated = false;
            if (_a == null) return;

            if (wasPullingSeated)
            {
                // Clic rapide ou traction trop courte sur un chargeur engagé : il reste verrouillé
                _magDropNow = 0f;
                return;
            }

            bool boltClosed = _a.Carrier.X < M16Action.StripAt - 0.006;

            if (startedFromSeated && wasDragging)
            {
                if (_magDropNow <= 0.008f && !_looseMag.IsFree)
                {
                    SeatMagazineHome();
                }
                else
                {
                    MagOut = true;
                    _magUnseated = false;
                    if (_droppedMagRounds <= 0)
                    {
                        _looseMag.Eject(keepOffset: _looseMag.IsFree);
                        NotifyMagazineDropped();
                    }
                    else if (_looseMag.IsFree)
                        _looseMag.Release(backToWell: _spareMag != null && _spareMag.IsOffered);
                }
                return;
            }

            if (wasQuickClick)
            {
                if (!MagOut && _magUnseated)
                {
                    // Clic rapide sur un chargeur mal engagé : tape franche sur le talon
                    SeatMagazineHome();
                    return;
                }
                if (MagOut)
                {
                    // Un chargeur libre ne s'insère pas d'un clic : il faut le porter jusqu'au puits
                    if (_looseMag.IsFree && !_looseMag.HeldUnderWell)
                    {
                        _looseMag.Release(backToWell: _spareMag != null && _spareMag.IsOffered);
                        return;
                    }
                    // Chargeur déjà sous le puits : un clic le pousse (verrouillé si la culasse est ouverte)
                    _heldMagRounds = _droppedMagRounds;
                    if (!boltClosed)
                    {
                        SeatMagazineHome();
                    }
                    else
                    {
                        MagOut = false;
                        _magUnseated = true;
                        _magUnseatedTargetDrop = UnseatedClosedBoltDrop;
                        _magDropNow = UnseatedClosedBoltDrop;
                        PlaySfx(WeaponSfxId.MagIn, 0.5f);
                        ReportMalfunction(
                            MalfunctionType.UnseatedMag,
                            "CHARGEUR MAL ENGAGÉ (Culasse fermée !)",
                            "La culasse fermée bloque le chargeur ! Cliquez sur le talon pour TAPER (ou glissez fermement)",
                            lowerRisk: false);
                    }
                    return;
                }
            }

            if (!wasDragging) return;

            if (MagOut && _looseMag.IsFree)
            {
                // Lâché loin de l'arme : il retourne à son emplacement d'attente, ou sous le puits si le chargeur plein y est
                _looseMag.Release(backToWell: _spareMag != null && _spareMag.IsOffered);
                return;
            }

            // Glisser lâché à mi-course
            if (_magDropNow <= 0.002f || (!boltClosed && _magDropNow <= 0.020f))
            {
                SeatMagazineHome();
            }
            else if (_magDropNow <= 0.055f)
            {
                // Arrêté contre la culasse fermée : il reste mal engagé
                if (MagOut) _heldMagRounds = _droppedMagRounds;
                MagOut = false;
                _magUnseated = true;
                _magUnseatedTargetDrop = UnseatedClosedBoltDrop;
                PlaySfx(WeaponSfxId.MagIn, 0.5f);
                ReportMalfunction(
                    MalfunctionType.UnseatedMag,
                    "CHARGEUR MAL ENGAGÉ (Non verrouillé !)",
                    "Arrêté sous la culasse fermée ! Glissez fermement vers le haut ou cliquez pour TAPER",
                    lowerRisk: false);
            }
            else
            {
                // Lâché trop bas : le chargeur reste en main sous le puits, avec ses cartouches
                if (!MagOut) _droppedMagRounds = Math.Max(0, _heldMagRounds);
                MagOut = true;
                _magUnseated = false;
            }
        }

        // Chargeur de rechange : porté à la main jusqu'au puits, il devient le chargeur de l'arme

        public override void BeginLooseRoundDrag(WeaponControlZone zone)
        {
            base.BeginLooseRoundDrag(zone);
            if (zone != _spareMagZone || _spareMag == null) return;
            _spareHandoff = false;
            _closedBoltPush.Reset();
            _spareMag.TryGrab();
        }

        public override void UpdateLooseRoundDrag(WeaponControlZone zone, Vector3 localDeltaMeters)
        {
            if (zone != _spareMagZone || _spareMag == null || _a == null) return;
            Vector3 axis = MagInsertAxisLocal.normalized;
            float metersUp = Vector3.Dot(localDeltaMeters, axis);
            if (_spareHandoff)
            {
                // Le puits a pris le chargeur : la suite du geste est celle du chargeur de l'arme
                UpdateMagDrag(metersUp, localDeltaMeters);
                return;
            }
            if (!_spareMag.Carry(localDeltaMeters, axis, MagDropMeters, _magEntryRise, out float rise, out Vector3 residual)) return;

            TakeSpareMagazine(rise, residual);
            _spareHandoff = true;
            _draggingMag = true;
            _magRailUpZero = metersUp;
            _magRailDeltaZero = localDeltaMeters;
            _magDragStartDrop = MagDropMeters - rise;
            UpdateMagDrag(0f);
        }

        public override void EndLooseRoundDrag(WeaponControlZone zone)
        {
            base.EndLooseRoundDrag(zone);
            if (zone != _spareMagZone || _spareMag == null) return;
            if (_spareHandoff)
            {
                _spareHandoff = false;
                EndMagDrag(false);
                return;
            }
            _spareMag.Release();
        }

        // Le chargeur plein entre dans l'axe du puits à la hauteur rise de la course et devient le chargeur de l'arme.
        // L'ancien, s'il était encore en main sous le puits, est chassé et tombe.
        void TakeSpareMagazine(float rise, Vector3 residual)
        {
            Vector3 axis = MagInsertAxisLocal.normalized;
            float lift = _spareMag.Offset.x;
            if (_looseMag.IsVisibleOut)
            {
                _spareMag.DiscardAs(axis * (MagDropMeters - _magDropNow) + _looseMag.Offset);
                NotifyMagazineDropped();
            }
            else
                _spareMag.Hide();

            _spareUsed = true;
            MagOut = true;
            _magUnseated = false;
            _droppedMagRounds = MagCapacity;
            _magDropNow = MagDropMeters - rise;
            _looseMag.TakeOver(residual, lift);
        }

        void SeatMagazineHome()
        {
            // Le chargeur remis garde ses cartouches ; seul un chargeur neuf (arrivé par le coin) est plein
            int rounds = MagOut ? Mathf.Clamp(_droppedMagRounds, 0, 30) : Math.Max(0, _heldMagRounds);
            MagOut = false;
            _magUnseated = false;
            _magDropNow = 0f;
            _magUnseatedTargetDrop = UnseatedClosedBoltDrop;
            _a.SetMagazine(rounds, null, MagKind.Good);
            _prevMagCount = rounds;
            _stackHold = 0f;

            if (ActiveMalfunction == MalfunctionType.UnseatedMag)
            {
                if (_a.Chamber == Chamber.Live)
                    ClearReportedMalfunction("Chargeur tapé et verrouillé !");
                else
                    IncidentHint = "Chargeur verrouillé ! Tirez maintenant le levier d'armement (ARMER)";
            }
        }

        // Cartouche ou douille coincée, retirée à la main (double alimentation, cheminée)

        public override void BeginJammedRoundDrag(WeaponControlZone zone)
        {
            base.BeginJammedRoundDrag(zone);
            _draggingJammed = true;
            _jamDragOffset = Vector3.zero;
        }

        public override void UpdateJammedRoundDrag(WeaponControlZone zone, Vector3 localDeltaMeters)
        {
            if (!_draggingJammed || _a == null || _a.Breech == null) return;

            if (_a.Breech.Stovepipe)
            {
                // Cheminée : la douille pincée se tire directement hors de la fenêtre d'éjection
                _jamDragOffset = Vector3.ClampMagnitude(localDeltaMeters, 0.045f);
                if (localDeltaMeters.magnitude > 0.022f)
                {
                    _draggingJammed = false;
                    _jamDragOffset = Vector3.zero;
                    _a.Breech.Stovepipe = false;
                    PlaySfx(WeaponSfxId.Case, 0.45f);
                    SpawnEjectedVisual(false);
                    ClearReportedMalfunction("Cheminée dégagée à la main !");
                }
                return;
            }

            if (_doubleFeedActive)
            {
                bool boltRelieved = _a.Carrier.X >= M16Action.CatchAt - 0.010;
                bool magDropped = MagOut;
                if (!boltRelieved || !magDropped)
                {
                    // Encore sous la tension du ressort : la cartouche frémit à peine et ne vient pas
                    _jamDragOffset = Vector3.ClampMagnitude(localDeltaMeters * 0.12f, 0.0028f);
                    if (Time.unscaledTime >= _nextJamTensionSound)
                    {
                        _nextJamTensionSound = Time.unscaledTime + 0.45f;
                        PlaySfx(WeaponSfxId.Detent, 0.4f);
                    }
                    return;
                }

                // Culasse bloquée ouverte et chargeur retiré : la cartouche se sort de la chambre
                _jamDragOffset = Vector3.ClampMagnitude(localDeltaMeters, 0.050f);
                if (localDeltaMeters.magnitude > 0.026f)
                {
                    ClearDoubleFeedByHand(localDeltaMeters);
                }
            }
        }

        public override void EndJammedRoundDrag(WeaponControlZone zone)
        {
            base.EndJammedRoundDrag(zone);
            _draggingJammed = false;
            _jamDragOffset = Vector3.zero;
        }

        void ClearDoubleFeedByHand(Vector3 pullDirLocal)
        {
            _draggingJammed = false;
            _jamDragOffset = Vector3.zero;
            _doubleFeedActive = false;
            if (_jammedRound2) _jammedRound2.SetActive(false);

            if (_a != null && _a.Breech != null)
            {
                _a.Breech.Jammed = false;
                _a.Breech.Feeding = false;
                _a.Breech.FeedT = 0;
                _a.Breech.ExternalMin = 0;
            }

            // La cartouche de 5,56 retirée part en tournoyant hors de la chambre
            PlaySfx(WeaponSfxId.RoundClick, 0.5f);
            if (_round != null && _roundMesh)
            {
                var go = new GameObject("Cleared_556_DoubleFeed");
                go.AddComponent<MeshFilter>().sharedMesh = _roundMesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (_roundRenderer) mr.sharedMaterials = _roundRenderer.sharedMaterials;
                Vector3 vel = pullDirLocal.normalized * 1.4f + new Vector3(0.9f, 0.5f, 0f);
                SpawnFlyingCase(go, _round.Pos + Back * 0.035f + pullDirLocal, _round.Rot, vel, new Vector3(4f, 6f, 3f), new Vector3(0f, 0f, 0.024f), live: true);
            }
            ClearReportedMalfunction("Double alimentation dégagée à la main !");
        }

        public override void ToggleHoldOpenOrRelease()
        {
            if (_a == null) return;
            if (_a.BoltCatch.Holding)
            {
                _releaseTimer = 0.14f;
                _magReleaseGuardTimer = 0.15f;
                PlaySfx(WeaponSfxId.Dry, 0.2f);
            }
            else if (_a.Carrier.X >= M16Action.CatchAt - 0.004)
            {
                _a.CatchPressed = true;
                _magReleaseGuardTimer = 0.15f;
                PlaySfx(WeaponSfxId.Dry, 0.15f);
            }
        }

        public override void OnControlClick(WeaponControlZone zone)
        {
            if (zone == null || _a == null) return;
            switch (zone.Kind)
            {
                case ControlKind.Selector:
                    CycleSelector();
                    break;
                case ControlKind.BoltCatch:
                    ToggleHoldOpenOrRelease();
                    break;
                case ControlKind.MagRelease:
                    _boltCatchGuardTimer = 0.15f;
                    ToggleMagazineOrLoad();
                    break;
                case ControlKind.PortCover:
                    if (_a.CoverDeg > 15.0)
                    {
                        // Culasse en arrière : le porte-culasse bloque le verrou du volet, rien ne se passe
                        if (_a.Carrier.X < 0.012)
                        {
                            _closingCover = true;
                            _openingCover = false;
                            _coverActionTimer = 0.65f;
                        }
                    }
                    else
                    {
                        // Le doigt décroche le clapet et l'accompagne jusqu'en butée (sans lui, le ressort le jette ouvert d'un coup).
                        // Départ au-delà de 3° : le loquet le lâche tout de suite.
                        _openingCover = true;
                        _closingCover = false;
                        _coverOpenTarget = Math.Max(_a.Cover.X, 3.5 * Mathf.Deg2Rad);
                        _coverActionTimer = (float)M16Action.CoverOpenDeg / Mathf.Max(1f, _coverOpenSpeedDeg) + 0.3f;
                    }
                    break;
                case ControlKind.ForwardAssist:
                    _assistHoldTimer = 0.20f;
                    PlaySfx(WeaponSfxId.SeatSmall, 0.6f);
                    if (_outOfBattery)
                    {
                        _outOfBattery = false;
                        _a.Breech.ExternalMin = 0;
                        ClearReportedMalfunction("Culasse verrouillée au poussoir !");
                    }
                    break;
            }
        }

        public override void ToggleMagazineOrLoad()
        {
            if (_a == null) return;
            MagButtonHold = 0.18f;
            if (!MagOut)
            {
                MagOut = true;
                _droppedMagRounds = _magUnseated ? _heldMagRounds : TakeMagazineKeepingJam();
                if (!_magUnseated) _heldMagRounds = _droppedMagRounds;
                // Chargeur vide : il tombe hors de l'écran. S'il reste des cartouches, il reste en main sous le puits
                // et peut être remis tel quel. Dans les deux cas un chargeur plein arrive en bas à gauche (PoseMagazine).
                if (_droppedMagRounds > 0) _looseMag.HoldAtWell();
                else
                {
                    _looseMag.Eject();
                    NotifyMagazineDropped();
                }
                _magUnseated = false;
                _stackHold = 0f;
                // La double alimentation bloque toujours la chambre une fois le chargeur sorti : le joueur doit retirer
                // la cartouche coincée à la main.
                if (_doubleFeedActive && _a.Breech != null)
                {
                    _a.Breech.Jammed = true;
                    _a.Breech.Feeding = true;
                    _a.Breech.FeedT = 0.42;
                    _a.Breech.ExternalMin = _a.Breech.JamX;
                }
            }
            else
            {
                // Chargeur déjà sorti : insertion rapide, qui respecte la culasse fermée.
                // Raccourci de test (aucune commande du jeu n'y mène) : le chargeur est placé sous le puits puis poussé.
                // Si l'ancien est tombé, c'est le chargeur plein qui est pris.
                if (_spareMag != null && !_spareUsed && !_looseMag.IsVisibleOut)
                {
                    _spareMag.Hide();
                    _spareUsed = true;
                    _droppedMagRounds = MagCapacity;
                }
                _looseMag.HoldAtWell();
                EndMagDrag(wasQuickClick: true);
            }
        }

        protected override void BeforeSim(float dt)
        {
            if (_a == null) return;

            Vector3 g = transform.InverseTransformDirection(Physics.gravity);
            _a.GravX = g.x; _a.GravY = g.y; _a.GravZ = g.z;

            // Butée avant de la culasse pendant un défaut de verrouillage ou une double alimentation
            if (_a.Breech != null)
            {
                double ext = 0.0;
                if (_outOfBattery) ext = Math.Max(ext, OutOfBatteryStopX);
                if (_doubleFeedActive) ext = Math.Max(ext, _a.Breech.JamX);
                _a.Breech.ExternalMin = ext;
            }

            // Cheminée et défaut de verrouillage en attente : déclenchés au bon point du cycle de la culasse
            if (_pendingDynamicArmed)
            {
                if (_pendingDynamic == MalfunctionType.Stovepipe && _a.Carrier.X >= M16Action.EjectAt - 0.004 && _a.Carrier.V < 0.8)
                {
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    _a.SetStovepipe();
                    ReportMalfunction(MalfunctionType.Stovepipe, "CHEMINÉE (Défaut d'éjection)", "Tirez le levier d'armement vers l'arrière (ou glissez la douille hors de la fenêtre)", lowerRisk: true);
                }
                else if (_pendingDynamic == MalfunctionType.OutOfBattery && _a.Carrier.X > 0.025 && _a.Carrier.V < -0.1)
                {
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    _outOfBattery = true;
                    _a.Breech.ExternalMin = OutOfBatteryStopX;
                    ReportMalfunction(MalfunctionType.OutOfBattery, "DÉFAUT DE VERROUILLAGE (Culasse entrouverte)", "Cliquez sur le poussoir d'aide à la fermeture pour verrouiller la culasse", lowerRisk: true);
                }
            }

            // Impulsion de libération de l'arrêtoir
            if (_releaseTimer > 0f)
            {
                _releaseTimer -= Time.deltaTime;
                _a.ReleasePressed = true;
                _a.CatchPressed = false;
            }
            else
            {
                _a.ReleasePressed = false;
                // Le doigt lâche l'arrêtoir dès que la culasse y est accrochée : c'est alors l'appui de la culasse qui le
                // garde levé. Sans ça, réarmer avec un chargeur non vide se refaisait attraper par l'arrêtoir.
                if (_a.BoltCatch.Holding
                    || (!_draggingHandle && _a.Carrier.X < M16Action.CatchAt - 0.005))
                    _a.CatchPressed = false;
            }

            // Le cache-poussière ne bouge que sur un clic (ou s'ouvre sous le choc de la culasse), il ne se referme jamais seul
            var ch = _a.Hand("cover");
            if (ch != null)
            {
                if (_coverActionTimer > 0f) _coverActionTimer -= Time.deltaTime;
                if (_closingCover)
                {
                    bool latched = _a.CoverLatch != null && _a.CoverLatch.Holding && _a.CoverDeg < 0.25;
                    if (_a.Carrier.X >= 0.012 || latched || _coverActionTimer <= 0f)
                    {
                        _closingCover = false;
                        ch.Holding = false;
                    }
                    else
                    {
                        // Poussé au-delà de la butée 0 rad pour que CoverLatch (jeu de 5e-5 rad) s'enclenche à coup sûr
                        ch.Holding = true;
                        ch.Target = -0.02;
                    }
                }
                else if (_openingCover)
                {
                    double open = M16Action.CoverOpenDeg * Mathf.Deg2Rad;
                    _coverOpenTarget = Math.Min(open, _coverOpenTarget + _coverOpenSpeedDeg * Mathf.Deg2Rad * Time.deltaTime);
                    if (_a.CoverDeg >= M16Action.CoverOpenDeg - 3.0 || _coverActionTimer <= 0f)
                    {
                        // En butée : le doigt lâche, le ressort le tient ouvert
                        _openingCover = false;
                        ch.Holding = false;
                    }
                    else
                    {
                        // Le doigt retient le clapet contre son ressort et le laisse s'ouvrir à la vitesse réglée
                        ch.Holding = true;
                        ch.Target = _coverOpenTarget;
                    }
                }
                else
                {
                    ch.Holding = false;
                }
            }

            // Impulsion du poussoir d'aide à la fermeture
            var ah = _a.Hand("assist");
            if (ah != null)
            {
                if (_assistHoldTimer > 0f)
                {
                    _assistHoldTimer -= Time.deltaTime;
                    ah.Holding = true;
                    ah.Target = M16Action.AssistStroke;
                }
                else
                {
                    ah.Holding = false;
                }
            }

            // Libellés et état des commandes
            if (_selectorZone != null)
                _selectorZone.Label = $"Sélecteur [{ModeLabel}] (Cliquer pour changer)";

            if (_magReleaseGuardTimer > 0f) _magReleaseGuardTimer -= Time.deltaTime;
            if (_boltCatchGuardTimer > 0f) _boltCatchGuardTimer -= Time.deltaTime;

            if (_boltCatchZone != null)
            {
                bool heldOpen = _a.BoltCatch != null && _a.BoltCatch.Holding;
                bool canManualLock = _draggingHandle && _a.Carrier.X >= M16Action.CatchAt - 0.004;
                _boltCatchZone.IsInteractable = (heldOpen || canManualLock) && _boltCatchGuardTimer <= 0f;
                _boltCatchZone.Label = heldOpen
                    ? "Arrêtoir de culasse — Cliquer pour relâcher la culasse"
                    : "Arrêtoir de culasse — Cliquer pour bloquer la culasse ouverte";
                _boltCatchZone.GlowColor = heldOpen
                    ? new Color(0.15f, 0.92f, 1.0f, 0.92f)
                    : new Color(1.0f, 0.72f, 0.15f, 0.92f);
            }

            if (_portCoverZone != null)
            {
                bool coverOpen = _a.CoverDeg > 15.0;
                _portCoverZone.IsInteractable = true;
                if (coverOpen)
                {
                    _portCoverZone.Label = _a.Carrier.X >= 0.012
                        ? "Cache-poussière (Fermer la culasse d'abord — le transporteur bloque le loquet)"
                        : "Cache-poussière (Cliquer pour fermer — stoppe l'encrassement !)";
                }
                else
                {
                    _portCoverZone.Label = "Cache-poussière [FERMÉ] (Cliquer pour ouvrir)";
                }
            }

            if (_magReleaseZone != null)
            {
                bool boltCatchActive = _boltCatchZone != null && _boltCatchZone.IsInteractable;
                bool magEmpty = !MagOut && (_magUnseated ? _heldMagRounds <= 0 : _a.MagRounds <= 0);
                _magReleaseZone.IsInteractable = !MagOut && _magReleaseGuardTimer <= 0f;
                _magReleaseZone.Label = "Verrou de chargeur (Cliquer pour éjecter le chargeur)";

                if (boltCatchActive && !MagOut)
                {
                    // Les deux boutons voisins sont en concurrence directe (distance au bord du bouton) avec une légère
                    // préférence contextuelle : verrou de chargeur si chargeur vide, arrêtoir de culasse sinon.
                    _magReleaseZone.ClickThroughReceiver = true;
                    if (magEmpty)
                    {
                        _magReleaseZone.ScreenPickRadiusPx = _favoredButtonPickRadiusPx;
                        _magReleaseZone.PickPriorityBias = -_favoredButtonBiasPx;
                        _boltCatchZone.ScreenPickRadiusPx = _otherButtonPickRadiusPx;
                        _boltCatchZone.PickPriorityBias = 0f;
                    }
                    else
                    {
                        _boltCatchZone.ScreenPickRadiusPx = _favoredButtonPickRadiusPx;
                        _boltCatchZone.PickPriorityBias = -_favoredButtonBiasPx;
                        _magReleaseZone.ScreenPickRadiusPx = _otherButtonPickRadiusPx;
                        _magReleaseZone.PickPriorityBias = 0f;
                    }
                }
                else
                {
                    if (_boltCatchZone != null)
                    {
                        _boltCatchZone.ScreenPickRadiusPx = _favoredButtonPickRadiusPx;
                        _boltCatchZone.PickPriorityBias = 0f;
                    }
                    _magReleaseZone.ClickThroughReceiver = false;
                    _magReleaseZone.ScreenPickRadiusPx = 18f;
                    _magReleaseZone.PickPriorityBias = 0f;
                }
            }

            if (_spareMagZone != null)
                _spareMagZone.IsInteractable = _spareMag != null && _spareMag.CanGrab;

            if (_magBodyZone != null)
            {
                _magBodyZone.IsInteractable = MagOut ? _looseMag.CanGrab : true;
                _magBodyZone.Label = MagOut && _looseMag.IsFree
                    ? $"Chargeur, {_droppedMagRounds} cartouche(s) (Glisser jusqu'au puits de chargeur)"
                    : MagOut
                    ? (_a.Carrier.X < M16Action.StripAt - 0.006
                        ? "Chargeur (Glisser fermement vers le HAUT — culasse fermée !)"
                        : "Chargeur (Glisser vers le HAUT pour engager)")
                    : _magUnseated
                    ? "Chargeur MAL ENGAGÉ (Cliquer pour TAPER / Glisser vers le HAUT !)"
                    : "Chargeur (Glisser vers le BAS pour retirer)";
            }

            if (_jammedRoundZone != null)
            {
                bool stove = _a.Breech != null && _a.Breech.Stovepipe;
                _jammedRoundZone.IsInteractable = _doubleFeedActive || stove;
                if (stove)
                    _jammedRoundZone.Label = "Douille en cheminée (Glisser hors de la fenêtre !)";
                else if (_doubleFeedActive)
                {
                    bool relieved = _a.Carrier.X >= M16Action.CatchAt - 0.010 && MagOut;
                    _jammedRoundZone.Label = relieved
                        ? "Cartouche coincée (Glisser HORS de la chambre !)"
                        : "Cartouche coincée (Bloquer la culasse et retirer le chargeur d'abord !)";
                }
            }
        }

        protected override void UpdateMalfunctionState(float dt)
        {
            if (_a == null || _a.Breech == null) return;

            // Vérifie si les gestes du joueur ont résolu l'incident en cours.
            // Défaut de verrouillage : la culasse est d'abord venue buter sur l'arrêt du défaut ; seul un geste du joueur (réarmer) la renvoie
            // plus loin. Sans ça, la culasse encore en course au moment du défaut le résolvait toute seule.
            if (ActiveMalfunction != MalfunctionType.OutOfBattery) _outOfBatterySettled = false;

            if (ActiveMalfunction == MalfunctionType.OutOfBattery)
            {
                if (_a.Carrier.X <= OutOfBatteryStopX + 0.003)
                {
                    _outOfBatterySettled = true;
                }
                else if (_outOfBatterySettled && _a.Carrier.X > 0.025)
                {
                    _outOfBattery = false;
                    _a.Breech.ExternalMin = 0;
                    ClearReportedMalfunction("Verrouillage rétabli !");
                }
            }
            else if (ActiveMalfunction == MalfunctionType.Dud)
            {
                bool stillDud = _a.Chamber == Chamber.Live && _a.KindAt(0) == RoundKind.Dud;
                if (!stillDud && !_a.Breech.CaseOnBolt)
                {
                    ClearReportedMalfunction("Cartouche défectueuse éjectée !");
                }
            }
            else if (ActiveMalfunction == MalfunctionType.Stovepipe)
            {
                if (!_a.Breech.Stovepipe)
                    ClearReportedMalfunction("Cheminée résolue !");
            }
            else if (ActiveMalfunction == MalfunctionType.UnseatedMag)
            {
                if (!_magUnseated && !MagOut && _a.Chamber == Chamber.Live)
                    ClearReportedMalfunction("Tap-Rack réussi !");
                else if (!_magUnseated && !MagOut)
                    IncidentHint = "Chargeur verrouillé ! Tirez maintenant le levier d'armement (ARMER)";
            }
            else if (ActiveMalfunction == MalfunctionType.DoubleFeed)
            {
                if (!_doubleFeedActive)
                {
                    ClearReportedMalfunction("Double alimentation résolue !");
                }
                else
                {
                    bool boltRelieved = _a.Carrier.X >= M16Action.CatchAt - 0.010;
                    if (!boltRelieved)
                        IncidentHint = "Étape 1/3 : Tirez le levier d'armement + Clic D / Arrêtoir pour bloquer ouvert";
                    else if (!MagOut)
                        IncidentHint = "Étape 2/3 : Retirez le chargeur (bouton d'éjection ou glisser vers le bas)";
                    else
                        IncidentHint = "Étape 3/3 : Saisissez et GLISSEZ la cartouche coincée hors de la chambre !";
                }
            }
        }

        protected override void CollectFixHighlightParts(List<Transform> targets)
        {
            if (_a == null) return;
            switch (ActiveMalfunction)
            {
                case MalfunctionType.UnseatedMag:
                    if (_magUnseated || MagOut)
                    {
                        if (_mag != null && _mag.T) targets.Add(_mag.T);
                        var fp = GetPart("MagazineFloorplate");
                        if (fp != null && fp.T) targets.Add(fp.T);
                    }
                    else
                    {
                        if (_handleZone != null) targets.AddRange(_handleZone.Parts);
                    }
                    break;

                case MalfunctionType.OutOfBattery:
                    if (_assist != null) foreach (var p in _assist) if (p.T) targets.Add(p.T);
                    break;

                case MalfunctionType.Dud:
                    if (_handleZone != null) targets.AddRange(_handleZone.Parts);
                    break;

                case MalfunctionType.Stovepipe:
                    if (_round != null && _round.T) targets.Add(_round.T);
                    if (_handleZone != null) targets.AddRange(_handleZone.Parts);
                    break;

                case MalfunctionType.DoubleFeed:
                    bool boltRelieved = _a.Carrier.X >= M16Action.CatchAt - 0.010;
                    if (!boltRelieved)
                    {
                        if (_handleZone != null) targets.AddRange(_handleZone.Parts);
                        if (_catch != null && _catch.T) targets.Add(_catch.T);
                    }
                    else if (!MagOut)
                    {
                        if (_magReleaseZone != null) targets.AddRange(_magReleaseZone.Parts);
                        if (_mag != null && _mag.T) targets.Add(_mag.T);
                        var fp = GetPart("MagazineFloorplate");
                        if (fp != null && fp.T) targets.Add(fp.T);
                    }
                    else
                    {
                        if (_round != null && _round.T) targets.Add(_round.T);
                        if (_jammedRound2) targets.Add(_jammedRound2.transform);
                    }
                    break;
            }
        }

        protected override void PoseRig(float dt)
        {
            if (_a == null) return;
            float s = (float)_a.S;
            float h = (float)_a.ChargingHandle.X;
            float boltBack = (float)_a.BoltBack;
            float boltDeg = (float)(_a.Bolt.X * Mathf.Rad2Deg);

            for (int i = 0; i < _carrier.Length; i++) SetPose(_carrier[i], _carrier[i].Pos + Back * s, _carrier[i].Rot);
            for (int i = 0; i < _buffer.Length; i++) SetPose(_buffer[i], _buffer[i].Pos + Back * s, _buffer[i].Rot);
            for (int i = 0; i < _handle.Length; i++) SetPose(_handle[i], _handle[i].Pos + Back * h, _handle[i].Rot);

            if (_bolt.Length > 0)
            {
                Vector3 axisAt = _bolt[0].Pos;
                var q = Quaternion.AngleAxis(boltDeg, Back);
                for (int i = 0; i < _bolt.Length; i++)
                    SetPose(_bolt[i], axisAt + q * (_bolt[i].Pos - axisAt) + Back * boltBack, q * _bolt[i].Rot);
            }

            if (_firingPin != null)
            {
                double ham = _a.HammerModelDeg;
                double pin = _lower.HammerOnPinDeg;
                float struck = s < 0.0005f ? Mathf.Clamp01((float)((ham - (pin - 3.0)) / 3.0)) * RigFiringPinFired : 0f;
                SetPose(_firingPin, _firingPin.Pos + Back * s - Back * struck, _firingPin.Rot);
            }

            float ejectorIn = 0f;
            if (_ejector != null && _bolt.Length > 0)
            {
                var br = _a.Breech;
                double outNow = _a.EjectorOutNow;
                if (!(br != null && br.CaseOnBolt) && ((_a.Chamber != Chamber.Empty && boltBack < 0.0005f) || (br != null && br.Feeding && br.FeedT > 0.97) || (br != null && br.Stovepipe)))
                    outNow = 0.0;
                ejectorIn = Mathf.Clamp((float)(M16Action.EjectorStroke - outNow), 0f, (float)M16Action.EjectorStroke);
                Vector3 axisAt = _bolt[0].Pos;
                var q = Quaternion.AngleAxis(boltDeg, Back);
                SetPose(_ejector, axisAt + q * (_ejector.Pos - axisAt) + Back * boltBack - Vector3.forward * ejectorIn, q * _ejector.Rot);
            }

            if (_actionSpringMesh != null)
                _actionSpringMesh.SetLength(_actionSpringMesh.Rest - s);

            TurnGroup(_hammer, Vector3.right, (float)_a.HammerModelDeg);
            float trigDeg = (float)_a.TriggerModelDeg;
            float backPast = -(float)_a.HammerModelDeg;
            if (backPast > 0f)
            {
                float ride = IsA2 ? LerpTbl(RideHammerA2, RideTriggerA2, backPast) : LerpTbl(RideHammerA3, RideTriggerA3, backPast);
                if (ride > trigDeg) trigDeg = ride;
            }
            TurnGroup(_trigger, Vector3.right, trigDeg);
            TurnGroup(_autoSear, Vector3.right, (float)_a.AutoSearModelDeg);
            if (IsA2) TurnGroup(_burstCam, Vector3.right, (float)_a.BurstCamModelDeg);

            if (_selector != null)
            {
                var kind = _a.CurrentMode.Kind;
                float wantSel = kind == FireModeKind.Safe ? 90f : kind == FireModeKind.Semi ? 0f : -90f;
                _selDeg = Mathf.MoveTowards(_selDeg, wantSel, 900f * Time.deltaTime);
                TurnGroup(new[] { _selector }, Vector3.right, _selDeg);
            }

            if (_catch != null)
            {
                _catchDeg = Mathf.MoveTowards(_catchDeg, _a.CatchUp ? -9.3f : 0f, 420f * Time.deltaTime);
                TurnGroup(new[] { _catch }, Back, _catchDeg);
            }
            float plungerIn = LerpTbl(CatchDegTbl, PlungerMmTbl, Mathf.Max(0f, -_catchDeg)) * 0.001f;
            if (_catchPlunger != null)
                SetPose(_catchPlunger, _catchPlunger.Pos + Vector3.right * plungerIn, _catchPlunger.Rot);

            if (_latch != null)
            {
                bool offHome = h > LatchRecess * 0.25f;
                float wantLatch = _a.HandleLatchPressed ? LatchReleasedDeg : (offHome ? LatchRideDeg : 0f);
                _latchDeg = Mathf.MoveTowards(_latchDeg, wantLatch, 1500f * Time.deltaTime);
                Vector3 pin = _latch.Pos + Back * h;
                var ql = Quaternion.AngleAxis(_latchDeg, Vector3.down);
                SetPose(_latch, pin, ql * _latch.Rot);
            }

            TurnGroupAbout(_cover, CoverHinge, Back, (float)_a.CoverDeg);

            if (Cutaway != null && _cover != null)
            {
                bool coverOpenCut = _a.CoverDeg > DustCoverOpenCutDeg;
                if (!_coverCutSynced || coverOpenCut != _coverCutActive)
                {
                    _coverCutSynced = true;
                    _coverCutActive = coverOpenCut;
                    for (int i = 0; i < _cover.Length; i++)
                        if (_cover[i] != null) Cutaway.SetPartCutawayEnabled(_cover[i].T, coverOpenCut);
                }
                if (!Mathf.Approximately(_lastDustCoverSlotWidthMm, _dustCoverSlotWidthMm))
                {
                    _lastDustCoverSlotWidthMm = _dustCoverSlotWidthMm;
                    Vector4 win = DustCoverBandWindow();
                    for (int i = 0; i < _cover.Length; i++)
                        if (_cover[i] != null) Cutaway.SetPartWindow(_cover[i].T, win);
                }
            }

            float assistX = (float)_a.Assist.X;
            for (int i = 0; i < _assist.Length; i++) SetPose(_assist[i], _assist[i].Pos + AssistWay * assistX, _assist[i].Rot);
            if (_assistSpringMesh != null) _assistSpringMesh.SetLength(_assistSpringMesh.Rest - assistX);

            float wantBtn = MagButtonHold > 0f ? 0.0028f : (_magUnseated ? 0.0014f : 0f);
            _buttonTravel = Mathf.MoveTowards(_buttonTravel, wantBtn, 0.04f * Time.deltaTime);
            for (int i = 0; i < _magCatch.Length; i++) SetPose(_magCatch[i], _magCatch[i].Pos + Vector3.left * _buttonTravel, _magCatch[i].Rot);
            if (_magCatchSpringMesh != null) _magCatchSpringMesh.SetLength(_magCatchSpringMesh.Rest - _buttonTravel);

            _hammerSpringMesh?.Twist((float)_a.HammerModelDeg);
            _triggerSpringMesh?.Twist(trigDeg);
            _autoSearSpringMesh?.Twist((float)_a.AutoSearModelDeg);
            _portCoverSpringMesh?.Twist((float)_a.CoverDeg);
            if (_ejectorSpringMesh != null) _ejectorSpringMesh.SetLength(_ejectorSpringMesh.Rest - ejectorIn);
            if (_boltCatchSpringMesh != null) _boltCatchSpringMesh.SetLength(_boltCatchSpringMesh.Rest - plungerIn);
            if (_latchSpringMesh != null) _latchSpringMesh.SetLength(_latchSpringMesh.Rest - (_latchDeg / LatchReleasedDeg) * 0.0018f);

            PoseMagazine(dt);
            PoseChamberRound();
        }

        static Vector3 M16StackPos(int idx, bool odd)
        {
            float[] rp = Lockwork.M16A3.RigData.RoundPos;
            float x = rp[idx * 3];
            return new Vector3(odd ? -x : x, rp[idx * 3 + 1], rp[idx * 3 + 2]);
        }

        static Quaternion M16StackRot(int idx, bool odd)
        {
            float[] rr = Lockwork.M16A3.RigData.RoundRot;
            float x = rr[idx * 4], y = rr[idx * 4 + 1], z = rr[idx * 4 + 2], w = rr[idx * 4 + 3];
            return odd ? new Quaternion(x, -y, -z, w) : new Quaternion(x, y, z, w);
        }

        void PoseMagazine(float simDt)
        {
            if (_mag == null || !_mag.T) return;
            if (!_draggingMag)
            {
                float targetDrop = MagOut ? MagDropMeters : (_magUnseated ? _magUnseatedTargetDrop : 0f);
                _magDropNow = Mathf.MoveTowards(_magDropNow, targetDrop, 0.72f * Time.deltaTime);
            }
            MagSlideT = Mathf.Clamp01(_magDropNow / MagDropMeters);

            // Chargeur hors de l'arme : en main sous le puits, en chute (vide), ou libre (porté, posé en bas de la vue)
            Vector3 toWell = Vector3.down * MagDropMeters;
            Rect atWell = new Rect(_magRestRect.x + toWell.z, _magRestRect.y + toWell.y, _magRestRect.width, _magRestRect.height);
            // Sans cadrage (caméra libre de la vitrine) : coin bas gauche d'une vue fictive autour du chargeur
            Rect fallbackView = new Rect(atWell.xMin - 0.17f, atWell.yMin - 0.07f, 0.6f, 0.6f);
            Rect view = GetViewArea(fallbackView);
            float hiddenBelow = GetViewHiddenBelow(fallbackView);
            if (!MagOut)
            {
                if (_looseMag.Current != LooseMagazine.Phase.None) _looseMag.Seat();
            }
            else
            {
                if (_looseMag.Current == LooseMagazine.Phase.None) _looseMag.HoldAtWell();
                // Lâché encore engagé : il redescend du puits, puis pend dessous sans être guidé
                else if (_looseMag.Current == LooseMagazine.Phase.OnRail && !_draggingMag && _magDropNow >= MagDropMeters - 0.0005f)
                    _looseMag.HoldAtWell();
                _looseMag.Configure(view, hiddenBelow, atWell, LooseItems);
            }
            _looseMag.Tick(Time.deltaTime);

            SetPose(_mag, _mag.Pos + Vector3.down * _magDropNow + _looseMag.Offset, _mag.Rot);
            if (_looseMag.IsFree) IgnoreRecoil(_mag.T);
            Cutaway?.SetLateralOffset(_mag.T, _looseMag.Offset.x);

            // Chargeur plein : proposé dès que celui de l'arme est sorti (tombé ou resté en main), rangé dès qu'il est remis
            if (_spareMag != null)
            {
                if (!MagOut)
                {
                    _spareUsed = false;
                    _spareMag.Dismiss();
                }
                else if (!_spareUsed)
                {
                    _spareMag.Present(SpareMagDelay);
                }
                _spareMag.Configure(view, hiddenBelow, atWell, LooseItems);
                _spareMag.Tick(Time.deltaTime, transform, _mag.Pos + toWell, _mag.Rot);
                IgnoreRecoil(_spareMag.Root);
                Cutaway?.SetLateralOffset(_spareMag.Root, _spareMag.Offset.x);
            }

            int count = MagOut ? Mathf.Clamp(_droppedMagRounds, 0, MagCapacity)
                : (_magUnseated ? Mathf.Clamp(_heldMagRounds, 0, MagCapacity) : Mathf.Clamp(_a.MagRounds, 0, MagCapacity));

            if (!MagOut && !_magUnseated)
            {
                if (_prevMagCount > count && _prevMagCount >= 0)
                    _stackHold = 1f;
                _prevMagCount = count;

                var br = _a.Breech;
                float targetHold = 0f;
                if (br != null && br.Feeding && count < 30)
                    targetHold = (br.Jammed || _doubleFeedActive) ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 0.86f, (float)br.FeedT));

                float step = simDt > 0f ? simDt / 0.028f : 1f;
                _stackHold = _stackHold > targetHold
                    ? Mathf.MoveTowards(_stackHold, targetHold, step)
                    : targetHold;
            }
            else
            {
                _stackHold = 0f;
            }

            PoseMagazineContents(count, count < MagCapacity ? _stackHold : 0f);
        }

        // Pose l'intérieur du chargeur pour count cartouches : pile, planchette, ressort.
        // hold (0..1) : pile retenue un cran plus bas pendant qu'une cartouche est chambrée.
        void PoseMagazineContents(int count, float hold)
        {
            count = Mathf.Clamp(count, 0, MagCapacity);
            int m = Mathf.Min(count + 1, 30);
            bool odd = (count & 1) == 1;
            bool wasOdd = !odd;

            if (_magRounds != null)
            {
                for (int i = 0; i < _magRounds.Length; i++)
                {
                    var rt = _magRounds[i];
                    if (!rt) continue;
                    bool show = i < count;
                    if (rt.gameObject.activeSelf != show) rt.gameObject.SetActive(show);
                    if (!show) continue;

                    int j = Mathf.Min(i + 1, 29);
                    rt.localPosition = Vector3.Lerp(M16StackPos(i, odd), M16StackPos(j, wasOdd), hold);
                    rt.localRotation = Quaternion.Slerp(M16StackRot(i, odd), M16StackRot(j, wasOdd), hold);
                }
            }

            float[] fpos = Lockwork.M16A3.RigData.FollowerMovePos;
            float[] frot = Lockwork.M16A3.RigData.FollowerMoveRot;
            if (_magFollower != null && _magFollower.T && fpos.Length >= (m + 1) * 3)
            {
                var t0 = new Vector3(fpos[count * 3], fpos[count * 3 + 1], fpos[count * 3 + 2]);
                var t1 = new Vector3(fpos[m * 3], fpos[m * 3 + 1], fpos[m * 3 + 2]);
                var q0 = new Quaternion(frot[count * 4], frot[count * 4 + 1], frot[count * 4 + 2], frot[count * 4 + 3]);
                var q1 = new Quaternion(frot[m * 4], frot[m * 4 + 1], frot[m * 4 + 2], frot[m * 4 + 3]);
                var t = Vector3.Lerp(t0, t1, hold);
                var q = Quaternion.Slerp(q0, q1, hold);
                _magFollower.T.localPosition = q * _magFollowerRestLocalPos + t;
                _magFollower.T.localRotation = q * _magFollowerRestLocalRot;
            }

            _magSpringCurve?.SetCompression(Mathf.Min(30f, count + hold) / 30f);
        }

        void PoseChamberRound()
        {
            if (_round == null || !_roundRenderer) return;
            var br = _a.Breech;
            var ch = _a.Chamber;
            bool fed = (br != null && br.Feeding) || _doubleFeedActive;
            bool onBolt = br != null && br.CaseOnBolt;
            bool stove = br != null && br.Stovepipe;
            bool show = fed || onBolt || stove || ch != Chamber.Empty;
            if (_roundRenderer.enabled != show) _roundRenderer.enabled = show;

            // Seconde cartouche coincée pendant une double alimentation
            if (_jammedRound2)
            {
                bool show2 = _doubleFeedActive && !MagOut;
                if (_jammedRound2.activeSelf != show2) _jammedRound2.SetActive(show2);
                if (show2)
                {
                    Vector3 p2 = _round.Pos + Back * 0.044f + new Vector3(-0.0045f, -0.0115f, 0f) + _jamDragOffset * 0.45f;
                    Quaternion r2 = Quaternion.AngleAxis(-18f, Vector3.right) * Quaternion.AngleAxis(11f, Vector3.up) * _round.Rot;
                    _jammedRound2.transform.localPosition = p2;
                    _jammedRound2.transform.localRotation = r2;
                }
            }

            if (!show) return;

            bool spent = stove || (onBolt ? !br.CaseLive : !fed && ch == Chamber.Spent);
            if (spent != _shownSpent && _roundFilter)
            {
                _shownSpent = spent;
                _roundFilter.sharedMesh = spent && _caseMesh ? _caseMesh : _roundMesh;
            }

            if (onBolt)
            {
                CasePoseAt((float)_a.BoltBack, (float)(_a.CaseTurn * Mathf.Rad2Deg), out var cp, out var cr);
                SetPose(_round, cp, cr);
                return;
            }
            if (stove)
            {
                var stand = Quaternion.AngleAxis(-20f, Vector3.forward) * Quaternion.AngleAxis(-70f, Vector3.right);
                SetPose(_round, _round.Pos + Back * (float)_a.BoltBack + _jamDragOffset, stand * _round.Rot);
                return;
            }
            if (_doubleFeedActive)
            {
                Vector3 p1 = _round.Pos + Back * 0.036f + new Vector3(0.0035f, -0.0035f, 0f) + _jamDragOffset;
                Quaternion r1 = Quaternion.AngleAxis(-9f, Vector3.right) * Quaternion.AngleAxis(-8f, Vector3.up) * _round.Rot;
                SetPose(_round, p1, r1);
                return;
            }
            if (!fed)
            {
                SetPose(_round, _round.Pos, _round.Rot);
                return;
            }

            float[] rp = IsA2 ? Lockwork.M16A2.RigData.RoundPos : Lockwork.M16A3.RigData.RoundPos;
            float[] rr = IsA2 ? Lockwork.M16A2.RigData.RoundRot : Lockwork.M16A3.RigData.RoundRot;
            var top = new Vector3(rp[0], rp[1], rp[2]);
            var topRot = new Quaternion(rr[0], rr[1], rr[2], rr[3]);
            if (((_a.MagRounds + 1) & 1) == 1)
            {
                top.x = -top.x;
                topRot = new Quaternion(topRot.x, -topRot.y, -topRot.z, topRot.w);
            }
            Vector3 from = MagSeat + top;
            float t = Mathf.Clamp01((float)br.FeedT);
            float stripBack = (float)(M16Action.StripAt - M16Action.BoltPickUp);
            float fedBack = Mathf.Lerp(stripBack, 0f, t);
            float y = LerpTbl(FeedT, FeedHeadY, t) * 0.001f;
            float tilt = LerpTbl(FeedT, FeedTiltDeg, t);
            float x = from.x * (t <= 0.6f ? 1f - t : 0.4f * Mathf.Clamp01((0.75f - t) / 0.15f));
            Vector3 head = new Vector3(x, y, _round.Pos.z - fedBack);
            float ahead = tilt > 0.05f && y < 0f ? Mathf.Min(1f, -y / Mathf.Tan(tilt * Mathf.Deg2Rad)) : 1f;
            var aim = Quaternion.FromToRotation(Vector3.forward, new Vector3(-x, -y, ahead).normalized);
            SetPose(_round, head, Quaternion.Slerp(topRot, aim * _round.Rot, Mathf.SmoothStep(0f, 1f, t / 0.05f)));
        }

        void CasePoseAt(float back, float turnDeg, out Vector3 pos, out Quaternion rot)
        {
            Vector3 head = _round.Pos + Back * back;
            float cl = (float)(M16Action.ClawDeg * Mathf.Deg2Rad);
            Vector3 claw = new Vector3((float)M16Action.RimR * Mathf.Cos(cl), (float)M16Action.RimR * Mathf.Sin(cl), _round.Pos.z + 0.00009f) + Back * back;
            var q = Quaternion.AngleAxis(turnDeg, CaseAxis);
            pos = claw + q * (head - claw);
            rot = q * _round.Rot;
        }

        protected override void SpawnEjectedVisual(bool live)
        {
            if (_round == null || !_round.T || !_roundMesh) return;
            float ejBack = (float)(M16Action.EjectAt - M16Action.BoltPickUp);
            CasePoseAt(ejBack, (float)(M16Action.CaseLeavesAt * Mathf.Rad2Deg), out var pos, out var rot);
            double spin = _a.ReleaseSpin();
            _a.CaseThrow(spin, out double vx, out double vy, out double vz);

            var go = new GameObject(live ? "Ejected_556_Live" : "Ejected_556_Case");
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = (!live && _caseMesh) ? _caseMesh : _roundMesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (_roundRenderer) mr.sharedMaterials = _roundRenderer.sharedMaterials;

            Vector3 localVel = new Vector3((float)vx, (float)vy, (float)vz);
            if (localVel.magnitude < 0.8f) localVel = new Vector3(2.4f, 1.0f, -1.6f);
            Vector3 comLocal = new Vector3(0f, 0f, (float)M16Action.CaseCentre);
            SpawnFlyingCase(go, pos, rot, localVel, CaseAxis * (float)spin, comLocal, live);
            if (_roundRenderer) _roundRenderer.enabled = false;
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

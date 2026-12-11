using System;
using System.Collections.Generic;
using Lockwork.Glock17;
using Lockwork.Sim;
using UnityEngine;
using G = Lockwork.Glock17.G17Geometry;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Glock 17 Gen 5 interactif, animé par G17Action, G17Geometry et G17Rig de Lockwork : canon basculant à court
    /// recul, double ressort récupérateur télescopique, percuteur et détente Safe Action, vue en coupe de la chambre,
    /// du percuteur, de la mécanique de détente et du puits, insertion du chargeur glissé ou tapé sur culasse fermée.
    /// </summary>
    public sealed class G17InteractiveWeapon : RackRunWeapon
    {
        public G17InteractiveWeapon() : base(MalfunctionSettings.WithRisk(0.0035f, 0.16f)) { }

        G17Action _a;

        [Header("Défaut de verrouillage")]
        [Tooltip("Distance (millimètres) dont il faut pousser la glissière vers l'avant pour la remettre en batterie.")]
        [SerializeField, Range(0.5f, 15f)] private float _pushToBatteryMm = 3f;

        PartRest[] _slide, _striker, _round, _catch;
        PartRest _barrel, _fps, _extractor, _trigger, _safety, _bar, _stop, _lock, _catchSpring;
        PartRest _tube, _outer, _inner, _tspring, _tbearing, _magTube, _magFollower, _magSpring;
        Transform[] _magRounds;
        Vector3[] _magRoundBasePos;
        Quaternion[] _magRoundBaseRot;

        LinearSpringMesh _strikerSpring, _fpsSpring, _outerSpring, _innerSpring, _trigSpring, _lockSpring, _stopSpring;
        SkinnedMeshRenderer _catchSkin, _magSpringSkin;
        int _catchPressedIdx = -1, _magFullIdx = -1;
        MeshRenderer[] _roundR;
        Vector3[] _inBarrelPos;
        Quaternion[] _inBarrelRot;

        // Deuxième cartouche 9 mm coincée dans la culasse pendant une double alimentation
        GameObject _jammedRound2;

        Vector3 _magFollowerRestLocalPos;
        float _safetyDeg;
        float _stopDeg;
        float _stopDownTimer;
        float _catchTravel;
        bool _draggingSlide;
        float _slideDragStartX;
        int _prevMagCount = -1;
        float _stackHold;
        int _droppedMagRounds;

        // Chargeur glissé ou tapé, résistance de la culasse fermée
        bool _magUnseated;
        bool _draggingMag;
        bool _pullingSeatedMag;
        bool _startedPullFromSeated;
        float _magDropNow;
        float _magDragStartDrop;
        ClosedBoltPushTracker _closedBoltPush;
        bool _hitClosedBoltWall;
        const float MagPullUnlatchMeters = 0.012f; // tiré de 12 mm vers le bas, le chargeur engagé se décroche sans le bouton

        // Chargeur hors de l'arme : l'ancien tombe hors champ, un plein arrive par le coin bas gauche de la vue
        readonly LooseMagazine _looseMag = new LooseMagazine();
        const int MagCapacity = 17;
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
        int _heldMagRounds = 16;
        const float MagDropMeters = 0.145f;
        const float UnseatedClosedBoltDrop = 0.007f;
        const float UnseatedRecoilDrop = 0.016f;

        // Incidents
        bool _outOfBattery;
        bool _outOfBatterySettled;
        bool _doubleFeedActive;
        int _seenDuds;
        MalfunctionType _pendingDynamic = MalfunctionType.None;
        bool _pendingDynamicArmed;

        // Cartouche coincée sortie à la main
        bool _draggingJammed;
        Vector3 _jamDragOffset;
        float _nextJamTensionSound;

        WeaponControlZone _slideZone;
        WeaponControlZone _slideStopZone;
        WeaponControlZone _magReleaseZone;
        WeaponControlZone _magBodyZone;
        WeaponControlZone _jammedRoundZone;

        static readonly Vector3 Back = Vector3.back;
        static readonly Vector3 TriggerPin = U(G.PinX, 0, G.PinZ);
        static readonly Vector3 BarRivet = U(G.RivetX, 0, G.RivetZ);
        static readonly Vector3 Claw = U(G.BreechX, G.ClawY, G.ClawZ);
        static readonly Vector3 HeadRest = U(-4.12, 0, 0);
        static readonly Vector3 MagAxis = UDir(0.29904, 0, 0.95424);
        static readonly Vector3 ExtractorFulcrum = U(RigData.ExtractorPivotBlenderMm[0], RigData.ExtractorPivotBlenderMm[1], RigData.ExtractorPivotBlenderMm[2]);
        static readonly Vector3 SlideLockSpringAxis = UDir(RigData.SlideLockSpringAxisBlender[0], RigData.SlideLockSpringAxisBlender[1], RigData.SlideLockSpringAxisBlender[2]);
        static readonly Vector3 SlideStopSpringAxis = UDir(RigData.SlideStopSpringAxisBlender[0], RigData.SlideStopSpringAxisBlender[1], RigData.SlideStopSpringAxisBlender[2]);
        static readonly Vector3 CaseAxisU = MakeAxis(G.CaseAxis);
        static readonly Quaternion CaseTilt = Quaternion.AngleAxis((float)G.CaseNoseDownDeg, Vector3.right);
        const double OutOfBatteryStopX = 0.0052; // 5,2 mm en arrière : canon déverrouillé, le connecteur libère la détente

        static readonly MalfunctionType[] G17Malfunctions =
        {
            MalfunctionType.UnseatedMag,
            MalfunctionType.OutOfBattery,
            MalfunctionType.Dud,
            MalfunctionType.Stovepipe,
            MalfunctionType.DoubleFeed
        };

        static Vector3 U(double x, double y, double z) => new Vector3((float)(-y * 0.001), (float)(z * 0.001), (float)(x * 0.001));
        static Vector3 UDir(double x, double y, double z) => new Vector3((float)-y, (float)z, (float)x).normalized;
        static Vector3 MakeAxis(double[] w) { G.UnityAxis(w, out double x, out double y, out double z); return new Vector3((float)x, (float)y, (float)z).normalized; }

        protected override float RecoilBackImpulse => 0.012f;
        protected override float RecoilPitchImpulse => 1.45f;
        protected override float RecoilBoltKickScale => 0.0014f;

        // Sons propres au Glock 17 (Lockwork, G17Weapon.Sounds) : coup de 9 mm et glissière de pistolet
        static readonly Dictionary<WeaponSfxId, string> SoundStems = new Dictionary<WeaponSfxId, string>
        {
            { WeaponSfxId.Shot, "g17_shot" },
            { WeaponSfxId.CarrierRear, "g17_slide_rear" },
            { WeaponSfxId.CarrierHome, "g17_slide_home" },
        };
        protected override IReadOnlyDictionary<WeaponSfxId, string> WeaponSoundStems => SoundStems;
        protected override float DefaultRearLoudSpeed => 6f;
        protected override float DefaultHomeLoudSpeed => 6f;
        public override bool IsHeldOpen => _a != null && _a.SlideStop != null && _a.SlideStop.Holding;
        public override string ModeLabel => "SEMI-AUTO";
        public override Vector3 MagInsertAxisLocal => MagAxis;
        public override WeaponVisualState GetVisualState()
        {
            float slide = _a != null && G17Action.Stroke > 1e-6
                ? Mathf.Clamp01((float)(_a.S / G17Action.Stroke))
                : 0f;
            var magPhase = _looseMag.Current;
            bool inWeapon = !MagOut || magPhase == LooseMagazine.Phase.OnRail;
            bool spareCarried = _spareMag != null && _spareMag.Current == SpareMagazine.Phase.Carried;
            bool heldInHand = spareCarried || (MagOut && (magPhase == LooseMagazine.Phase.UnderWell
                || magPhase == LooseMagazine.Phase.Carried || magPhase == LooseMagazine.Phase.Returning));

            WeaponHandActivity activity = WeaponHandActivity.None;
            if (_draggingJammed) activity = WeaponHandActivity.JamClear;
            else if (_draggingSlide) activity = WeaponHandActivity.Slide;
            else if (_draggingMag || spareCarried || heldInHand) activity = WeaponHandActivity.Magazine;
            else if (_stopDownTimer > 0f || (_a != null && _a.StopUp)) activity = WeaponHandActivity.BoltCatch;
            else if (MagButtonHold > 0f) activity = WeaponHandActivity.MagButton;

            return new WeaponVisualState
            {
                SlideProgress = slide,
                MagazineInWeapon = inWeapon,
                MagazineHeldInHand = heldInHand,
                MagazineInsertProgress = 1f - MagSlideT,
                MagazineUnseated = _magUnseated,
                HandActivity = activity,
                Malfunction = ActiveMalfunction
            };
        }

        public override MalfunctionType[] SupportedMalfunctions => G17Malfunctions;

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
            _a = new G17Action();
            Action = _a;

            _a.SetMagazine(16, null, MagKind.Good);
            _a.DebugChamber(RoundKind.Good);
            _heldMagRounds = 16;

            _slide = GetParts("Slide", "SlideCoverPlate", "FrontSight", "FrontSightScrew", "RearSight", "ChannelLiner", "SpacerSleeve", "ExtractorDepressorPlunger", "EDPSpring", "SpringLoadedBearing");
            _striker = GetParts("FiringPin", "SpringCupLeft", "SpringCupRight");
            _round = GetParts("Case", "Primer", "Bullet");
            _catch = GetParts("MagCatch");

            _barrel = GetPart("Barrel");
            _fps = GetPart("FiringPinSafety");
            _extractor = GetPart("Extractor");
            _trigger = GetPart("Trigger");
            _safety = GetPart("TriggerSafety");
            _bar = GetPart("TriggerBar");
            _stop = GetPart("SlideStopLever");
            _lock = GetPart("SlideLock");
            _catchSpring = GetPart("MagCatchSpring");
            _tube = GetPart("RSA_Tube");
            _outer = GetPart("RSA_OuterSpring");
            _inner = GetPart("RSA_InnerSpring");
            _tspring = GetPart("TriggerSpring");
            _tbearing = GetPart("TriggerSpringBearing");
            _magTube = GetPart("MagTube");
            _magFollower = GetPart("MagFollower");
            _magSpring = GetPart("MagSpring");

            _inBarrelPos = new Vector3[_round.Length];
            _inBarrelRot = new Quaternion[_round.Length];
            if (_barrel != null)
            {
                var inv = Quaternion.Inverse(_barrel.Rot);
                for (int i = 0; i < _round.Length; i++)
                {
                    _inBarrelPos[i] = inv * (_round[i].Pos - _barrel.Pos);
                    _inBarrelRot[i] = inv * (_round[i].Rot);
                }
            }
            var rr = new List<MeshRenderer>();
            for (int i = 0; i < _round.Length; i++)
            {
                var mr = _round[i].T.GetComponent<MeshRenderer>();
                if (mr) rr.Add(mr);
            }
            _roundR = rr.ToArray();

            // Copie de cartouche pour montrer les deux cartouches d'une double alimentation
            if (_round.Length > 0)
            {
                _jammedRound2 = CloneRoundVisual(true, "DoubleFeed9mm_2");
                _jammedRound2.transform.SetParent(transform, false);
                _jammedRound2.SetActive(false);
            }

            if (_magTube != null && _magTube.T)
            {
                if (_magFollower != null && _magFollower.T)
                {
                    if (_magFollower.T.parent != _magTube.T) _magFollower.T.SetParent(_magTube.T, true);
                    Vector3 lp = _magFollower.T.localPosition;
                    if (lp.y < 0.055f) lp += MagAxis * 0.093702f;
                    _magFollowerRestLocalPos = lp;
                }
                if (_magSpring != null && _magSpring.T)
                {
                    _magSpringSkin = _magSpring.T.GetComponent<SkinnedMeshRenderer>();
                    if (_magSpringSkin && _magSpringSkin.sharedMesh)
                        _magFullIdx = _magSpringSkin.sharedMesh.GetBlendShapeIndex("Full");
                }
                var holder = _magTube.T.Find("LoadedRounds");
                if (holder)
                {
                    var list = new List<Transform>();
                    for (int i = 0; i < holder.childCount; i++) list.Add(holder.GetChild(i));
                    list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                    _magRounds = list.ToArray();
                    _magRoundBasePos = new Vector3[_magRounds.Length];
                    _magRoundBaseRot = new Quaternion[_magRounds.Length];
                    for (int i = 0; i < _magRounds.Length; i++)
                    {
                        _magRoundBasePos[i] = _magRounds[i].localPosition;
                        _magRoundBaseRot[i] = _magRounds[i].localRotation;
                    }
                }
            }

            if (_catchSpring != null && _catchSpring.T)
            {
                _catchSkin = _catchSpring.T.GetComponent<SkinnedMeshRenderer>();
                if (_catchSkin && _catchSkin.sharedMesh)
                    _catchPressedIdx = _catchSkin.sharedMesh.GetBlendShapeIndex("Pressed");
            }

            _strikerSpring = LinearSpringMesh.Create(GetPart("FiringPinSpring")?.T, transform, Vector3.forward, true);
            _fpsSpring = LinearSpringMesh.Create(GetPart("FiringPinSafetySpring")?.T, transform, Vector3.up, false);
            _outerSpring = LinearSpringMesh.Create(_outer?.T, transform, Vector3.forward, true);
            _innerSpring = LinearSpringMesh.Create(_inner?.T, transform, Vector3.forward, true);
            _trigSpring = LinearSpringMesh.Create(_tspring?.T, transform, Vector3.forward, false);
            _lockSpring = LinearSpringMesh.Create(GetPart("SlideLockSpring")?.T, transform, SlideLockSpringAxis, true);
            _stopSpring = LinearSpringMesh.Create(GetPart("SlideStopLeverSpring")?.T, transform, SlideStopSpringAxis, true);

            var fx = gameObject.AddComponent<WeaponBallisticsFx>();
            fx.Init(this, WeaponBallisticsFx.WeaponStyle.G17);

            if (_magTube != null && _magTube.T)
            {
                // Chargeur libre : emprise du chargeur engagé (pose de repos)
                _magRestRect = ComputeSideRect(_magTube.T, includeChildren: false);
                _magEntryRise = ComputeMagwellEntryRise(_magRestRect, GetPart("Frame")?.T, MagInsertAxisLocal, MagDropMeters);
                // Chargeur de rechange : copie du chargeur de l'arme, prise pendant qu'il est posé plein
                PoseMagazineContents(MagCapacity, 0f);
                _spareMag = SpareMagazine.Create(_magTube.T);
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
                    ReportMalfunction(MalfunctionType.Dud, "DÉFAUT DE PERCUSSION (Détente morte)", "Tirez la culasse vers l'arrière pour éjecter la cartouche et réarmer");
                }
                else if (_magUnseated && _a.Chamber == Chamber.Empty && ActiveMalfunction != MalfunctionType.UnseatedMag)
                {
                    ReportMalfunction(MalfunctionType.UnseatedMag, "CHARGEUR MAL ENGAGÉ", "Tapez / glissez le chargeur vers le haut, puis armez la culasse", lowerRisk: false);
                }
            };
            // Les incidents dynamiques partent des événements de la simulation, à l'instant mécanique exact.
            // Sondée une fois par image, la glissière du Glock (cycle plus court qu'une image) passait souvent
            // la fenêtre, et l'incident tombait plus tard, pendant un armement à la main.
            _a.OnEject += live =>
            {
                // La douille du coup tiré se coince dans la fenêtre. Pris à l'éjection, avant que la glissière
                // reparte chercher une cartouche : aucune cartouche du chargeur ne se perd.
                if (!live && _pendingDynamic == MalfunctionType.Stovepipe && _pendingDynamicArmed)
                {
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    // Douille restée dans la chambre et sortie plus tard à la main : pas de cheminée sous la main.
                    if (_draggingSlide) return;
                    _a.SetStovepipe();
                    ReportMalfunction(MalfunctionType.Stovepipe, "CHEMINÉE (Défaut d'éjection)", "Tirez la culasse vers l'arrière (ou glissez la douille 9 mm hors de la fenêtre)", lowerRisk: true);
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
                else if (_pendingDynamic == MalfunctionType.OutOfBattery && _pendingDynamicArmed)
                {
                    // La glissière revient avec sa cartouche et s'arrête avant le verrouillage.
                    _pendingDynamic = MalfunctionType.None;
                    _pendingDynamicArmed = false;
                    _outOfBattery = true;
                    _a.Breech.ExternalMin = OutOfBatteryStopX;
                    ReportMalfunction(MalfunctionType.OutOfBattery, "DÉFAUT DE VERROUILLAGE (Culasse entrouverte)", "Cliquez sur la culasse pour la pousser en avant (ou réarmez)", lowerRisk: true);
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

        protected override HashSet<string> GetOuterPartNames()
        {
            return new HashSet<string>(StringComparer.Ordinal)
            {
                "Slide", "Frame", "Barrel", "ChannelLiner", "SpacerSleeve", "RSA_Tube", "MagTube", "MagBasepad", "Backstrap"
            };
        }

        // Coupe partielle : fenêtres arrondies sur le percuteur, la chambre, la mécanique de détente et la pile du
        // chargeur. Organes de visée, bouche, rail, dos de poignée et talon du chargeur restent pleins.
        protected override Dictionary<string, CutawayRule> GetCutawayRules()
        {
            float hz = HeadRest.z;
            Color steelRim = new Color(0.84f, 0.88f, 0.93f, 1f);
            Color polyRim = new Color(0.68f, 0.73f, 0.79f, 1f);
            Color chamberRim = new Color(0.92f, 0.82f, 0.64f, 1f);
            return new Dictionary<string, CutawayRule>(StringComparer.Ordinal)
            {
                // Glissière : poche sur le percuteur, la culasse et la chambre
                { "Slide", CutawayRule.RoundedWindow(hz - 0.086f, hz + 0.042f, -0.016f, 0.036f, cornerRadiusMm: 7f, rimMm: 1.5f, rimColor: steelRim) },
                // Canon : fenêtre sur la chambre seulement
                { "Barrel", CutawayRule.RoundedWindow(hz - 0.014f, hz + 0.035f, -0.020f, 0.026f, cornerRadiusMm: 5f, rimMm: 1.4f, rimColor: chamberRim) },
                // Carcasse : puits de chargeur, barre de détente et bloc de verrouillage ; avant et dos de poignée pleins
                { "Frame", CutawayRule.RoundedWindow(hz - 0.106f, hz + 0.020f, -0.128f, 0.020f, cornerRadiusMm: 9f, rimMm: 1.6f, rimColor: polyRim) },
                // Chargeur : coupé sur toute sa hauteur pour voir les 17 cartouches, l'élévateur orange et le ressort
                { "MagTube", CutawayRule.FullHalf(rimMm: 1.3f, rimColor: polyRim) }
            };
        }

        protected override void BuildControlZones()
        {
            Controls.Clear();

            var trig = new WeaponControlZone { Id = "trigger", Label = "Détente (Maintenir Clic G pour tirer)", Kind = ControlKind.Trigger, ScreenPickRadiusPx = 28f };
            if (_trigger != null && _trigger.T) trig.Parts.Add(_trigger.T);
            if (_safety != null && _safety.T) trig.Parts.Add(_safety.T);
            Controls.Add(trig);

            _slideZone = new WeaponControlZone { Id = "slide", Label = "Culasse (Glisser pour armer / contrôler la chambre)", Kind = ControlKind.SlideDrag, ScreenPickRadiusPx = 36f };
            if (_slide != null && _slide.Length > 0 && _slide[0].T) _slideZone.Parts.Add(_slide[0].T);
            Controls.Add(_slideZone);

            _slideStopZone = new WeaponControlZone
            {
                Id = "slide_stop",
                Label = "Arrêtoir de culasse (Cliquer pour relâcher)",
                Kind = ControlKind.BoltCatch,
                ScreenPickRadiusPx = 28f,
                ClickThroughReceiver = true,
                GlowThroughReceiver = true,
                IsInteractable = false,
                GlowColor = new Color(0.15f, 0.92f, 1.0f, 0.90f)
            };
            if (_stop != null && _stop.T) _slideStopZone.Parts.Add(_stop.T);
            Controls.Add(_slideStopZone);

            _magReleaseZone = new WeaponControlZone { Id = "mag_release", Label = "Verrou de chargeur (Cliquer pour éjecter)", Kind = ControlKind.MagRelease, ScreenPickRadiusPx = 26f };
            if (_catch != null && _catch.Length > 0 && _catch[0].T) _magReleaseZone.Parts.Add(_catch[0].T);
            Controls.Add(_magReleaseZone);

            _magBodyZone = new WeaponControlZone { Id = "mag_body", Label = "Chargeur (Glisser vers le haut / Cliquer pour TAPER)", Kind = ControlKind.MagDrag, ScreenPickRadiusPx = 34f, IsInteractable = false };
            if (_magTube != null && _magTube.T) _magBodyZone.Parts.Add(_magTube.T);
            var bp = GetPart("MagBasepad");
            if (bp != null && bp.T) _magBodyZone.Parts.Add(bp.T);
            Controls.Add(_magBodyZone);

            if (_spareMag != null)
            {
                _spareMagZone = new WeaponControlZone { Id = "spare_mag", Label = "Chargeur plein (Glisser jusqu'au puits de chargeur)", Kind = ControlKind.LooseRoundDrag, ScreenPickRadiusPx = 34f, IsInteractable = false };
                _spareMagZone.Parts.Add(_spareMag.Root);
                var spareBasepad = bp != null ? _spareMag.Find(bp.T) : null;
                if (spareBasepad) _spareMagZone.Parts.Add(spareBasepad);
                Controls.Add(_spareMagZone);
            }

            _jammedRoundZone = new WeaponControlZone
            {
                Id = "jammed_round",
                Label = "Cartouche 9 mm coincée (Glisser hors de la chambre !)",
                Kind = ControlKind.JammedRoundDrag,
                ScreenPickRadiusPx = 36f,
                ClickThroughReceiver = true,
                IsInteractable = false
            };
            for (int i = 0; i < _round.Length; i++) if (_round[i].T) _jammedRoundZone.Parts.Add(_round[i].T);
            if (_jammedRound2) _jammedRoundZone.Parts.Add(_jammedRound2.transform);
            Controls.Add(_jammedRoundZone);
        }

        // Tirage d'un incident dynamique à chaque coup

        protected override void OnShotForDynamicRisk()
        {
            if (_a == null) return;

            if (_magUnseated && !MagOut)
            {
                _magUnseatedTargetDrop = UnseatedRecoilDrop;
                PlaySfx(WeaponSfxId.MagOut, 0.6f);
                ReportMalfunction(
                    MalfunctionType.UnseatedMag,
                    "CHARGEUR MAL ENGAGÉ (Délogé par le recul !)",
                    "Glissez le chargeur vers le haut ou cliquez sur le talon pour TAPER, puis armez la culasse",
                    lowerRisk: false);
                return;
            }

            if (ActiveMalfunction != MalfunctionType.None || _pendingDynamic != MalfunctionType.None) return;
            if (!RollDynamicMalfunction()) return;

            float r = UnityEngine.Random.value;
            bool hasMagRounds = !MagOut && !_magUnseated && _a.MagRounds > 0;
            // Double alimentation volontairement rare (~8 %) : c'est l'incident le plus long à résoudre.
            if (r < 0.40f)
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

        // Incidents scénarisés ou déclenchés par les boutons de test

        public override void TriggerMalfunction(MalfunctionType type, bool fromDynamicRoll = false)
        {
            if (_a == null) return;
            if (type != ActiveMalfunction) ResetJamFlagsForInject();

            switch (type)
            {
                case MalfunctionType.UnseatedMag:
                    MagOut = false;
                    _magUnseated = true;
                    _magUnseatedTargetDrop = UnseatedClosedBoltDrop;
                    _magDropNow = UnseatedClosedBoltDrop;
                    _heldMagRounds = Math.Max(1, _a.MagRounds > 0 ? _a.MagRounds : 16);
                    _a.TakeMagazine();
                    ReportMalfunction(
                        MalfunctionType.UnseatedMag,
                        "CHARGEUR MAL ENGAGÉ",
                        _a.Chamber == Chamber.Live
                            ? "Chargeur bloqué sous la culasse fermée ! Tapez / glissez-le vers le haut avant de tirer"
                            : "Glissez le chargeur vers le haut ou cliquez sur le talon pour TAPER, puis armez la culasse",
                        lowerRisk: !fromDynamicRoll);
                    break;

                case MalfunctionType.OutOfBattery:
                    _outOfBattery = true;
                    if (_a.Chamber == Chamber.Empty) _a.DebugChamber(RoundKind.Good);
                    _a.Breech.ExternalMin = OutOfBatteryStopX;
                    if (_a.Slide.X < OutOfBatteryStopX) { _a.Slide.X = OutOfBatteryStopX; _a.Slide.V = 0; }
                    ReportMalfunction(
                        MalfunctionType.OutOfBattery,
                        "DÉFAUT DE VERROUILLAGE (Culasse entrouverte)",
                        "Cliquez sur la culasse pour la pousser en avant (ou réarmez)",
                        lowerRisk: true);
                    break;

                case MalfunctionType.Dud:
                    _a.Breech.ExternalMin = 0;
                    _a.Slide.X = 0; _a.Slide.V = 0;
                    _a.DebugChamber(RoundKind.Dud);
                    _a.Striker.X = G17Action.PreCocked;
                    ReportMalfunction(
                        MalfunctionType.Dud,
                        "DÉFAUT DE PERCUSSION (Détente morte)",
                        "Tirez la culasse vers l'arrière pour éjecter la cartouche défectueuse et réarmer",
                        lowerRisk: true);
                    break;

                case MalfunctionType.Stovepipe:
                    _a.Breech.ExternalMin = 0;
                    _a.SetStovepipe();
                    ReportMalfunction(
                        MalfunctionType.Stovepipe,
                        "CHEMINÉE (Défaut d'éjection)",
                        "Tirez la culasse vers l'arrière (ou glissez la douille 9 mm hors de la fenêtre)",
                        lowerRisk: true);
                    break;

                case MalfunctionType.DoubleFeed:
                    if (MagOut || _magUnseated || _a.MagRounds < 2)
                    {
                        MagOut = false;
                        _magUnseated = false;
                        _magDropNow = 0f;
                        _a.SetMagazine(15, null, MagKind.Good);
                        _heldMagRounds = 15;
                    }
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
            _a.Breech.FeedT = 0.40;
            _a.Breech.FeedKind = RoundKind.Good;
            _a.Breech.Jammed = true;
            _a.Breech.ExternalMin = _a.Breech.JamX;
            _a.Slide.X = Math.Max(_a.Slide.X, _a.Breech.JamX);
            _a.Slide.V = 0;
            if (_jammedRound2) _jammedRound2.SetActive(true);
            ReportMalfunction(
                MalfunctionType.DoubleFeed,
                "DOUBLE ALIMENTATION (Deux cartouches 9 mm coincées)",
                "1) Bloquer la culasse ouverte  2) Retirer le chargeur  3) Glisser la cartouche hors de la chambre",
                lowerRisk: lowerRisk);
        }

        // Commandes

        public override void BeginSlideDrag()
        {
            base.BeginSlideDrag();
            _draggingSlide = true;
            _slideDragStartX = (float)_a.Slide.X;
            var h = _a.Hand("slide");
            if (h != null)
            {
                h.Holding = true;
                h.Target = _a.Slide.X;
            }
        }

        public override void UpdateSlideDrag(float metersBack)
        {
            var h = _a.Hand("slide");
            if (h == null) return;
            h.Holding = true;
            h.Target = Math.Max(0.0, Math.Min(G17Action.Stroke, _slideDragStartX + metersBack));

            // Défaut de verrouillage : pousser la glissière vers l'avant la remet en batterie (comme un coup de paume)
            if (_outOfBattery && metersBack <= -_pushToBatteryMm * 0.001f)
                PushToBattery();
        }

        void PushToBattery()
        {
            if (!_outOfBattery || _a == null || _a.Breech == null) return;
            _outOfBattery = false;
            _a.Breech.ExternalMin = 0;
            ClearReportedMalfunction("Culasse verrouillée !");
        }

        public override void EndSlideDrag()
        {
            base.EndSlideDrag();
            _draggingSlide = false;
            var h = _a.Hand("slide");
            if (h != null) h.Holding = false;
        }

        public override void OnSlideQuickClick()
        {
            PushToBattery();
        }

        // Chargeur : glissé vers le haut ou tapé, contre la résistance de la culasse fermée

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
                _a.Breech.FeedT = 0.40;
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
                // Chargeur libre : il suit le pointeur. Dès qu'il entre dans le puits par son ouverture (jamais par le
                // côté), le puits le guide et la poussée continue de là où il se trouve.
                if (_looseMag.Carry(localDeltaMeters, MagAxis, MagDropMeters, _magEntryRise, out float rise))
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
                Vector3 riseOffset = MagAxis * (MagDropMeters - _magDropNow);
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
            bool slideClosed = _a.Slide.X < G17Action.StripAt - 0.005;

            // Culasse fermée : verrouiller le chargeur demande un effort réel (pousser loin, pousser vite, ou les deux)
            float targetDrop = _magDragStartDrop - metersUp;
            if (slideClosed && targetDrop < UnseatedClosedBoltDrop)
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

            bool slideClosed = _a.Slide.X < G17Action.StripAt - 0.005;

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
                    if (!slideClosed)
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
                // Lâché loin de l'arme : il retourne à son emplacement d'attente, ou sous le puits si le chargeur
                // plein occupe cet emplacement
                _looseMag.Release(backToWell: _spareMag != null && _spareMag.IsOffered);
                return;
            }

            if (_magDropNow <= 0.002f || (!slideClosed && _magDropNow <= 0.020f))
            {
                SeatMagazineHome();
            }
            else if (_magDropNow <= 0.055f)
            {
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
            float metersUp = Vector3.Dot(localDeltaMeters, MagAxis);
            if (_spareHandoff)
            {
                // Le puits a pris le chargeur : la suite du geste est celle du chargeur de l'arme
                UpdateMagDrag(metersUp, localDeltaMeters);
                return;
            }
            if (!_spareMag.Carry(localDeltaMeters, MagAxis, MagDropMeters, _magEntryRise, out float rise, out Vector3 residual)) return;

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

        // Le chargeur plein entre dans l'axe du puits, à la hauteur rise de la course : il devient le chargeur de
        // l'arme. L'ancien, s'il était encore là (en main sous le puits), est chassé et tombe.
        void TakeSpareMagazine(float rise, Vector3 residual)
        {
            float lift = _spareMag.Offset.x;
            if (_looseMag.IsVisibleOut)
            {
                _spareMag.DiscardAs(MagAxis * (MagDropMeters - _magDropNow) + _looseMag.Offset);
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
            int rounds = MagOut ? Mathf.Clamp(_droppedMagRounds, 0, 17) : Math.Max(0, _heldMagRounds);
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
                    IncidentHint = "Chargeur verrouillé ! Tirez maintenant la culasse (ARMER)";
            }
        }

        // Cartouche coincée sortie à la main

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
                _jamDragOffset = Vector3.ClampMagnitude(localDeltaMeters, 0.040f);
                if (localDeltaMeters.magnitude > 0.020f)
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
                bool slideRelieved = _a.Slide.X >= G17Action.StopAt - 0.006;
                bool magDropped = MagOut;
                if (!slideRelieved || !magDropped)
                {
                    _jamDragOffset = Vector3.ClampMagnitude(localDeltaMeters * 0.12f, 0.0024f);
                    // La cartouche coincée sous la tension du ressort ne fait que tressaillir
                    if (Time.unscaledTime >= _nextJamTensionSound)
                    {
                        _nextJamTensionSound = Time.unscaledTime + 0.45f;
                        PlaySfx(WeaponSfxId.Detent, 0.4f);
                    }
                    return;
                }

                _jamDragOffset = Vector3.ClampMagnitude(localDeltaMeters, 0.045f);
                if (localDeltaMeters.magnitude > 0.024f)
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

            if (_round.Length > 0)
            {
                PlaySfx(WeaponSfxId.RoundClick, 0.5f);
                var go = CloneRoundVisual(true, "Cleared_9mm_DoubleFeed");
                Vector3 vel = pullDirLocal.normalized * 1.2f + new Vector3(0.8f, 0.5f, 0f);
                SpawnFlyingCase(go, HeadRest + Back * 0.020f + pullDirLocal, Quaternion.identity, vel, new Vector3(5f, 7f, 3f), new Vector3(0f, 0f, 0.012f), live: true);
            }
            ClearReportedMalfunction("Double alimentation dégagée à la main !");
        }

        public override void ToggleHoldOpenOrRelease()
        {
            if (_a == null) return;
            if (_a.SlideStop.Holding)
            {
                _stopDownTimer = 0.14f;
                PlaySfx(WeaponSfxId.Dry, 0.2f);
            }
            else if (_a.Slide.X >= G17Action.StopAt - 0.003)
            {
                _a.StopUp = true;
                PlaySfx(WeaponSfxId.Dry, 0.15f);
            }
        }

        public override void OnControlClick(WeaponControlZone zone)
        {
            if (zone == null || _a == null) return;
            switch (zone.Kind)
            {
                case ControlKind.BoltCatch:
                    ToggleHoldOpenOrRelease();
                    break;
                case ControlKind.MagRelease:
                    ToggleMagazineOrLoad();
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
                // et peut être remis tel quel. Dans les deux cas un chargeur plein arrive en bas de la vue (PoseMagazine).
                if (_droppedMagRounds > 0) _looseMag.HoldAtWell();
                else
                {
                    _looseMag.Eject();
                    NotifyMagazineDropped();
                }
                _magUnseated = false;
                _stackHold = 0f;
                if (_doubleFeedActive && _a.Breech != null)
                {
                    _a.Breech.Jammed = true;
                    _a.Breech.Feeding = true;
                    _a.Breech.FeedT = 0.40;
                    _a.Breech.ExternalMin = _a.Breech.JamX;
                }
            }
            else
            {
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

            if (_a.Breech != null)
            {
                double ext = 0.0;
                if (_outOfBattery) ext = Math.Max(ext, OutOfBatteryStopX);
                if (_doubleFeedActive) ext = Math.Max(ext, _a.Breech.JamX);
                _a.Breech.ExternalMin = ext;
            }

            if (_stopDownTimer > 0f)
            {
                _stopDownTimer -= Time.deltaTime;
                _a.StopDown = true;
                _a.StopUp = false;
            }
            else
            {
                _a.StopDown = false;
                // Le pouce lâche l'arrêtoir dès que la culasse y est accrochée : c'est alors l'appui de la culasse qui
                // le garde levé. Sans ça, racker avec un chargeur non vide se refaisait attraper par l'arrêtoir.
                if (_a.SlideStop.Holding
                    || (!_draggingSlide && _a.Slide.X < G17Action.StopAt - 0.004))
                    _a.StopUp = false;
            }

            if (_slideZone != null)
            {
                _slideZone.Label = _outOfBattery
                    ? "Culasse NON VERROUILLÉE (Cliquer pour pousser / Glisser pour armer !)"
                    : "Culasse (Glisser pour armer / contrôler la chambre)";
            }

            if (_slideStopZone != null)
            {
                bool heldOpen = _a.SlideStop != null && _a.SlideStop.Holding;
                bool canManualLock = _draggingSlide && _a.Slide.X >= G17Action.StopAt - 0.003;
                _slideStopZone.IsInteractable = heldOpen || canManualLock;
                _slideStopZone.Label = heldOpen ? "Arrêtoir de culasse — Cliquer pour relâcher" : "Arrêtoir de culasse — Cliquer pour bloquer ouvert";
                _slideStopZone.GlowColor = heldOpen
                    ? new Color(0.15f, 0.92f, 1.0f, 0.90f)
                    : new Color(1.0f, 0.72f, 0.15f, 0.90f);
            }

            if (_magReleaseZone != null)
            {
                _magReleaseZone.IsInteractable = !MagOut;
                _magReleaseZone.Label = "Verrou de chargeur (Cliquer pour éjecter le chargeur)";
            }

            if (_spareMagZone != null)
                _spareMagZone.IsInteractable = _spareMag != null && _spareMag.CanGrab;

            if (_magBodyZone != null)
            {
                _magBodyZone.IsInteractable = MagOut ? _looseMag.CanGrab : true;
                _magBodyZone.Label = MagOut && _looseMag.IsFree
                    ? $"Chargeur, {_droppedMagRounds} cartouche(s) (Glisser jusqu'au puits de chargeur)"
                    : MagOut
                    ? (_a.Slide.X < G17Action.StripAt - 0.005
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
                    _jammedRoundZone.Label = "Douille 9 mm en cheminée (Glisser hors de la fenêtre !)";
                else if (_doubleFeedActive)
                {
                    bool relieved = _a.Slide.X >= G17Action.StopAt - 0.006 && MagOut;
                    _jammedRoundZone.Label = relieved
                        ? "Cartouche 9 mm coincée (Glisser HORS de la chambre !)"
                        : "Cartouche 9 mm coincée (Bloquer la culasse et retirer le chargeur d'abord !)";
                }
            }
        }

        protected override void UpdateMalfunctionState(float dt)
        {
            if (_a == null || _a.Breech == null) return;

            // La culasse est d'abord venue buter sur l'arrêt du défaut ; seul un geste du joueur (réarmer) la renvoie
            // plus loin. Sans ça, la culasse encore en course au moment du défaut le résolvait toute seule.
            if (ActiveMalfunction != MalfunctionType.OutOfBattery) _outOfBatterySettled = false;

            if (ActiveMalfunction == MalfunctionType.OutOfBattery)
            {
                if (_a.Slide.X <= OutOfBatteryStopX + 0.003)
                {
                    _outOfBatterySettled = true;
                }
                else if (_outOfBatterySettled && _a.Slide.X > 0.015)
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
                    ClearReportedMalfunction("Cartouche défectueuse éjectée !");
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
                    IncidentHint = "Chargeur verrouillé ! Tirez maintenant la culasse (ARMER)";
            }
            else if (ActiveMalfunction == MalfunctionType.DoubleFeed)
            {
                if (!_doubleFeedActive)
                {
                    ClearReportedMalfunction("Double alimentation résolue !");
                }
                else
                {
                    bool slideRelieved = _a.Slide.X >= G17Action.StopAt - 0.006;
                    if (!slideRelieved)
                        IncidentHint = "Étape 1/3 : Tirez la culasse + Clic D / Arrêtoir pour bloquer ouvert";
                    else if (!MagOut)
                        IncidentHint = "Étape 2/3 : Retirez le chargeur (bouton d'éjection ou glisser vers le bas)";
                    else
                        IncidentHint = "Étape 3/3 : Saisissez et GLISSEZ la cartouche 9 mm hors de la chambre !";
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
                        if (_magTube != null && _magTube.T) targets.Add(_magTube.T);
                        var bp = GetPart("MagBasepad");
                        if (bp != null && bp.T) targets.Add(bp.T);
                    }
                    else
                    {
                        if (_slideZone != null) targets.AddRange(_slideZone.Parts);
                    }
                    break;

                case MalfunctionType.OutOfBattery:
                case MalfunctionType.Dud:
                    if (_slideZone != null) targets.AddRange(_slideZone.Parts);
                    break;

                case MalfunctionType.Stovepipe:
                    for (int i = 0; i < _round.Length; i++) if (_round[i].T) targets.Add(_round[i].T);
                    if (_slideZone != null) targets.AddRange(_slideZone.Parts);
                    break;

                case MalfunctionType.DoubleFeed:
                    bool slideRelieved = _a.Slide.X >= G17Action.StopAt - 0.006;
                    if (!slideRelieved)
                    {
                        if (_slideZone != null) targets.AddRange(_slideZone.Parts);
                        if (_stop != null && _stop.T) targets.Add(_stop.T);
                    }
                    else if (!MagOut)
                    {
                        if (_magReleaseZone != null) targets.AddRange(_magReleaseZone.Parts);
                        if (_magTube != null && _magTube.T) targets.Add(_magTube.T);
                        var bp = GetPart("MagBasepad");
                        if (bp != null && bp.T) targets.Add(bp.T);
                    }
                    else
                    {
                        for (int i = 0; i < _round.Length; i++) if (_round[i].T) targets.Add(_round[i].T);
                        if (_jammedRound2) targets.Add(_jammedRound2.transform);
                    }
                    break;
            }
        }

        protected override void PoseRig(float dt)
        {
            if (_a == null) return;
            float s = (float)_a.S;

            for (int i = 0; i < _slide.Length; i++) SetPose(_slide[i], _slide[i].Pos + Back * s, _slide[i].Rot);

            float strikerDelta = (float)(_a.Striker.X - G17Action.PreCocked);
            for (int i = 0; i < _striker.Length; i++) SetPose(_striker[i], _striker[i].Pos + Back * (s + strikerDelta), _striker[i].Rot);
            _strikerSpring?.SetLength(_strikerSpring.Rest - strikerDelta);

            float lift = (float)(_a.FpsLiftMm * 0.001);
            if (_fps != null) SetPose(_fps, _fps.Pos + Back * s + Vector3.up * lift, _fps.Rot);
            _fpsSpring?.SetLength(_fpsSpring.Rest - lift);

            var br = _a.Breech;
            bool rim = (_a.Chamber != Chamber.Empty && s < G17Action.UnlockedAt) || (br != null && (br.CaseOnBolt || br.Stovepipe || (br.Feeding && br.FeedT > 0.9)));
            if (_extractor != null)
            {
                float deg = rim ? 0f : -RigData.ExtractorEmptyDeg;
                var q = Quaternion.AngleAxis(deg, Vector3.up);
                Vector3 f = ExtractorFulcrum + Back * s;
                SetPose(_extractor, f + q * (_extractor.Pos + Back * s - f), q * _extractor.Rot);
            }

            if (_barrel != null)
            {
                BarrelPose(_a.S, out var bp, out var bq, _barrel.Pos, _barrel.Rot);
                SetPose(_barrel, bp, bq);
            }

            G.RecoilSprings(_a.S * 1000.0, out double co, out double ci);
            float o = (float)(co * 0.001);
            float inn = (float)(ci * 0.001);
            if (_tube != null) SetPose(_tube, _tube.Pos + Back * inn, _tube.Rot);
            _innerSpring?.SetLength(_innerSpring.Rest - inn);
            if (_outer != null) SetPose(_outer, _outer.Pos + Back * inn, _outer.Rot);
            _outerSpring?.SetLength(_outerSpring.Rest - o);

            float tdeg = (float)_a.TriggerDeg;
            var qt = Quaternion.AngleAxis(tdeg, Vector3.right);
            if (_trigger != null) SetPose(_trigger, TriggerPin + qt * (_trigger.Pos - TriggerPin), qt * _trigger.Rot);

            bool fingerOn = _a.TriggerShoe.X > 0.0002 || _a.TriggerInput > 0.01;
            _safetyDeg = Mathf.MoveTowards(_safetyDeg, fingerOn ? RigData.SafetyPressedDeg : 0f, 420f * Time.deltaTime);
            if (_safety != null)
            {
                Vector3 piv = TriggerPin + qt * (_safety.Pos - TriggerPin);
                SetPose(_safety, piv, Quaternion.AngleAxis(_safetyDeg, Vector3.right) * qt * _safety.Rot);
            }

            if (_bar != null)
            {
                G.BarFront(_a.TriggerShoe.X, out double fb, out double fu);
                G.BarPose(_a.TriggerShoe.X, _a.OnLug, out double tilt, out _);
                Vector3 rivet = BarRivet + Back * (float)(fb * 0.001) + Vector3.up * (float)(fu * 0.001);
                var qb = Quaternion.AngleAxis((float)(tilt * Mathf.Rad2Deg), Vector3.right);
                SetPose(_bar, rivet + qb * (_bar.Pos - BarRivet), qb * _bar.Rot);

                float grow = (float)(G.BearingBackMm(_a.TriggerShoe.X, _a.OnLug) * 0.001);
                _trigSpring?.SetLength(_trigSpring.Rest + grow);
                if (_tbearing != null) SetPose(_tbearing, _tbearing.Pos + Back * grow, _tbearing.Rot);
            }

            _stopDeg = Mathf.MoveTowards(_stopDeg, _a.StopShownUp ? (float)G.StopUpDeg : 0f, 220f * Time.deltaTime);
            if (_stop != null)
            {
                var qs = Quaternion.AngleAxis(_stopDeg, Vector3.right);
                SetPose(_stop, TriggerPin + qs * (_stop.Pos - TriggerPin), qs * _stop.Rot);
            }
            _stopSpring?.SetLength(_stopSpring.Rest - _stopDeg / (float)G.StopUpDeg * 0.00027f);

            float wantCatch = MagButtonHold > 0f ? 0.0020f : (_magUnseated ? 0.0010f : 0f);
            _catchTravel = Mathf.MoveTowards(_catchTravel, wantCatch, 0.03f * Time.deltaTime);
            for (int i = 0; i < _catch.Length; i++) SetPose(_catch[i], _catch[i].Pos + Vector3.right * _catchTravel, _catch[i].Rot);
            if (_catchSkin && _catchPressedIdx >= 0)
                _catchSkin.SetBlendShapeWeight(_catchPressedIdx, Mathf.Clamp01(_catchTravel / 0.0020f) * 100f);

            PoseMagazine(dt);
            PoseChamberRound();
        }

        Vector3 G17StackPos(int idx, bool mirrorX)
        {
            Vector3 p = _magRoundBasePos[idx];
            if (mirrorX) p.x = -p.x;
            return p;
        }

        Quaternion G17StackRot(int idx, bool mirrorX)
        {
            Quaternion r = _magRoundBaseRot[idx];
            return mirrorX ? new Quaternion(r.x, -r.y, -r.z, r.w) : r;
        }

        void PoseMagazine(float simDt)
        {
            if (_magTube == null || !_magTube.T) return;
            if (!_draggingMag)
            {
                float targetDrop = MagOut ? MagDropMeters : (_magUnseated ? _magUnseatedTargetDrop : 0f);
                _magDropNow = Mathf.MoveTowards(_magDropNow, targetDrop, 0.72f * Time.deltaTime);
            }
            MagSlideT = Mathf.Clamp01(_magDropNow / MagDropMeters);

            // Chargeur hors de l'arme : en main sous le puits, en chute (vide), ou libre (porté, posé en bas de la vue)
            Vector3 toWell = (-MagAxis) * MagDropMeters;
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

            SetPose(_magTube, _magTube.Pos - MagAxis * _magDropNow + _looseMag.Offset, _magTube.Rot);
            if (_looseMag.IsFree) IgnoreRecoil(_magTube.T);
            Cutaway?.SetLateralOffset(_magTube.T, _looseMag.Offset.x);

            // Chargeur plein : proposé dès que celui de l'arme est sorti (tombé ou resté en main), rangé dès qu'il
            // est remis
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
                _spareMag.Tick(Time.deltaTime, transform, _magTube.Pos + toWell, _magTube.Rot);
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
                if (br != null && br.Feeding && count < 17)
                    targetHold = (br.Jammed || _doubleFeedActive) ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 0.86f, (float)br.FeedT));

                float step = simDt > 0f ? simDt / 0.026f : 1f;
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

        // Pose l'intérieur du chargeur pour count cartouches : pile, élévateur, ressort.
        // hold : 0..1, pile retenue un cran plus bas pendant qu'une cartouche est chambrée.
        void PoseMagazineContents(int count, float hold)
        {
            count = Mathf.Clamp(count, 0, MagCapacity);
            bool mirrorNow = (count & 1) == 0;
            bool mirrorPrev = !mirrorNow;

            if (_magRounds != null && _magRoundBasePos != null)
            {
                int maxIdx = _magRounds.Length - 1;
                for (int i = 0; i < _magRounds.Length; i++)
                {
                    var rt = _magRounds[i];
                    if (!rt) continue;
                    bool show = i < count;
                    if (rt.gameObject.activeSelf != show) rt.gameObject.SetActive(show);
                    if (!show) continue;

                    int j = Mathf.Min(i + 1, maxIdx);
                    rt.localPosition = Vector3.Lerp(G17StackPos(i, mirrorNow), G17StackPos(j, mirrorPrev), hold);
                    rt.localRotation = Quaternion.Slerp(G17StackRot(i, mirrorNow), G17StackRot(j, mirrorPrev), hold);
                }
            }

            float effCount = Mathf.Min(17f, count + hold);
            float dropM = (effCount / 17f) * 0.093702f;
            if (_magFollower != null && _magFollower.T)
                _magFollower.T.localPosition = _magFollowerRestLocalPos - MagAxis * dropM;

            if (_magSpringSkin && _magFullIdx >= 0)
                _magSpringSkin.SetBlendShapeWeight(_magFullIdx, (effCount / 17f) * 100f);
        }

        void PoseChamberRound()
        {
            if (_round.Length == 0) return;
            var br = _a.Breech;
            var ch = _a.Chamber;
            bool fed = (br != null && br.Feeding) || _doubleFeedActive;
            bool onFace = br != null && br.CaseOnBolt;
            bool stove = br != null && br.Stovepipe;
            bool show = fed || onFace || stove || ch != Chamber.Empty;
            bool spent = stove || (onFace ? !br.CaseLive : !fed && ch == Chamber.Spent);

            if (_jammedRound2)
            {
                bool show2 = _doubleFeedActive && !MagOut;
                if (_jammedRound2.activeSelf != show2) _jammedRound2.SetActive(show2);
                if (show2)
                {
                    _jammedRound2.transform.localPosition = HeadRest + Back * 0.023f + new Vector3(-0.003f, -0.010f, 0f) + _jamDragOffset * 0.45f;
                    _jammedRound2.transform.localRotation = Quaternion.AngleAxis(-20f, Vector3.right) * Quaternion.AngleAxis(10f, Vector3.up);
                }
            }

            for (int i = 0; i < _roundR.Length; i++)
            {
                bool on = show && !(spent && _roundR[i].name == "Bullet");
                if (_roundR[i].enabled != on) _roundR[i].enabled = on;
            }
            if (!show) return;

            if (!fed && !onFace && !stove)
            {
                if (_barrel == null) return;
                BarrelPose(_a.S, out var bp, out var bq, _barrel.Pos, _barrel.Rot);
                for (int i = 0; i < _round.Length; i++)
                    SetPose(_round[i], bp + bq * _inBarrelPos[i], bq * _inBarrelRot[i]);
                return;
            }

            Vector3 head;
            Quaternion rot;
            if (_doubleFeedActive)
            {
                head = HeadRest + Back * 0.017f + new Vector3(0.0025f, -0.002f, 0f) + _jamDragOffset;
                rot = Quaternion.AngleAxis(-12f, Vector3.right) * Quaternion.AngleAxis(-9f, Vector3.up);
            }
            // La douille en cheminée passe avant une cartouche en cours d'alimentation : c'est elle qu'on voit.
            else if (stove)
            {
                head = HeadRest + Back * (float)_a.S + _jamDragOffset;
                rot = Quaternion.AngleAxis(-20f, Vector3.forward) * Quaternion.AngleAxis(-70f, Vector3.right);
            }
            else if (fed)
            {
                double fedS = G17Action.StripAt + (G17Action.LockedTravel - G17Action.StripAt) * br.FeedT;
                G.FeedPose(fedS * 1000.0, out double hx, out double hz, out double rise);
                head = U(hx + (HeadRest.z * 1000.0 - G.BreechX), 0, hz);
                rot = Quaternion.AngleAxis(-(float)rise, Vector3.right);
            }
            else
            {
                CasePoseAt((float)_a.S, (float)(_a.CaseTurn * Mathf.Rad2Deg), out head, out rot);
            }
            for (int i = 0; i < _round.Length; i++)
                SetPose(_round[i], head + rot * (_round[i].Pos - HeadRest), rot * _round[i].Rot);
        }

        static void BarrelPose(double s, out Vector3 pos, out Quaternion rot, Vector3 restPos, Quaternion restRot)
        {
            G.BarrelPose(s * 1000.0, out double back, out double tilt, out double pivotX);
            var q = Quaternion.AngleAxis(-(float)tilt, Vector3.right);
            Vector3 pivot = U(pivotX, 0, 0);
            Vector3 moved = restPos + Back * (float)(back * 0.001);
            pos = pivot + q * (moved - pivot);
            rot = q * restRot;
        }

        void CasePoseAt(float back, float turnDeg, out Vector3 head, out Quaternion rot)
        {
            Vector3 h = HeadRest + Back * back + Vector3.down * (float)(G.CaseDropMm * 0.001);
            Vector3 claw = Claw + Back * back;
            var q = Quaternion.AngleAxis(turnDeg, CaseAxisU);
            head = claw + q * (h - claw);
            rot = q * CaseTilt;
        }

        GameObject CloneRoundVisual(bool live, string goName)
        {
            var rootGo = new GameObject(goName);
            for (int i = 0; i < _round.Length; i++)
            {
                if (!live && _round[i].T.name == "Bullet") continue;
                var srcF = _round[i].T.GetComponent<MeshFilter>();
                var srcR = _round[i].T.GetComponent<MeshRenderer>();
                if (!srcF || !srcF.sharedMesh || !srcR) continue;
                var partGo = new GameObject(_round[i].T.name);
                partGo.transform.SetParent(rootGo.transform, false);
                partGo.transform.localPosition = _round[i].Pos - HeadRest;
                partGo.transform.localRotation = _round[i].Rot;
                partGo.AddComponent<MeshFilter>().sharedMesh = srcF.sharedMesh;
                partGo.AddComponent<MeshRenderer>().sharedMaterials = srcR.sharedMaterials;
            }
            return rootGo;
        }

        protected override void SpawnEjectedVisual(bool live)
        {
            // Cette douille va rester coincée en cheminée (voir OnEject) : elle ne s'envole pas. Marche parce que
            // RackRunWeapon s'abonne à OnEject avant le G17 : on passe ici avant que l'incident soit consommé.
            if (_round.Length == 0 || (!live && _pendingDynamic == MalfunctionType.Stovepipe && _pendingDynamicArmed && !_draggingSlide)) return;
            CasePoseAt((float)G17Action.CaseLeavesAt, (float)G.CaseLeavesDeg, out var head, out var rot);
            _a.CaseThrow(out double spin, out double vx, out double vy, out double vz);

            var rootGo = CloneRoundVisual(live, live ? "Ejected_9mm_Live" : "Ejected_9mm_Case");

            Vector3 localVel = new Vector3((float)-vy, (float)vz, (float)vx);
            if (localVel.magnitude < 0.7f) localVel = new Vector3(1.8f, 1.5f, -0.7f);
            Vector3 comLocal = new Vector3(0f, 0f, (float)(G.CaseCentreMm * 0.001));
            SpawnFlyingCase(rootGo, head, rot, localVel, CaseAxisU * (float)spin, comLocal, live);
            for (int i = 0; i < _roundR.Length; i++) _roundR[i].enabled = false;
        }
    }
}

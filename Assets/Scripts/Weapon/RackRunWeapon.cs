using System;
using System.Collections.Generic;
using Lockwork.Sim;
using UnityEngine;

namespace RackAndRun.Weapon
{
    public enum WeaponHandActivity
    {
        None,
        Slide,
        ChargingHandle,
        Magazine,
        MagButton,
        BoltCatch,
        ForwardAssist,
        PortCover,
        ShellLoad,
        JamClear
    }

    public struct WeaponVisualState
    {
        public float SlideProgress;
        public float ChargingHandleProgress;
        public bool MagazineInWeapon;
        public bool MagazineHeldInHand;
        public float MagazineInsertProgress;
        public bool MagazineUnseated;
        public bool LoadingShell;
        public float ShellLoadProgress;
        public WeaponHandActivity HandActivity;
        public MalfunctionType Malfunction;
    }

    public enum ControlKind
    {
        Trigger,
        SlideDrag,       // Poignée d'armement (M16), glissière (G17), pompe (M590)
        Selector,        // Sélecteur de tir, sûreté de queue de culasse
        BoltCatch,       // Arrêtoir de culasse (M16, visible et cliquable à travers la carcasse) ou de glissière (G17)
        MagRelease,      // Bouton d'arrêtoir de chargeur (M16, G17), fenêtre de chargement (M590)
        MagDrag,         // Chargeur (M16, G17) : glisser vers le haut, même culasse fermée, ou clic court pour le taper
        PortCover,       // Volet de fenêtre d'éjection (M16)
        ForwardAssist,   // Assistance à la fermeture (M16)
        ActionLock,      // Levier de verrou de pompe (M590)
        JammedRoundDrag, // Dégagement à la main : double alimentation, douille en cheminée, cartouche coincée du tube
        LooseRoundDrag   // Cartouche libre tenue à la main (M590) : la glisser jusqu'à la fenêtre de chargement
    }

    /// <summary>
    /// Une commande de l'arme manipulable à la souris (pas de démontage). Sélection par maillage ou emprise, avec une
    /// priorité possible à travers la carcasse (arrêtoir de culasse du M16).
    /// </summary>
    public sealed class WeaponControlZone
    {
        public string Id;
        public string Label;
        public ControlKind Kind;
        public List<Transform> Parts = new List<Transform>();
        public Vector3 LocalFallbackCenter;
        public float ScreenPickRadiusPx = 28f;
        public float PickPriorityBias;
        public bool ClickThroughReceiver;
        public bool GlowThroughReceiver;
        public bool IsInteractable = true;
        public Color GlowColor = new Color(0.15f, 0.92f, 1.0f, 0.90f);
    }

    /// <summary>
    /// Base commune des trois armes interactives, animées par la simulation mécanique de Lockwork (IMechanism).
    /// Gère le recul visuel, les douilles éjectées, la vue en coupe, les incidents (dynamiques et scénarisés) avec la
    /// mise en évidence des pièces à manipuler, et expose les commandes souris et l'état de l'arme (HUD, IA ennemie).
    /// </summary>
    [DisallowMultipleComponent]
    public abstract class RackRunWeapon : MonoBehaviour
    {
        protected RackRunWeapon() { }

        // Valeurs de départ des incidents propres à l'arme, gardées tant qu'elles ne sont pas changées dans l'Inspector.
        protected RackRunWeapon(MalfunctionSettings defaults)
        {
            _malfunctionSettings = defaults;
        }

        public string WeaponDisplayName = "Weapon";
        public int HotkeySlot = 1;

        [Header("Incidents de tir et risque dynamique")]
        [SerializeField] private MalfunctionSettings _malfunctionSettings = MalfunctionSettings.Default;

        [Header("Chargeur de rechange et cartouches libres")]
        [SerializeField] private LooseItemSettings _looseItems = LooseItemSettings.Default;
        [Tooltip("Course (mm) depuis la position « chargeur sorti sous le puits » jusqu'à l'ouverture du puits. En dessous le chargeur est libre, il n'est guidé qu'une fois engagé. 0 = calculé d'après les maillages.")]
        [SerializeField, Min(0f)] private float _magwellEntryOverrideMm = 0f;

        [Header("Insertion chargeur sur culasse fermée")]
        [SerializeField] private ClosedBoltInsertSettings _closedBoltEffort = ClosedBoltInsertSettings.Default;
        [Tooltip("Part de l'effort demandé à la souris (1 = réglage ci-dessus, plus petit = verrouillage plus facile).")]
        [SerializeField, Range(0.3f, 1f)] private float _closedBoltMouseEase = 0.85f;
        [Tooltip("Part de l'effort demandé à la manette : le curseur au joystick ne peut pas donner un coup sec comme la souris.")]
        [SerializeField, Range(0.3f, 1f)] private float _closedBoltGamepadEase = 0.6f;

        [Header("Sons (repris de Lockwork)")]
        [SerializeField] private WeaponSoundSettings _sounds = WeaponSoundSettings.Default;
        [Tooltip("Écrit dans la Console chaque bruit joué, avec l'incident en cours, et le début / la fin de chaque incident.")]
        [SerializeField] private bool _logSoundsToConsole;

        protected LooseItemSettings LooseItems => _looseItems;
        // Course et élan demandés réduits selon ce qui tient le chargeur : souris, ou curseur de la manette.
        protected ClosedBoltInsertSettings ClosedBoltInsert
        {
            get
            {
                var settings = _closedBoltEffort.Sanitized();
                float ease = RackAndRun.UI.GamepadCursor.IsActive ? _closedBoltGamepadEase : _closedBoltMouseEase;
                settings.PushDistanceMm *= ease;
                settings.SlamSpeedMps *= ease;
                settings.MinOverTravelMm = Mathf.Max(1f, settings.MinOverTravelMm * ease);
                return settings;
            }
        }

        public MalfunctionSettings MalfunctionConfig
        {
            get => _malfunctionSettings;
            set => _malfunctionSettings = value;
        }

        public IMechanism Action { get; protected set; }
        public WeaponCutaway Cutaway { get; protected set; }
        public List<WeaponControlZone> Controls { get; } = new List<WeaponControlZone>();

        protected readonly Dictionary<string, PartRest> Parts = new Dictionary<string, PartRest>();
        protected sealed class PartRest
        {
            public Transform T;
            public Vector3 Pos;
            public Quaternion Rot;
            public Vector3 Scale;
        }

        // État de l'arme et incident en cours, lus par le HUD et l'IA ennemie
        public WeaponState State { get; private set; } = WeaponState.Ready;
        public MalfunctionType ActiveMalfunction { get; protected set; } = MalfunctionType.None;
        public float CurrentMalfunctionRisk { get; protected set; }
        public string IncidentTitle { get; protected set; } = "";
        public string IncidentHint { get; protected set; } = "";
        public string LastClearedNotice { get; protected set; } = "";
        public float LastClearedTimer { get; protected set; }

        public event Action<WeaponState> OnWeaponStateChanged;
        public event Action<MalfunctionType, string> OnMalfunctionTriggered;
        public event Action<MalfunctionType> OnMalfunctionCleared;
        public event Action<bool> OnCaseEjected;
        public event Action OnMagazineDropped;

        readonly List<Transform> _fixHighlightBuf = new List<Transform>();
        readonly List<string> _guideControls = new List<string>();
        float _recentShotTimer;

        /// <summary>
        /// Munitions d'entraînement (tutoriel) : le chargeur reste plein et une cartouche revient en chambre après
        /// chaque coup, sans toucher à l'arme. Faux en jeu normal.
        /// </summary>
        public bool PracticeAmmo { get; set; }

        /// <summary>Arme avec chargeur amovible (Glock, M16), par opposition au tube du M590.</summary>
        public bool HasDetachableMagazine => Action != null && Action.FeedKind != FeedKind.Tube;

        /// <summary>Chargeur retiré de l'arme (en main ou tombé).</summary>
        public bool IsMagazineOut => MagOut;

        /// <summary>
        /// Fait clignoter des commandes (ids des zones de contrôle) pour guider le joueur, comme les pièces à manœuvrer
        /// pendant un incident. Sans argument : plus rien. Un incident en cours garde la priorité.
        /// </summary>
        public void SetGuideHighlights(params string[] controlIds)
        {
            _guideControls.Clear();
            if (controlIds != null) _guideControls.AddRange(controlIds);
        }

        // Sons
        WeaponVoice _voice;
        string _lastHammerCatch = "";
        bool _soundStateKnown;
        bool _prevMagSeated;
        int _prevTubeRounds;

        // Simulation et recul visuel
        public float SimTimeScale = 1.0f;
        Vector3 _baseWorldPos;
        Quaternion _baseWorldRot;
        bool _baseSaved;
        float _recoilBack, _recoilBackVel;
        float _recoilUp, _recoilUpVel;
        float _recoilPitch, _recoilPitchVel;
        float _recoilRoll, _recoilRollVel;

        // Armement rapide animé
        protected bool QuickRacking;
        protected float QuickRackTimer;
        protected bool QuickRackPushHome;

        // Éjection et insertion du chargeur
        protected bool MagOut;
        protected float MagSlideT; // 0 = engagé, 1 = complètement sorti
        protected float MagButtonHold;
        protected bool IsDraggingAnyControl;

        // Douilles et cartouches éjectées en vol (elles tournent autour de leur centre de masse)
        readonly List<EjectedShell> _shells = new List<EjectedShell>();
        sealed class EjectedShell
        {
            public GameObject Go;
            public Vector3 ComLocal;
            public Vector3 Vel;
            public Vector3 AngVelDeg;
            public float Age;
        }

        public static readonly List<RackRunWeapon> All = new List<RackRunWeapon>();

        protected virtual void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        protected virtual void OnDisable()
        {
            All.Remove(this);
            WeaponSfx.StopRails(this);

            // Encore active à sa désactivation : c'est la scène qui se décharge. Une arme rangée par la zone d'arme
            // (SetActive(false)) n'est pas celle du joueur et ne doit rien enregistrer.
            if (gameObject.activeSelf)
            {
                CaptureCarriedState();
            }
        }

        protected virtual void Awake()
        {
            var anim = GetComponent<Animator>();
            if (anim) anim.enabled = false;

            _baseWorldPos = transform.position;
            _baseWorldRot = transform.rotation;
            _baseSaved = true;

            CurrentMalfunctionRisk = Mathf.Clamp(_malfunctionSettings.BaseRisk, 0f, _malfunctionSettings.MaxRisk);

            CacheRestPoses();
            InitWeapon();
            _voice = new WeaponVoice(_sounds, WeaponSoundStems);
            Cutaway = new WeaponCutaway(transform, GetOuterPartNames(), GetCutawayRules());
            BuildControlZones();
            HookActionEvents();
            ApplyCarriedState();
            PoseRig(0f);
        }

        // ---- État reporté d'une scène à l'autre ----
        // Niveau suivant : l'arme repart exactement comme le joueur l'a laissée (munitions, chambre, culasse, chargeur,
        // sélecteur, incident en cours). Respawn : l'arme est neuve et chargée, seul le sélecteur (sûreté) est gardé.

        sealed class CarriedState
        {
            public string Key;
            public object Snapshot;
            public int Mode;
            public int MagRounds;
            public MalfunctionType Malfunction;
            public bool MagOut;
            public object Extra;
        }

        static bool _carryPending;
        static bool _keepModePending;
        static CarriedState _carried;
        static string _carriedModeKey;
        static int _carriedMode;

        // Domain reload désactivé : rien ne doit survivre d'une partie lancée dans l'éditeur à la suivante.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ClearCarriedState();

        /// <summary>L'arme de la scène qui se termine passe telle quelle dans le niveau suivant.</summary>
        public static void CarryStateToNextLevel() => _carryPending = true;

        /// <summary>Rechargement après une mort : l'arme repart neuve, mais garde la position du sélecteur.</summary>
        public static void KeepSelectorOnReload() => _keepModePending = true;

        /// <summary>Nouvelle partie : rien n'est reporté.</summary>
        public static void ClearCarriedState()
        {
            _carryPending = false;
            _keepModePending = false;
            _carried = null;
            _carriedModeKey = null;
        }

        // Le nom de l'objet distingue les variantes d'une même classe (M16A2 / M16A3).
        string CarryKey => $"{GetType().Name}/{name}";

        void CaptureCarriedState()
        {
            if (Action == null)
            {
                return;
            }

            if (_carryPending)
            {
                _carryPending = false;
                _carried = new CarriedState
                {
                    Key = CarryKey,
                    Snapshot = Action.Snapshot(),
                    Mode = Action.Mode,
                    MagRounds = Action.MagRounds,
                    Malfunction = ActiveMalfunction,
                    MagOut = MagOut,
                    Extra = SaveCarryExtra(),
                };
            }

            if (_keepModePending)
            {
                _keepModePending = false;
                _carriedModeKey = CarryKey;
                _carriedMode = Action.Mode;
            }
        }

        void ApplyCarriedState()
        {
            if (Action == null)
            {
                return;
            }

            if (_carried != null && _carried.Key == CarryKey)
            {
                CarriedState carried = _carried;
                _carried = null;
                if (carried.Malfunction == MalfunctionType.None)
                {
                    Action.Restore(carried.Snapshot);
                    ReleaseHands();
                    MagOut = carried.MagOut;
                    MagSlideT = carried.MagOut ? 1f : 0f;
                    LoadCarryExtra(carried.Extra);
                }
                else
                {
                    // Un incident ne se rejoue pas depuis une image de la simulation (l'arme et son affichage gardent
                    // chacun une part de son état) : même nombre de cartouches, puis l'incident est relancé à neuf.
                    Action.SetMagazine(Mathf.Max(0, carried.MagRounds), null, MagKind.Good);
                    Action.Mode = carried.Mode;
                    TriggerMalfunction(carried.Malfunction);
                }
                return;
            }

            if (_carriedModeKey == CarryKey)
            {
                Action.Mode = _carriedMode;
            }
        }

        // Une main qui tenait une pièce au moment du changement de scène ne la tient plus.
        void ReleaseHands()
        {
            foreach (IMember member in Action.Members)
            {
                IHandDrive hand = Action.Hand(member.Id);
                if (hand != null) hand.Holding = false;
            }
        }

        /// <summary>État propre à l'arme, hors simulation (chargeur tenu, sorti…), à reporter au niveau suivant.</summary>
        protected virtual object SaveCarryExtra() => null;

        protected virtual void LoadCarryExtra(object extra) { }

        void CacheRestPoses()
        {
            Parts.Clear();
            CacheRecursive(transform);
        }

        void CacheRecursive(Transform node)
        {
            for (int i = 0; i < node.childCount; i++)
            {
                var child = node.GetChild(i);
                // Les copies de cartouches rangées sous LoadedRounds et TubeShells ne sont pas des pièces
                if (child.name == "LoadedRounds" || child.name == "TubeShells") continue;
                if (!Parts.ContainsKey(child.name))
                {
                    Parts[child.name] = new PartRest
                    {
                        T = child,
                        Pos = transform.InverseTransformPoint(child.position),
                        Rot = Quaternion.Inverse(transform.rotation) * child.rotation,
                        Scale = child.localScale
                    };
                }
                CacheRecursive(child);
            }
        }

        protected PartRest GetPart(string name)
        {
            Parts.TryGetValue(name, out var p);
            return p;
        }

        protected PartRest[] GetParts(params string[] names)
        {
            var list = new List<PartRest>();
            for (int i = 0; i < names.Length; i++)
                if (Parts.TryGetValue(names[i], out var p)) list.Add(p);
            return list.ToArray();
        }

        protected void SetPose(PartRest p, Vector3 posInWeapon, Quaternion rotInWeapon)
        {
            if (p == null || !p.T) return;
            var t = p.T;
            if (t.parent == transform)
            {
                t.localPosition = posInWeapon;
                t.localRotation = rotInWeapon;
            }
            else
            {
                t.position = transform.TransformPoint(posInWeapon);
                t.rotation = transform.rotation * rotInWeapon;
            }
        }

        protected void TurnGroup(PartRest[] ps, Vector3 axis, float deg)
        {
            if (ps == null || ps.Length == 0 || ps[0] == null) return;
            Vector3 pin = ps[0].Pos;
            var q = Quaternion.AngleAxis(deg, axis);
            for (int i = 0; i < ps.Length; i++)
                if (ps[i] != null) SetPose(ps[i], pin + q * (ps[i].Pos - pin), q * ps[i].Rot);
        }

        protected void TurnGroupAbout(PartRest[] ps, Vector3 pivot, Vector3 axis, float deg)
        {
            if (ps == null) return;
            var q = Quaternion.AngleAxis(deg, axis);
            for (int i = 0; i < ps.Length; i++)
            {
                var p = ps[i];
                if (p == null) continue;
                Vector3 at = new Vector3(pivot.x, pivot.y, p.Pos.z);
                SetPose(p, at + q * (p.Pos - at), q * p.Rot);
            }
        }

        protected abstract void InitWeapon();
        protected abstract HashSet<string> GetOuterPartNames();
        protected virtual Dictionary<string, CutawayRule> GetCutawayRules() => null;
        protected abstract void BuildControlZones();
        protected abstract void BeforeSim(float dt);
        protected abstract void PoseRig(float dt);
        protected abstract void SpawnEjectedVisual(bool live);
        protected virtual float RecoilBackImpulse => 0.014f;
        protected virtual float RecoilPitchImpulse => 0.75f;
        protected virtual float RecoilBoltKickScale => 0.0012f;

        // Sons

        // Prises propres à l'arme qui remplacent les génériques (racines de fichiers dans Resources/Sfx).
        protected virtual IReadOnlyDictionary<WeaponSfxId, string> WeaponSoundStems => null;
        // Vitesse (m/s) de la pièce principale à laquelle sa butée arrière sonne à plein volume
        // (Lockwork : Recoil.RearLoud).
        protected virtual float DefaultRearLoudSpeed => 3f;
        // Idem pour le retour en batterie (Lockwork : Recoil.HomeLoud).
        protected virtual float DefaultHomeLoudSpeed => 3.5f;

        // Volume relatif, multiplié par les volumes de l'Inspector.
        protected void PlaySfx(WeaponSfxId id, float volume)
        {
            if (_voice == null || volume <= 0f) return;
            AudioClip clip = _voice.Pick(id);
            LogSound(id, clip);
            if (id == WeaponSfxId.Shot)
            {
                float shot = volume * _sounds.ShotVolume * _sounds.MasterVolume;
                WeaponSfx.Play(clip, shot, _sounds.PitchJitter, shot: true, tailVolume: shot * _sounds.ShotTailVolume);
                return;
            }
            WeaponSfx.Play(clip, volume * _sounds.MechanicsVolume * _sounds.MasterVolume, _sounds.PitchJitter);
        }

        // Messages de Console en anglais.
        void LogSound(WeaponSfxId id, AudioClip clip)
        {
            if (!_logSoundsToConsole || !Application.isPlaying) return;
            string clipName = clip ? clip.name : "no clip";
            string incident = ActiveMalfunction != MalfunctionType.None ? $" | malfunction: {ActiveMalfunction}" : "";
            Debug.Log($"[WeaponSfx] {WeaponDisplayName}: playing sound {id} ({clipName}){incident}", this);
        }

        // Chargeur engagé ou retiré, cartouche entrée dans le tube : lus sur l'état de la simulation à chaque image,
        // quel que soit le geste qui les a produits (glisser, clic, raccourci de test).
        void UpdateStateSounds()
        {
            bool seated = Action.MagSeated;
            int tube = Action.FeedKind == FeedKind.Tube ? Action.MagRounds : 0;
            if (_soundStateKnown)
            {
                if (Action.FeedKind == FeedKind.DetachableBox && seated != _prevMagSeated)
                    PlaySfx(seated ? WeaponSfxId.MagIn : WeaponSfxId.MagOut, seated ? 0.9f : 0.6f);
                if (tube > _prevTubeRounds)
                    PlaySfx(WeaponSfxId.RoundClick, 0.6f);
            }
            _soundStateKnown = true;
            _prevMagSeated = seated;
            _prevTubeRounds = tube;
        }

        // Pièce principale tirée ou accompagnée à la main : frottement sur ses rails et ressort récupérateur.
        void UpdateRailsSound()
        {
            float speed = Mathf.Abs((float)Action.V);
            // Un cycle de tir dure un vingtième de seconde et a ses deux chocs : seule une main lente fait frotter.
            bool byHand = (IsDraggingAnyControl || QuickRacking) && speed < 3f;
            float shut = Action.Stroke > 1e-6 ? Mathf.Clamp01((float)(Action.S / Action.Stroke)) : 0f;
            WeaponSfx.Rails(this, byHand ? speed : 0f, shut, _sounds.RailsVolume * _sounds.MasterVolume);
        }

        // Incidents

        /// <summary>Incidents que l'arme sait produire (liste des boutons de test du HUD).</summary>
        public virtual MalfunctionType[] SupportedMalfunctions => Array.Empty<MalfunctionType>();

        /// <summary>Vrai tant que le risque monte tout seul (volet de fenêtre du M16 ouvert, par exemple).</summary>
        public virtual bool IsPassiveRiskActive => false;
        public virtual string PassiveRiskReason => "";

        /// <summary>Déclenche tout de suite un incident (événement scénarisé ou bouton de test du HUD).</summary>
        public virtual void TriggerMalfunction(MalfunctionType type, bool fromDynamicRoll = false) { }

        // Appelé à chaque image : état de l'incident, consigne affichée et pièces à mettre en évidence.
        protected virtual void UpdateMalfunctionState(float dt) { }

        // Pièces qui doivent clignoter maintenant pour guider le prochain geste du joueur.
        protected virtual void CollectFixHighlightParts(List<Transform> targets) { }

        // Tirage d'un incident dynamique, juste après un coup.
        protected virtual void OnShotForDynamicRisk() { }

        public void SetDynamicMode(DynamicMalfunctionPreset preset)
        {
            _malfunctionSettings.DynamicMode = preset;
            if (preset == DynamicMalfunctionPreset.Off)
                CurrentMalfunctionRisk = 0f;
        }

        public void ResetMalfunctionRisk()
        {
            CurrentMalfunctionRisk = Mathf.Clamp(_malfunctionSettings.BaseRisk, 0f, _malfunctionSettings.MaxRisk);
        }

        protected float DynamicMultiplier =>
            _malfunctionSettings.DynamicMode == DynamicMalfunctionPreset.JungleMud
                ? Mathf.Max(1f, _malfunctionSettings.JungleMudMultiplier)
                : (_malfunctionSettings.DynamicMode == DynamicMalfunctionPreset.Normal ? 1f : 0f);

        protected void EscalateRiskFromShot()
        {
            float mult = DynamicMultiplier;
            if (mult <= 0f) return;
            CurrentMalfunctionRisk = Mathf.Min(_malfunctionSettings.MaxRisk, CurrentMalfunctionRisk + _malfunctionSettings.RiskPerShot * mult);
        }

        protected void LowerRiskAfterMalfunction()
        {
            CurrentMalfunctionRisk = Mathf.Max(
                _malfunctionSettings.BaseRisk,
                CurrentMalfunctionRisk * Mathf.Clamp01(_malfunctionSettings.RiskRetentionAfterMalfunction));
        }

        protected bool RollDynamicMalfunction()
        {
            if (_malfunctionSettings.DynamicMode == DynamicMalfunctionPreset.Off) return false;
            if (ActiveMalfunction != MalfunctionType.None) return false;
            if (CurrentMalfunctionRisk <= 0.0001f) return false;
            return UnityEngine.Random.value < CurrentMalfunctionRisk;
        }

        protected void ReportMalfunction(MalfunctionType type, string title, string hint, bool lowerRisk = true)
        {
            bool changed = ActiveMalfunction != type;
            ActiveMalfunction = type;
            IncidentTitle = title;
            IncidentHint = hint;
            if (changed && type != MalfunctionType.None)
            {
                if (lowerRisk) LowerRiskAfterMalfunction();
                if (_logSoundsToConsole) Debug.Log($"[Weapon] {WeaponDisplayName}: malfunction started: {type}", this);
                OnMalfunctionTriggered?.Invoke(type, title);
            }
        }

        protected void ClearReportedMalfunction(string clearedMsg = null)
        {
            if (ActiveMalfunction == MalfunctionType.None) return;
            var prev = ActiveMalfunction;
            ActiveMalfunction = MalfunctionType.None;
            IncidentTitle = "";
            IncidentHint = "";
            LastClearedNotice = string.IsNullOrEmpty(clearedMsg) ? $"Résolu : {GetMalfunctionShortName(prev)}" : clearedMsg;
            LastClearedTimer = 2.0f;
            if (_logSoundsToConsole) Debug.Log($"[Weapon] {WeaponDisplayName}: malfunction cleared: {prev}", this);
            OnMalfunctionCleared?.Invoke(prev);
        }

        public static string GetMalfunctionShortName(MalfunctionType t)
        {
            switch (t)
            {
                case MalfunctionType.UnseatedMag: return "Chargeur mal engagé";
                case MalfunctionType.OutOfBattery: return "Défaut de verrouillage";
                case MalfunctionType.Dud: return "Défaut de percussion";
                case MalfunctionType.Stovepipe: return "Cheminée";
                case MalfunctionType.DoubleFeed: return "Double alimentation";
                case MalfunctionType.ShortStroke: return "Pompage incomplet";
                case MalfunctionType.TubeDoubleFeed: return "Double alim. (tube)";
                default: return "Aucun";
            }
        }

        public static string GetStateLabel(WeaponState s)
        {
            switch (s)
            {
                case WeaponState.Ready: return "Prête";
                case WeaponState.Firing: return "Tir";
                case WeaponState.Reloading: return "Rechargement";
                case WeaponState.Malfunction: return "Incident";
                case WeaponState.Manipulating: return "Manipulation";
                default: return "Prête";
            }
        }

        public virtual string ModeLabel
        {
            get
            {
                if (Action == null || Action.Modes == null || Action.Modes.Count == 0) return "ACTIF";
                int idx = Mathf.Clamp(Action.Mode, 0, Action.Modes.Count - 1);
                string n = Action.Modes[idx].Name;
                if (n == "SAFE") return "SÛRETÉ";
                if (n == "SEMI") return "SEMI";
                if (n == "AUTO") return "AUTO";
                if (n == "BURST") return "RAFALE (3)";
                if (n == "FIRE") return "FEU";
                return n;
            }
        }

        public virtual string AmmoLabel
        {
            get
            {
                if (Action == null) return "";
                string ch = Action.Chamber == Chamber.Live ? "CHAMBRÉE" : Action.Chamber == Chamber.Spent ? "DOUILLE" : "VIDE";
                return $"Chambre : {ch}  |  Chargeur : {Action.MagRounds}/{Action.MagCapacity}" + (MagOut ? " (RETIRÉ)" : "");
            }
        }

        public virtual string ActionStateLabel
        {
            get
            {
                if (Action == null) return "";
                if (ActiveMalfunction != MalfunctionType.None) return $"INCIDENT : {GetMalfunctionShortName(ActiveMalfunction).ToUpperInvariant()}";
                if (IsHeldOpen) return "BLOQUÉE OUVERTE";
                if (Action.S > 0.005) return "OUVERTE";
                return "VERROUILLÉE";
            }
        }

        public virtual bool IsHeldOpen => false;

        public virtual WeaponVisualState GetVisualState()
        {
            float slide = Action != null && Action.Stroke > 1e-6
                ? Mathf.Clamp01((float)(Action.S / Action.Stroke))
                : 0f;
            return new WeaponVisualState
            {
                SlideProgress = slide,
                MagazineInWeapon = !MagOut,
                MagazineInsertProgress = 1f - MagSlideT,
                Malfunction = ActiveMalfunction
            };
        }

        protected void NotifyMagazineDropped()
        {
            OnMagazineDropped?.Invoke();
        }

        protected virtual void HookActionEvents()
        {
            if (Action == null) return;
            Action.OnShot += () =>
            {
                _recentShotTimer = 0.14f;
                PlaySfx(WeaponSfxId.Shot, 1f);
                AddRecoil(RecoilBackImpulse, RecoilPitchImpulse);
                EscalateRiskFromShot();
                OnShotForDynamicRisk();
            };
            Action.OnEject += live =>
            {
                PlaySfx(live ? WeaponSfxId.Feed : WeaponSfxId.Case, 0.3f);
                SpawnEjectedVisual(live);
            };
            Action.OnDry += () => PlaySfx(WeaponSfxId.Dry, 0.9f);
            Action.OnFeedStart += () => PlaySfx(WeaponSfxId.Feed, 0.6f);
            Action.OnImpact += (id, speed, end) =>
            {
                PlayImpactSound(id, (float)speed, end);
                if (speed < 0.25) return;
                if (id == Action.MainMember || id == "bolt" || id == "carrier" || id == "slide" || id == "forend")
                {
                    float sNorm = Mathf.Clamp01((float)speed / 6f);
                    float kick = (end == MemberEnd.Max ? 1f : -0.65f) * RecoilBoltKickScale * sNorm;
                    _recoilBackVel += kick * 26f;
                    _recoilPitchVel += (end == MemberEnd.Max ? 0.25f : -0.35f) * sNorm * 14f;
                }
            };
            Action.OnCaught += PlayCatchSound;
        }

        // Pièce en butée : la pièce principale à ses deux bouts, le volet de fenêtre, la poignée d'armement.
        void PlayImpactSound(string id, float v, MemberEnd end)
        {
            if (id == Action.MainMember)
            {
                float rear = _sounds.RearLoudSpeed > 0f ? _sounds.RearLoudSpeed : DefaultRearLoudSpeed;
                float home = _sounds.HomeLoudSpeed > 0f ? _sounds.HomeLoudSpeed : DefaultHomeLoudSpeed;
                if (end == MemberEnd.Max) PlaySfx(WeaponSfxId.CarrierRear, Mathf.Clamp01(v / Mathf.Max(0.01f, rear)));
                else PlaySfx(WeaponSfxId.CarrierHome, Mathf.Clamp01(v / Mathf.Max(0.01f, home)));
            }
            // Volet de tôle emboutie qui claque sur sa butée, puis repris par son loquet
            else if (id == "cover" && end == MemberEnd.Max && v > 0.5f) PlaySfx(WeaponSfxId.SeatSheet, Mathf.Clamp01(v / 40f) * 0.5f);
            else if (id == "cover" && end == MemberEnd.Min && v > 0.2f) PlaySfx(WeaponSfxId.Detent, 0.5f);
            else if (id == "handle" && end == MemberEnd.Min && v > 0.05f) PlaySfx(WeaponSfxId.SeatSmall, Mathf.Clamp01(v / 2f));
        }

        // Cran qui prend une pièce : chien armé ou relâché par le séparateur, culasse prise ouverte, verrou de pompe.
        void PlayCatchSound(string id)
        {
            switch (id)
            {
                case "trigger sear":
                case "sear":
                    // Pris par la gâchette juste après le séparateur : c'est la détente qu'on relâche après un tir
                    PlaySfx(_lastHammerCatch == "disconnector" ? WeaponSfxId.TriggerReset : WeaponSfxId.HammerCock, 0.45f);
                    break;
                case "bolt catch":
                case "slide stop":
                    PlaySfx(WeaponSfxId.Seat, 0.6f);
                    break;
                case "action lock":
                    PlaySfx(WeaponSfxId.Detent, 0.3f);
                    break;
            }
            if (id == "trigger sear" || id == "sear" || id == "disconnector" || id == "auto sear") _lastHammerCatch = id;
        }

        protected void AddRecoil(float backMeters, float pitchDeg)
        {
            _recoilBack = Mathf.Min(_recoilBack + backMeters * 0.35f, 0.032f);
            _recoilBackVel += backMeters * 22f;
            _recoilUpVel += backMeters * 2.2f;
            _recoilPitch = Mathf.Min(_recoilPitch + pitchDeg * 0.25f, 3.0f);
            _recoilPitchVel += pitchDeg * 14f;
            _recoilRollVel += UnityEngine.Random.Range(-1f, 1f) * pitchDeg * 4.0f;
        }

        // Replace un objet posé dans le repère de l'arme là où il serait sans le recul. Sert aux chargeurs et aux
        // cartouches sortis de l'arme : ils sont tenus à part et ne doivent pas sauter avec elle à chaque tir.
        protected void IgnoreRecoil(Transform t)
        {
            if (!t || !_baseSaved) return;
            Quaternion undo = _baseWorldRot * Quaternion.Inverse(transform.rotation);
            t.SetPositionAndRotation(_baseWorldPos + undo * (t.position - transform.position), undo * t.rotation);
        }

        protected void SpawnFlyingCase(GameObject visualClone, Vector3 localPos, Quaternion localRot, Vector3 localVel, Vector3 localAngVelRad, Vector3 comLocal = default, bool live = false)
        {
            if (!visualClone) return;
            visualClone.transform.SetPositionAndRotation(transform.TransformPoint(localPos), transform.rotation * localRot);
            visualClone.SetActive(true);
            _shells.Add(new EjectedShell
            {
                Go = visualClone,
                ComLocal = comLocal,
                Vel = transform.TransformDirection(localVel),
                AngVelDeg = transform.TransformDirection(localAngVelRad) * Mathf.Rad2Deg,
                Age = 0f
            });
            OnCaseEjected?.Invoke(live);
        }

        protected virtual void Update()
        {
            if (Action == null) return;
            float realDt = Mathf.Min(Time.deltaTime, 0.04f);
            float dt = realDt * Mathf.Clamp(SimTimeScale, 0.02f, 2f);

            if (_recentShotTimer > 0f) _recentShotTimer = Mathf.Max(0f, _recentShotTimer - realDt);
            if (LastClearedTimer > 0f) LastClearedTimer = Mathf.Max(0f, LastClearedTimer - realDt);

            // Encrassement passif (volet de fenêtre du M16 laissé ouvert dans la jungle, par exemple)
            if (IsPassiveRiskActive && DynamicMultiplier > 0f && ActiveMalfunction == MalfunctionType.None)
            {
                CurrentMalfunctionRisk = Mathf.Min(
                    _malfunctionSettings.MaxRisk,
                    CurrentMalfunctionRisk + _malfunctionSettings.OpenDustCoverRiskPerSec * DynamicMultiplier * realDt);
            }

            UpdateQuickRack(dt);
            if (MagButtonHold > 0f) MagButtonHold = Mathf.Max(0f, MagButtonHold - realDt);
            BeforeSim(dt);

            if (dt > 1e-6f) Action.Advance(dt);

            UpdateMalfunctionState(dt);
            if (PracticeAmmo) KeepPracticeAmmo();
            UpdateWeaponStateEnum();
            UpdateStateSounds();
            UpdateRailsSound();

            UpdateRecoil(dt);
            PoseRig(dt);
            UpdateEjectedShells(dt);
            UpdateThroughGlows();
            UpdateFixHighlights();
        }

        void UpdateWeaponStateEnum()
        {
            WeaponState next;
            if (ActiveMalfunction != MalfunctionType.None) next = WeaponState.Malfunction;
            else if (MagOut) next = WeaponState.Reloading;
            else if (IsDraggingAnyControl) next = WeaponState.Manipulating;
            else if (_recentShotTimer > 0f) next = WeaponState.Firing;
            else next = WeaponState.Ready;

            if (next != State)
            {
                State = next;
                OnWeaponStateChanged?.Invoke(State);
            }
        }

        void UpdateFixHighlights()
        {
            if (Cutaway == null) return;
            _fixHighlightBuf.Clear();
            if (ActiveMalfunction != MalfunctionType.None)
                CollectFixHighlightParts(_fixHighlightBuf);
            else if (_guideControls.Count > 0)
                CollectGuideParts(_fixHighlightBuf);

            if (_fixHighlightBuf.Count > 0)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6.5f);
                Color col = new Color(1.0f, 0.58f, 0.08f, 0.45f + 0.48f * pulse);
                Cutaway.SetFixHighlights(_fixHighlightBuf, col);
            }
            else
            {
                Cutaway.SetFixHighlights(null, Color.clear);
            }
        }

        void CollectGuideParts(List<Transform> targets)
        {
            foreach (var zone in Controls)
            {
                if (!_guideControls.Contains(zone.Id)) continue;
                foreach (var part in zone.Parts)
                    if (part) targets.Add(part);
            }
        }

        // Laisse finir le cycle du coup avant de recharger, et jamais pendant une manipulation.
        void KeepPracticeAmmo()
        {
            if (Action == null || ActiveMalfunction != MalfunctionType.None || MagOut || IsDraggingAnyControl || QuickRacking) return;
            if (Action.TimeSinceShot < 0.2) return;
            RefillPracticeAmmo();
        }

        protected virtual void RefillPracticeAmmo()
        {
            if (Action.MagSeated && Action.MagRounds < Action.MagCapacity)
                Action.SetMagazine(Action.MagCapacity, null, MagKind.Good);
            if (Action.Chamber != Chamber.Live && Action.S < 0.001)
                Action.DebugChamber(RoundKind.Good);
        }

        void UpdateRecoil(float dt)
        {
            if (!_baseSaved || dt <= 1e-6f) return;
            const float kBack = 320f, dBack = 35f;
            const float kPitch = 420f, dPitch = 40f;
            const float kRoll = 380f, dRoll = 36f;

            _recoilBackVel += (-kBack * _recoilBack - dBack * _recoilBackVel) * dt;
            _recoilBack = Mathf.Clamp(_recoilBack + _recoilBackVel * dt, -0.004f, 0.034f);

            _recoilUpVel += (-kPitch * _recoilUp - dPitch * _recoilUpVel) * dt;
            _recoilUp = Mathf.Clamp(_recoilUp + _recoilUpVel * dt, -0.003f, 0.006f);

            _recoilPitchVel += (-kPitch * _recoilPitch - dPitch * _recoilPitchVel) * dt;
            _recoilPitch = Mathf.Clamp(_recoilPitch + _recoilPitchVel * dt, -0.5f, 3.0f);

            _recoilRollVel += (-kRoll * _recoilRoll - dRoll * _recoilRollVel) * dt;
            _recoilRoll = Mathf.Clamp(_recoilRoll + _recoilRollVel * dt, -1.0f, 1.0f);

            if (Mathf.Abs(_recoilBack) < 1e-5f && Mathf.Abs(_recoilPitch) < 1e-3f && Mathf.Abs(_recoilRoll) < 1e-3f && Mathf.Abs(_recoilUp) < 1e-5f)
            {
                transform.position = _baseWorldPos;
                transform.rotation = _baseWorldRot;
            }
            else
            {
                Quaternion kickRot = Quaternion.AngleAxis(-_recoilPitch, Vector3.right) * Quaternion.AngleAxis(_recoilRoll, Vector3.forward);
                transform.rotation = _baseWorldRot * kickRot;
                transform.position = _baseWorldPos + _baseWorldRot * (Vector3.back * _recoilBack + Vector3.up * _recoilUp);
            }
        }

        void UpdateEjectedShells(float dt)
        {
            for (int i = _shells.Count - 1; i >= 0; i--)
            {
                var s = _shells[i];
                s.Age += dt;
                if (!s.Go || s.Age > 3.2f)
                {
                    if (s.Go) Destroy(s.Go);
                    _shells.RemoveAt(i);
                    continue;
                }
                s.Vel += Physics.gravity * dt;
                var t = s.Go.transform;
                Vector3 comWorld = t.TransformPoint(s.ComLocal);
                comWorld += s.Vel * dt;
                float angSpd = s.AngVelDeg.magnitude;
                if (angSpd > 1e-3f)
                {
                    Quaternion dq = Quaternion.AngleAxis(angSpd * dt, s.AngVelDeg / angSpd);
                    t.rotation = dq * t.rotation;
                }
                t.position = comWorld - (t.rotation * s.ComLocal);
            }
        }

        protected virtual void UpdateThroughGlows()
        {
            if (Cutaway == null) return;
            for (int i = 0; i < Controls.Count; i++)
            {
                var c = Controls[i];
                if (!c.GlowThroughReceiver) continue;
                for (int p = 0; p < c.Parts.Count; p++)
                    Cutaway.SetThroughReceiverGlow(c.Parts[p], c.IsInteractable, c.GlowColor);
            }
        }

        // Commandes de l'arme, appelées par l'interaction souris

        public virtual void SetTrigger(bool pulled)
        {
            if (Action != null) Action.TriggerInput = pulled ? 1.0 : 0.0;
        }

        public virtual void CycleSelector()
        {
            if (Action == null || Action.Modes == null || Action.Modes.Count <= 1) return;

            // Un cran peut être refusé (M16 : pas de SÛRETÉ chien abattu). On passe alors au suivant, sinon le
            // sélecteur resterait bloqué sur RAFALE ou AUTO.
            int count = Action.Modes.Count;
            int before = Action.Mode;
            for (int step = 1; step < count && Action.Mode == before; step++)
            {
                Action.Mode = (before + step) % count;
            }

            if (Action.Mode != before) PlaySfx(WeaponSfxId.Selector, 0.6f);
        }

        public virtual void BeginSlideDrag() { QuickRacking = false; IsDraggingAnyControl = true; }
        public virtual void UpdateSlideDrag(float metersBack) { }
        public virtual void EndSlideDrag() { IsDraggingAnyControl = false; }
        public virtual void OnSlideQuickClick() { }

        // Chargeur : glissé vers le haut pour l'insérer, ou clic court pour le taper
        public virtual void BeginMagDrag() { IsDraggingAnyControl = true; }
        public virtual void UpdateMagDrag(float metersUp) { }

        /// <summary>
        /// Glisser du chargeur avec le déplacement complet du pointeur depuis la saisie (repère de l'arme) : un chargeur
        /// libre suit le pointeur dans le plan, un chargeur engagé sous le puits ne garde que metersUp, la composante le
        /// long de l'axe d'insertion.
        /// </summary>
        public virtual void UpdateMagDrag(float metersUp, Vector3 localDeltaMeters) { UpdateMagDrag(metersUp); }
        public virtual void EndMagDrag(bool wasQuickClick) { IsDraggingAnyControl = false; }

        // Dégagement à la main (double alimentation, cheminée, double alimentation du tube)
        public virtual void BeginJammedRoundDrag(WeaponControlZone zone) { IsDraggingAnyControl = true; }
        public virtual void UpdateJammedRoundDrag(WeaponControlZone zone, Vector3 localDeltaMeters) { }
        public virtual void EndJammedRoundDrag(WeaponControlZone zone) { IsDraggingAnyControl = false; }

        // Cartouche libre portée à la main jusqu'à l'arme (M590)
        public virtual void BeginLooseRoundDrag(WeaponControlZone zone) { IsDraggingAnyControl = true; }
        public virtual void UpdateLooseRoundDrag(WeaponControlZone zone, Vector3 localDeltaMeters) { }
        public virtual void EndLooseRoundDrag(WeaponControlZone zone) { IsDraggingAnyControl = false; }

        public virtual void StartQuickRack()
        {
            QuickRacking = true;
            QuickRackTimer = 0f;
            QuickRackPushHome = false;
        }

        protected virtual void UpdateQuickRack(float dt) { }

        public virtual void OnControlClick(WeaponControlZone zone) { }
        public virtual void OnControlHold(WeaponControlZone zone, bool held) { }

        public virtual void ToggleMagazineOrLoad() { }
        public virtual void ToggleHoldOpenOrRelease() { }

        /// <summary>Axe local de l'arme le long duquel le chargeur monte dans le puits.</summary>
        public virtual Vector3 MagInsertAxisLocal => Vector3.up;

        public Vector2 GetSlideAxisScreenDir(Camera cam)
        {
            if (!cam) return Vector2.left;
            Vector3 p0 = cam.WorldToScreenPoint(transform.position);
            Vector3 p1 = cam.WorldToScreenPoint(transform.position + transform.TransformDirection(Vector3.back) * 0.1f);
            Vector2 d = new Vector2(p1.x - p0.x, p1.y - p0.y);
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.left;
        }

        public Vector2 GetMagUpAxisScreenDir(Camera cam)
        {
            if (!cam) return Vector2.up;
            Vector3 p0 = cam.WorldToScreenPoint(transform.position);
            Vector3 p1 = cam.WorldToScreenPoint(transform.position + transform.TransformDirection(MagInsertAxisLocal) * 0.1f);
            Vector2 d = new Vector2(p1.x - p0.x, p1.y - p0.y);
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.up;
        }

        public float PixelsToSlideMeters(Camera cam, float pixelsAlongBack)
        {
            return PixelsToLocalMeters(cam, Vector3.back, pixelsAlongBack);
        }

        public float PixelsToMagMeters(Camera cam, float pixelsAlongUp)
        {
            return PixelsToLocalMeters(cam, MagInsertAxisLocal, pixelsAlongUp);
        }

        public float PixelsToLocalMeters(Camera cam, Vector3 localAxis, float pixels)
        {
            if (!cam) return pixels * 0.0005f;
            Vector3 p0 = cam.WorldToScreenPoint(transform.position);
            Vector3 p1 = cam.WorldToScreenPoint(transform.position + transform.TransformDirection(localAxis.normalized) * 0.10f);
            float pxPer10cm = Vector2.Distance(new Vector2(p0.x, p0.y), new Vector2(p1.x, p1.y));
            if (pxPer10cm < 4f) pxPer10cm = 120f;
            return (pixels / pxPer10cm) * 0.10f;
        }

        /// <summary>
        /// Convertit un déplacement en pixels écran en déplacement approché (m) dans le repère de l'arme, dans le plan
        /// de la caméra.
        /// </summary>
        public Vector3 ScreenDeltaToWeaponLocal(Camera cam, Vector2 screenDeltaPx)
        {
            if (!cam) return new Vector3(0f, screenDeltaPx.y * 0.0005f, screenDeltaPx.x * 0.0005f);
            Vector3 p0 = cam.WorldToScreenPoint(transform.position);
            Vector3 pR = cam.WorldToScreenPoint(transform.position + cam.transform.right * 0.10f);
            float pxPer10cm = Vector2.Distance(new Vector2(p0.x, p0.y), new Vector2(pR.x, pR.y));
            if (pxPer10cm < 4f) pxPer10cm = 120f;
            float scale = 0.10f / pxPer10cm;
            Vector3 worldDelta = cam.transform.right * (screenDeltaPx.x * scale) + cam.transform.up * (screenDeltaPx.y * scale);
            return transform.InverseTransformDirection(worldDelta);
        }

        // Vue de l'arme et objets libres (chargeur de rechange, cartouches à la main)

        Rect _viewAreaLocal;
        float _viewHiddenBelow;
        bool _hasViewArea;

        /// <summary>
        /// Indique à l'arme la partie visible à l'écran, dans son plan latéral (x = Z local vers la bouche du canon,
        /// y = Y local). Elle s'en sert pour faire sortir le chargeur éjecté du champ et présenter les objets libres
        /// dans le coin bas gauche. À appeler chaque image par ce qui cadre l'arme.
        /// hiddenBelowY : hauteur (Y local) sous laquelle plus rien n'est visible, bandeaux d'interface compris. C'est le
        /// bas de l'écran, plus bas que le bas de la vue quand un bandeau la borde.
        /// </summary>
        public void SetViewArea(Rect areaInSidePlane, float hiddenBelowY)
        {
            _viewAreaLocal = areaInSidePlane;
            _viewHiddenBelow = Mathf.Min(hiddenBelowY, areaInSidePlane.yMin);
            _hasViewArea = areaInSidePlane.width > 0.01f && areaInSidePlane.height > 0.01f;
        }

        public void SetViewArea(Rect areaInSidePlane)
        {
            SetViewArea(areaInSidePlane, areaInSidePlane.yMin);
        }

        // Hauteur sous laquelle un objet a quitté l'écran, pour la vue fournie ou à défaut pour fallback.
        protected float GetViewHiddenBelow(Rect fallback)
        {
            return _hasViewArea ? _viewHiddenBelow : fallback.yMin;
        }

        // Vue fournie par le cadrage, ou fallback si personne ne cadre l'arme (caméra libre).
        protected Rect GetViewArea(Rect fallback)
        {
            return _hasViewArea ? _viewAreaLocal : fallback;
        }

        // Hauteur sur la course d'insertion (m, depuis la position « sorti sous le puits ») à laquelle le haut du
        // chargeur atteint l'ouverture du puits, c'est-à-dire le bas de wellBody (carcasse inférieure, carcasse du
        // pistolet). magSeatedRect : emprise du chargeur engagé.
        protected float ComputeMagwellEntryRise(Rect magSeatedRect, Transform wellBody, Vector3 insertAxis, float dropMeters)
        {
            float rise;
            if (_magwellEntryOverrideMm > 0f)
            {
                rise = _magwellEntryOverrideMm * 0.001f;
            }
            else
            {
                Rect well = ComputeSideRect(wellBody, includeChildren: false);
                if (well.height <= 0f) well = ComputeSideRect(wellBody, includeChildren: true);
                if (well.height > 0f)
                {
                    // Sorti, le haut du chargeur est à « haut engagé moins la course » : il touche l'ouverture en
                    // remontant jusqu'au bas du puits.
                    float axisY = Mathf.Max(0.2f, insertAxis.normalized.y);
                    rise = dropMeters - (magSeatedRect.yMax - well.yMin) / axisY;
                }
                else
                {
                    rise = dropMeters * 0.4f;
                }
            }
            return Mathf.Clamp(rise, 0.005f, dropMeters - 0.02f);
        }

        // Emprise des maillages de root (et de ses enfants si demandé) dans le plan latéral de l'arme
        // (x = Z local, y = Y local), dans la pose actuelle.
        protected Rect ComputeSideRect(Transform root, bool includeChildren = true)
        {
            if (!root) return new Rect(0f, 0f, 0f, 0f);
            bool any = false;
            float zMin = 0f, zMax = 0f, yMin = 0f, yMax = 0f;
            var filters = includeChildren ? root.GetComponentsInChildren<MeshFilter>(true) : root.GetComponents<MeshFilter>();
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (!mf || !mf.sharedMesh || mf.name.EndsWith("_ThroughGlow")) continue;
                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center, e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = transform.InverseTransformPoint(
                        mf.transform.TransformPoint(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz)));
                    if (!any)
                    {
                        zMin = zMax = p.z;
                        yMin = yMax = p.y;
                        any = true;
                        continue;
                    }
                    if (p.z < zMin) zMin = p.z;
                    if (p.z > zMax) zMax = p.z;
                    if (p.y < yMin) yMin = p.y;
                    if (p.y > yMax) yMax = p.y;
                }
            }
            return any ? Rect.MinMaxRect(zMin, yMin, zMax, yMax) : new Rect(0f, 0f, 0f, 0f);
        }

        public Bounds GetWorldBounds()
        {
            var rs = GetComponentsInChildren<Renderer>(false);
            if (rs.Length == 0) return new Bounds(transform.position, Vector3.one * 0.5f);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                if (rs[i].enabled && !rs[i].name.EndsWith("_ThroughGlow")) b.Encapsulate(rs[i].bounds);
            return b;
        }
    }
}

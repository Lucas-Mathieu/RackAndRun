using RackAndRun.Player;
using RackAndRun.Weapon;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Affiche l'arme active du soldat en pixel art 2D (Glock 17, M16 ou M590), orientée vers le viseur,
    /// et reflète en temps réel la zone d'arme : recul, pièces mobiles (glissière, levier, pompe), chargeur
    /// (chute, tenue en main, insertion à mi-course), cartouches M590, douilles éjectées et pose des bras.
    /// Passe après SoldierAnimator et avant PixelArtStyle.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class HeldWeaponVisual : MonoBehaviour
    {
        private const float Px = 1f / WeaponPixelSprites.PixelsPerUnit;

        [Tooltip("Zone de l'arme dont on suit l'arme active. Vide : cherchée dans la scène au démarrage.")]
        [SerializeField] private WeaponZoneController _weaponZone;
        [Tooltip("Angle de l'arme au repos quand il n'y a pas de visée, en degrés.")]
        [SerializeField] private float _restAngle = -10f;
        [Tooltip("Repli si les bras ne peuvent pas être résolus en IK.")]
        [SerializeField] private float _armDrop = 35f;
        [SerializeField] private float _elbowBend = 60f;

        [Header("Profils visuels par arme (vide = réglages par défaut)")]
        [SerializeField] private WeaponVisualProfile _m16Profile;
        [SerializeField] private WeaponVisualProfile _glockProfile;
        [SerializeField] private WeaponVisualProfile _m590Profile;

        [Header("Affichage et effets")]
        [SerializeField] private int _weaponSortingOrder = 8;
        [SerializeField] private LayerMask _debrisGroundLayer = ~0;
        [Tooltip("Vitesse de transition de l'angle d'inspection pendant un incident.")]
        [SerializeField, Min(1f)] private float _poseBlendSpeed = 16f;
        [Tooltip("Décalage de la main qui tient un chargeur sorti sous le puits (pixels d'art).")]
        [SerializeField] private Vector2 _heldMagOffsetPx = new Vector2(0f, -4.5f);

        private WeaponShooter _shooter;
        private PlayerController _controller;
        private Transform _visual;
        private Transform _pivot;
        private Transform _armR, _armL, _forearmR, _forearmL, _handR, _handL;
        private float _upperLenR, _forearmLenR, _upperLenL, _forearmLenL;

        private WeaponVisualProfile _runtimeM16, _runtimeGlock, _runtimeM590;
        private WeaponVisualProfile _activeProfile;
        private RackRunWeapon _boundWeapon;
        private WeaponDebrisPool _debrisPool;

        private Transform _weaponRoot;
        private SpriteRenderer _bodySr;
        private SpriteRenderer _slideSr;
        private SpriteRenderer _handleSr;
        private SpriteRenderer _magSr;
        private SpriteRenderer _loadShellSr;
        private Material _spriteMaterial;

        private float _recoilBack;
        private float _recoilPitch;
        private float _malfunctionTilt;
        private float _currentAimAngle;
        private bool _hasMuzzleWorldPos;
        private Vector2 _muzzleWorldPos;

        /// <summary>Position monde exacte de la bouche du canon du sprite d'arme (pour la flamme et les tirs).</summary>
        public bool TryGetMuzzleWorldPosition(out Vector2 position)
        {
            position = _muzzleWorldPos;
            return _hasMuzzleWorldPos;
        }

        private void Awake()
        {
            _shooter = GetComponent<WeaponShooter>();
            _controller = GetComponent<PlayerController>();
            if (_weaponZone == null)
            {
                _weaponZone = FindFirstObjectByType<WeaponZoneController>();
            }

            _pivot = FindDeep(transform, "WeaponPivot");
            _visual = _pivot != null ? FindVisualRoot(_pivot) : transform.Find("Visual");
            _armR = FindDeep(transform, "UpperArm_R");
            _armL = FindDeep(transform, "UpperArm_L");
            _forearmR = FindDeep(transform, "Forearm_R");
            _forearmL = FindDeep(transform, "Forearm_L");
            _handR = _forearmR != null ? FindHandPoint(_forearmR) : null;
            _handL = _forearmL != null ? FindHandPoint(_forearmL) : null;

            MeasureArm(_armR, _forearmR, _handR, out _upperLenR, out _forearmLenR);
            MeasureArm(_armL, _forearmL, _handL, out _upperLenL, out _forearmLenL);

            HideLegacy3DGuns();
            Build2DWeaponRig();
            SetupDebrisPool();
        }

        private void OnEnable()
        {
            if (_weaponZone != null)
            {
                _weaponZone.ShotFired += OnShotFired;
                _weaponZone.ActiveWeaponChanged += BindWeapon;
                BindWeapon(_weaponZone.ActiveWeapon);
            }
        }

        private void OnDisable()
        {
            if (_weaponZone != null)
            {
                _weaponZone.ShotFired -= OnShotFired;
                _weaponZone.ActiveWeaponChanged -= BindWeapon;
            }

            BindWeapon(null);
        }

        private void OnDestroy()
        {
            if (_runtimeM16 != null) Destroy(_runtimeM16);
            if (_runtimeGlock != null) Destroy(_runtimeGlock);
            if (_runtimeM590 != null) Destroy(_runtimeM590);
            if (_spriteMaterial != null) Destroy(_spriteMaterial);
        }

        private void LateUpdate()
        {
            if (_pivot == null || _weaponRoot == null) return;

            // Sans arme (début du tutoriel) : rien en main, les bras gardent la pose de course du SoldierAnimator.
            bool unarmed = _weaponZone != null && _weaponZone.IsUnarmed;
            if (_weaponRoot.gameObject.activeSelf == unarmed)
            {
                _weaponRoot.gameObject.SetActive(!unarmed);
            }

            if (unarmed)
            {
                _hasMuzzleWorldPos = false;
                return;
            }

            RackRunWeapon active = _weaponZone != null ? _weaponZone.ActiveWeapon : null;
            if (active != _boundWeapon)
            {
                BindWeapon(active);
            }

            WeaponVisualProfile profile = ResolveProfile(active);
            if (profile != _activeProfile)
            {
                ApplyProfile(profile);
            }

            WeaponVisualState state = active != null ? active.GetVisualState() : new WeaponVisualState { MagazineInWeapon = true, MagazineInsertProgress = 1f };

            UpdateRecoil(profile, Time.deltaTime);
            UpdateAimAndPose(profile, state, Time.deltaTime);
            UpdateMovingParts(profile, state);
            UpdateArms(profile, state);

            _muzzleWorldPos = WeaponPointToWorld(profile.MuzzlePx);
            _hasMuzzleWorldPos = true;
        }

        private void BindWeapon(RackRunWeapon next)
        {
            if (_boundWeapon == next) return;
            if (_boundWeapon != null)
            {
                _boundWeapon.OnCaseEjected -= OnCaseEjected;
                _boundWeapon.OnMagazineDropped -= OnMagazineDropped;
            }

            _boundWeapon = next;
            if (_boundWeapon != null)
            {
                _boundWeapon.OnCaseEjected += OnCaseEjected;
                _boundWeapon.OnMagazineDropped += OnMagazineDropped;
            }
        }

        private void OnShotFired()
        {
            if (_activeProfile == null) return;
            _recoilBack = Mathf.Min(_recoilBack + _activeProfile.RecoilBackUnits, _activeProfile.RecoilBackUnits * 1.6f);
            _recoilPitch = Mathf.Min(_recoilPitch + _activeProfile.RecoilKickDeg, _activeProfile.RecoilKickDeg * 1.8f);
        }

        private void OnCaseEjected(bool live)
        {
            if (_activeProfile == null || _debrisPool == null || _weaponRoot == null) return;

            WeaponPixelSprites.WeaponSet generated = WeaponPixelSprites.Get(_activeProfile.Kind);
            Sprite sprite = live
                ? (_activeProfile.LiveRoundSprite != null ? _activeProfile.LiveRoundSprite : generated.LiveRound)
                : (_activeProfile.SpentCaseSprite != null ? _activeProfile.SpentCaseSprite : generated.SpentCase);

            Vector3 origin = WeaponPointToWorld(_activeProfile.EjectionPortPx);
            origin.z = transform.position.z - 0.05f;

            float facing = _visual != null ? Mathf.Sign(_visual.lossyScale.x) : 1f;
            float rad = _currentAimAngle * Mathf.Deg2Rad;
            Vector2 right = new Vector2(Mathf.Cos(rad) * facing, Mathf.Sin(rad));
            Vector2 up = new Vector2(-Mathf.Sin(rad) * facing, Mathf.Cos(rad));

            Vector2 ejectLocal = _activeProfile.CaseEjectVelocity;
            float jitterX = Random.Range(0.85f, 1.2f);
            float jitterY = Random.Range(0.85f, 1.15f);
            Vector2 vel = right * (ejectLocal.x * jitterX) + up * (ejectLocal.y * jitterY);
            if (_controller != null)
            {
                vel += _controller.Velocity * 0.35f;
            }

            float spin = _activeProfile.CaseSpinDegPerSec * Random.Range(0.8f, 1.25f) * facing;
            _debrisPool.SpawnCase(sprite, origin, vel, _currentAimAngle * facing, spin);
        }

        private void OnMagazineDropped()
        {
            if (_activeProfile == null || _debrisPool == null || _weaponRoot == null) return;

            WeaponPixelSprites.WeaponSet generated = WeaponPixelSprites.Get(_activeProfile.Kind);
            Sprite sprite = _activeProfile.MagazineSprite != null ? _activeProfile.MagazineSprite : generated.Magazine;
            if (sprite == null) return;

            Vector3 origin = WeaponPointToWorld(_activeProfile.MagazineSeatedPx + _activeProfile.MagazineDropAxis * 2f);
            origin.z = transform.position.z - 0.04f;

            float facing = _visual != null ? Mathf.Sign(_visual.lossyScale.x) : 1f;
            Vector2 vel = new Vector2(-0.5f * facing, -_activeProfile.MagDropSpeed);
            if (_controller != null)
            {
                vel += _controller.Velocity * 0.4f;
            }

            float spin = _activeProfile.MagSpinDegPerSec * facing;
            _debrisPool.SpawnMagazine(sprite, origin, vel, _currentAimAngle * facing, spin);
        }

        private void UpdateRecoil(WeaponVisualProfile profile, float dt)
        {
            float decay = Mathf.Exp(-profile.RecoilRecoverySpeed * dt);
            _recoilBack *= decay;
            _recoilPitch *= decay;
            if (_recoilBack < 0.0005f) _recoilBack = 0f;
            if (_recoilPitch < 0.05f) _recoilPitch = 0f;
        }

        private void UpdateAimAndPose(WeaponVisualProfile profile, in WeaponVisualState state, float dt)
        {
            float angle = _restAngle;
            if (_shooter != null && _visual != null)
            {
                Vector2 aim = _shooter.AimDirection;
                float facing = Mathf.Sign(_visual.lossyScale.x);
                angle = Mathf.Atan2(aim.y, aim.x * facing) * Mathf.Rad2Deg;
            }

            angle = Mathf.Clamp(angle, -80f, 80f);

            float targetTilt = GetMalfunctionTilt(profile, state);
            float blend = 1f - Mathf.Exp(-_poseBlendSpeed * dt);
            _malfunctionTilt = Mathf.Lerp(_malfunctionTilt, targetTilt, blend);

            _currentAimAngle = angle + _recoilPitch + _malfunctionTilt;
            Aim(_pivot, _currentAimAngle);

            Vector2 offset = profile.WeaponOffsetPx * Px;
            _weaponRoot.localPosition = new Vector3(offset.x - _recoilBack, offset.y, -0.05f);
        }

        private static float GetMalfunctionTilt(WeaponVisualProfile profile, in WeaponVisualState state)
        {
            if (state.Malfunction == MalfunctionType.None) return 0f;
            switch (state.Malfunction)
            {
                case MalfunctionType.UnseatedMag:
                    return -profile.MalfunctionTiltDeg * 0.65f;
                case MalfunctionType.OutOfBattery:
                    return profile.MalfunctionTiltDeg * 0.45f;
                case MalfunctionType.ShortStroke:
                    return profile.MalfunctionTiltDeg * 0.6f;
                default:
                    return profile.MalfunctionTiltDeg;
            }
        }

        private void UpdateMovingParts(WeaponVisualProfile profile, in WeaponVisualState state)
        {
            if (_slideSr != null && _slideSr.sprite != null)
            {
                Vector2 slidePx = profile.SlideRestPx + profile.SlideTravelPx * state.SlideProgress;
                _slideSr.transform.localPosition = new Vector3(slidePx.x * Px, slidePx.y * Px, -0.005f);
            }

            if (_handleSr != null && _handleSr.sprite != null)
            {
                Vector2 handlePx = profile.ChargingHandleRestPx + profile.ChargingHandleTravelPx * state.ChargingHandleProgress;
                _handleSr.transform.localPosition = new Vector3(handlePx.x * Px, handlePx.y * Px, -0.006f);
            }

            if (_magSr != null && _magSr.sprite != null)
            {
                bool showMag = state.MagazineInWeapon || state.MagazineHeldInHand;
                if (_magSr.enabled != showMag) _magSr.enabled = showMag;
                if (showMag)
                {
                    Vector2 magPx;
                    if (state.MagazineInWeapon)
                    {
                        float dropPx = state.MagazineUnseated
                            ? profile.MagazineUnseatedDropPx
                            : (1f - Mathf.Clamp01(state.MagazineInsertProgress)) * profile.MagazineDropDistancePx;
                        magPx = profile.MagazineSeatedPx + profile.MagazineDropAxis * dropPx;
                    }
                    else
                    {
                        magPx = profile.MagazineSeatedPx + _heldMagOffsetPx;
                    }

                    _magSr.transform.localPosition = new Vector3(magPx.x * Px, magPx.y * Px, 0.005f);
                }
            }

            if (_loadShellSr != null)
            {
                bool showShell = state.LoadingShell && _loadShellSr.sprite != null;
                if (_loadShellSr.enabled != showShell) _loadShellSr.enabled = showShell;
                if (showShell)
                {
                    Vector2 startPx = profile.LoadPortPx + new Vector2(-1f, -3.5f);
                    Vector2 shellPx = Vector2.Lerp(startPx, profile.LoadPortPx, Mathf.Clamp01(state.ShellLoadProgress));
                    _loadShellSr.transform.localPosition = new Vector3(shellPx.x * Px, shellPx.y * Px, -0.004f);
                }
            }
        }

        private void UpdateArms(WeaponVisualProfile profile, in WeaponVisualState state)
        {
            Vector3 rearTarget = WeaponPointToWorld(profile.RearHandPx);
            Vector3 supportTarget = WeaponPointToWorld(GetSupportHandLocalPx(profile, state));

            if (!SolveArmIK(_armR, _forearmR, _upperLenR, _forearmLenR, rearTarget))
            {
                Aim(_armR, _currentAimAngle + 90f - _armDrop);
                Pose(_forearmR, _elbowBend);
            }

            if (!SolveArmIK(_armL, _forearmL, _upperLenL, _forearmLenL, supportTarget))
            {
                Aim(_armL, _currentAimAngle + 90f - _armDrop);
                Pose(_forearmL, _elbowBend);
            }
        }

        private Vector2 GetSupportHandLocalPx(WeaponVisualProfile profile, in WeaponVisualState state)
        {
            switch (state.HandActivity)
            {
                case WeaponHandActivity.Slide:
                    return profile.SlideRestPx + profile.SlideTravelPx * state.SlideProgress;
                case WeaponHandActivity.ChargingHandle:
                    return profile.ChargingHandleRestPx + profile.ChargingHandleTravelPx * state.ChargingHandleProgress;
                case WeaponHandActivity.Magazine:
                    if (state.MagazineInWeapon)
                    {
                        float dropPx = state.MagazineUnseated
                            ? profile.MagazineUnseatedDropPx
                            : (1f - Mathf.Clamp01(state.MagazineInsertProgress)) * profile.MagazineDropDistancePx;
                        return profile.MagazineSeatedPx + profile.MagazineDropAxis * (dropPx + 2.5f);
                    }
                    return profile.MagazineSeatedPx + _heldMagOffsetPx + new Vector2(0f, -1f);
                case WeaponHandActivity.MagButton:
                    return profile.MagButtonPx;
                case WeaponHandActivity.BoltCatch:
                    return profile.BoltCatchPx;
                case WeaponHandActivity.ForwardAssist:
                    return profile.ForwardAssistPx;
                case WeaponHandActivity.PortCover:
                case WeaponHandActivity.JamClear:
                    return profile.EjectionPortPx + new Vector2(0f, 0.5f);
                case WeaponHandActivity.ShellLoad:
                    Vector2 shellStart = profile.LoadPortPx + new Vector2(-1f, -3.5f);
                    return Vector2.Lerp(shellStart, profile.LoadPortPx, Mathf.Clamp01(state.ShellLoadProgress));
                default:
                    // Sur le M590, la main gauche reste posée sur la pompe et suit toujours sa course réelle.
                    if (profile.Kind == WeaponVisualKind.M590)
                    {
                        return profile.SlideRestPx + profile.SlideTravelPx * state.SlideProgress;
                    }
                    return profile.SupportHandRestPx;
            }
        }

        // IK 2 os dans le plan XY du modèle : coude toujours plié vers le bas (naturel pour tenir une arme).
        private bool SolveArmIK(Transform upper, Transform forearm, float upperLen, float forearmLen, Vector3 targetWorld)
        {
            if (upper == null || forearm == null || _visual == null || upperLen < 0.02f || forearmLen < 0.02f)
            {
                return false;
            }

            Vector3 shoulderLocal = _visual.InverseTransformPoint(upper.position);
            Vector3 targetLocal = _visual.InverseTransformPoint(targetWorld);
            Vector2 delta = new Vector2(targetLocal.x - shoulderLocal.x, targetLocal.y - shoulderLocal.y);
            float dist = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLen - forearmLen) + 0.005f, upperLen + forearmLen - 0.005f);

            float cosShoulder = Mathf.Clamp((upperLen * upperLen + dist * dist - forearmLen * forearmLen) / (2f * upperLen * dist), -1f, 1f);
            float cosElbow = Mathf.Clamp((upperLen * upperLen + forearmLen * forearmLen - dist * dist) / (2f * upperLen * forearmLen), -1f, 1f);

            float targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            float shoulderOffset = Mathf.Acos(cosShoulder) * Mathf.Rad2Deg;
            float elbowBend = 180f - Mathf.Acos(cosElbow) * Mathf.Rad2Deg;

            // Les bras au repos pointent vers -Y : +90° convertit un angle depuis +X en rotation d'os.
            float upperAngle = targetAngle - shoulderOffset + 90f;
            Aim(upper, upperAngle);
            Pose(forearm, elbowBend);
            return true;
        }

        private WeaponVisualProfile ResolveProfile(RackRunWeapon active)
        {
            WeaponVisualKind kind = active is G17InteractiveWeapon ? WeaponVisualKind.Glock17
                : active is M590InteractiveWeapon ? WeaponVisualKind.M590
                : WeaponVisualKind.M16;

            switch (kind)
            {
                case WeaponVisualKind.Glock17:
                    if (_glockProfile != null) return _glockProfile;
                    if (_runtimeGlock == null) _runtimeGlock = WeaponVisualProfile.CreateRuntimeDefault(WeaponVisualKind.Glock17);
                    return _runtimeGlock;

                case WeaponVisualKind.M590:
                    if (_m590Profile != null) return _m590Profile;
                    if (_runtimeM590 == null) _runtimeM590 = WeaponVisualProfile.CreateRuntimeDefault(WeaponVisualKind.M590);
                    return _runtimeM590;

                default:
                    if (_m16Profile != null) return _m16Profile;
                    if (_runtimeM16 == null) _runtimeM16 = WeaponVisualProfile.CreateRuntimeDefault(WeaponVisualKind.M16);
                    return _runtimeM16;
            }
        }

        private void ApplyProfile(WeaponVisualProfile profile)
        {
            _activeProfile = profile;
            WeaponPixelSprites.WeaponSet generated = WeaponPixelSprites.Get(profile.Kind);

            _bodySr.sprite = profile.BodySprite != null ? profile.BodySprite : generated.Body;
            _slideSr.sprite = profile.SlideSprite != null ? profile.SlideSprite : generated.Slide;
            _slideSr.enabled = _slideSr.sprite != null;

            _handleSr.sprite = profile.ChargingHandleSprite != null ? profile.ChargingHandleSprite : generated.ChargingHandle;
            _handleSr.enabled = _handleSr.sprite != null;

            _magSr.sprite = profile.MagazineSprite != null ? profile.MagazineSprite : generated.Magazine;
            _magSr.enabled = _magSr.sprite != null;

            _loadShellSr.sprite = profile.Kind == WeaponVisualKind.M590
                ? (profile.LiveRoundSprite != null ? profile.LiveRoundSprite : generated.LiveRound)
                : null;
            _loadShellSr.enabled = false;
        }

        private void HideLegacy3DGuns()
        {
            DisableObject(FindDeep(transform, "Gun_M16"));
            DisableObject(FindDeep(transform, "Gun_G17"));
            DisableObject(FindDeep(transform, "Gun_M590"));
        }

        private void Build2DWeaponRig()
        {
            if (_pivot == null) return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) _spriteMaterial = new Material(shader) { name = "HeldWeapon2D" };

            var rootGo = new GameObject("PixelWeapon");
            rootGo.transform.SetParent(_pivot, false);
            _weaponRoot = rootGo.transform;

            _magSr = CreatePartRenderer("Magazine", _weaponSortingOrder);
            _bodySr = CreatePartRenderer("Body", _weaponSortingOrder);
            _slideSr = CreatePartRenderer("Slide", _weaponSortingOrder + 1);
            _handleSr = CreatePartRenderer("ChargingHandle", _weaponSortingOrder + 1);
            _loadShellSr = CreatePartRenderer("LoadingShell", _weaponSortingOrder + 1);
        }

        private SpriteRenderer CreatePartRenderer(string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_weaponRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            if (_spriteMaterial != null) sr.sharedMaterial = _spriteMaterial;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private void SetupDebrisPool()
        {
            _debrisPool = GetComponent<WeaponDebrisPool>();
            if (_debrisPool == null)
            {
                _debrisPool = gameObject.AddComponent<WeaponDebrisPool>();
            }
            _debrisPool.ConfigureGroundLayer(_debrisGroundLayer);
            _debrisPool.SetSortingOrder(_weaponSortingOrder);
        }

        private Vector3 WeaponPointToWorld(Vector2 artPx)
        {
            return _weaponRoot.TransformPoint(new Vector3(artPx.x * Px, artPx.y * Px, 0f));
        }

        private void Aim(Transform bone, float angle)
        {
            if (bone == null || _visual == null) return;
            Quaternion parentInModel = Quaternion.Inverse(_visual.rotation) * bone.parent.rotation;
            bone.localRotation = Quaternion.Inverse(parentInModel) * Quaternion.Euler(0f, 0f, angle);
        }

        private static void Pose(Transform bone, float angle)
        {
            if (bone != null) bone.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static void DisableObject(Transform target)
        {
            if (target != null && target.gameObject.activeSelf)
            {
                target.gameObject.SetActive(false);
            }
        }

        private static Transform FindHandPoint(Transform forearm)
        {
            Transform hand = forearm.Find("Hand");
            return hand != null ? hand : forearm.Find("HandPoint");
        }

        private static void MeasureArm(Transform upper, Transform forearm, Transform hand, out float upperLen, out float forearmLen)
        {
            upperLen = upper != null && forearm != null ? Vector2.Distance(upper.position, forearm.position) : 0.25f;
            forearmLen = forearm != null && hand != null ? Vector2.Distance(forearm.position, hand.position) : 0.25f;
            if (upperLen < 0.05f) upperLen = 0.25f;
            if (forearmLen < 0.05f) forearmLen = 0.25f;
        }

        private Transform FindVisualRoot(Transform from)
        {
            Transform current = from;
            while (current.parent != null && current.parent != transform)
            {
                current = current.parent;
            }
            return current.parent == transform && current.name == "Visual" ? current : transform;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}

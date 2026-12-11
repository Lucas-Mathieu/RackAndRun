using UnityEngine;

namespace RackAndRun.Visuals
{
    public enum WeaponVisualKind
    {
        M16 = 0,
        Glock17 = 1,
        M590 = 2
    }

    /// <summary>
    /// Données visuelles d'une arme tenue par le soldat en pixel art (sprites optionnels, points d'ancrage en pixels
    /// d'art à 16 px/u, recul, éjection et positions des mains). Permet aux trois armes de partager le même code.
    /// </summary>
    [CreateAssetMenu(menuName = "Rack & Run/Visuel/Profil visuel d'arme", fileName = "WeaponVisualProfile")]
    public sealed class WeaponVisualProfile : ScriptableObject
    {
        [SerializeField] private WeaponVisualKind _kind = WeaponVisualKind.M16;

        [Header("Sprites (vide = générés en pixel art 16 px/u)")]
        [SerializeField] private Sprite _bodySprite;
        [SerializeField] private Sprite _slideSprite;
        [SerializeField] private Sprite _chargingHandleSprite;
        [SerializeField] private Sprite _magazineSprite;
        [SerializeField] private Sprite _spentCaseSprite;
        [SerializeField] private Sprite _liveRoundSprite;

        [Header("Ancrages en pixels d'art (origine = main arrière)")]
        [SerializeField] private Vector2 _weaponOffsetPx = new Vector2(2f, 0f);
        [SerializeField] private Vector2 _muzzlePx = new Vector2(13f, 2f);
        [SerializeField] private Vector2 _ejectionPortPx = new Vector2(3f, 2f);
        [SerializeField] private Vector2 _slideRestPx = new Vector2(3f, 2f);
        [SerializeField] private Vector2 _slideTravelPx = new Vector2(-3f, 0f);
        [SerializeField] private Vector2 _chargingHandleRestPx = new Vector2(-1f, 3f);
        [SerializeField] private Vector2 _chargingHandleTravelPx = new Vector2(-3.5f, 0f);
        [SerializeField] private Vector2 _magazineSeatedPx = new Vector2(4f, -2f);
        [SerializeField] private Vector2 _magazineDropAxis = new Vector2(0f, -1f);
        [SerializeField, Min(0f)] private float _magazineDropDistancePx = 5f;
        [SerializeField, Min(0f)] private float _magazineUnseatedDropPx = 1.5f;
        [SerializeField] private Vector2 _loadPortPx = new Vector2(3f, 0f);

        [Header("Mains (pixels d'art)")]
        [SerializeField] private Vector2 _rearHandPx = new Vector2(0f, -1f);
        [SerializeField] private Vector2 _supportHandRestPx = new Vector2(7f, 1f);
        [SerializeField] private Vector2 _boltCatchPx = new Vector2(2f, 2f);
        [SerializeField] private Vector2 _magButtonPx = new Vector2(3f, 0f);
        [SerializeField] private Vector2 _forwardAssistPx = new Vector2(-1f, 2f);

        [Header("Recul")]
        [SerializeField, Min(0f)] private float _recoilBackUnits = 0.10f;
        [SerializeField, Min(0f)] private float _recoilKickDeg = 5.5f;
        [SerializeField, Min(1f)] private float _recoilRecoverySpeed = 20f;

        [Header("Éjection et chargeur")]
        [SerializeField] private Vector2 _caseEjectVelocity = new Vector2(-2.2f, 3.0f);
        [SerializeField] private float _caseSpinDegPerSec = 540f;
        [SerializeField, Min(0f)] private float _magDropSpeed = 1.2f;
        [SerializeField] private float _magSpinDegPerSec = 220f;

        [Header("Incident")]
        [SerializeField] private float _malfunctionTiltDeg = 14f;

        public WeaponVisualKind Kind => _kind;
        public Sprite BodySprite => _bodySprite;
        public Sprite SlideSprite => _slideSprite;
        public Sprite ChargingHandleSprite => _chargingHandleSprite;
        public Sprite MagazineSprite => _magazineSprite;
        public Sprite SpentCaseSprite => _spentCaseSprite;
        public Sprite LiveRoundSprite => _liveRoundSprite;

        public Vector2 WeaponOffsetPx => _weaponOffsetPx;
        public Vector2 MuzzlePx => _muzzlePx;
        public Vector2 EjectionPortPx => _ejectionPortPx;
        public Vector2 SlideRestPx => _slideRestPx;
        public Vector2 SlideTravelPx => _slideTravelPx;
        public Vector2 ChargingHandleRestPx => _chargingHandleRestPx;
        public Vector2 ChargingHandleTravelPx => _chargingHandleTravelPx;
        public Vector2 MagazineSeatedPx => _magazineSeatedPx;
        public Vector2 MagazineDropAxis => _magazineDropAxis.sqrMagnitude > 0.001f ? _magazineDropAxis.normalized : Vector2.down;
        public float MagazineDropDistancePx => _magazineDropDistancePx;
        public float MagazineUnseatedDropPx => _magazineUnseatedDropPx;
        public Vector2 LoadPortPx => _loadPortPx;

        public Vector2 RearHandPx => _rearHandPx;
        public Vector2 SupportHandRestPx => _supportHandRestPx;
        public Vector2 BoltCatchPx => _boltCatchPx;
        public Vector2 MagButtonPx => _magButtonPx;
        public Vector2 ForwardAssistPx => _forwardAssistPx;

        public float RecoilBackUnits => _recoilBackUnits;
        public float RecoilKickDeg => _recoilKickDeg;
        public float RecoilRecoverySpeed => _recoilRecoverySpeed;

        public Vector2 CaseEjectVelocity => _caseEjectVelocity;
        public float CaseSpinDegPerSec => _caseSpinDegPerSec;
        public float MagDropSpeed => _magDropSpeed;
        public float MagSpinDegPerSec => _magSpinDegPerSec;
        public float MalfunctionTiltDeg => _malfunctionTiltDeg;

        public static WeaponVisualProfile CreateRuntimeDefault(WeaponVisualKind kind)
        {
            var profile = CreateInstance<WeaponVisualProfile>();
            profile.hideFlags = HideFlags.DontSave;
            profile.ApplyDefaults(kind);
            return profile;
        }

        public void ApplyDefaults(WeaponVisualKind kind)
        {
            _kind = kind;
            switch (kind)
            {
                case WeaponVisualKind.Glock17:
                    _weaponOffsetPx = new Vector2(4f, 0.5f);
                    _muzzlePx = new Vector2(8f, 2f);
                    _ejectionPortPx = new Vector2(3f, 2.5f);
                    _slideRestPx = new Vector2(3.5f, 2f);
                    _slideTravelPx = new Vector2(-2.5f, 0f);
                    _chargingHandleRestPx = Vector2.zero;
                    _chargingHandleTravelPx = Vector2.zero;
                    _magazineSeatedPx = new Vector2(0.5f, -1.5f);
                    _magazineDropAxis = new Vector2(-0.28f, -0.96f);
                    _magazineDropDistancePx = 4.5f;
                    _magazineUnseatedDropPx = 1.2f;
                    _loadPortPx = new Vector2(0.5f, -2f);
                    _rearHandPx = new Vector2(0.5f, -0.5f);
                    _supportHandRestPx = new Vector2(2f, -1f);
                    _boltCatchPx = new Vector2(2f, 1.5f);
                    _magButtonPx = new Vector2(1.5f, 0f);
                    _forwardAssistPx = new Vector2(1f, 2f);
                    _recoilBackUnits = 0.055f;
                    _recoilKickDeg = 7.5f;
                    _recoilRecoverySpeed = 24f;
                    _caseEjectVelocity = new Vector2(-1.8f, 2.7f);
                    _caseSpinDegPerSec = 640f;
                    _magDropSpeed = 1.1f;
                    _magSpinDegPerSec = 240f;
                    _malfunctionTiltDeg = 18f;
                    break;

                case WeaponVisualKind.M590:
                    _weaponOffsetPx = new Vector2(2f, 0f);
                    _muzzlePx = new Vector2(13.5f, 1.5f);
                    _ejectionPortPx = new Vector2(3.5f, 1.5f);
                    _slideRestPx = new Vector2(8.5f, 0.5f);
                    _slideTravelPx = new Vector2(-3.5f, 0f);
                    _chargingHandleRestPx = Vector2.zero;
                    _chargingHandleTravelPx = Vector2.zero;
                    _magazineSeatedPx = Vector2.zero;
                    _magazineDropAxis = Vector2.down;
                    _magazineDropDistancePx = 0f;
                    _magazineUnseatedDropPx = 0f;
                    _loadPortPx = new Vector2(3.5f, -0.5f);
                    _rearHandPx = new Vector2(0f, -0.5f);
                    _supportHandRestPx = new Vector2(8.5f, 0f);
                    _boltCatchPx = new Vector2(1.5f, -0.5f);
                    _magButtonPx = new Vector2(3.5f, -0.5f);
                    _forwardAssistPx = new Vector2(3.5f, 1f);
                    _recoilBackUnits = 0.20f;
                    _recoilKickDeg = 14f;
                    _recoilRecoverySpeed = 15f;
                    _caseEjectVelocity = new Vector2(-2.4f, 3.2f);
                    _caseSpinDegPerSec = 480f;
                    _magDropSpeed = 1.2f;
                    _magSpinDegPerSec = 180f;
                    _malfunctionTiltDeg = 13f;
                    break;

                default:
                    _weaponOffsetPx = new Vector2(2f, 0f);
                    _muzzlePx = new Vector2(13.5f, 1.5f);
                    _ejectionPortPx = new Vector2(3.5f, 1.5f);
                    _slideRestPx = new Vector2(3.5f, 1.5f);
                    _slideTravelPx = new Vector2(-2.5f, 0f);
                    _chargingHandleRestPx = new Vector2(-0.5f, 2.5f);
                    _chargingHandleTravelPx = new Vector2(-3.2f, 0f);
                    _magazineSeatedPx = new Vector2(4.5f, -1.5f);
                    _magazineDropAxis = new Vector2(0.08f, -1f);
                    _magazineDropDistancePx = 5f;
                    _magazineUnseatedDropPx = 1.5f;
                    _loadPortPx = new Vector2(4.5f, -1.5f);
                    _rearHandPx = new Vector2(0f, -1f);
                    _supportHandRestPx = new Vector2(8f, 0.5f);
                    _boltCatchPx = new Vector2(3f, 1.5f);
                    _magButtonPx = new Vector2(4f, 0.5f);
                    _forwardAssistPx = new Vector2(0.5f, 2f);
                    _recoilBackUnits = 0.10f;
                    _recoilKickDeg = 5.5f;
                    _recoilRecoverySpeed = 20f;
                    _caseEjectVelocity = new Vector2(-2.3f, 3.1f);
                    _caseSpinDegPerSec = 560f;
                    _magDropSpeed = 1.3f;
                    _magSpinDegPerSec = 220f;
                    _malfunctionTiltDeg = 14f;
                    break;
            }
        }
    }
}

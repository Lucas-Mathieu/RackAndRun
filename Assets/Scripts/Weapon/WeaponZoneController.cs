using System;
using RackAndRun.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RackAndRun.Weapon
{
    /// <summary>
    /// Une arme présentable dans la zone d'arme, avec la partie de l'arme à cadrer.
    /// Le cadrage est un rectangle dans le plan latéral de l'arme (repère local du prefab : Z vers la bouche
    /// du canon, Y vers le haut). Il est toujours vu en entier : plus il est petit, plus l'arme est grosse à l'écran.
    /// </summary>
    [Serializable]
    public struct WeaponZoneSlot
    {
        [Tooltip("Instance de l'arme dans la scène (enfant du plateau d'arme).")]
        [SerializeField] private RackRunWeapon _weapon;

        [Tooltip("Nom court affiché sur le bouton du tiroir de debug.")]
        [SerializeField] private string _shortName;

        [Tooltip("Centre de la partie cadrée, en mètres dans le repère de l'arme. X = le long du canon (positif vers la bouche), Y = hauteur.")]
        [SerializeField] private Vector2 _focusCenter;

        [Tooltip("Largeur et hauteur de la partie cadrée, en mètres. Réduire la largeur grossit l'arme.")]
        [SerializeField] private Vector2 _focusSize;

        [Tooltip("Ce que l'arme envoie dans la zone de jeu à chaque coup (projectiles, dispersion, dégâts).")]
        [SerializeField] private WeaponBallisticsProfile _ballistics;

        public RackRunWeapon Weapon => _weapon;
        public WeaponBallisticsProfile Ballistics => _ballistics;
        public string ShortName => _shortName;
        public Vector2 FocusCenter => _focusCenter;
        public Vector2 FocusSize => _focusSize;
    }

    /// <summary>
    /// Pilote la zone de l'arme de l'écran divisé : arme active, gros plan sur la partie manipulable de l'arme,
    /// manipulation à la souris quand le pointeur est dans la zone, et lien avec le HUD (cadre, état, debug).
    /// Totalement indépendant du déplacement du personnage : ce composant ne lit que la souris et ne touche
    /// jamais au contrôleur du joueur ni au temps de jeu.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponZoneController : MonoBehaviour
    {
        [Header("Références")]
        [SerializeField] private SplitScreenLayout _layout;
        [SerializeField] private WeaponZoneHud _hud;

        [Header("Armes")]
        [SerializeField] private WeaponZoneSlot[] _weapons = Array.Empty<WeaponZoneSlot>();
        [SerializeField] private int _startWeaponIndex;
        [Tooltip("Vrai : le joueur commence sans arme (tutoriel). La zone de l'arme reste vide jusqu'à l'appel de Equip().")]
        [SerializeField] private bool _startUnarmed;
        [SerializeField] private CutawayMode _cutawayMode = CutawayMode.HalfCutaway;

        [Tooltip("Si vrai, cliquer la détente sur l'arme tire. Laisser faux en jeu : le tir se fait dans la zone de jeu, " +
                 "un clic dans la zone de l'arme ne doit jamais déclencher un tir.")]
        [SerializeField] private bool _triggerClickableInZone;

        [Header("Cadrage")]
        [Tooltip("Champ de vision vertical de la caméra de l'arme. Petit = vue latérale presque orthographique.")]
        [SerializeField, Range(6f, 45f)] private float _fieldOfView = 24f;

        [Tooltip("Vitesse du recadrage quand on change d'arme (0 = instantané).")]
        [SerializeField, Min(0f)] private float _reframeSpeed = 12f;

        [Header("Fond de la zone d'arme")]
        [Tooltip("Par défaut, utilise le tapis d'entretien pixel art du thème. Cocher pour revenir à un dégradé propre à ce niveau.")]
        [SerializeField] private bool _overrideBackdrop;
        [SerializeField] private Color _backdropTop = new Color(0.415f, 0.470f, 0.335f, 1f);
        [SerializeField] private Color _backdropCenter = new Color(0.490f, 0.545f, 0.395f, 1f);
        [SerializeField] private Color _backdropBottom = new Color(0.240f, 0.280f, 0.195f, 1f);
        [SerializeField] private Color _backdropGrid = new Color(0.14f, 0.17f, 0.11f, 0.35f);
        [SerializeField, Min(1f)] private float _backdropGridScale = 16f;

        [Header("Rendu")]
        [Tooltip("Crée un volume global (tonemapping ACES + léger bloom) s'il n'y en a aucun dans la scène, comme la vitrine.")]
        [SerializeField] private bool _createPostProcessVolume = true;

        readonly WeaponPointerInteraction _pointer = new WeaponPointerInteraction();
        Camera _cam;
        RackRunWeapon _active;
        int _activeIndex = -1;
        System.Action _shotHandler;

        // Zone cadrée dans le repère de la vue latérale : X vers la bouche du canon, Y vers le haut, Z vers l'arme.
        struct FocusData
        {
            public Quaternion ViewRotation;
            public Vector2 Min, Max;
            public float Depth;
        }

        // Cadrage de repli si un slot n'a pas de taille : la carcasse d'une arme longue.
        static readonly Vector2 FallbackFocusSize = new Vector2(0.35f, 0.30f);
        const float MinFocusSize = 0.05f;

        // Pose de repos de chaque arme : le recul la fait bouger, mais le cadrage ne doit pas trembler pendant le tir.
        Matrix4x4[] _restMatrices = Array.Empty<Matrix4x4>();
        Quaternion[] _restRotations = Array.Empty<Quaternion>();
        bool _snapCamera = true;

        Transform _backdropQuad;
        Material _backdropMat;
        Texture2D _backdropTex;
        bool _backdropUsesMatTexture;

        public RackRunWeapon ActiveWeapon => _active;
        public int ActiveWeaponIndex => _activeIndex;

        /// <summary>État de l'arme active, lisible par l'IA ennemie et le HUD de jeu.</summary>
        public WeaponState ActiveWeaponState => _active ? _active.State : WeaponState.Ready;

        /// <summary>Profil balistique de l'arme active (null si elle n'en a pas).</summary>
        public WeaponBallisticsProfile ActiveBallistics =>
            _activeIndex >= 0 && _activeIndex < _weapons.Length ? _weapons[_activeIndex].Ballistics : null;

        /// <summary>Déclenché à chaque coup réellement parti (pas sur un clic à vide ni pendant un incident).</summary>
        public event System.Action ShotFired;
        public event Action<RackRunWeapon> ActiveWeaponChanged;

        void Awake()
        {
            _cam = _layout ? _layout.WeaponCamera : null;
            _shotHandler = () => ShotFired?.Invoke();
            _pointer.TriggerEnabled = _triggerClickableInZone;

            // Une seule arme visible à la fois : les autres restent désactivées jusqu'à leur sélection.
            // On retient la pose de repos de chacune pour un cadrage stable.
            _restMatrices = new Matrix4x4[_weapons.Length];
            _restRotations = new Quaternion[_weapons.Length];
            for (int i = 0; i < _weapons.Length; i++)
            {
                var weapon = _weapons[i].Weapon;
                if (!weapon) continue;
                _restMatrices[i] = weapon.transform.localToWorldMatrix;
                _restRotations[i] = weapon.transform.rotation;
                weapon.gameObject.SetActive(false);
            }

            InitHud();
            CreateBackdrop();
            if (_createPostProcessVolume) EnsurePostProcessVolume();
        }

        void Start()
        {
            if (!_startUnarmed)
            {
                SelectWeapon(StartIndex());
            }
        }

        /// <summary>Vrai tant que le joueur n'a pas d'arme (début du tutoriel) : pas de tir, zone de l'arme vide.</summary>
        public bool IsUnarmed => !_active;

        /// <summary>Vrai si la scène commence sans arme (lisible avant le Start qui sort l'arme).</summary>
        public bool StartsUnarmed => _startUnarmed;

        /// <summary>
        /// Donne l'arme au joueur : celle de la difficulté choisie au menu, sinon l'arme de départ de la scène.
        /// Sans effet si une arme est déjà en main.
        /// </summary>
        public void Equip()
        {
            if (_active) return;
            SelectWeapon(StartIndex());
        }

        // Arme choisie au menu (difficulté) si elle est sur le plateau, sinon l'arme de départ de la scène.
        int StartIndex()
        {
            string chosen = WeaponSelection.WeaponPrefab;
            if (!string.IsNullOrEmpty(chosen))
            {
                for (int i = 0; i < _weapons.Length; i++)
                {
                    if (_weapons[i].Weapon && _weapons[i].Weapon.gameObject.name == chosen) return i;
                }

                Debug.LogWarning($"[WeaponZone] Arme choisie introuvable sur le plateau : {chosen}.");
            }

            return _startWeaponIndex;
        }

        void OnDisable()
        {
            if (_active) _pointer.Cancel(_active);
        }

        void OnDestroy()
        {
            UnhookShot();
            if (_backdropMat) Destroy(_backdropMat);
            if (_backdropTex) Destroy(_backdropTex);
        }

        void InitHud()
        {
            if (!_hud) return;
            var names = new string[_weapons.Length];
            for (int i = 0; i < _weapons.Length; i++)
                names[i] = _weapons[i].ShortName;

            _hud.Init(
                names,
                onSelectWeapon: SelectWeapon,
                onCycleView: () =>
                {
                    _cutawayMode = (CutawayMode)(((int)_cutawayMode + 1) % 3);
                    if (_active) _active.Cutaway?.SetMode(_cutawayMode);
                },
                onSetDynamicMode: preset => { if (_active) _active.SetDynamicMode(preset); },
                onResetRisk: () => { if (_active) _active.ResetMalfunctionRisk(); },
                onTriggerMalfunction: TriggerMalfunction);
        }

        // API pour le reste du jeu

        /// <summary>
        /// Change l'arme présentée. En jeu, l'arme est imposée par la difficulté : ne sert qu'au debug et au chargement
        /// du niveau.
        /// </summary>
        public void SelectWeapon(int index)
        {
            if (_weapons.Length == 0) return;
            index = Mathf.Clamp(index, 0, _weapons.Length - 1);
            var next = _weapons[index].Weapon;
            if (!next || next == _active) return;

            if (_active)
            {
                _pointer.Cancel(_active);
                UnhookShot();
                _active.gameObject.SetActive(false);
            }

            _activeIndex = index;
            _active = next;
            _active.gameObject.SetActive(true); // exécute son Awake au premier affichage : zones de contrôle et vue en coupe prêtes
            _active.SimTimeScale = 1f;
            _active.Cutaway?.SetMode(_cutawayMode);
            if (_active.Action != null) _active.Action.OnShot += _shotHandler;

            if (_reframeSpeed <= 0f) _snapCamera = true;
            ActiveWeaponChanged?.Invoke(_active);
        }

        /// <summary>Détente pressée / relâchée par le gameplay (clic gauche dans la zone de jeu).</summary>
        public void SetTrigger(bool pulled)
        {
            if (_active) _active.SetTrigger(pulled);
        }

        /// <summary>Incident scénarisé : à appeler par le level design pour créer une pression maîtrisée.</summary>
        public void TriggerMalfunction(MalfunctionType type)
        {
            if (_active) _active.TriggerMalfunction(type, fromDynamicRoll: false);
        }

        public bool IsPointerInWeaponZone(Vector2 screenPos)
        {
            return _layout && _layout.GetZone(screenPos) == ScreenZone.Weapon;
        }

        /// <summary>
        /// Vrai si le pointeur est sur un élément d'interface (bouton ou tiroir de debug) : ni tir ni manipulation.
        /// </summary>
        public bool IsPointerOverUi(Vector2 screenPos)
        {
            return _hud && _hud.IsPointerOverUi(screenPos);
        }

        void Update()
        {
            if (!_cam || !_layout) return;
            if (!_active)
            {
                if (_hud) _hud.Sync(null, _activeIndex, _cutawayMode, null);
                return;
            }

            UpdateCamera();

            _active.Cutaway?.SetMode(_cutawayMode);
            _active.Cutaway?.UpdateCutawayPlane(_cam);

            // La souris n'agit sur l'arme que si elle survole la zone de l'arme. Une manipulation déjà commencée
            // continue même si le pointeur sort de la zone, jusqu'au relâchement du bouton.
            var input = WeaponPointerInput.ReadMouse();
            bool canInteract = _layout.IsOnScreen(input.Position)
                && _layout.GetZone(input.Position) == ScreenZone.Weapon
                && !IsPointerOverUi(input.Position);
            _pointer.Tick(_active, _cam, input, canInteract);

            if (_hud) _hud.Sync(_active, _activeIndex, _cutawayMode, _pointer.GetTooltip(_active));
        }

        // Cadrage

        // Zone cadrée de l'arme active : le rectangle du slot, posé dans le plan latéral de l'arme au repos.
        // Relu à chaque frame pour rester réglable en jeu. Le Glock est ainsi vu presque entier, le M16 cadré
        // sur sa carcasse et le M590 sur son boîtier et sa pompe.
        bool TryGetFocus(out FocusData focus)
        {
            focus = default;
            if (_activeIndex < 0 || _activeIndex >= _weapons.Length || _activeIndex >= _restMatrices.Length) return false;
            if (!_weapons[_activeIndex].Weapon) return false;

            var slot = _weapons[_activeIndex];
            Matrix4x4 rest = _restMatrices[_activeIndex];
            Quaternion restRotation = _restRotations[_activeIndex];

            // Vue du flanc droit, bouche du canon vers la droite de l'écran.
            Quaternion viewRotation = Quaternion.LookRotation(restRotation * Vector3.left, restRotation * Vector3.up);
            Vector3 center = Quaternion.Inverse(viewRotation) * rest.MultiplyPoint3x4(new Vector3(0f, slot.FocusCenter.y, slot.FocusCenter.x));

            Vector2 size = slot.FocusSize;
            if (size.x <= 0f || size.y <= 0f) size = FallbackFocusSize;
            Vector3 scale = rest.lossyScale;
            Vector2 half = new Vector2(
                Mathf.Max(MinFocusSize, size.x * Mathf.Abs(scale.z)) * 0.5f,
                Mathf.Max(MinFocusSize, size.y * Mathf.Abs(scale.y)) * 0.5f);

            focus.ViewRotation = viewRotation;
            focus.Min = new Vector2(center.x - half.x, center.y - half.y);
            focus.Max = new Vector2(center.x + half.x, center.y + half.y);
            focus.Depth = center.z;
            return true;
        }

        // Place la caméra pour que la zone cadrée remplisse la fenêtre du cadre, quelles que soient la résolution
        // et la largeur de la zone d'arme. La caméra reste fixe en jeu : elle ne suit jamais le scrolling.
        void UpdateCamera()
        {
            if (!TryGetFocus(out var focus)) return;

            Rect zone = _layout.WeaponZoneFullPixelRect;
            Rect window = _hud && _hud.IsBuilt ? _hud.WeaponWindowPixelRect : zone;
            if (zone.height < 2f || window.width < 2f || window.height < 2f) return;

            Vector2 size = focus.Max - focus.Min;
            Vector2 center = (focus.Min + focus.Max) * 0.5f;

            // Mètres par pixel pour que la zone cadrée tienne dans la fenêtre, selon la dimension la plus contraignante.
            float metersPerPixel = Mathf.Max(size.x / window.width, size.y / window.height);
            float halfFov = _fieldOfView * 0.5f * Mathf.Deg2Rad;
            float distance = metersPerPixel * zone.height * 0.5f / Mathf.Tan(halfFov);

            // La fenêtre n'est pas centrée dans la zone (plaque de nom en haut, indications en bas) : on décale la caméra.
            Vector2 offsetPx = window.center - zone.center;
            Vector3 viewPos = new Vector3(
                center.x - offsetPx.x * metersPerPixel,
                center.y - offsetPx.y * metersPerPixel,
                focus.Depth - distance);
            Vector3 target = focus.ViewRotation * viewPos;

            var ct = _cam.transform;
            if (_snapCamera || _reframeSpeed <= 0f)
            {
                ct.position = target;
                _snapCamera = false;
            }
            else
            {
                ct.position = Vector3.Lerp(ct.position, target, 1f - Mathf.Exp(-_reframeSpeed * Time.unscaledDeltaTime));
            }
            ct.rotation = focus.ViewRotation;
            if (!Mathf.Approximately(_cam.fieldOfView, _fieldOfView)) _cam.fieldOfView = _fieldOfView;
            _cam.nearClipPlane = Mathf.Max(0.02f, distance * 0.25f);
            _cam.farClipPlane = distance + 12f;
            CropToVisiblePart(zone);

            FitBackdrop(distance);
            PushViewArea(zone, window, metersPerPixel);
        }

        // Zone de l'arme en train d'entrer (tutoriel) : la caméra ne couvre que la partie déjà à l'écran. On garde la
        // projection de la zone entière et on n'en montre que le côté gauche : l'arme glisse au lieu de rétrécir.
        void CropToVisiblePart(Rect fullZone)
        {
            float visible = Mathf.Min(fullZone.width, Screen.width - fullZone.x);
            if (visible >= fullZone.width - 0.5f || visible <= 0.5f)
            {
                _cam.ResetProjectionMatrix();
                return;
            }

            float near = _cam.nearClipPlane;
            float top = near * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfWidth = top * fullZone.width / fullZone.height;
            float right = -halfWidth + 2f * halfWidth * (visible / fullZone.width);
            _cam.projectionMatrix = Matrix4x4.Frustum(-halfWidth, right, -top, top, near, _cam.farClipPlane);
        }

        // Indique à l'arme ce qui est visible, dans son propre plan latéral : elle s'en sert pour faire tomber le
        // chargeur éjecté hors de l'écran et présenter le chargeur de rechange ou les cartouches dans le coin bas gauche.
        void PushViewArea(Rect zone, Rect window, float metersPerPixel)
        {
            Vector3 scale = _restMatrices[_activeIndex].lossyScale;
            float perPixelZ = metersPerPixel / Mathf.Max(1e-5f, Mathf.Abs(scale.z));
            float perPixelY = metersPerPixel / Mathf.Max(1e-5f, Mathf.Abs(scale.y));

            Vector2 center = _weapons[_activeIndex].FocusCenter;
            float width = window.width * perPixelZ;
            float height = window.height * perPixelY;
            var area = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);

            // Le bas de l'écran est plus bas que la fenêtre : le bloc d'état recouvre le bas de la zone.
            float screenBottom = area.yMin - Mathf.Max(0f, window.yMin - zone.yMin) * perPixelY;
            _active.SetViewArea(area, screenBottom);
        }

        // Fond et rendu

        void CreateBackdrop()
        {
            if (!_cam || _backdropQuad) return;
            WeaponZoneTheme theme = !_overrideBackdrop && _hud ? _hud.ActiveTheme : null;

            var shader = Shader.Find("RackRun/StudioBackdrop");
            if (!shader)
            {
                _cam.backgroundColor = theme ? theme.MatEdge : _backdropCenter;
                return;
            }

            _backdropMat = new Material(shader);
            if (theme)
            {
                _backdropTex = WeaponZoneSprites.BuildWorkbenchMatTexture(theme);
                _backdropMat.SetTexture("_MainTex", _backdropTex);
                _backdropMat.SetFloat("_UseTex", 1f);
                _backdropUsesMatTexture = true;
                AttachBackdropQuad(theme.MatEdge);
                return;
            }

            _backdropMat.SetColor("_TopColor", _backdropTop);
            _backdropMat.SetColor("_CenterColor", _backdropCenter);
            _backdropMat.SetColor("_BottomColor", _backdropBottom);
            _backdropMat.SetColor("_GridColor", _backdropGrid);
            _backdropMat.SetFloat("_GridScale", _backdropGridScale);
            _backdropUsesMatTexture = false;
            AttachBackdropQuad(_backdropCenter);
        }

        void AttachBackdropQuad(Color clearColor)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "WeaponZone_Backdrop";
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
            go.transform.SetParent(_cam.transform, false);
            go.transform.localRotation = Quaternion.identity;
            _backdropQuad = go.transform;

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _backdropMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = clearColor;
        }

        void FitBackdrop(float weaponDistance)
        {
            if (!_backdropQuad) return;
            float depth = weaponDistance + 4f;
            float h = 2f * depth * Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.04f;
            float w = _backdropUsesMatTexture
                ? h * Mathf.Max(0.25f, _cam.aspect)
                : h * Mathf.Max(16f / 9f, _cam.aspect);
            _backdropQuad.localPosition = new Vector3(0f, 0f, depth);
            _backdropQuad.localScale = new Vector3(w, h, 1f);
        }

        static void EnsurePostProcessVolume()
        {
            if (FindFirstObjectByType<Volume>()) return;

            var go = new GameObject("WeaponZone_PostProcessVolume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.18f);
            bloom.intensity.Override(0.20f);
            bloom.scatter.Override(0.58f);
            bloom.highQualityFiltering.Override(true);

            volume.sharedProfile = profile;
        }

        void UnhookShot()
        {
            if (_active && _active.Action != null) _active.Action.OnShot -= _shotHandler;
        }

        void OnDrawGizmosSelected()
        {
            // Rectangle cadré, visible en Play mode seulement : aide à régler le cadrage des slots.
            if (!TryGetFocus(out var focus)) return;
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Vector3 a = focus.ViewRotation * new Vector3(focus.Min.x, focus.Min.y, focus.Depth);
            Vector3 b = focus.ViewRotation * new Vector3(focus.Max.x, focus.Min.y, focus.Depth);
            Vector3 c = focus.ViewRotation * new Vector3(focus.Max.x, focus.Max.y, focus.Depth);
            Vector3 d = focus.ViewRotation * new Vector3(focus.Min.x, focus.Max.y, focus.Depth);
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }
    }
}

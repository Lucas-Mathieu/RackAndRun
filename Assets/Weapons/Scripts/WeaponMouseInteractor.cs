using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RackRun.Weapons
{
    /// <summary>
    /// 100% mouse-only 2D/orbit weapon interaction controller for Rack &amp; Run Play Mode (zero keyboard bindings, no disassembly).
    /// - Launches in targeted Half-Cutaway mode (bolt, chamber, FCG &amp; magazine visible; stock, grip, handguard &amp; muzzle solid).
    /// - Left-click / hold / drag directly on gun parts (Trigger, Selector/Safety, Charging Handle, Slide, Fore-end Pump,
    ///   Mag Release, Magazine drag-up / TAP, Loading Port, Dust Cover, Forward Assist, Action Lock, click-through Bolt Catch,
    ///   and hands-in-chamber Jammed Round drag!).
    /// - Mouse-only Malfunctions testing drawer + live escalating risk meter + prominent Incident Alert banner.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponMouseInteractor : MonoBehaviour
    {
        Camera _cam;
        RackRunWeapon _active;
        int _activeIndex;

        // Orbit / 2D side-view camera state
        Vector3 _targetCenter;
        float _yawDeg = 0f;
        float _pitchDeg = 3f;
        float _distance = 0.85f;
        float _targetYaw = 0f;
        float _targetPitch = 3f;
        float _targetDist = 0.85f;
        Vector3 _panOffset;
        Vector3 _targetPan;

        // Mouse interaction state
        readonly WeaponPointerInteraction _pointer = new WeaponPointerInteraction();
        bool _orbiting;
        bool _panning;
        Vector2 _lastMouse;

        // Cutaway (defaults to permanent targeted HalfCutaway) & time scale
        CutawayMode _cutawayMode = CutawayMode.HalfCutaway;
        int _speedIdx;
        static readonly float[] Speeds = { 1.0f, 0.25f, 0.05f };
        static readonly string[] SpeedLabels = { "1.0x", "0.25x", "0.05x" };

        // Studio backdrop (eliminates black void; supports Studio / Blueprint / Clear alpha overlay)
        enum BackdropMode { Studio = 0, Blueprint = 1, Clear = 2 }
        BackdropMode _bgMode = BackdropMode.Studio;
        Transform _backdropQuad;
        MeshRenderer _backdropRenderer;
        Material _backdropMat;

        // Crisp uGUI HUD (replaces legacy blurry OnGUI)
        WeaponShowcaseHud _hud;
        bool _showMalfunctionPanel = true;

        // L'asset URP est partagé par tout le projet : on lui rend son réglage en quittant la scène.
        UniversalRenderPipelineAsset _urp;
        int _urpMsaaBefore;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            if (!_cam) _cam = Camera.main;
            ConfigurePresentation();
            InitHud();
        }

        void OnDestroy()
        {
            if (_urp) _urp.msaaSampleCount = _urpMsaaBefore;
        }

        void InitHud()
        {
            _hud = GetComponent<WeaponShowcaseHud>();
            if (!_hud) _hud = gameObject.AddComponent<WeaponShowcaseHud>();
            _hud.Init(
                onSelectWeapon: idx => RefreshWeaponListAndSelect(idx),
                onFlipSide: () =>
                {
                    _targetYaw = Mathf.Abs(Mathf.DeltaAngle(_targetYaw, 0f)) < 45f ? 180f : 0f;
                    _targetPitch = 3f;
                    _targetPan = Vector3.zero;
                },
                onCycleView: () =>
                {
                    _cutawayMode = (CutawayMode)(((int)_cutawayMode + 1) % 3);
                    if (_active) _active.Cutaway?.SetMode(_cutawayMode);
                },
                onCycleSpeed: () =>
                {
                    _speedIdx = (_speedIdx + 1) % Speeds.Length;
                    if (_active) _active.SimTimeScale = Speeds[_speedIdx];
                },
                onResetView: () => FrameActiveWeapon(resetAngles: true),
                onCycleBg: () =>
                {
                    _bgMode = (BackdropMode)(((int)_bgMode + 1) % 3);
                    ApplyBackdropMode();
                },
                onToggleMalfunctions: () => _showMalfunctionPanel = !_showMalfunctionPanel,
                onSetDynamicMode: preset => { if (_active) _active.SetDynamicMode(preset); },
                onResetRisk: () => { if (_active) _active.ResetMalfunctionRisk(); },
                onTriggerMalfunction: mt => { if (_active) _active.TriggerMalfunction(mt, fromDynamicRoll: false); }
            );
        }

        void ConfigurePresentation()
        {
            QualitySettings.antiAliasing = 4;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                _urp = urp;
                _urpMsaaBefore = urp.msaaSampleCount;
                urp.msaaSampleCount = 4;
            }

            // Lift studio ambient light so dark steel, polymer & cutaway interiors never crush to black
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.76f, 0.82f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.54f, 0.59f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.35f, 0.39f, 1f);

            if (_cam)
            {
                _cam.allowMSAA = true;
                _cam.allowHDR = true;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                var uacd = _cam.GetComponent<UniversalAdditionalCameraData>();
                if (!uacd) uacd = _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                uacd.renderPostProcessing = true;
                uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                uacd.antialiasingQuality = AntialiasingQuality.High;
                uacd.dithering = true;

                CreateStudioBackdrop();
                ApplyBackdropMode();
            }

            // Clean studio post-processing Global Volume (ACES tonemapping + subtle HDR bloom on muzzle flash, NO dark vignette)
            if (!FindFirstObjectByType<Volume>())
            {
                var vgo = new GameObject("RackRun_PostProcessVolume");
                var vol = vgo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 10f;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();

                var tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);

                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.18f);
                bloom.intensity.Override(0.20f);
                bloom.scatter.Override(0.58f);
                bloom.highQualityFiltering.Override(true);

                vol.sharedProfile = profile;
            }
        }

        void CreateStudioBackdrop()
        {
            if (!_cam || _backdropQuad) return;
            var sh = Shader.Find("RackRun/StudioBackdrop");
            if (!sh) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "RackRun_StudioBackdrop";
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
            go.transform.SetParent(_cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 38f);
            go.transform.localRotation = Quaternion.identity;
            _backdropQuad = go.transform;
            _backdropRenderer = go.GetComponent<MeshRenderer>();
            _backdropMat = new Material(sh);
            _backdropRenderer.sharedMaterial = _backdropMat;
            _backdropRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _backdropRenderer.receiveShadows = false;
            FitBackdropToCamera();
        }

        void FitBackdropToCamera()
        {
            if (!_cam || !_backdropQuad) return;
            float dist = 38f;
            float h = 2f * dist * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.15f;
            float w = h * Mathf.Max(0.5f, _cam.aspect);
            _backdropQuad.localPosition = new Vector3(0f, 0f, dist);
            _backdropQuad.localScale = new Vector3(w, h, 1f);
        }

        void ApplyBackdropMode()
        {
            if (!_cam) return;
            if (_bgMode == BackdropMode.Clear)
            {
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                if (_backdropRenderer) _backdropRenderer.enabled = false;
                return;
            }

            if (_backdropRenderer) _backdropRenderer.enabled = true;
            if (_bgMode == BackdropMode.Studio)
            {
                _cam.backgroundColor = new Color(0.84f, 0.87f, 0.90f, 1f);
                if (_backdropMat)
                {
                    _backdropMat.SetColor("_TopColor", new Color(0.84f, 0.87f, 0.91f, 1f));
                    _backdropMat.SetColor("_CenterColor", new Color(0.93f, 0.95f, 0.97f, 1f));
                    _backdropMat.SetColor("_BottomColor", new Color(0.73f, 0.78f, 0.83f, 1f));
                    _backdropMat.SetColor("_GridColor", new Color(0.42f, 0.50f, 0.60f, 0.0f));
                }
            }
            else // Blueprint
            {
                _cam.backgroundColor = new Color(0.18f, 0.27f, 0.37f, 1f);
                if (_backdropMat)
                {
                    _backdropMat.SetColor("_TopColor", new Color(0.18f, 0.28f, 0.40f, 1f));
                    _backdropMat.SetColor("_CenterColor", new Color(0.24f, 0.37f, 0.51f, 1f));
                    _backdropMat.SetColor("_BottomColor", new Color(0.14f, 0.22f, 0.32f, 1f));
                    _backdropMat.SetColor("_GridColor", new Color(0.62f, 0.82f, 0.98f, 0.24f));
                    _backdropMat.SetFloat("_GridScale", 22f);
                }
            }
        }

        void Start()
        {
            RefreshWeaponListAndSelect(0);
        }

        void RefreshWeaponListAndSelect(int index)
        {
            RackRunWeapon.All.Sort((a, b) => a.HotkeySlot.CompareTo(b.HotkeySlot));
            if (RackRunWeapon.All.Count == 0) return;

            if (_active) _pointer.Cancel(_active);

            _activeIndex = Mathf.Clamp(index, 0, RackRunWeapon.All.Count - 1);
            _active = RackRunWeapon.All[_activeIndex];
            _active.SimTimeScale = Speeds[_speedIdx];
            _active.Cutaway?.SetMode(_cutawayMode);

            FrameActiveWeapon(resetAngles: true);
        }

        void FrameActiveWeapon(bool resetAngles)
        {
            if (!_active) return;
            Bounds b = _active.GetWorldBounds();
            _targetCenter = b.center;
            float span = Mathf.Max(b.size.x, b.size.z, b.size.y * 1.45f, 0.22f);
            float fovRad = (_cam ? _cam.fieldOfView : 36f) * Mathf.Deg2Rad;
            _targetDist = Mathf.Clamp((span * 0.64f) / Mathf.Tan(fovRad * 0.5f), 0.28f, 2.0f);
            _targetPan = Vector3.zero;
            if (resetAngles)
            {
                _targetYaw = 0f;
                _targetPitch = 3f;
                _yawDeg = _targetYaw;
                _pitchDeg = _targetPitch;
                _distance = _targetDist;
                _panOffset = Vector3.zero;
            }
        }

        void Update()
        {
            if (!_active && RackRunWeapon.All.Count > 0)
                RefreshWeaponListAndSelect(0);
            if (!_active || !_cam) return;

            _active.SimTimeScale = Speeds[_speedIdx];
            _active.Cutaway?.SetMode(_cutawayMode);
            _active.Cutaway?.UpdateCutawayPlane(_cam);

            var pointer = WeaponPointerInput.ReadMouse();
            Vector2 mousePos = pointer.Position;
            bool rDown = pointer.SecondaryDown;
            bool rHeld = WeaponMouse.GetButton(1);
            bool rUp = WeaponMouse.GetButtonUp(1);
            bool mDown = WeaponMouse.GetButtonDown(2);
            bool mHeld = WeaponMouse.GetButton(2);
            bool mUp = WeaponMouse.GetButtonUp(2);
            float scroll = WeaponMouse.ScrollY;

            bool overUi = _hud && _hud.IsPointerOverHud(mousePos);

            if (!overUi && Mathf.Abs(scroll) > 0.001f)
            {
                _targetDist = Mathf.Clamp(_targetDist * (1f - scroll * 0.12f), 0.14f, 2.2f);
            }

            // While dragging charging handle / slide, an RMB tap locks it open on the catch (handled by _pointer.Tick):
            // that tap must not start an orbit.
            if (!(_pointer.IsDraggingSlide && rDown))
            {
                if (rDown && !overUi) { _orbiting = true; _lastMouse = mousePos; }
                if (rUp || !rHeld) _orbiting = false;
                if (_orbiting)
                {
                    Vector2 delta = mousePos - _lastMouse;
                    _targetYaw += delta.x * 0.35f;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * 0.30f, -65f, 75f);
                    _lastMouse = mousePos;
                }
            }

            if (mDown && !overUi) { _panning = true; _lastMouse = mousePos; }
            if (mUp || !mHeld) _panning = false;
            if (_panning)
            {
                Vector2 delta = mousePos - _lastMouse;
                float scale = _distance * 0.0016f;
                _targetPan -= (_cam.transform.right * delta.x + _cam.transform.up * delta.y) * scale;
                _lastMouse = mousePos;
            }

            // Left-mouse weapon control interactions (hover, click, drag) on the active weapon
            _pointer.Tick(_active, _cam, pointer, !overUi && !_orbiting && !_panning);

            UpdateCameraTransform();
            FitBackdropToCamera();

            if (_hud)
            {
                string bgLabel = _bgMode == BackdropMode.Studio ? "Fond : Studio"
                    : _bgMode == BackdropMode.Blueprint ? "Fond : Plan"
                    : "Fond : Transp.";

                string tipText = _pointer.GetTooltip(_active);

                _hud.Sync(
                    _active,
                    _activeIndex,
                    _cutawayMode,
                    SpeedLabels[_speedIdx],
                    _speedIdx,
                    bgLabel,
                    _bgMode != BackdropMode.Clear,
                    _showMalfunctionPanel,
                    tipText,
                    mousePos);
            }
        }

        void UpdateCameraTransform()
        {
            if (!_cam || !_active) return;
            float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            _yawDeg = Mathf.LerpAngle(_yawDeg, _targetYaw, k);
            _pitchDeg = Mathf.Lerp(_pitchDeg, _targetPitch, k);
            _distance = Mathf.Lerp(_distance, _targetDist, k);
            _panOffset = Vector3.Lerp(_panOffset, _targetPan, k);

            Vector3 pivot = _targetCenter + _panOffset;
            Quaternion rot = Quaternion.Euler(_pitchDeg, _yawDeg, 0f);
            Vector3 offset = rot * (Vector3.back * _distance);
            _cam.transform.position = pivot + offset;
            _cam.transform.LookAt(pivot, Vector3.up);
        }
    }
}

using System;
using System.Collections.Generic;
using RackAndRun.Weapon;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RackAndRun.UI
{
    /// <summary>
    /// Affiche les modèles 3D pleins (sans vue en coupe) dans les cadres WeaponImage de l'écran de choix
    /// de difficulté de MainMenu, en respectant la mise en page et l'habillage PixelUiSkin.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponSelectShowcase : MonoBehaviour
    {
        [Serializable]
        public struct WeaponPrefabEntry
        {
            [SerializeField] private string _weaponKey;
            [SerializeField] private GameObject _prefab;
            [SerializeField, Min(0.3f)] private float _distanceScale;

            public string WeaponKey => _weaponKey;
            public GameObject Prefab => _prefab;
            public float DistanceScale => _distanceScale > 0.01f ? _distanceScale : 1f;

            public WeaponPrefabEntry(string weaponKey, GameObject prefab, float distanceScale)
            {
                _weaponKey = weaponKey;
                _prefab = prefab;
                _distanceScale = distanceScale;
            }
        }

        [Header("Modèles 3D (sans cutaway)")]
        [SerializeField] private WeaponPrefabEntry[] _prefabs = Array.Empty<WeaponPrefabEntry>();

        [Header("Cadres dans les colonnes")]
        [SerializeField, Min(80f)] private float _frameHeight = 160f;
        [SerializeField] private Vector2Int _renderTextureSize = new Vector2Int(768, 288);
        [Tooltip("Index du Renderer 3D dans UniversalRP.asset (1 dans ce projet).")]
        [SerializeField, Min(0)] private int _renderer3DIndex = 1;
        [SerializeField, Range(14f, 40f)] private float _cameraFov = 24f;
        [SerializeField, Min(0.8f)] private float _framingPadding = 1.18f;
        [SerializeField, Range(0.75f, 1f)] private float _activeZoomMultiplier = 0.89f;
        [SerializeField] private Vector3 _stageWorldOrigin = new Vector3(0f, -420f, 0f);
        [SerializeField, Min(4f)] private float _slotWorldSpacing = 20f;

        [Header("Présentation et rotation")]
        [SerializeField] private float _baseYawDeg = 16f;
        [SerializeField] private float _basePitchDeg = 5f;
        [SerializeField, Range(0f, 25f)] private float _idleSwayYawDeg = 6f;
        [SerializeField, Range(0f, 25f)] private float _activeSwayYawDeg = 11f;
        [SerializeField, Min(0f)] private float _swaySpeed = 0.75f;
        [SerializeField, Min(0f)] private float _floatAmplitude = 0.005f;
        [SerializeField, Min(0.05f)] private float _dragSensitivity = 0.42f;
        [SerializeField, Min(1f)] private float _orbitReturnSpeed = 5f;
        [SerializeField, Min(1f)] private float _focusBlendSpeed = 9f;

        [Header("Clic sur un modèle")]
        [Tooltip("Colonne à plusieurs armes (M16A2 / M16A3) : durée du clignotement des choix (s).")]
        [SerializeField, Min(0.1f)] private float _choiceBlinkDuration = 1.2f;
        [SerializeField, Min(0.02f)] private float _choiceBlinkInterval = 0.15f;

        [Header("Éclairage d'armurerie")]
        [SerializeField] private Color _keyLightColor = new Color(1f, 0.94f, 0.84f, 1f);
        [SerializeField, Min(0f)] private float _keyLightIntensity = 2.2f;
        [SerializeField] private Color _fillLightColor = new Color(0.64f, 0.78f, 0.66f, 1f);
        [SerializeField, Min(0f)] private float _fillLightIntensity = 0.85f;
        [SerializeField] private Color _rimLightColor = new Color(1f, 0.83f, 0.54f, 1f);
        [SerializeField, Min(0f)] private float _rimLightIntensity = 1.25f;

        [Header("Tapis de fond (palette PixelUiSkin)")]
        [SerializeField] private Color _matCenter = new Color(0.155f, 0.195f, 0.130f, 1f);
        [SerializeField] private Color _matEdge = new Color(0.085f, 0.110f, 0.070f, 1f);
        [SerializeField] private Color _matGrid = new Color(0.245f, 0.295f, 0.195f, 1f);
        [SerializeField] private Color _matCross = new Color(0.460f, 0.470f, 0.295f, 1f);

        private sealed class ColumnSlot
        {
            public Image FrameImage;
            public Image ActiveBorder;
            public RawImage PreviewRaw;
            public Camera Camera;
            public RenderTexture RenderTexture;
            public Transform Turntable;
            public Transform BackdropQuad;

            public string WeaponKey;
            public float HalfWidth = 0.2f;
            public float HalfHeight = 0.1f;
            public float DistanceScale = 1f;
            public readonly List<Button> Buttons = new List<Button>();

            public float CurrentDistance = 1f;
            public float FocusWeight;
            public float DragYaw;
            public float DragPitch;
            public bool IsDragging;
            public float PhaseOffset;
        }

        private readonly List<(Button button, string weaponKey)> _boundChoices = new List<(Button, string)>();
        private readonly List<ColumnSlot> _slots = new List<ColumnSlot>();

        private bool _built;
        private int _focusedSlotIndex = -1;
        private GameObject _stageRoot;
        private Material _backdropMat;
        private Texture2D _backdropTex;
        private ColumnSlot _blinkingSlot;
        private float _blinkEnd;

        public void BindChoices(IReadOnlyList<(Button button, string weaponKey)> choices)
        {
            _boundChoices.Clear();
            if (choices != null)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    if (choices[i].button != null && !string.IsNullOrEmpty(choices[i].weaponKey))
                    {
                        _boundChoices.Add(choices[i]);
                    }
                }
            }

            if (isActiveAndEnabled)
            {
                EnsureBuilt();
            }
        }

        private void OnEnable()
        {
            EnsureBuilt();
            if (_stageRoot != null)
            {
                _stageRoot.SetActive(true);
            }
        }

        private void OnDisable()
        {
            StopChoiceBlink();
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].IsDragging = false;
            }

            if (_stageRoot != null)
            {
                _stageRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                ColumnSlot slot = _slots[i];
                if (slot.Camera != null)
                {
                    slot.Camera.targetTexture = null;
                }

                if (slot.RenderTexture != null)
                {
                    slot.RenderTexture.Release();
                    Destroy(slot.RenderTexture);
                }
            }

            if (_stageRoot != null) Destroy(_stageRoot);
            if (_backdropMat != null) Destroy(_backdropMat);
            if (_backdropTex != null) Destroy(_backdropTex);
        }

        private void Update()
        {
            if (!_built || _slots.Count == 0)
            {
                return;
            }

            SyncSelectionFromEventSystem();
            UpdateChoiceBlink();

            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            float retBlend = 1f - Mathf.Exp(-_orbitReturnSpeed * dt);
            float focusBlend = 1f - Mathf.Exp(-_focusBlendSpeed * dt);

            for (int i = 0; i < _slots.Count; i++)
            {
                ColumnSlot slot = _slots[i];
                if (slot.Turntable == null || slot.Camera == null)
                {
                    continue;
                }

                bool focused = i == _focusedSlotIndex || slot.IsDragging;
                slot.FocusWeight = Mathf.Lerp(slot.FocusWeight, focused ? 1f : 0f, focusBlend);

                if (slot.ActiveBorder != null)
                {
                    Color c = slot.ActiveBorder.color;
                    c.a = slot.FocusWeight;
                    slot.ActiveBorder.color = c;
                    slot.ActiveBorder.enabled = slot.FocusWeight > 0.01f;
                }

                if (!slot.IsDragging)
                {
                    slot.DragYaw = Mathf.Lerp(slot.DragYaw, 0f, retBlend);
                    slot.DragPitch = Mathf.Lerp(slot.DragPitch, 0f, retBlend);
                }

                float swayAmp = Mathf.Lerp(_idleSwayYawDeg, _activeSwayYawDeg, slot.FocusWeight);
                float phase = t * _swaySpeed + slot.PhaseOffset;
                float sway = Mathf.Sin(phase) * swayAmp;
                float bob = Mathf.Sin(phase * 1.35f) * _floatAmplitude;

                slot.Turntable.localPosition = new Vector3(0f, bob, 0f);
                slot.Turntable.localRotation = Quaternion.Euler(
                    _basePitchDeg + slot.DragPitch,
                    _baseYawDeg + sway + slot.DragYaw,
                    0f);

                UpdateSlotCamera(slot, focusBlend);
            }
        }

        private void SyncSelectionFromEventSystem()
        {
            if (EventSystem.current == null)
            {
                return;
            }

            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null)
            {
                return;
            }

            for (int s = 0; s < _slots.Count; s++)
            {
                ColumnSlot slot = _slots[s];
                for (int b = 0; b < slot.Buttons.Count; b++)
                {
                    if (slot.Buttons[b] != null && slot.Buttons[b].gameObject == selected)
                    {
                        _focusedSlotIndex = s;
                        return;
                    }
                }
            }
        }

        private void UpdateSlotCamera(ColumnSlot slot, float blend)
        {
            float aspect = slot.RenderTexture.width / (float)slot.RenderTexture.height;
            if (slot.PreviewRaw != null)
            {
                Rect r = slot.PreviewRaw.rectTransform.rect;
                if (r.width > 8f && r.height > 8f)
                {
                    aspect = r.width / r.height;
                }
            }

            slot.Camera.aspect = aspect;

            float tanHalfV = Mathf.Tan(_cameraFov * 0.5f * Mathf.Deg2Rad);
            float tanHalfH = tanHalfV * aspect;

            float distH = slot.HalfWidth * _framingPadding / Mathf.Max(0.05f, tanHalfH);
            float distV = slot.HalfHeight * _framingPadding / Mathf.Max(0.05f, tanHalfV);
            float baseDist = Mathf.Max(distH, distV, 0.22f) * slot.DistanceScale;
            float zoomMul = Mathf.Lerp(1f, _activeZoomMultiplier, slot.FocusWeight);
            float targetDist = baseDist * zoomMul;

            slot.CurrentDistance = blend >= 1f ? targetDist : Mathf.Lerp(slot.CurrentDistance, targetDist, blend);
            slot.Camera.transform.localPosition = new Vector3(0f, 0f, -slot.CurrentDistance);

            if (slot.BackdropQuad != null)
            {
                float depth = slot.CurrentDistance + 3.5f;
                float h = 2f * depth * tanHalfV * 1.08f;
                float w = h * aspect;
                slot.BackdropQuad.localPosition = new Vector3(0f, 0f, depth);
                slot.BackdropQuad.localScale = new Vector3(w, h, 1f);
            }
        }

        private void EnsureBuilt()
        {
            if (_built || _boundChoices.Count == 0)
            {
                return;
            }

            _built = true;
            BuildStageRoot();
            BuildColumnSlots();
            BuildSolidModels();
            FinalizeSlots();
        }

        private void BuildStageRoot()
        {
            _stageRoot = new GameObject("WeaponSelect_3DStage");
            _stageRoot.transform.position = _stageWorldOrigin;

            CreateStageLight("KeyLight", _keyLightColor, _keyLightIntensity, Quaternion.Euler(26f, -34f, 0f));
            CreateStageLight("FillLight", _fillLightColor, _fillLightIntensity, Quaternion.Euler(-14f, 44f, 0f));
            CreateStageLight("RimLight", _rimLightColor, _rimLightIntensity, Quaternion.Euler(18f, 155f, 0f));

            Shader backdropShader = Shader.Find("RackRun/StudioBackdrop");
            if (backdropShader != null)
            {
                _backdropTex = BuildTacticalMatTexture(192, 72);
                _backdropMat = new Material(backdropShader);
                _backdropMat.SetTexture("_MainTex", _backdropTex);
                _backdropMat.SetFloat("_UseTex", 1f);
            }
        }

        private void CreateStageLight(string lightName, Color color, float intensity, Quaternion rotation)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.localRotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        private void BuildColumnSlots()
        {
            _slots.Clear();
            var byColumn = new Dictionary<Transform, ColumnSlot>();

            for (int i = 0; i < _boundChoices.Count; i++)
            {
                (Button btn, string key) = _boundChoices[i];
                Transform column = btn.transform.parent;
                if (column == null)
                {
                    continue;
                }

                if (!byColumn.TryGetValue(column, out ColumnSlot slot))
                {
                    Image frameImg = FindColumnWeaponImage(column);
                    if (frameImg == null)
                    {
                        continue;
                    }

                    // Chaque colonne garde son premier modèle (Glock17, M16A2, M590).
                    slot = new ColumnSlot
                    {
                        FrameImage = frameImg,
                        WeaponKey = key,
                        DistanceScale = DefaultDistanceScaleFor(key),
                        PhaseOffset = _slots.Count * 1.45f,
                    };
                    byColumn.Add(column, slot);
                    _slots.Add(slot);
                }

                int slotIdx = _slots.IndexOf(slot);
                slot.Buttons.Add(btn);

                var watcher = btn.gameObject.GetComponent<SlotButtonWatcher>();
                if (watcher == null)
                {
                    watcher = btn.gameObject.AddComponent<SlotButtonWatcher>();
                }
                watcher.Init(this, slotIdx);
            }
        }

        private void BuildSolidModels()
        {
            // Parent inactif : empêche RackRunWeapon.Awake() d'activer la coupe ou la physique sur les clones.
            var holder = new GameObject("InactiveCloneHolder");
            holder.SetActive(false);

            int rtW = Mathf.Max(192, _renderTextureSize.x);
            int rtH = Mathf.Max(96, _renderTextureSize.y);
            Canvas canvas = GetComponentInParent<Canvas>(true);
            float refPpu = canvas != null ? canvas.rootCanvas.referencePixelsPerUnit : 100f;

            for (int s = 0; s < _slots.Count; s++)
            {
                ColumnSlot slot = _slots[s];
                var slotRoot = new GameObject($"Slot_{s}");
                slotRoot.transform.SetParent(_stageRoot.transform, false);
                slotRoot.transform.localPosition = new Vector3((s - 1) * _slotWorldSpacing, 0f, 0f);

                slot.RenderTexture = new RenderTexture(rtW, rtH, 24, RenderTextureFormat.ARGB32)
                {
                    name = $"WeaponSelect_Slot{s}_RT",
                    antiAliasing = 4,
                };
                slot.RenderTexture.Create();

                var camGo = new GameObject($"Camera_{s}");
                camGo.transform.SetParent(slotRoot.transform, false);
                slot.Camera = camGo.AddComponent<Camera>();
                slot.Camera.fieldOfView = _cameraFov;
                slot.Camera.nearClipPlane = 0.03f;
                slot.Camera.farClipPlane = 18f;
                slot.Camera.depth = -10f;
                slot.Camera.clearFlags = CameraClearFlags.SolidColor;
                slot.Camera.backgroundColor = _matEdge;
                slot.Camera.targetTexture = slot.RenderTexture;
                slot.Camera.allowMSAA = true;

                var camData = slot.Camera.GetUniversalAdditionalCameraData();
                camData.SetRenderer(_renderer3DIndex);
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;

                if (_backdropMat != null)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = $"Backdrop_{s}";
                    Collider col = quad.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    quad.transform.SetParent(slot.Camera.transform, false);
                    quad.transform.localRotation = Quaternion.identity;
                    var mr = quad.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = _backdropMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    slot.BackdropQuad = quad.transform;
                }

                var turntableGo = new GameObject($"Turntable_{s}");
                turntableGo.transform.SetParent(slotRoot.transform, false);
                slot.Turntable = turntableGo.transform;

                GameObject prefab = ResolveWeaponPrefab(slot.WeaponKey, out float scaleOverride);
                if (scaleOverride > 0.01f)
                {
                    slot.DistanceScale = scaleOverride;
                }

                if (prefab != null)
                {
                    GameObject clone = Instantiate(prefab, holder.transform);
                    clone.name = $"Solid_{slot.WeaponKey}";
                    StripInteractiveComponents(clone);

                    clone.transform.SetParent(slot.Turntable, false);
                    // Prefabs d'armes : +Z vers le canon, +Y vers le haut. -90° Y présente le flanc droit, canon à droite.
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    clone.SetActive(true);

                    DisableCutawayAndHighlights(clone);

                    Bounds bounds = ComputeHierarchyBounds(slot.Turntable);
                    Vector3 centerLocal = slot.Turntable.InverseTransformPoint(bounds.center);
                    clone.transform.localPosition -= centerLocal;

                    slot.HalfWidth = Mathf.Max(0.05f, bounds.extents.x);
                    slot.HalfHeight = Mathf.Max(0.05f, bounds.extents.y);
                }
                else
                {
                    Debug.LogWarning($"[WeaponSelectShowcase] Prefab d'arme introuvable : {slot.WeaponKey}.");
                }

                DecorateColumnFrame(slot, s, refPpu);
            }

            Destroy(holder);
        }

        private void DecorateColumnFrame(ColumnSlot slot, int slotIndex, float refPpu)
        {
            Image frame = slot.FrameImage;
            if (frame == null)
            {
                return;
            }

            LayoutElement le = frame.GetComponent<LayoutElement>();
            if (le == null)
            {
                le = frame.gameObject.AddComponent<LayoutElement>();
            }
            le.minHeight = _frameHeight;
            le.preferredHeight = _frameHeight;

            frame.sprite = PixelUiSkin.InsetSprite;
            frame.type = Image.Type.Sliced;
            frame.fillCenter = true;
            frame.color = Color.white;
            frame.pixelsPerUnitMultiplier = refPpu / (PixelUiSkin.InsetSprite.pixelsPerUnit * PixelUiSkin.ArtScale);

            float insetPx = 2f * PixelUiSkin.ArtScale;
            var rawGo = new GameObject("Weapon3DPreview", typeof(RectTransform), typeof(RawImage));
            rawGo.layer = frame.gameObject.layer;
            rawGo.transform.SetParent(frame.transform, false);
            var rawRt = (RectTransform)rawGo.transform;
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(insetPx, insetPx);
            rawRt.offsetMax = new Vector2(-insetPx, -insetPx);

            slot.PreviewRaw = rawGo.GetComponent<RawImage>();
            slot.PreviewRaw.texture = slot.RenderTexture;
            slot.PreviewRaw.color = Color.white;
            slot.PreviewRaw.raycastTarget = true;

            var dragger = rawGo.AddComponent<SlotOrbitDrag>();
            dragger.Init(this, slotIndex);

            var borderGo = new GameObject("ActiveAmberBorder", typeof(RectTransform), typeof(Image));
            borderGo.layer = frame.gameObject.layer;
            borderGo.transform.SetParent(frame.transform, false);
            var borderRt = (RectTransform)borderGo.transform;
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = Vector2.zero;
            borderRt.offsetMax = Vector2.zero;

            slot.ActiveBorder = borderGo.GetComponent<Image>();
            slot.ActiveBorder.sprite = PixelUiSkin.ButtonHotSprite;
            slot.ActiveBorder.type = Image.Type.Sliced;
            slot.ActiveBorder.fillCenter = false;
            slot.ActiveBorder.pixelsPerUnitMultiplier = refPpu / (PixelUiSkin.ButtonHotSprite.pixelsPerUnit * PixelUiSkin.ArtScale);
            slot.ActiveBorder.color = new Color(1f, 1f, 1f, 0f);
            slot.ActiveBorder.raycastTarget = false;
            slot.ActiveBorder.enabled = false;
        }

        private void FinalizeSlots()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);

            for (int i = 0; i < _slots.Count; i++)
            {
                UpdateSlotCamera(_slots[i], 1f);
            }

            if (_slots.Count > 1)
            {
                _focusedSlotIndex = 1;
            }
            else if (_slots.Count > 0)
            {
                _focusedSlotIndex = 0;
            }
        }

        private GameObject ResolveWeaponPrefab(string key, out float distanceScale)
        {
            distanceScale = 0f;
            for (int i = 0; i < _prefabs.Length; i++)
            {
                if (string.Equals(_prefabs[i].WeaponKey, key, StringComparison.OrdinalIgnoreCase) && _prefabs[i].Prefab != null)
                {
                    distanceScale = _prefabs[i].DistanceScale;
                    return _prefabs[i].Prefab;
                }
            }

#if UNITY_EDITOR
            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Weapons/Prefabs/{key}.prefab");
            if (loaded != null)
            {
                return loaded;
            }
#endif
            return null;
        }

        private static float DefaultDistanceScaleFor(string key)
        {
            if (string.Equals(key, "Glock17", StringComparison.OrdinalIgnoreCase))
            {
                return 1.02f;
            }

            return 0.96f;
        }

        private static Image FindColumnWeaponImage(Transform column)
        {
            Transform named = column.Find("WeaponImage");
            if (named != null && named.TryGetComponent(out Image found))
            {
                return found;
            }

            for (int i = 0; i < column.childCount; i++)
            {
                Transform child = column.GetChild(i);
                if (child.GetComponent<Button>() == null && child.TryGetComponent(out Image img) && child.GetComponent<LayoutElement>() != null)
                {
                    return img;
                }
            }

            return null;
        }

        private static void StripInteractiveComponents(GameObject root)
        {
            foreach (RackRunWeapon rw in root.GetComponentsInChildren<RackRunWeapon>(true))
                DestroyImmediate(rw);
            foreach (Animator anim in root.GetComponentsInChildren<Animator>(true))
                DestroyImmediate(anim);
            foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(col);
            foreach (AudioSource audio in root.GetComponentsInChildren<AudioSource>(true))
                DestroyImmediate(audio);
        }

        private static void DisableCutawayAndHighlights(GameObject root)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.EndsWith("_ThroughGlow", StringComparison.Ordinal))
                {
                    r.enabled = false;
                    continue;
                }

                Material[] mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    if (m.HasProperty("_CutawayEnabled")) m.SetFloat("_CutawayEnabled", 0f);
                    if (m.HasProperty("_CutawayBoxEnabled")) m.SetFloat("_CutawayBoxEnabled", 0f);
                    if (m.HasProperty("_HighlightColor")) m.SetColor("_HighlightColor", Color.clear);
                    if (m.HasProperty("_FixHighlightColor")) m.SetColor("_FixHighlightColor", Color.clear);
                }
            }
        }

        private static Bounds ComputeHierarchyBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasAny = false;
            Bounds bounds = new Bounds(root.position, Vector3.one * 0.2f);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i].enabled) continue;
                if (!hasAny)
                {
                    bounds = renderers[i].bounds;
                    hasAny = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            return bounds;
        }

        private Texture2D BuildTacticalMatTexture(int w, int h)
        {
            var pixels = new Color32[w * h];
            const int cell = 12;

            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float vig = Mathf.Clamp01(nx * nx * 0.42f + ny * ny * 0.58f);
                    Color baseCol = Color.Lerp(_matCenter, _matEdge, vig);

                    bool gridX = x % cell == 0;
                    bool gridY = y % cell == 0;
                    if (gridX && gridY)
                    {
                        baseCol = Color.Lerp(baseCol, _matCross, 0.72f);
                    }
                    else if (gridX || gridY)
                    {
                        baseCol = Color.Lerp(baseCol, _matGrid, 0.52f);
                    }
                    else if (((x + y) & 1) == 0)
                    {
                        baseCol *= 0.965f;
                    }

                    pixels[y * w + x] = baseCol;
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private void SelectSlotFromPreview(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Count) return;
            _focusedSlotIndex = slotIndex;

            ColumnSlot slot = _slots[slotIndex];
            if (slot.Buttons.Count == 0 || EventSystem.current == null) return;

            // Si un bouton de cette colonne est déjà sélectionné (ex. M16A3), on ne force pas le retour sur le premier.
            GameObject current = EventSystem.current.currentSelectedGameObject;
            for (int i = 0; i < slot.Buttons.Count; i++)
            {
                if (slot.Buttons[i] != null && slot.Buttons[i].gameObject == current)
                {
                    return;
                }
            }

            Button first = slot.Buttons[0];
            if (first != null && first.interactable)
            {
                EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }

        // Une seule arme dans la colonne : le clic vaut le bouton. Plusieurs : on montre les choix sans en imposer un.
        private void ClickSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Count) return;
            ColumnSlot slot = _slots[slotIndex];
            if (slot.Buttons.Count == 1)
            {
                Button only = slot.Buttons[0];
                if (only != null && only.interactable)
                {
                    only.onClick.Invoke();
                }
                return;
            }

            StopChoiceBlink();
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            _blinkingSlot = slot;
            _blinkEnd = Time.unscaledTime + _choiceBlinkDuration;
        }

        private void UpdateChoiceBlink()
        {
            if (_blinkingSlot == null)
            {
                return;
            }

            if (Time.unscaledTime >= _blinkEnd)
            {
                StopChoiceBlink();
                return;
            }

            bool lit = Mathf.FloorToInt((_blinkEnd - Time.unscaledTime) / _choiceBlinkInterval) % 2 == 0;
            foreach (Button button in _blinkingSlot.Buttons)
            {
                if (button != null && button.image != null)
                {
                    button.image.overrideSprite = lit ? PixelUiSkin.ButtonHotSprite : null;
                }
            }
        }

        // Rend à chaque bouton l'aspect de son état réel (survolé ou sélectionné entre-temps).
        private void StopChoiceBlink()
        {
            if (_blinkingSlot == null)
            {
                return;
            }

            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            foreach (Button button in _blinkingSlot.Buttons)
            {
                if (button != null && button.image != null)
                {
                    button.image.overrideSprite = button.gameObject == selected ? PixelUiSkin.ButtonHotSprite : null;
                }
            }

            _blinkingSlot = null;
        }

        private void BeginOrbitDrag(int slotIndex)
        {
            SelectSlotFromPreview(slotIndex);
            if (slotIndex < 0 || slotIndex >= _slots.Count) return;
            _slots[slotIndex].IsDragging = true;
        }

        private void ApplyOrbitDrag(int slotIndex, Vector2 delta)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Count) return;
            ColumnSlot slot = _slots[slotIndex];
            slot.DragYaw -= delta.x * _dragSensitivity;
            slot.DragPitch = Mathf.Clamp(slot.DragPitch + delta.y * _dragSensitivity, -42f, 42f);
        }

        private void EndOrbitDrag(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Count) return;
            _slots[slotIndex].IsDragging = false;
        }

        private sealed class SlotButtonWatcher : MonoBehaviour, IPointerEnterHandler, ISelectHandler
        {
            private WeaponSelectShowcase _owner;
            private int _slotIndex;

            public void Init(WeaponSelectShowcase owner, int slotIndex)
            {
                _owner = owner;
                _slotIndex = slotIndex;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (_owner != null) _owner._focusedSlotIndex = _slotIndex;
            }

            public void OnSelect(BaseEventData eventData)
            {
                if (_owner != null) _owner._focusedSlotIndex = _slotIndex;
            }
        }

        private sealed class SlotOrbitDrag : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, IBeginDragHandler,
            IDragHandler, IEndDragHandler
        {
            private WeaponSelectShowcase _owner;
            private int _slotIndex;

            public void Init(WeaponSelectShowcase owner, int slotIndex)
            {
                _owner = owner;
                _slotIndex = slotIndex;
            }

            public void OnPointerEnter(PointerEventData eventData) => _owner?.SelectSlotFromPreview(_slotIndex);

            public void OnPointerClick(PointerEventData eventData)
            {
                // Le relâchement qui termine une rotation du modèle n'est pas un choix.
                if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging)
                {
                    _owner?.ClickSlot(_slotIndex);
                }
            }

            public void OnBeginDrag(PointerEventData eventData) => _owner?.BeginOrbitDrag(_slotIndex);
            public void OnDrag(PointerEventData eventData) => _owner?.ApplyOrbitDrag(_slotIndex, eventData.delta);
            public void OnEndDrag(PointerEventData eventData) => _owner?.EndOrbitDrag(_slotIndex);
        }
    }
}

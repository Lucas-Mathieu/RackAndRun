using System.Collections.Generic;
using UnityEngine;

namespace RackRun.Weapons
{
    public enum CutawayMode
    {
        Solid = 0,
        XRay = 1,
        HalfCutaway = 2
    }

    /// <summary>
    /// Describes how a single housing part is sliced in HalfCutaway mode:
    /// either a full near-half slice or a CNC-milled rounded-corner window in weapon (Z, Y) space,
    /// with customizable corner radius, machined rim width, bevel width, and rim color.
    /// </summary>
    public struct CutawayRule
    {
        public bool HideCompletely;
        public bool HasWindow;
        public Vector4 Window;       // zMin, zMax, yMin, yMax in weapon-local metres
        public float CornerRadius;   // metres (rounded CNC corner radius)
        public float RimWidth;       // metres (bright machined satin-steel cut edge)
        public float BevelWidth;     // metres (subtle recessed bevel outside rim)
        public float InteriorLift;   // 0..1 bright matte cavity lift on interior backfaces
        public Color RimColor;
        public static CutawayRule Hide() => new CutawayRule
        {
            HideCompletely = true
        };

        public static CutawayRule FullHalf(float rimMm = 1.6f, Color? rimColor = null) => new CutawayRule
        {
            HasWindow = false,
            CornerRadius = 0.008f,
            RimWidth = rimMm * 0.001f,
            BevelWidth = (rimMm + 1.4f) * 0.001f,
            InteriorLift = 1.0f,
            RimColor = rimColor ?? new Color(0.84f, 0.88f, 0.93f, 1f)
        };

        public static CutawayRule RoundedWindow(float zMin, float zMax, float yMin, float yMax, float cornerRadiusMm = 9f, float rimMm = 1.7f, Color? rimColor = null) => new CutawayRule
        {
            HasWindow = true,
            Window = new Vector4(zMin, zMax, yMin, yMax),
            CornerRadius = cornerRadiusMm * 0.001f,
            RimWidth = rimMm * 0.001f,
            BevelWidth = (rimMm + 1.5f) * 0.001f,
            InteriorLift = 1.0f,
            RimColor = rimColor ?? new Color(0.84f, 0.88f, 0.93f, 1f)
        };
    }

    /// <summary>
    /// Targeted Half-Cutaway, X-Ray, hover highlight, fix-guide highlight, and Through-Receiver Glow controller.
    /// In HalfCutaway mode (the permanent view in Rack &amp; Run), ONLY the housing parts covering critical
    /// mechanics (bolt, chamber, FCG, magazine/tube) are cut with smooth rounded CNC windows, anti-aliased
    /// machined rims, and softly lit interior cavities (never a dark black hole).
    /// </summary>
    public sealed class WeaponCutaway
    {
        static readonly int PropHighlight = Shader.PropertyToID("_HighlightColor");
        static readonly int PropFixHighlight = Shader.PropertyToID("_FixHighlightColor");
        static readonly int PropCutEnabled = Shader.PropertyToID("_CutawayEnabled");
        static readonly int PropCutPlane = Shader.PropertyToID("_CutawayPlane");
        static readonly int PropCutBoxEnabled = Shader.PropertyToID("_CutawayBoxEnabled");
        static readonly int PropCutZAxis = Shader.PropertyToID("_CutawayZAxis");
        static readonly int PropCutYAxis = Shader.PropertyToID("_CutawayYAxis");
        static readonly int PropCutWindow = Shader.PropertyToID("_CutawayWindow");
        static readonly int PropCutStyle = Shader.PropertyToID("_CutawayStyle");
        static readonly int PropCutRimColor = Shader.PropertyToID("_CutawayRimColor");
        static readonly int PropCullMode = Shader.PropertyToID("_CullMode");
        static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");

        readonly Transform _root;
        readonly List<Renderer> _xrayRenderers = new List<Renderer>();
        readonly List<CutEntry> _cutEntries = new List<CutEntry>();
        readonly Dictionary<Renderer, Material[]> _originalMats = new Dictionary<Renderer, Material[]>();
        // Copies double face des matériaux des pièces coupées. Le culling est un état de rendu lu sur le matériau :
        // un MaterialPropertyBlock ne peut pas le changer, sans ces copies la moitié arrière des pièces pleines disparaît.
        readonly Dictionary<Material, Material> _twoSidedMats = new Dictionary<Material, Material>();
        readonly Dictionary<Renderer, MaterialPropertyBlock> _mpbs = new Dictionary<Renderer, MaterialPropertyBlock>();
        readonly Dictionary<Transform, MeshRenderer> _throughGlows = new Dictionary<Transform, MeshRenderer>();
        readonly HashSet<Renderer> _activeFixRenderers = new HashSet<Renderer>();
        readonly List<Renderer> _prevFixRenderers = new List<Renderer>();

        // Décalage latéral (repère de l'arme, mètres) des pièces sorties du plan de l'arme : leur coupe les suit
        readonly Dictionary<Renderer, float> _lateralOffsets = new Dictionary<Renderer, float>();
        // Pièces dont la coupe est temporairement désactivée (ex. cache-poussière tant qu'il est fermé)
        readonly HashSet<Renderer> _disabledCutRenderers = new HashSet<Renderer>();
        Vector4 _lastPlane;
        Vector4 _lastZVec;
        Vector4 _lastYVec;
        bool _hasLastPlane;

        struct CutEntry
        {
            public Renderer Renderer;
            public CutawayRule Rule;
        }

        Material _xrayMat;
        Material _glowMat;
        CutawayMode _mode = CutawayMode.Solid;
        public CutawayMode Mode => _mode;

        public WeaponCutaway(Transform root, HashSet<string> xrayOuterPartNames, Dictionary<string, CutawayRule> cutawayRules = null)
        {
            _root = root;
            var xrayShader = Shader.Find("RackRun/WeaponXRayGhost");
            if (xrayShader) _xrayMat = new Material(xrayShader);
            var glowShader = Shader.Find("RackRun/ThroughReceiverGlow");
            if (glowShader) _glowMat = new Material(glowShader);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r) continue;
                _originalMats[r] = r.sharedMaterials;
                string name = r.gameObject.name;
                if (xrayOuterPartNames != null && xrayOuterPartNames.Contains(name))
                    _xrayRenderers.Add(r);

                if (cutawayRules != null)
                {
                    if (cutawayRules.TryGetValue(name, out var rule))
                        _cutEntries.Add(new CutEntry { Renderer = r, Rule = rule });
                }
                else if (xrayOuterPartNames != null && xrayOuterPartNames.Contains(name))
                {
                    _cutEntries.Add(new CutEntry { Renderer = r, Rule = CutawayRule.FullHalf() });
                }
            }
        }

        public void SetMode(CutawayMode mode)
        {
            if (_mode == mode) return;
            _mode = mode;

            // Les pièces coupées reprennent d'abord leurs matériaux d'origine (elles portent des copies double face en demi-coupe)
            for (int i = 0; i < _cutEntries.Count; i++)
            {
                var r = _cutEntries[i].Renderer;
                if (r && _originalMats.TryGetValue(r, out var orig)) r.sharedMaterials = orig;
            }

            for (int i = 0; i < _xrayRenderers.Count; i++)
            {
                var r = _xrayRenderers[i];
                if (!r) continue;
                if (_mode == CutawayMode.XRay && _xrayMat)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = _xrayMat;
                    r.sharedMaterials = mats;
                }
                else if (_originalMats.TryGetValue(r, out var orig))
                {
                    r.sharedMaterials = orig;
                }
                ResetCutBlock(r);
            }

            for (int i = 0; i < _cutEntries.Count; i++)
            {
                var e = _cutEntries[i];
                if (!e.Renderer) continue;
                ApplyCutawayBlock(e);
            }
        }

        /// <summary>
        /// Indique qu'une pièce coupée (et ses enfants) est décalée de <paramref name="localX"/> mètres le long de
        /// l'axe latéral de l'arme. Le plan de coupe passe par le milieu de l'arme : sans ça, une pièce tenue devant
        /// l'arme (chargeur de rechange) se retrouve entièrement du côté retiré et disparaît.
        /// </summary>
        public void SetLateralOffset(Transform part, float localX)
        {
            if (!part) return;
            for (int i = 0; i < _cutEntries.Count; i++)
            {
                var r = _cutEntries[i].Renderer;
                if (!r) continue;
                var t = r.transform;
                if (t == part || t.IsChildOf(part)) _lateralOffsets[r] = localX;
            }
        }

        /// <summary>
        /// Active ou suspend la coupe sur une pièce (et ses enfants) en mode HalfCutaway. Permet par exemple de
        /// n'ouvrir la bande invisible du cache-poussière que lorsqu'il est rabattu.
        /// </summary>
        public void SetPartCutawayEnabled(Transform part, bool enabled)
        {
            if (!part) return;
            for (int i = 0; i < _cutEntries.Count; i++)
            {
                var e = _cutEntries[i];
                if (!e.Renderer) continue;
                var t = e.Renderer.transform;
                if (t != part && !t.IsChildOf(part)) continue;
                bool changed = enabled
                    ? _disabledCutRenderers.Remove(e.Renderer)
                    : _disabledCutRenderers.Add(e.Renderer);
                if (changed && _mode == CutawayMode.HalfCutaway)
                    ApplyCutawayBlock(e);
            }
        }

        /// <summary>
        /// Met à jour la fenêtre de coupe (zMin, zMax, yMin, yMax en mètres) d'une pièce déjà inscrite,
        /// pour répercuter en direct un réglage de l'Inspector en Play mode.
        /// </summary>
        public void SetPartWindow(Transform part, Vector4 window)
        {
            if (!part) return;
            for (int i = 0; i < _cutEntries.Count; i++)
            {
                var e = _cutEntries[i];
                if (!e.Renderer) continue;
                var t = e.Renderer.transform;
                if (t != part && !t.IsChildOf(part)) continue;
                e.Rule.Window = window;
                _cutEntries[i] = e;
            }
        }

        public void UpdateCutawayPlane(Camera cam)
        {
            if (_mode != CutawayMode.HalfCutaway || !_root) return;

            Vector3 planeNormal = _root.right;
            if (cam)
            {
                Vector3 toCam = (cam.transform.position - _root.position).normalized;
                if (Vector3.Dot(planeNormal, toCam) > 0f) planeNormal = -planeNormal;
            }
            float d = -Vector3.Dot(planeNormal, _root.position);
            Vector4 plane = new Vector4(planeNormal.x, planeNormal.y, planeNormal.z, d);

            Vector3 zAxis = _root.forward;
            Vector3 yAxis = _root.up;
            Vector4 zVec = new Vector4(zAxis.x, zAxis.y, zAxis.z, -Vector3.Dot(zAxis, _root.position));
            Vector4 yVec = new Vector4(yAxis.x, yAxis.y, yAxis.z, -Vector3.Dot(yAxis, _root.position));

            _lastPlane = plane;
            _lastZVec = zVec;
            _lastYVec = yVec;
            _hasLastPlane = true;

            for (int i = 0; i < _cutEntries.Count; i++)
            {
                var e = _cutEntries[i];
                if (!e.Renderer || e.Rule.HideCompletely || _disabledCutRenderers.Contains(e.Renderer)) continue;
                var mpb = GetMpb(e.Renderer);
                mpb.SetFloat(PropCutEnabled, 1f);
                Vector4 entryPlane = plane;
                if (_lateralOffsets.TryGetValue(e.Renderer, out float lateral) && lateral != 0f)
                    entryPlane.w = d - Vector3.Dot(planeNormal, _root.TransformVector(new Vector3(lateral, 0f, 0f)));
                mpb.SetVector(PropCutPlane, entryPlane);
                mpb.SetFloat(PropCutBoxEnabled, e.Rule.HasWindow ? 1f : 0f);
                mpb.SetVector(PropCutStyle, new Vector4(e.Rule.CornerRadius, e.Rule.RimWidth, e.Rule.BevelWidth, e.Rule.InteriorLift));
                mpb.SetColor(PropCutRimColor, e.Rule.RimColor);
                if (e.Rule.HasWindow)
                {
                    mpb.SetVector(PropCutZAxis, zVec);
                    mpb.SetVector(PropCutYAxis, yVec);
                    mpb.SetVector(PropCutWindow, e.Rule.Window);
                }
                mpb.SetFloat(PropCullMode, 0f);
                e.Renderer.SetPropertyBlock(mpb);
            }
        }

        void ResetCutBlock(Renderer r)
        {
            var mpb = GetMpb(r);
            mpb.SetFloat(PropCutEnabled, 0f);
            mpb.SetFloat(PropCutBoxEnabled, 0f);
            mpb.SetFloat(PropCullMode, 2f);
            r.SetPropertyBlock(mpb);
        }

        void ApplyCutawayBlock(CutEntry e)
        {
            bool cutActive = _mode == CutawayMode.HalfCutaway && !_disabledCutRenderers.Contains(e.Renderer);
            if (e.Rule.HideCompletely)
            {
                e.Renderer.enabled = !cutActive;
                ResetCutBlock(e.Renderer);
                return;
            }
            var mpb = GetMpb(e.Renderer);
            if (cutActive)
            {
                e.Renderer.sharedMaterials = GetTwoSidedMaterials(e.Renderer);
                mpb.SetFloat(PropCutEnabled, 1f);
                if (_hasLastPlane)
                {
                    Vector4 entryPlane = _lastPlane;
                    if (_lateralOffsets.TryGetValue(e.Renderer, out float lateral) && lateral != 0f && _root)
                    {
                        Vector3 n = new Vector3(_lastPlane.x, _lastPlane.y, _lastPlane.z);
                        entryPlane.w = _lastPlane.w - Vector3.Dot(n, _root.TransformVector(new Vector3(lateral, 0f, 0f)));
                    }
                    mpb.SetVector(PropCutPlane, entryPlane);
                }
                mpb.SetFloat(PropCutBoxEnabled, e.Rule.HasWindow ? 1f : 0f);
                mpb.SetVector(PropCutStyle, new Vector4(e.Rule.CornerRadius, e.Rule.RimWidth, e.Rule.BevelWidth, e.Rule.InteriorLift));
                mpb.SetColor(PropCutRimColor, e.Rule.RimColor);
                if (e.Rule.HasWindow)
                {
                    if (_hasLastPlane)
                    {
                        mpb.SetVector(PropCutZAxis, _lastZVec);
                        mpb.SetVector(PropCutYAxis, _lastYVec);
                    }
                    mpb.SetVector(PropCutWindow, e.Rule.Window);
                }
                mpb.SetFloat(PropCullMode, 0f);
                e.Renderer.SetPropertyBlock(mpb);
            }
            else
            {
                if (_mode == CutawayMode.HalfCutaway && _originalMats.TryGetValue(e.Renderer, out var orig))
                    e.Renderer.sharedMaterials = orig;
                ResetCutBlock(e.Renderer);
            }
        }

        /// <summary>Matériaux de la pièce en version double face (faces arrière dessinées), créés une fois par matériau source.</summary>
        Material[] GetTwoSidedMaterials(Renderer r)
        {
            if (!_originalMats.TryGetValue(r, out var orig)) orig = r.sharedMaterials;
            var mats = new Material[orig.Length];
            for (int i = 0; i < orig.Length; i++)
            {
                var src = orig[i];
                if (!src) continue;
                if (!_twoSidedMats.TryGetValue(src, out var twoSided) || !twoSided)
                {
                    twoSided = new Material(src) { name = src.name + " (coupe)" };
                    if (twoSided.HasProperty(PropCullMode)) twoSided.SetFloat(PropCullMode, 0f);
                    _twoSidedMats[src] = twoSided;
                }
                mats[i] = twoSided;
            }
            return mats;
        }

        /// <summary>
        /// Change la finition de surface de pièces (sans toucher au matériau partagé) : <paramref name="linearTint"/>
        /// multiplie la couleur de base (valeurs linéaires, peut dépasser 1), <paramref name="metallic"/> et
        /// <paramref name="smoothness"/> remplacent les échelles du matériau. Passe par le même bloc de propriétés
        /// que la coupe et la surbrillance, qui ne l'écrasent donc pas.
        /// </summary>
        public void SetSurfaceFinish(IList<Transform> parts, Vector4 linearTint, float metallic, float smoothness)
        {
            if (parts == null) return;
            for (int i = 0; i < parts.Count; i++)
            {
                var t = parts[i];
                if (!t) continue;
                var r = t.GetComponent<Renderer>();
                if (!r) continue;
                var mpb = GetMpb(r);
                mpb.SetVector(PropBaseColor, linearTint);
                mpb.SetFloat(PropMetallic, metallic);
                mpb.SetFloat(PropSmoothness, smoothness);
                r.SetPropertyBlock(mpb);
            }
        }

        public void SetHoverHighlight(IList<Transform> parts, Color color)
        {
            if (parts == null) return;
            for (int i = 0; i < parts.Count; i++)
            {
                var t = parts[i];
                if (!t) continue;
                var r = t.GetComponent<Renderer>();
                if (!r) continue;
                var mpb = GetMpb(r);
                mpb.SetColor(PropHighlight, color);
                r.SetPropertyBlock(mpb);
            }
        }

        public void SetFixHighlights(IList<Transform> parts, Color color)
        {
            _activeFixRenderers.Clear();
            if (parts != null && color.a > 0.001f)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    var t = parts[i];
                    if (!t) continue;
                    var direct = t.GetComponent<Renderer>();
                    if (direct)
                    {
                        ApplyFixColor(direct, color);
                        _activeFixRenderers.Add(direct);
                    }
                    else
                    {
                        var childRs = t.GetComponentsInChildren<Renderer>(false);
                        for (int c = 0; c < childRs.Length; c++)
                        {
                            var cr = childRs[c];
                            if (!cr || cr.name.EndsWith("_ThroughGlow")) continue;
                            ApplyFixColor(cr, color);
                            _activeFixRenderers.Add(cr);
                        }
                    }
                }
            }

            for (int i = 0; i < _prevFixRenderers.Count; i++)
            {
                var old = _prevFixRenderers[i];
                if (old && !_activeFixRenderers.Contains(old))
                    ApplyFixColor(old, Color.clear);
            }

            _prevFixRenderers.Clear();
            foreach (var r in _activeFixRenderers)
                _prevFixRenderers.Add(r);
        }

        void ApplyFixColor(Renderer r, Color color)
        {
            var mpb = GetMpb(r);
            mpb.SetColor(PropFixHighlight, color);
            r.SetPropertyBlock(mpb);
        }

        public void SetThroughReceiverGlow(Transform target, bool visible, Color glowColor)
        {
            if (!target || !_glowMat) return;
            if (!_throughGlows.TryGetValue(target, out var overlay) || !overlay)
            {
                if (!visible) return;
                var srcFilter = target.GetComponent<MeshFilter>();
                if (!srcFilter || !srcFilter.sharedMesh) return;
                var go = new GameObject(target.name + "_ThroughGlow");
                go.transform.SetParent(target, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one * 1.03f;
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = srcFilter.sharedMesh;
                overlay = go.AddComponent<MeshRenderer>();
                overlay.sharedMaterial = _glowMat;
                overlay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlay.receiveShadows = false;
                _throughGlows[target] = overlay;
            }
            if (overlay.enabled != visible) overlay.enabled = visible;
            if (visible)
            {
                var mpb = GetMpb(overlay);
                mpb.SetColor(PropGlowColor, glowColor);
                overlay.SetPropertyBlock(mpb);
            }
        }

        MaterialPropertyBlock GetMpb(Renderer r)
        {
            if (!_mpbs.TryGetValue(r, out var mpb))
            {
                mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                _mpbs[r] = mpb;
            }
            return mpb;
        }
    }
}

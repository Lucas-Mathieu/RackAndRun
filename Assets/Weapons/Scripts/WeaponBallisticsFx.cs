using System.Collections.Generic;
using Lockwork.Glock17;
using Lockwork.M16A3;
using Lockwork.M590;
using Lockwork.Sim;
using UnityEngine;

namespace RackRun.Weapons
{
    /// <summary>
    /// Expanding propellant gas (ported from Lockwork's M16GasView / G17GasView / M590GasView),
    /// in-bore bullet travel (visible in X-Ray / Cutaway), flying projectile/00-buckshot tracer streaks,
    /// and stylized multi-card volumetric muzzle flash + dynamic point light flash.
    /// </summary>
    public sealed class WeaponBallisticsFx : MonoBehaviour
    {
        public enum WeaponStyle { M16, G17, M590 }

        static readonly int FrontId = Shader.PropertyToID("_Front");
        static readonly int BackId = Shader.PropertyToID("_Back");
        static readonly int PressId = Shader.PropertyToID("_Pressure");
        static readonly int ScrollId = Shader.PropertyToID("_Scroll");
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");

        RackRunWeapon _weapon;
        WeaponStyle _style;
        Material _matIn;
        Material _matOut;
        Material _matBullet;
        Material _matTracer;
        MaterialPropertyBlock _mpb;

        // Gas renderers
        MeshRenderer _bore, _port, _tube, _key, _chamber, _vents, _jets, _blast, _leak;
        Transform _carrierGas, _chamberGas, _leakGas;

        // Muzzle flash + point light
        Transform _flashRoot;
        MeshRenderer _flashMesh;
        Light _flashLight;
        float _flashAge = 10f;
        float _flashDur = 0.055f;
        Vector3 _muzzleLocal;
        float _boreStartZ, _boreEndZ, _boreRadius;

        // In-bore travelling projectile (visible in X-Ray / Cutaway)
        Transform _inBoreBullet;
        MeshRenderer _inBoreRenderer;

        // Flying exterior projectiles / buckshot pellets
        readonly List<FlyingProjectile> _projectiles = new List<FlyingProjectile>();
        sealed class FlyingProjectile
        {
            public GameObject Go;
            public Vector3 Vel;
            public float Age;
            public float MaxAge;
        }

        float _scroll;

        public void Init(RackRunWeapon weapon, WeaponStyle style)
        {
            _weapon = weapon;
            _style = style;
            _mpb = new MaterialPropertyBlock();

            var gasShader = Shader.Find("RackRun/GasFlow");
            if (gasShader)
            {
                _matIn = new Material(gasShader) { name = "M_RackRun_GasIn" };
                _matIn.SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.Always);

                _matOut = new Material(gasShader) { name = "M_RackRun_GasOut" };
                _matOut.SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            }

            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlitShader) unlitShader = Shader.Find("Unlit/Color");
            if (unlitShader)
            {
                _matBullet = new Material(unlitShader) { name = "M_RackRun_Bullet" };
                _matBullet.SetColor("_BaseColor", new Color(0.92f, 0.56f, 0.24f, 1f));
                _matBullet.color = new Color(0.92f, 0.56f, 0.24f, 1f);

                _matTracer = new Material(unlitShader) { name = "M_RackRun_Tracer" };
                _matTracer.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.42f, 1f));
                _matTracer.color = new Color(1.0f, 0.88f, 0.42f, 1f);
            }

            BuildGasRibbons();
            BuildMuzzleFlash();
            BuildInBoreBullet();

            if (_weapon && _weapon.Action != null)
                _weapon.Action.OnBulletExit += HandleBulletExit;
        }

        void OnDestroy()
        {
            if (_weapon && _weapon.Action != null)
                _weapon.Action.OnBulletExit -= HandleBulletExit;
            for (int i = 0; i < _projectiles.Count; i++)
                if (_projectiles[i].Go) Destroy(_projectiles[i].Go);
            _projectiles.Clear();
        }

        void HandleBulletExit()
        {
            _flashAge = 0f;
            if (_flashRoot)
                _flashRoot.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            SpawnExitingProjectiles();
        }

        void BuildGasRibbons()
        {
            if (!_matIn || !_matOut) return;
            var t = transform;

            if (_style == WeaponStyle.M16)
            {
                _muzzleLocal = new Vector3(0f, 0f, (float)M16Gas.CompensatorFront);
                _boreStartZ = (float)M16Gas.BoreFrom;
                _boreEndZ = (float)M16Gas.BoreTo;
                _boreRadius = 0.0028f;

                _carrierGas = new GameObject("CarrierGas").transform;
                _carrierGas.SetParent(t, false);

                _bore = MakeRibbon("Bore", t, _matIn, Polyline(new[] { V(0, 0, M16Gas.BoreFrom), V(0, 0, M16Gas.BoreTo) }, 0.0065f));
                _port = MakeRibbon("Port", t, _matIn, Polyline(new[] { V(0, M16Gas.PortFromY, M16Gas.PortZ), V(0, M16Gas.TubeLowY, M16Gas.PortZ) }, (float)M16Gas.PortWidth * 1.4f));
                _tube = MakeRibbon("Tube", t, _matIn, Polyline(new[]
                {
                    V(0, M16Gas.TubeLowY, M16Gas.PortZ),
                    V(0, M16Gas.TubeLowY, M16Gas.TubeBendFront),
                    V(0, M16Gas.TubeHighY, M16Gas.TubeBendRear),
                    V(0, M16Gas.TubeHighY, M16Gas.TubeRearZ)
                }, (float)M16Gas.TubeBore * 1.35f));
                _key = MakeRibbon("Key", _carrierGas, _matIn, Polyline(new[]
                {
                    V(0, M16Gas.KeyBoreY, M16Gas.TubeRearZ),
                    V(0, M16Gas.KeyBoreY, M16Gas.KeyBoreEndZ),
                    V(0, M16Gas.KeyFootY, M16Gas.KeyPortZ),
                    V(0, M16Gas.ChamberOutR, M16Gas.KeyPortZ)
                }, 0.0038f));

                _chamberGas = new GameObject("ChamberGas").transform;
                _chamberGas.SetParent(t, false);
                float r = (float)(M16Gas.ChamberInR + M16Gas.ChamberOutR) * 0.5f;
                float w = (float)(M16Gas.ChamberOutR - M16Gas.ChamberInR);
                var ring = new List<(Vector3, Vector3, float, float, float)>();
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 0.25f;
                    var p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
                    ring.Add((p, p + Vector3.back, w, 0f, 1f));
                }
                _chamber = MakeRibbon("Chamber", _chamberGas, _matIn, ring);

                // Real M16 bolt carrier has two round side exhaust vents facing straight OUT the right side (+X) through the ejection port
                var vents = new List<(Vector3, Vector3, float, float, float)>();
                var jets = new List<(Vector3, Vector3, float, float, float)>();
                float[] ventZs = { (float)M16Gas.VentZ + 0.0022f, (float)M16Gas.VentZ - 0.0022f };
                for (int vi = 0; vi < ventZs.Length; vi++)
                {
                    float vz = ventZs[vi];
                    var vIn = new Vector3((float)M16Gas.ChamberOutR, 0f, vz);
                    var vOut = new Vector3((float)M16Gas.VentOutR, 0f, vz);
                    var jEnd = new Vector3(0.044f, 0.0015f, vz - 0.002f);
                    vents.Add((vIn, vOut, 0.0018f, 0f, 1f));
                    jets.Add((vOut, jEnd, 0.0060f, 0f, 1f));
                }
                _vents = MakeRibbon("Vents", _carrierGas, _matIn, vents);
                _jets = MakeRibbon("Jets", _carrierGas, _matOut, jets);

                _blast = MakeRibbon("Blast", t, _matOut, new List<(Vector3, Vector3, float, float, float)>
                {
                    (V(0, 0, M16Gas.CompensatorFront), V(0, 0, M16Gas.CompensatorFront + 0.11), 0.032f, 0f, 1f),
                    (V(0, 0.006, M16Gas.CompensatorFront - 0.018), V(0.008, 0.042, M16Gas.CompensatorFront - 0.005), 0.014f, 0f, 1f),
                    (V(0, 0.006, M16Gas.CompensatorFront - 0.018), V(-0.008, 0.042, M16Gas.CompensatorFront - 0.005), 0.014f, 0f, 1f),
                });
            }
            else if (_style == WeaponStyle.G17)
            {
                _muzzleLocal = new Vector3(0f, 0f, (float)G17Gas.BoreTo);
                _boreStartZ = (float)G17Gas.BoreFrom;
                _boreEndZ = (float)G17Gas.BoreTo;
                _boreRadius = 0.0045f;

                _bore = MakeRibbon("Bore", t, _matIn, Polyline(new[] { new Vector3(0f, 0f, _boreStartZ), new Vector3(0f, 0f, _boreEndZ) }, 0.0090f));
                float m = _boreEndZ;
                _blast = MakeRibbon("Blast", t, _matOut, new List<(Vector3, Vector3, float, float, float)>
                {
                    (new Vector3(0f, 0f, m), new Vector3(0f, 0f, m + 0.095f), 0.028f, 0f, 1f),
                    (new Vector3(0f, 0f, m), new Vector3(0f, 0.012f, m + 0.050f), 0.016f, 0f, 1f),
                });

                // Subtle residual chamber gas puff out the right ejection port strictly AFTER the barrel unlocks
                _leakGas = new GameObject("LeakGas").transform;
                _leakGas.SetParent(t, false);
                _leak = MakeRibbon("Leak", _leakGas, _matOut, new List<(Vector3, Vector3, float, float, float)>
                {
                    (new Vector3(0.005f, 0.002f, 0.002f), new Vector3(0.024f, 0.012f, 0.005f), 0.009f, 0f, 1f),
                });
            }
            else // M590
            {
                _muzzleLocal = new Vector3(0f, 0f, 0.528f);
                _boreStartZ = -0.008f;
                _boreEndZ = 0.528f;
                _boreRadius = 0.0092f;

                _bore = MakeRibbon("Bore", t, _matIn, new List<(Vector3, Vector3, float, float, float)>
                {
                    (new Vector3(0f, 0f, _boreStartZ), new Vector3(0f, 0f, _boreEndZ), 0.019f, 0f, 1f)
                });
                _blast = MakeRibbon("Blast", t, _matOut, new List<(Vector3, Vector3, float, float, float)>
                {
                    (new Vector3(0f, 0f, 0.528f), new Vector3(0f, 0f, 0.528f + 0.22f), 0.065f, 0f, 1f),
                    (new Vector3(0f, 0f, 0.528f), new Vector3(0f, 0f, 0.528f + 0.08f), 0.110f, 0f, 1f),
                });
            }
        }

        void BuildMuzzleFlash()
        {
            if (!_matOut) return;
            _flashRoot = new GameObject("MuzzleFlash").transform;
            _flashRoot.SetParent(transform, false);
            _flashRoot.localPosition = _muzzleLocal;

            float scale = _style == WeaponStyle.M590 ? 1.05f : _style == WeaponStyle.M16 ? 0.80f : 0.56f;
            _flashDur = _style == WeaponStyle.M590 ? 0.036f : _style == WeaponStyle.M16 ? 0.028f : 0.024f;

            var segs = new List<(Vector3, Vector3, float, float, float)>
            {
                // Core forward flame tongue
                (Vector3.zero, new Vector3(0f, 0f, 0.13f * scale), 0.048f * scale, 0f, 1f),
                // Side starburst petals (A2 birdcage / muzzle crown look)
                (new Vector3(0f, 0f, 0.012f * scale), new Vector3(0.055f * scale, 0.025f * scale, 0.040f * scale), 0.028f * scale, 0f, 1f),
                (new Vector3(0f, 0f, 0.012f * scale), new Vector3(-0.055f * scale, 0.025f * scale, 0.040f * scale), 0.028f * scale, 0f, 1f),
                (new Vector3(0f, 0f, 0.012f * scale), new Vector3(0f, 0.062f * scale, 0.035f * scale), 0.030f * scale, 0f, 1f),
                (new Vector3(0f, 0f, 0.012f * scale), new Vector3(0.035f * scale, -0.040f * scale, 0.035f * scale), 0.024f * scale, 0f, 1f),
                (new Vector3(0f, 0f, 0.012f * scale), new Vector3(-0.035f * scale, -0.040f * scale, 0.035f * scale), 0.024f * scale, 0f, 1f),
            };
            _flashMesh = MakeRibbon("MuzzleFlashCards", _flashRoot, _matOut, segs);

            var lgo = new GameObject("MuzzleFlashLight");
            lgo.transform.SetParent(_flashRoot, false);
            lgo.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            _flashLight = lgo.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.color = new Color(1.0f, 0.68f, 0.25f);
            _flashLight.range = 2.4f;
            _flashLight.intensity = 0f;
            _flashLight.enabled = false;
        }

        void BuildInBoreBullet()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "InBoreBullet";
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float d = _boreRadius * 1.95f;
            float len = _style == WeaponStyle.M16 ? 0.012f : _style == WeaponStyle.G17 ? 0.008f : 0.022f;
            go.transform.localScale = new Vector3(d, len, d);
            _inBoreRenderer = go.GetComponent<MeshRenderer>();
            if (_inBoreRenderer && _matBullet)
            {
                _inBoreRenderer.sharedMaterial = _matBullet;
                _inBoreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _inBoreRenderer.enabled = false;
            }
            _inBoreBullet = go.transform;
        }

        void SpawnExitingProjectiles()
        {
            if (!_matTracer) return;
            Vector3 muzzleW = transform.TransformPoint(_muzzleLocal);
            Vector3 fwdW = transform.TransformDirection(Vector3.forward);
            Vector3 rightW = transform.TransformDirection(Vector3.right);
            Vector3 upW = transform.TransformDirection(Vector3.up);

            int pellets = _style == WeaponStyle.M590 ? 9 : 1;
            // Visual bullet speed: crisp readable streak (~45 m/s so it zips visibly across the screen in real time & slow-mo!)
            float visSpeed = _style == WeaponStyle.M16 ? 58f : _style == WeaponStyle.G17 ? 38f : 34f;
            float spreadRad = _style == WeaponStyle.M590 ? 2.8f * Mathf.Deg2Rad : 0.12f * Mathf.Deg2Rad;
            float streakLen = _style == WeaponStyle.M590 ? 0.055f : _style == WeaponStyle.M16 ? 0.16f : 0.10f;
            float streakThick = _style == WeaponStyle.M590 ? 0.0075f : _style == WeaponStyle.M16 ? 0.0055f : 0.0070f;

            for (int i = 0; i < pellets; i++)
            {
                float ax = Random.Range(-spreadRad, spreadRad);
                float ay = Random.Range(-spreadRad, spreadRad);
                Vector3 dir = (fwdW + rightW * ax + upW * ay).normalized;

                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = pellets > 1 ? "BuckshotPellet" : "BulletStreak";
                var col = go.GetComponent<Collider>();
                if (col) Destroy(col);

                go.transform.position = muzzleW + dir * (streakLen * 0.5f);
                go.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = new Vector3(streakThick, streakLen * 0.5f, streakThick);
                var mr = go.GetComponent<MeshRenderer>();
                if (mr)
                {
                    mr.sharedMaterial = _matTracer;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                _projectiles.Add(new FlyingProjectile
                {
                    Go = go,
                    Vel = dir * visSpeed * Random.Range(0.94f, 1.06f),
                    Age = 0f,
                    MaxAge = 0.25f
                });
            }
        }

        void Update()
        {
            if (!_weapon || _weapon.Action == null) return;
            float simDt = Mathf.Min(Time.deltaTime, 0.04f) * Mathf.Clamp(_weapon.SimTimeScale, 0.02f, 2f);
            _scroll += simDt * 900f;

            bool showXray = _weapon.Cutaway != null && _weapon.Cutaway.Mode == CutawayMode.XRay;
            bool showChamber = _weapon.Cutaway != null && _weapon.Cutaway.Mode != CutawayMode.Solid;

            UpdateGas(showXray, showChamber);
            UpdateInBoreBullet(showXray);
            UpdateMuzzleFlash(simDt);
            UpdateFlyingProjectiles(simDt);
        }

        void UpdateGas(bool showXray, bool showChamber)
        {
            if (_style == WeaponStyle.M16 && _weapon.Action is M16Action m16)
            {
                var g = M16Gas.Of(m16);
                if (_carrierGas) _carrierGas.localPosition = new Vector3(0f, 0f, -(float)m16.Carrier.X);

                // Bore & gas-tube ribbons only render in X-Ray (in targeted HalfCutaway the forward barrel/handguard is solid!)
                SetRibbon(_bore, showXray, (float)g.Bore, 0f, (float)g.BorePress, _scroll);
                SetRibbon(_port, showXray, (float)g.Port, 0f, (float)g.TubePress, _scroll * 0.7f);
                SetRibbon(_tube, showXray, (float)g.Tube, 0f, (float)g.TubePress, _scroll * 0.6f);
                SetRibbon(_key, showChamber && !g.KeyOff, (float)g.Chamber, 0f, (float)g.ChamberPress, _scroll * 0.6f);

                if (_chamberGas)
                {
                    _chamberGas.localPosition = new Vector3(0f, 0f, (float)g.ChamberFront);
                    _chamberGas.localScale = new Vector3(1f, 1f, Mathf.Max(0.0005f, (float)g.ChamberLength));
                }
                SetRibbon(_chamber, showChamber, (float)g.Chamber, 0f, (float)g.ChamberPress, _scroll * 0.4f);
                SetRibbon(_vents, showChamber, (float)g.Vent, 0f, (float)g.VentPress, _scroll * 0.8f);

                // Side bolt-carrier exhaust jets expelled out the right ejection port ONLY once vents uncover past rings
                SetRibbon(_jets, true, Mathf.Clamp01((float)g.Vent * 1.2f), 0f, (float)g.VentPress * 0.9f, _scroll * 0.8f);

                float since = (float)g.SinceExit;
                float blast = since < 0f ? 0f : Mathf.Exp(-since / 0.0012f);
                float reach = since < 0f ? 0f : Mathf.Clamp01(since / 0.0005f);
                SetRibbon(_blast, true, reach, 0f, blast, _scroll * 1.3f);
            }
            else if (_style == WeaponStyle.G17 && _weapon.Action is G17Action g17)
            {
                var g = G17Gas.Of(g17);
                SetRibbon(_bore, showXray, (float)g.Bore, 0f, (float)g.BorePress, _scroll);

                float since = (float)g.SinceExit;
                float blast = since < 0f ? 0f : Mathf.Exp(-since / 0.0012f) * (float)g17.Bore.ShotGas;
                float reach = since < 0f ? 0f : Mathf.Clamp01(since / 0.0005f);
                SetRibbon(_blast, true, reach, 0f, blast, _scroll * 1.3f);

                if (_leakGas)
                    _leakGas.localPosition = new Vector3(0f, 0f, (float)(G17Geometry.BreechX * 0.001 - g17.Barrel.X));
                SetRibbon(_leak, true, (float)g.Leak, 0f, (float)g.LeakPress, _scroll * 0.9f);
            }
            else if (_style == WeaponStyle.M590 && _weapon.Action is M590Action m590 && m590.Bore != null)
            {
                var b = m590.Bore;
                double t = b.SinceShot;
                bool fresh = t < 0.05;
                float colZ = b.BulletX >= 0 ? Mathf.Lerp(0.0483f, 0.528f, (float)System.Math.Min(1.0, b.BulletX / b.BoreLength)) : 0.528f;
                float front = (colZ - _boreStartZ) / (_boreEndZ - _boreStartZ);
                SetRibbon(_bore, showXray && fresh, front, 0f, fresh ? (float)b.PressureShare : 0f, _scroll);

                float since = fresh && b.BulletX < 0 ? (float)(t - b.TimeInBore) : -1f;
                float blast = since < 0f ? 0f : Mathf.Exp(-since / 0.0015f);
                float reach = since < 0f ? 0f : Mathf.Clamp01(since / 0.0007f);
                SetRibbon(_blast, true, reach, 0f, blast, _scroll * 1.3f);
            }
        }

        void UpdateInBoreBullet(bool showInside)
        {
            if (!_inBoreBullet || !_inBoreRenderer) return;
            double bx = _weapon.Action.BulletX;
            bool vis = showInside && bx >= 0.0;
            if (_inBoreRenderer.enabled != vis) _inBoreRenderer.enabled = vis;
            if (vis)
            {
                float z = Mathf.Clamp(_boreStartZ + (float)bx, _boreStartZ, _boreEndZ);
                _inBoreBullet.localPosition = new Vector3(0f, 0f, z);
            }
        }

        void UpdateMuzzleFlash(float simDt)
        {
            if (_flashAge < _flashDur)
            {
                _flashAge += simDt;
                float u = Mathf.Clamp01(_flashAge / _flashDur);
                float power = (1f - u) * (1f - u);
                float grow = Mathf.Lerp(0.55f, 1.15f, Mathf.Sqrt(u));
                if (_flashRoot) _flashRoot.localScale = Vector3.one * grow;
                SetRibbon(_flashMesh, true, 1f, 0f, power * 1.25f, _scroll * 2f);

                if (_flashLight)
                {
                    _flashLight.enabled = true;
                    _flashLight.intensity = power * (_style == WeaponStyle.M590 ? 12f : _style == WeaponStyle.M16 ? 8f : 6f);
                }
            }
            else
            {
                if (_flashMesh && _flashMesh.enabled) _flashMesh.enabled = false;
                if (_flashLight && _flashLight.enabled) { _flashLight.intensity = 0f; _flashLight.enabled = false; }
            }
        }

        void UpdateFlyingProjectiles(float simDt)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                p.Age += simDt;
                if (!p.Go || p.Age >= p.MaxAge)
                {
                    if (p.Go) Destroy(p.Go);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                p.Go.transform.position += p.Vel * simDt;
            }
        }

        void SetRibbon(MeshRenderer r, bool show, float front, float back, float p, float scroll)
        {
            if (!r) return;
            bool vis = show && p > 0.004f && front > back;
            if (r.enabled != vis) r.enabled = vis;
            if (!vis) return;
            _mpb.SetFloat(FrontId, front);
            _mpb.SetFloat(BackId, back);
            _mpb.SetFloat(PressId, p);
            _mpb.SetFloat(ScrollId, scroll);
            r.SetPropertyBlock(_mpb);
        }

        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        static List<(Vector3, Vector3, float, float, float)> Polyline(Vector3[] pts, float width)
        {
            float total = 0f;
            for (int i = 1; i < pts.Length; i++) total += (pts[i] - pts[i - 1]).magnitude;
            total = Mathf.Max(1e-5f, total);
            var segs = new List<(Vector3, Vector3, float, float, float)>();
            float u = 0f;
            for (int i = 1; i < pts.Length; i++)
            {
                float l = (pts[i] - pts[i - 1]).magnitude / total;
                segs.Add((pts[i - 1], pts[i], width, u, u + l));
                u += l;
            }
            return segs;
        }

        static MeshRenderer MakeRibbon(string name, Transform parent, Material mat, List<(Vector3 a, Vector3 b, float w, float u0, float u1)> segs)
        {
            var g = new GameObject("Gas_" + name);
            g.transform.SetParent(parent, false);
            const int N = 20;
            var vs = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            foreach (var (a, b, w, u0, u1) in segs)
            {
                Vector3 d = (b - a).normalized;
                Vector3 s1 = Vector3.Cross(d, Vector3.up);
                if (s1.sqrMagnitude < 1e-4f) s1 = Vector3.right;
                s1 = s1.normalized;
                Vector3 s2 = Vector3.Cross(d, s1).normalized;
                foreach (var side in new[] { s1, s2 })
                {
                    int o = vs.Count;
                    for (int i = 0; i <= N; i++)
                    {
                        float u = i / (float)N;
                        Vector3 p = Vector3.Lerp(a, b, u);
                        vs.Add(p - side * (w * 0.5f));
                        vs.Add(p + side * (w * 0.5f));
                        float uu = Mathf.Lerp(u0, u1, u);
                        uv.Add(new Vector2(uu, 0f));
                        uv.Add(new Vector2(uu, 1f));
                    }
                    for (int i = 0; i < N; i++)
                    {
                        int k = o + i * 2;
                        tris.Add(k); tris.Add(k + 1); tris.Add(k + 3);
                        tris.Add(k); tris.Add(k + 3); tris.Add(k + 2);
                    }
                }
            }
            var m = new Mesh { name = "Gas_" + name };
            m.SetVertices(vs);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }
    }
}

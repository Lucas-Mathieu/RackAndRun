using System.Collections.Generic;
using UnityEngine;

namespace RackRun.Weapons
{
    /// <summary>
    /// Vertex-level spring deformers adapted directly from Lockwork (M16RigSprings, M16RigFx.StretchMesh, G17Spring, M590RigFx).
    /// Deforms an instantiated copy of each spring's mesh without scaling its transform, so coil wire pitch compresses
    /// realistically and never distorts child parts or parent rigs. Requires Read/Write enabled on imported FBX meshes.
    /// </summary>
    public sealed class LinearSpringMesh
    {
        readonly Mesh _mesh;
        readonly Vector3[] _base;
        readonly Vector3[] _now;
        readonly Vector3 _axis;
        readonly float _end;
        public readonly float Rest;
        public float Now { get; private set; }

        LinearSpringMesh(MeshFilter f, Transform root, Vector3 rootAxis, bool fixLowEnd)
        {
            var t = f.transform;
            _mesh = Object.Instantiate(f.sharedMesh);
            _mesh.name = f.sharedMesh.name + " (Sprung)";
            f.sharedMesh = _mesh;
            _base = _mesh.vertices;
            _now = (Vector3[])_base.Clone();
            _axis = t.InverseTransformVector(root.TransformDirection(rootAxis)).normalized;

            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < _base.Length; i++)
            {
                float d = Vector3.Dot(_base[i], _axis);
                if (d < lo) lo = d;
                if (d > hi) hi = d;
            }
            _end = fixLowEnd ? lo : hi;

            Vector3 mid = Vector3.zero;
            for (int i = 0; i < _base.Length; i++) mid += _base[i];
            if (_base.Length > 0) mid /= _base.Length;
            mid -= _axis * Vector3.Dot(mid, _axis);
            Vector3 a = root.InverseTransformPoint(t.TransformPoint(mid + _axis * lo));
            Vector3 b = root.InverseTransformPoint(t.TransformPoint(mid + _axis * hi));
            Rest = (b - a).magnitude;
            Now = Rest;
        }

        public static LinearSpringMesh Create(Transform spring, Transform root, Vector3 rootAxis, bool fixLowEnd)
        {
            if (!spring || !root) return null;
            var f = spring.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh || !f.sharedMesh.isReadable) return null;
            return new LinearSpringMesh(f, root, rootAxis, fixLowEnd);
        }

        public void SetLength(float lengthMeters)
        {
            if (Rest <= 1e-6f) return;
            float clamped = Mathf.Max(Rest * 0.14f, lengthMeters);
            if (Mathf.Abs(clamped - Now) < 2e-5f) return;
            Now = clamped;
            float k = clamped / Rest;
            for (int i = 0; i < _base.Length; i++)
            {
                float d = Vector3.Dot(_base[i], _axis) - _end;
                _now[i] = _base[i] + _axis * (d * (k - 1f));
            }
            _mesh.vertices = _now;
            _mesh.RecalculateBounds();
        }
    }

    /// <summary>
    /// Compression spring with both ends independently movable along one weapon-frame axis (ported from M590RigFx.SpringMesh).
    /// </summary>
    public sealed class TwoEndSpringMesh
    {
        readonly Mesh _mesh;
        readonly Vector3[] _base;
        readonly Vector3[] _now;
        readonly Vector3 _axis;
        readonly float _lo, _hi, _perM;
        public readonly float Rest;
        public float Now { get; private set; }
        float _dLo = float.NaN, _dHi = float.NaN;

        TwoEndSpringMesh(MeshFilter f, Transform root, Vector3 rootAxis)
        {
            var t = f.transform;
            _mesh = Object.Instantiate(f.sharedMesh);
            _mesh.name = f.sharedMesh.name + " (Sprung2)";
            f.sharedMesh = _mesh;
            _base = _mesh.vertices;
            _now = (Vector3[])_base.Clone();
            Vector3 aL = t.InverseTransformVector(root.TransformDirection(rootAxis));
            _perM = Mathf.Max(1e-5f, aL.magnitude);
            _axis = aL / _perM;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < _base.Length; i++)
            {
                float d = Vector3.Dot(_base[i], _axis);
                if (d < lo) lo = d;
                if (d > hi) hi = d;
            }
            _lo = lo;
            _hi = hi;
            Rest = (hi - lo) / _perM;
            Now = Rest;
        }

        public static TwoEndSpringMesh Create(Transform spring, Transform root, Vector3 rootAxis)
        {
            if (!spring || !root) return null;
            var f = spring.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh || !f.sharedMesh.isReadable) return null;
            return new TwoEndSpringMesh(f, root, rootAxis);
        }

        public void SetEnds(float dLoMeters, float dHiMeters)
        {
            if (Mathf.Abs(dLoMeters - _dLo) < 2e-6f && Mathf.Abs(dHiMeters - _dHi) < 2e-6f) return;
            _dLo = dLoMeters;
            _dHi = dHiMeters;
            float a = dLoMeters * _perM;
            float b = dHiMeters * _perM;
            float span = _hi - _lo;
            if (span <= 1e-6f) return;
            for (int i = 0; i < _base.Length; i++)
            {
                float u = (Vector3.Dot(_base[i], _axis) - _lo) / span;
                _now[i] = _base[i] + _axis * (a + u * (b - a));
            }
            _mesh.vertices = _now;
            _mesh.RecalculateBounds();
            Now = Rest + dHiMeters - dLoMeters;
        }
    }

    /// <summary>
    /// Torsion spring deformer ported from Lockwork (M16RigSprings &amp; M590RigFx.TorsionMesh):
    /// holds the fixed leg stationary, rotates the moving leg/loop with the driver part, and winds coils smoothly between.
    /// </summary>
    public sealed class TorsionSpringMesh
    {
        readonly Mesh _mesh;
        readonly Vector3[] _base;
        readonly Vector3[] _baseN;
        readonly Vector3[] _now;
        readonly Vector3[] _nowN;
        readonly Vector3[] _rest;
        readonly Vector3[] _restN;
        readonly Matrix4x4 _toLocal;
        readonly float[] _weights;
        readonly Vector3 _pivot;
        readonly Vector3 _axis;
        float _lastDeg = float.NaN;

        TorsionSpringMesh(MeshFilter f, Transform root, Vector3 pivotInRoot, Vector3 axisInRoot, float[] weights, Vector3[] rest, Vector3[] restN, Matrix4x4 toLocal)
        {
            _mesh = Object.Instantiate(f.sharedMesh);
            _mesh.name = f.sharedMesh.name + " (Torsion)";
            f.sharedMesh = _mesh;
            _base = _mesh.vertices;
            _baseN = _mesh.normals;
            _now = (Vector3[])_base.Clone();
            _nowN = (Vector3[])_baseN.Clone();
            _rest = rest;
            _restN = restN;
            _toLocal = toLocal;
            _weights = weights;
            _pivot = pivotInRoot;
            _axis = axisInRoot.normalized;
        }

        public static TorsionSpringMesh CreateWeighted(Transform spring, Transform root, Vector3 pivotInRoot, Vector3 axisInRoot, float coilRadius, Vector3 movingPointInRoot, bool twoSided)
        {
            if (!spring || !root) return null;
            var f = spring.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh || !f.sharedMesh.isReadable) return null;

            var mesh = f.sharedMesh;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var tris = mesh.triangles;
            var toRoot = root.worldToLocalMatrix * spring.localToWorldMatrix;
            var toLocal = toRoot.inverse;

            var rest = new Vector3[verts.Length];
            var restN = new Vector3[norms.Length];
            for (int i = 0; i < verts.Length; i++) rest[i] = toRoot.MultiplyPoint3x4(verts[i]);
            for (int i = 0; i < norms.Length; i++) restN[i] = toRoot.MultiplyVector(norms[i]).normalized;

            var weights = ComputeTorsionWeights(rest, tris, pivotInRoot, axisInRoot.normalized, coilRadius, movingPointInRoot, twoSided);
            return new TorsionSpringMesh(f, root, pivotInRoot, axisInRoot, weights, rest, restN, toLocal);
        }

        public static TorsionSpringMesh CreateLinearZ(Transform spring, Transform root, Vector3 pivotInRoot, Vector3 axisInRoot, float zFixed, float zMoving)
        {
            if (!spring || !root) return null;
            var f = spring.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh || !f.sharedMesh.isReadable) return null;

            var mesh = f.sharedMesh;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var toRoot = root.worldToLocalMatrix * spring.localToWorldMatrix;
            var toLocal = toRoot.inverse;

            var rest = new Vector3[verts.Length];
            var restN = new Vector3[norms.Length];
            var w = new float[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                rest[i] = toRoot.MultiplyPoint3x4(verts[i]);
                w[i] = Mathf.Clamp01((rest[i].z - zFixed) / (zMoving - zFixed));
            }
            for (int i = 0; i < norms.Length; i++) restN[i] = toRoot.MultiplyVector(norms[i]).normalized;

            return new TorsionSpringMesh(f, root, pivotInRoot, axisInRoot, w, rest, restN, toLocal);
        }

        public static TorsionSpringMesh CreatePinSplit(Transform spring, Transform root, Vector3 pivotInRoot, Vector3 axisInRoot, bool partAtHigh)
        {
            if (!spring || !root) return null;
            var f = spring.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh || !f.sharedMesh.isReadable) return null;

            var mesh = f.sharedMesh;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var toRoot = root.worldToLocalMatrix * spring.localToWorldMatrix;
            var toLocal = toRoot.inverse;
            Vector3 ax = axisInRoot.normalized;

            var rest = new Vector3[verts.Length];
            var restN = new Vector3[norms.Length];
            var tVals = new float[verts.Length];
            var rads = new float[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                rest[i] = toRoot.MultiplyPoint3x4(verts[i]);
                Vector3 d = rest[i] - pivotInRoot;
                tVals[i] = Vector3.Dot(d, ax);
                rads[i] = (d - ax * tVals[i]).magnitude;
            }
            for (int i = 0; i < norms.Length; i++) restN[i] = toRoot.MultiplyVector(norms[i]).normalized;

            var sorted = (float[])rads.Clone();
            System.Array.Sort(sorted);
            float coil = sorted.Length > 0 ? sorted[sorted.Length / 2] : 0.002f;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                if (rads[i] <= coil * 1.35f)
                {
                    if (tVals[i] < lo) lo = tVals[i];
                    if (tVals[i] > hi) hi = tVals[i];
                }
            }
            float partEnd = partAtHigh ? hi : lo;
            float keptEnd = partAtHigh ? lo : hi;
            var w = new float[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                if (rads[i] > coil * 1.35f)
                    w[i] = Mathf.Abs(tVals[i] - partEnd) < Mathf.Abs(tVals[i] - keptEnd) ? 1f : 0f;
                else
                    w[i] = Mathf.Abs(partEnd - keptEnd) < 1e-6f ? 0f : Mathf.Clamp01((tVals[i] - keptEnd) / (partEnd - keptEnd));
            }
            return new TorsionSpringMesh(f, root, pivotInRoot, ax, w, rest, restN, toLocal);
        }

        public void Twist(float deg)
        {
            if (Mathf.Abs(deg) < 0.02f)
            {
                if (_lastDeg == 0f) return;
                _lastDeg = 0f;
                _mesh.vertices = _base;
                if (_baseN.Length == _base.Length) _mesh.normals = _baseN;
                _mesh.RecalculateBounds();
                return;
            }
            if (!float.IsNaN(_lastDeg) && Mathf.Abs(_lastDeg - deg) < 0.05f) return;
            _lastDeg = deg;
            bool hasN = _baseN.Length == _base.Length;
            for (int i = 0; i < _rest.Length; i++)
            {
                var q = Quaternion.AngleAxis(_weights[i] * deg, _axis);
                _now[i] = _toLocal.MultiplyPoint3x4(_pivot + q * (_rest[i] - _pivot));
                if (hasN) _nowN[i] = _toLocal.MultiplyVector(q * _restN[i]).normalized;
            }
            _mesh.vertices = _now;
            if (hasN) _mesh.normals = _nowN;
            _mesh.RecalculateBounds();
        }

        static float[] ComputeTorsionWeights(Vector3[] rest, int[] tris, Vector3 pivot, Vector3 axis, float coilR, Vector3 movingAt, bool twoSided)
        {
            int n = rest.Length;
            var id = new int[n];
            var map = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
            {
                var key = Vector3Int.RoundToInt(rest[i] * 1e5f);
                if (!map.TryGetValue(key, out int k)) { k = map.Count; map[key] = k; }
                id[i] = k;
            }
            int m = map.Count;
            var pos = new Vector3[m];
            for (int i = 0; i < n; i++) pos[id[i]] = rest[i];

            var t = new float[m];
            var coil = new bool[m];
            for (int j = 0; j < m; j++)
            {
                var d = pos[j] - pivot;
                t[j] = Vector3.Dot(d, axis);
                coil[j] = (d - axis * t[j]).magnitude <= coilR;
            }
            var adj = new List<int>[m];
            for (int j = 0; j < m; j++) adj[j] = new List<int>(6);
            void Link(int a, int b) { if (a == b) return; if (!adj[a].Contains(b)) adj[a].Add(b); if (!adj[b].Contains(a)) adj[b].Add(a); }
            for (int i = 0; i + 2 < tris.Length; i += 3) { int a = id[tris[i]], b = id[tris[i + 1]], c = id[tris[i + 2]]; Link(a, b); Link(b, c); Link(c, a); }

            var comp = new int[m];
            for (int j = 0; j < m; j++) comp[j] = -1;
            int nc = 0;
            var stack = new Stack<int>();
            for (int j = 0; j < m; j++)
            {
                if (coil[j] || comp[j] >= 0) continue;
                comp[j] = nc;
                stack.Push(j);
                while (stack.Count > 0)
                {
                    int a = stack.Pop();
                    foreach (int b in adj[a]) if (!coil[b] && comp[b] < 0) { comp[b] = nc; stack.Push(b); }
                }
                nc++;
            }

            int moving = -1;
            float best = float.MaxValue;
            for (int j = 0; j < m; j++)
            {
                if (coil[j]) continue;
                float d = (pos[j] - movingAt).sqrMagnitude;
                if (d < best) { best = d; moving = comp[j]; }
            }

            var fixS = new float[2]; var fixN = new int[2];
            var movS = new float[2]; var movN = new int[2];
            var lo = new[] { float.MaxValue, float.MaxValue };
            var hi = new[] { float.MinValue, float.MinValue };
            for (int j = 0; j < m; j++)
            {
                if (!coil[j]) continue;
                int s = twoSided && t[j] >= 0 ? 1 : 0;
                float at = twoSided ? Mathf.Abs(t[j]) : t[j];
                if (at < lo[s]) lo[s] = at;
                if (at > hi[s]) hi[s] = at;
                foreach (int b in adj[j])
                {
                    if (coil[b]) continue;
                    if (comp[b] == moving) { movS[s] += at; movN[s]++; }
                    else { fixS[s] += at; fixN[s]++; }
                }
            }

            var w = new float[m];
            for (int j = 0; j < m; j++)
            {
                if (!coil[j]) { w[j] = comp[j] == moving ? 1f : 0f; continue; }
                int s = twoSided && t[j] >= 0 ? 1 : 0;
                float at = twoSided ? Mathf.Abs(t[j]) : t[j];
                float a = twoSided ? hi[s] : (fixN[s] > 0 ? fixS[s] / fixN[s] : lo[s]);
                float b = twoSided ? lo[s] : (movN[s] > 0 ? movS[s] / movN[s] : hi[s]);
                w[j] = Mathf.Abs(b - a) < 1e-6f ? 0.5f : Mathf.Clamp01((at - a) / (b - a));
            }
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = w[id[i]];
            return o;
        }
    }

    /// <summary>
    /// Curved USGI 30-round M16 magazine spring deformer:
    /// Compresses coils smoothly along the curved magazine channel between the slanted floorplate (u=0)
    /// and the follower's underside (u=1) so zero coils ever protrude through the slanted floorplate or curved spine.
    /// </summary>
    public sealed class CurvedMagSpringMesh
    {
        readonly Mesh _mesh;
        readonly Vector3[] _base;
        readonly Vector3[] _now;
        readonly float[] _u; // 0 at bottom coil (floorplate), 1 at top coil (follower)
        readonly Vector3 _arcCenter; // curved mag center of curvature in spring-local space
        readonly float _yMin, _yMax;
        float _lastT = float.NaN;

        CurvedMagSpringMesh(MeshFilter f, Vector3 arcCenterInSpringLocal)
        {
            _mesh = Object.Instantiate(f.sharedMesh);
            _mesh.name = f.sharedMesh.name + " (CurvedMagSpring)";
            f.sharedMesh = _mesh;
            _base = _mesh.vertices;
            _now = (Vector3[])_base.Clone();
            _arcCenter = arcCenterInSpringLocal;

            float yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 0; i < _base.Length; i++)
            {
                if (_base[i].y < yMin) yMin = _base[i].y;
                if (_base[i].y > yMax) yMax = _base[i].y;
            }
            _yMin = yMin;
            _yMax = yMax;
            _u = new float[_base.Length];
            float span = Mathf.Max(1e-5f, yMax - yMin);
            for (int i = 0; i < _base.Length; i++)
                _u[i] = Mathf.Clamp01((_base[i].y - yMin) / span);
        }

        public static CurvedMagSpringMesh Create(Transform spring, Transform mag)
        {
            if (!spring || !mag) return null;
            var f = spring.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh || !f.sharedMesh.isReadable) return null;
            // M16 curved magazine arc center in Magazine-local coords is ~(0, -0.0265, +0.2907)
            Vector3 arcLocal = spring.InverseTransformPoint(mag.TransformPoint(new Vector3(0f, -0.0265f, 0.2907f)));
            return new CurvedMagSpringMesh(f, arcLocal);
        }

        /// <summary>
        /// compression01: 0 = empty magazine (full 169 mm), 1 = 30 rounds loaded (compressed cleanly above slanted floorplate).
        /// </summary>
        public void SetCompression(float compression01)
        {
            compression01 = Mathf.Clamp01(compression01);
            if (!float.IsNaN(_lastT) && Mathf.Abs(_lastT - compression01) < 0.002f) return;
            _lastT = compression01;

            // At compression = 1 (30 rounds), top coil drops by ~132 mm along the curved channel while bottom coil stays fixed on the slanted floorplate.
            // Because the bottom coil ALREADY sits flush along the slanted floorplate (slope dy/dz ~ +0.29),
            // each vertex blends from its rest position toward a tightly-stacked coil right above the floorplate plane!
            float targetScale = Mathf.Lerp(1.0f, 0.16f, compression01);
            // Slight forward arc shift for upper coils only (proportional to u) so they follow the curved body without pushing bottom coils past the slanted floorplate!
            float maxArcDeg = -16.5f * compression01;
            for (int i = 0; i < _base.Length; i++)
            {
                Vector3 v = _base[i];
                float u = _u[i];
                // Slanted floorplate height at this vertex's Z (the bottom of the spring mesh at rest slopes upward toward +Z by ~16.5 deg = tan(16.5) ~ 0.296)
                float floorY = _yMin + Mathf.Max(0f, (v.z + 0.030f)) * 0.295f;
                float aboveFloor = Mathf.Max(0f, v.y - floorY);
                float newY = floorY + aboveFloor * targetScale;

                // Rotate upper coils slightly forward along the magazine curve around the bottom-center so they stay centered in the curved lower body
                float extraZ = u * compression01 * 0.011f;
                // Keep bottom coils (u < 0.15) strictly on the floorplate with zero downward drift
                float tiltShiftY = Mathf.Sin(-maxArcDeg * Mathf.Deg2Rad) * extraZ * 0.25f;
                _now[i] = new Vector3(v.x, Mathf.Max(floorY + 0.001f, newY + tiltShiftY), v.z + extraZ);
            }
            _mesh.vertices = _now;
            _mesh.RecalculateBounds();
        }
    }
}

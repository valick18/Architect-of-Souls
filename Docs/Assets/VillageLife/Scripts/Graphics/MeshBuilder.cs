using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>A generated low-poly model: one mesh with one sub-mesh per palette colour.</summary>
    public sealed class AssetMesh
    {
        public Mesh Mesh;
        public Material[] Materials;

        public GameObject Spawn(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = Materials;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        public GameObject Spawn(string name, Transform parent) => Spawn(name, parent, Vector3.zero, Quaternion.identity, Vector3.one);
    }

    /// <summary>
    /// Procedural low-poly mesh builder (stylized flat-shaded art). Shapes are added in local space through the
    /// current transform M; faces are oriented outwards from each convex shape's centre. Colours become a
    /// palette, and each palette entry is one sub-mesh with a cached URP/Lit material.
    /// </summary>
    public sealed class MeshBuilder
    {
        struct Entry { public Color Color; public float Smooth; public float Emission; }

        readonly List<Vector3> _verts = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Entry> _palette = new List<Entry>();
        readonly List<List<int>> _tris = new List<List<int>>();

        public Matrix4x4 M = Matrix4x4.identity;
        /// <summary>Stage 13: every face is also emitted reversed, so roofs, gables and walls never look see-through
        /// from below, from the side or from inside (and cast proper shadows).</summary>
        public bool TwoSided;
        /// <summary>Stage 13: optional colour remap applied to every palette entry (building variants).</summary>
        public System.Func<Color, Color> Remap;
        public int VertexCount => _verts.Count;

        public void SetTRS(Vector3 pos, Quaternion rot, Vector3 scale) => M = Matrix4x4.TRS(pos, rot, scale);
        public void ResetTransform() => M = Matrix4x4.identity;

        public int Col(Color c, float smooth = 0.05f, float emission = 0f)
        {
            if (Remap != null) c = Remap(c);
            for (int i = 0; i < _palette.Count; i++)
            {
                var e = _palette[i];
                if (Mathf.Abs(e.Smooth - smooth) < 0.01f && Mathf.Abs(e.Emission - emission) < 0.01f &&
                    Mathf.Abs(e.Color.r - c.r) < 0.004f && Mathf.Abs(e.Color.g - c.g) < 0.004f && Mathf.Abs(e.Color.b - c.b) < 0.004f)
                    return i;
            }
            _palette.Add(new Entry { Color = c, Smooth = smooth, Emission = emission });
            _tris.Add(new List<int>());
            return _palette.Count - 1;
        }

        /// <summary>Adds a world-space (already transformed) triangle, front face as given (Unity winding).</summary>
        public void RawTri(Vector3 a, Vector3 b, Vector3 c, int col)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n.Normalize();
            int s = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c);
            _normals.Add(n); _normals.Add(n); _normals.Add(n);
            var list = _tris[col];
            list.Add(s); list.Add(s + 1); list.Add(s + 2);
            if (TwoSided)
            {
                int s2 = _verts.Count;
                _verts.Add(a); _verts.Add(c); _verts.Add(b);
                _normals.Add(-n); _normals.Add(-n); _normals.Add(-n);
                list.Add(s2); list.Add(s2 + 1); list.Add(s2 + 2);
            }
        }

        /// <summary>Local-space triangle facing away from the local point 'inside'.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, int col, Vector3 inside)
        {
            Vector3 wa = M.MultiplyPoint3x4(a), wb = M.MultiplyPoint3x4(b), wc = M.MultiplyPoint3x4(c);
            Vector3 wi = M.MultiplyPoint3x4(inside);
            Vector3 n = Vector3.Cross(wb - wa, wc - wa);
            if (Vector3.Dot(n, (wa + wb + wc) / 3f - wi) < 0f) RawTri(wa, wc, wb, col);
            else RawTri(wa, wb, wc, col);
        }

        /// <summary>Double-sided triangle (grass blades, leaves, flags).</summary>
        public void TriDouble(Vector3 a, Vector3 b, Vector3 c, int col)
        {
            Vector3 wa = M.MultiplyPoint3x4(a), wb = M.MultiplyPoint3x4(b), wc = M.MultiplyPoint3x4(c);
            RawTri(wa, wb, wc, col);
            RawTri(wa, wc, wb, col);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int col, Vector3 inside)
        {
            Tri(a, b, c, col, inside);
            Tri(a, c, d, col, inside);
        }

        public void Box(Vector3 center, Vector3 size, int col) => Box(center, size, col, col);

        public void Box(Vector3 center, Vector3 size, int sideCol, int topCol)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), topCol, center);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), sideCol, center);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), sideCol, center);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), sideCol, center);
            Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), sideCol, center);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), sideCol, center);
        }

        /// <summary>Tapered prism along +Y from baseCenter. r1 = 0 makes a cone. Optional per-vertex radius jitter.</summary>
        public void Cylinder(Vector3 baseCenter, float r0, float r1, float height, int segments, int col,
                             int capCol = -1, float jitter = 0f, System.Random rng = null, int altCol = -1)
        {
            segments = Mathf.Max(3, segments);
            if (capCol < 0) capCol = col;
            var bottom = new Vector3[segments];
            var top = new Vector3[segments];
            float phase = rng != null ? (float)rng.NextDouble() * Mathf.PI : 0f;
            for (int i = 0; i < segments; i++)
            {
                float a = phase + i * Mathf.PI * 2f / segments;
                float j0 = rng != null ? 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter : 1f;
                float j1 = rng != null ? 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter : 1f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bottom[i] = baseCenter + d * r0 * j0;
                top[i] = baseCenter + Vector3.up * height + d * r1 * j1;
            }
            Vector3 inside = baseCenter + Vector3.up * height * 0.5f;
            Vector3 apex = baseCenter + Vector3.up * height;
            for (int i = 0; i < segments; i++)
            {
                int k = (i + 1) % segments;
                int c = altCol >= 0 && (i & 1) == 1 ? altCol : col;
                if (r1 <= 0.0001f) Tri(bottom[i], bottom[k], apex, c, inside);
                else Quad(bottom[i], bottom[k], top[k], top[i], c, inside);
            }
            for (int i = 1; i < segments - 1; i++)
            {
                Tri(bottom[0], bottom[i], bottom[i + 1], capCol, inside);
                if (r1 > 0.0001f) Tri(top[0], top[i + 1], top[i], capCol, inside);
            }
        }

        /// <summary>Cylinder between two arbitrary local points (logs, branches, poles).</summary>
        public void Beam(Vector3 from, Vector3 to, float radius, int segments, int col)
        {
            Vector3 axis = to - from;
            float len = axis.magnitude;
            if (len < 1e-4f) return;
            var saved = M;
            M = saved * Matrix4x4.TRS(from, Quaternion.FromToRotation(Vector3.up, axis / len), Vector3.one);
            Cylinder(Vector3.zero, radius, radius, len, segments, col);
            M = saved;
        }

        // ---------- icosphere blobs ----------

        static readonly Dictionary<int, KeyValuePair<Vector3[], int[]>> Ico = new Dictionary<int, KeyValuePair<Vector3[], int[]>>();

        static KeyValuePair<Vector3[], int[]> GetIco(int detail)
        {
            if (Ico.TryGetValue(detail, out var cached)) return cached;
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int d = 0; d < detail; d++)
            {
                var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int idx)) return idx;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized);
                    mid[key] = v.Count - 1;
                    return v.Count - 1;
                }
                var nf = new List<int>(f.Count * 4);
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            var result = new KeyValuePair<Vector3[], int[]>(v.ToArray(), f.ToArray());
            Ico[detail] = result;
            return result;
        }

        /// <summary>
        /// Lumpy low-poly sphere (tree crowns, rocks, bushes, clouds, heads). noise = radial displacement amount,
        /// colB is used for a share of the faces (two-tone look), faces below flattenY (in -1..1) are flattened.
        /// </summary>
        public void Blob(Vector3 center, Vector3 radii, int detail, float noise, int seed, int colA, int colB = -1,
                         float colBChance = 0.35f, float flattenY = -2f, int topCol = -1)
        {
            var ico = GetIco(Mathf.Clamp(detail, 0, 3));
            var src = ico.Key;
            var p = new Vector3[src.Length];
            Vector3 off = new Vector3(seed * 1.73f, seed * 0.37f, seed * 2.91f);
            for (int i = 0; i < src.Length; i++)
            {
                Vector3 d = src[i];
                float k = 1f + noise * (Noise3D.Value(d * 2.3f + off, seed) - 0.5f) * 2f;
                Vector3 q = d * k;
                if (q.y < flattenY) q.y = flattenY;
                p[i] = center + Vector3.Scale(q, radii);
            }
            var rng = new System.Random(seed);
            var f = ico.Value;
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = p[f[i]], b = p[f[i + 1]], c = p[f[i + 2]];
                int col = colB >= 0 && rng.NextDouble() < colBChance ? colB : colA;
                if (topCol >= 0)
                {
                    Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                    Vector3 mid = (a + b + c) / 3f - center;
                    if (Vector3.Dot(n, mid) < 0f) n = -n;
                    if (n.y > 0.72f) col = topCol;
                }
                Tri(a, b, c, col, center);
            }
        }

        /// <summary>Small octahedron (berries, pebbles, embers).</summary>
        public void Octa(Vector3 c, float r, int col)
        {
            Vector3 u = c + Vector3.up * r, d = c - Vector3.up * r;
            Vector3[] ring = { c + Vector3.right * r, c + Vector3.forward * r, c - Vector3.right * r, c - Vector3.forward * r };
            for (int i = 0; i < 4; i++)
            {
                int k = (i + 1) % 4;
                Tri(ring[i], ring[k], u, col, c);
                Tri(ring[i], ring[k], d, col, c);
            }
        }

        // ---------- smooth organic shapes (characters) ----------

        /// <summary>
        /// Local-space triangle kept exactly as wound: Cross(b - a, c - a) is the front normal (Unity front face).
        /// Transformed by M; stays front-facing when M mirrors.
        /// </summary>
        public void TriLocal(Vector3 a, Vector3 b, Vector3 c, int col)
        {
            Vector3 wa = M.MultiplyPoint3x4(a), wb = M.MultiplyPoint3x4(b), wc = M.MultiplyPoint3x4(c);
            if (M.determinant < 0f) RawTri(wa, wc, wb, col);
            else RawTri(wa, wb, wc, col);
        }

        /// <summary>Unit direction for polar angle theta (0 = +Y) and azimuth phi (0 = +X, PI/2 = +Z).</summary>
        public static Vector3 SphereDir(float theta, float phi)
        {
            float st = Mathf.Sin(theta);
            return new Vector3(st * Mathf.Cos(phi), Mathf.Cos(theta), st * Mathf.Sin(phi));
        }

        /// <summary>UV-sphere ellipsoid (smooth-shading friendly: use BuildSmooth).</summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, int rings, int segments, int col) =>
            SphereBand(center, radii, rings, segments, null, 0f, Mathf.PI, col, null, null, 0f, Mathf.PI * 2f, 0f);

        /// <summary>
        /// Ellipsoid with an optional shape function (unit direction -> local offset from center, replaces the
        /// radii scaling) and an optional per-face colour picker (unit direction of the face middle -> palette index).
        /// </summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, int rings, int segments, int col,
                              System.Func<Vector3, Vector3> shape, System.Func<Vector3, int> colorAt = null) =>
            SphereBand(center, radii, rings, segments, null, 0f, Mathf.PI, col, shape, colorAt, 0f, Mathf.PI * 2f, 0f);

        /// <summary>Part of an ellipsoid between polar angles theta0..theta1 and azimuths phi0..phi1 (open surface).</summary>
        public void SphereSection(Vector3 center, Vector3 radii, int rings, int segments, float theta0, float theta1,
                                  float phi0, float phi1, int col, System.Func<Vector3, Vector3> shape = null,
                                  System.Func<Vector3, int> colorAt = null) =>
            SphereBand(center, radii, rings, segments, null, theta0, theta1, col, shape, colorAt, phi0, phi1, 0f);

        /// <summary>
        /// Sphere grid whose polar extent may vary with azimuth: thetaRange(phi) returns (theta0, theta1); when null
        /// the constant theta0..theta1 is used. Rows run from theta0 (top) to theta1, columns along phi0..phi1.
        /// rimInset &gt; 0 adds a closing lip row at theta1 pulled toward the center by that fraction (gives shells
        /// such as hair caps and scarves a visible thickness). Wound so faces point away from the center.
        /// </summary>
        public void SphereBand(Vector3 center, Vector3 radii, int rings, int segments, System.Func<float, Vector2> thetaRange,
                               float theta0, float theta1, int col, System.Func<Vector3, Vector3> shape,
                               System.Func<Vector3, int> colorAt, float phi0, float phi1, float rimInset)
        {
            rings = Mathf.Max(1, rings);
            segments = Mathf.Max(3, segments);
            int rows = rings + 1 + (rimInset > 0f ? 1 : 0);
            int cols = segments + 1;
            var pts = new Vector3[rows * cols];
            var dirs = new Vector3[rows * cols];
            for (int j = 0; j < cols; j++)
            {
                float phi = Mathf.Lerp(phi0, phi1, j / (float)segments);
                float t0 = theta0, t1 = theta1;
                if (thetaRange != null) { Vector2 r = thetaRange(phi); t0 = r.x; t1 = Mathf.Max(r.x, r.y); }
                for (int i = 0; i <= rings; i++)
                {
                    Vector3 d = SphereDir(Mathf.Lerp(t0, t1, i / (float)rings), phi);
                    dirs[i * cols + j] = d;
                    pts[i * cols + j] = center + (shape != null ? shape(d) : Vector3.Scale(d, radii));
                }
                if (rimInset > 0f)
                {
                    int k = (rings + 1) * cols + j;
                    dirs[k] = dirs[rings * cols + j];
                    pts[k] = center + (pts[rings * cols + j] - center) * (1f - rimInset);
                }
            }
            for (int i = 0; i < rows - 1; i++)
            {
                for (int j = 0; j < segments; j++)
                {
                    int ia = i * cols + j, ib = ia + 1, id = ia + cols, ic = id + 1;
                    int c = col;
                    if (colorAt != null)
                    {
                        Vector3 m = dirs[ia] + dirs[ib] + dirs[ic] + dirs[id];
                        c = colorAt(m.sqrMagnitude > 1e-12f ? m.normalized : dirs[ia]);
                    }
                    TriLocal(pts[ia], pts[ib], pts[ic], c);
                    TriLocal(pts[ia], pts[ic], pts[id], c);
                }
            }
        }

        /// <summary>Surface of revolution around local +Y. profile[k] = (radius, y), ordered from bottom to top.</summary>
        public void Lathe(Vector2[] profile, int segments, int col, Vector3 offset) =>
            Lathe(profile, segments, col, offset, Vector2.one, 0f, 360f, null);

        /// <summary>
        /// Surface of revolution around local +Y through 'offset'. profile[k] = (radius, y), walked along the surface
        /// so that the outside lies on the right of the walking direction in the (radius, y) plane (bottom to top on an
        /// outer wall). radialScale scales X and Z (elliptic torsos), angle0..angle1 in degrees (0 = +X, 90 = +Z) allows
        /// open arcs (aprons, vests), segmentCols optionally colours profile segment k (k..k+1).
        /// </summary>
        public void Lathe(Vector2[] profile, int segments, int col, Vector3 offset, Vector2 radialScale,
                          float angle0, float angle1, int[] segmentCols)
        {
            if (profile == null || profile.Length < 2) return;
            segments = Mathf.Max(3, segments);
            float a0 = angle0 * Mathf.Deg2Rad, a1 = angle1 * Mathf.Deg2Rad;
            int cols = segments + 1;
            var cs = new float[cols];
            var sn = new float[cols];
            for (int j = 0; j < cols; j++)
            {
                float a = Mathf.Lerp(a0, a1, j / (float)segments);
                cs[j] = Mathf.Cos(a);
                sn[j] = Mathf.Sin(a);
            }
            for (int k = 0; k < profile.Length - 1; k++)
            {
                Vector2 p0 = profile[k], p1 = profile[k + 1];
                float dr = p1.x - p0.x, dy = p1.y - p0.y;
                if (Mathf.Abs(dr) < 1e-7f && Mathf.Abs(dy) < 1e-7f) continue;
                int c = segmentCols != null && k < segmentCols.Length && segmentCols[k] >= 0 ? segmentCols[k] : col;
                for (int j = 0; j < segments; j++)
                {
                    // unscaled corners decide the winding, scaled corners are emitted (positive scales keep orientation)
                    Vector3 ua = new Vector3(p0.x * cs[j], p0.y, p0.x * sn[j]);
                    Vector3 ub = new Vector3(p0.x * cs[j + 1], p0.y, p0.x * sn[j + 1]);
                    Vector3 uc = new Vector3(p1.x * cs[j + 1], p1.y, p1.x * sn[j + 1]);
                    Vector3 ud = new Vector3(p1.x * cs[j], p1.y, p1.x * sn[j]);
                    float am = (j + 0.5f) / segments;
                    float ang = Mathf.Lerp(a0, a1, am);
                    Vector3 outward = new Vector3(dy * Mathf.Cos(ang), -dr, dy * Mathf.Sin(ang));
                    LatheTri(ua, ub, uc, outward, radialScale, offset, c);
                    LatheTri(ua, uc, ud, outward, radialScale, offset, c);
                }
            }
        }

        void LatheTri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector2 s, Vector3 offset, int col)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) return;
            Vector3 sa = offset + new Vector3(a.x * s.x, a.y, a.z * s.y);
            Vector3 sb = offset + new Vector3(b.x * s.x, b.y, b.z * s.y);
            Vector3 sc = offset + new Vector3(c.x * s.x, c.y, c.z * s.y);
            if (Vector3.Dot(n, outward) < 0f) TriLocal(sa, sc, sb, col);
            else TriLocal(sa, sb, sc, col);
        }

        /// <summary>Tapered limb segment with rounded ends: sphere of r0 at 'from', r1 at 'to'.</summary>
        public void Capsule(Vector3 from, Vector3 to, float r0, float r1, int segments, int rings, int col)
        {
            Vector3 axis = to - from;
            float len = axis.magnitude;
            if (len < 1e-5f)
            {
                float r = Mathf.Max(r0, r1);
                Ellipsoid(from, new Vector3(r, r, r), Mathf.Max(2, rings * 2), segments, col);
                return;
            }
            rings = Mathf.Max(1, rings);
            var prof = new Vector2[(rings + 1) * 2];
            for (int k = 0; k <= rings; k++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * 0.5f * k / rings;
                prof[k] = new Vector2(r0 * Mathf.Cos(a), r0 * Mathf.Sin(a));
                float b = Mathf.PI * 0.5f * k / rings;
                prof[rings + 1 + k] = new Vector2(r1 * Mathf.Cos(b), len + r1 * Mathf.Sin(b));
            }
            var saved = M;
            M = saved * Matrix4x4.TRS(from, Quaternion.FromToRotation(Vector3.up, axis / len), Vector3.one);
            Lathe(prof, segments, col, Vector3.zero);
            M = saved;
        }

        static long CellKey(int x, int y, int z) =>
            ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);

        /// <summary>
        /// Like Build, but smooth shaded: coincident vertices (within weldDistance, spatial hash) are welded and get
        /// area-weighted averaged face normals. Faces meeting at more than 70 degrees keep a hard edge (box corners,
        /// cylinder caps). Each sub-mesh gets its own welded vertices; normals also average across colour seams.
        /// </summary>
        public AssetMesh BuildSmooth(string name, float weldDistance = 0.0005f) => BuildSmooth(name, weldDistance, 70f);

        public AssetMesh BuildSmooth(string name, float weldDistance, float creaseAngle)
        {
            int n = _verts.Count;
            float cell = Mathf.Max(weldDistance, 1e-6f);
            float inv = 1f / cell, weld2 = weldDistance * weldDistance;
            float cosCrease = Mathf.Cos(Mathf.Clamp(creaseAngle, 0f, 180f) * Mathf.Deg2Rad);

            // 1. weld positions into clusters
            var cluster = new int[n];
            var clusterPos = new List<Vector3>(n / 3 + 8);
            var grid = new Dictionary<long, List<int>>(n / 3 + 8);
            for (int v = 0; v < n; v++)
            {
                Vector3 p = _verts[v];
                int cx = Mathf.FloorToInt(p.x * inv), cy = Mathf.FloorToInt(p.y * inv), cz = Mathf.FloorToInt(p.z * inv);
                int found = -1;
                for (int dx = -1; dx <= 1 && found < 0; dx++)
                    for (int dy = -1; dy <= 1 && found < 0; dy++)
                        for (int dz = -1; dz <= 1 && found < 0; dz++)
                        {
                            if (!grid.TryGetValue(CellKey(cx + dx, cy + dy, cz + dz), out var list)) continue;
                            for (int q = 0; q < list.Count; q++)
                                if ((clusterPos[list[q]] - p).sqrMagnitude <= weld2) { found = list[q]; break; }
                        }
                if (found < 0)
                {
                    found = clusterPos.Count;
                    clusterPos.Add(p);
                    long key = CellKey(cx, cy, cz);
                    if (!grid.TryGetValue(key, out var list)) { list = new List<int>(2); grid[key] = list; }
                    list.Add(found);
                }
                cluster[v] = found;
            }

            // 2. face normals (RawTri adds 3 fresh vertices per triangle, so triangle = vertex / 3)
            int triCount = n / 3;
            var faceArea = new Vector3[triCount];
            var faceUnit = new Vector3[triCount];
            for (int t = 0; t < triCount; t++)
            {
                Vector3 a = _verts[t * 3], b = _verts[t * 3 + 1], c = _verts[t * 3 + 2];
                faceArea[t] = Vector3.Cross(b - a, c - a);
                faceUnit[t] = _normals[t * 3];
            }

            // 3. cluster -> member vertices (CSR)
            int clusters = clusterPos.Count;
            var start = new int[clusters + 1];
            for (int v = 0; v < n; v++) start[cluster[v] + 1]++;
            for (int c = 0; c < clusters; c++) start[c + 1] += start[c];
            var fill = new int[clusters];
            var members = new int[n];
            for (int v = 0; v < n; v++) { int c = cluster[v]; members[start[c] + fill[c]++] = v; }

            // 4. per-corner smooth normal, dedupe per (sub-mesh, cluster, normal)
            var outVerts = new List<Vector3>(n / 2 + 8);
            var outNormals = new List<Vector3>(n / 2 + 8);
            var outNext = new List<int>(n / 2 + 8);
            var outSub = new List<int>(n / 2 + 8);
            var head = new int[clusters];
            for (int c = 0; c < clusters; c++) head[c] = -1;
            var subTris = new List<int>[_palette.Count];
            for (int s = 0; s < _palette.Count; s++)
            {
                var src = _tris[s];
                var dst = new List<int>(src.Count);
                subTris[s] = dst;
                for (int q = 0; q < src.Count; q++)
                {
                    int v = src[q];
                    int t = v / 3, c = cluster[v];
                    Vector3 fu = faceUnit[t];
                    Vector3 sum = Vector3.zero;
                    for (int m = start[c]; m < start[c + 1]; m++)
                    {
                        int t2 = members[m] / 3;
                        if (Vector3.Dot(faceUnit[t2], fu) >= cosCrease) sum += faceArea[t2];
                    }
                    Vector3 nrm = sum.sqrMagnitude > 1e-24f ? sum.normalized : fu;
                    int found = -1;
                    for (int o = head[c]; o >= 0; o = outNext[o])
                        if (outSub[o] == s && Vector3.Dot(outNormals[o], nrm) > 0.9999f) { found = o; break; }
                    if (found < 0)
                    {
                        found = outVerts.Count;
                        outVerts.Add(clusterPos[c]);
                        outNormals.Add(nrm);
                        outSub.Add(s);
                        outNext.Add(head[c]);
                        head[c] = found;
                    }
                    dst.Add(found);
                }
            }

            var mesh = new Mesh { name = name };
            if (outVerts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(outVerts);
            mesh.SetNormals(outNormals);
            mesh.subMeshCount = _palette.Count;
            var mats = new Material[_palette.Count];
            for (int i = 0; i < _palette.Count; i++)
            {
                mesh.SetTriangles(subTris[i], i, false);
                mats[i] = MaterialFactory.GetLit(_palette[i].Color, _palette[i].Smooth, _palette[i].Emission);
            }
            mesh.RecalculateBounds();
            return new AssetMesh { Mesh = mesh, Materials = mats };
        }

        public AssetMesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_verts);
            mesh.SetNormals(_normals);
            mesh.subMeshCount = _palette.Count;
            var mats = new Material[_palette.Count];
            for (int i = 0; i < _palette.Count; i++)
            {
                mesh.SetTriangles(_tris[i], i, false);
                mats[i] = MaterialFactory.GetLit(_palette[i].Color, _palette[i].Smooth, _palette[i].Emission);
            }
            mesh.RecalculateBounds();
            return new AssetMesh { Mesh = mesh, Materials = mats };
        }
    }
}

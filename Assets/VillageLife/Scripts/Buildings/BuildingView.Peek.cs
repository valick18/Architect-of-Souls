using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VillageLife.Buildings
{
    /// <summary>
    /// «Зазирнути всередину» (see HousePeek): while the god looks into this building the model mesh is swapped for a
    /// cut-away copy: every triangle is clipped at HousePeek.CutHeight (roof, gables, chimney and the upper walls go),
    /// horizontal faces inside the walls above the floor are dropped (solid wall blocks become hollow), and the rest
    /// is drawn from both sides so the inner faces of the walls show. Child renderers above the cut (sails, smoke,
    /// goods on the roof) are switched off. Everything is restored when the peek ends; the cut meshes are cached per
    /// source mesh (every model is shared by many buildings).
    /// </summary>
    public sealed partial class BuildingView
    {
        static readonly Dictionary<Mesh, Mesh> PeekMeshes = new Dictionary<Mesh, Mesh>();

        bool _peekOn;
        MeshFilter _peekFilter;
        MeshRenderer _peekRenderer;
        Mesh _peekOriginal, _peekMesh;
        bool _peekRendererWasOn;
        readonly List<Renderer> _peekHidden = new List<Renderer>();

        /// <summary>True while the roof and the upper walls are cut away (HousePeek).</summary>
        public bool PeekShown => _peekOn;

        void UpdatePeek()
        {
            // the model was replaced (new level, fire, rebuild): the old one is gone together with its state
            if (_peekOn && (_peekFilter == null || _model == null || _peekFilter.gameObject != _model)) ForgetPeek();
            bool want = Data != null && HousePeek.IsPeeking(Data.Id) && _model != null && _frame == null && _partial == null &&
                        _placing == null && HousePeek.CanPeek(Data);
            if (want == _peekOn) return;
            if (want) ApplyPeek();
            else RestorePeek();
        }

        void ApplyPeek()
        {
            var mf = _model.GetComponent<MeshFilter>();
            if (mf == null) return;
            _peekFilter = mf;
            _peekRenderer = _model.GetComponent<MeshRenderer>();
            _peekOriginal = mf.sharedMesh;
            FoundationOf(Data.Type, Mathf.Max(1, Data.Level), out float hx, out float hz, out bool round, out _);
            _peekMesh = PeekMeshFor(_peekOriginal, hx, hz, round);
            _peekRendererWasOn = _peekRenderer != null && _peekRenderer.enabled;
            if (_peekMesh != null) mf.sharedMesh = _peekMesh;
            else if (_peekRenderer != null) _peekRenderer.enabled = false;   // mesh not readable: the whole model goes

            _peekHidden.Clear();
            var t = _model.transform;
            var all = _model.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null || r == _peekRenderer || !r.enabled) continue;
                float h = Vector3.Dot(r.bounds.center - t.position, t.up);
                if (h <= HousePeek.CutHeight) continue;
                r.enabled = false;
                _peekHidden.Add(r);
            }
            _peekOn = true;
        }

        void RestorePeek()
        {
            // only our own mesh is put back: the construction code may already have set its partial mesh
            if (_peekFilter != null && _peekMesh != null && _peekFilter.sharedMesh == _peekMesh) _peekFilter.sharedMesh = _peekOriginal;
            if (_peekMesh == null && _peekRenderer != null) _peekRenderer.enabled = _peekRendererWasOn;
            for (int i = 0; i < _peekHidden.Count; i++)
                if (_peekHidden[i] != null) _peekHidden[i].enabled = true;
            ForgetPeek();
        }

        void ForgetPeek()
        {
            _peekOn = false;
            _peekFilter = null;
            _peekRenderer = null;
            _peekOriginal = null;
            _peekMesh = null;
            _peekHidden.Clear();
        }

        static Mesh PeekMeshFor(Mesh src, float hx, float hz, bool round)
        {
            if (src == null) return null;
            if (PeekMeshes.TryGetValue(src, out var cached) && cached != null) return cached;
            if (!src.isReadable) return null;
            var m = BuildPeekMesh(src, HousePeek.CutHeight, hx, hz, round);
            PeekMeshes[src] = m;
            return m;
        }

        static Mesh BuildPeekMesh(Mesh src, float cut, float hx, float hz, bool round)
        {
            var verts = src.vertices;
            var norms = src.normals;
            bool hasNormals = norms != null && norms.Length == verts.Length;
            int subs = src.subMeshCount;
            var outV = new List<Vector3>(verts.Length * 2);
            var outN = new List<Vector3>(verts.Length * 2);
            var outT = new List<int>[subs];
            var p = new Vector3[3];
            var n = new Vector3[3];
            var cp = new Vector3[6];
            var cn = new Vector3[6];
            for (int s = 0; s < subs; s++)
            {
                var list = new List<int>();
                outT[s] = list;
                if (src.GetTopology(s) != MeshTopology.Triangles) continue;
                int[] tris = src.GetTriangles(s);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int ia = tris[i], ib = tris[i + 1], ic = tris[i + 2];
                    p[0] = verts[ia]; p[1] = verts[ib]; p[2] = verts[ic];
                    if (p[0].y > cut && p[1].y > cut && p[2].y > cut) continue;
                    Vector3 g = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
                    if (g.sqrMagnitude < 1e-14f) continue;
                    g.Normalize();
                    if (hasNormals) { n[0] = norms[ia]; n[1] = norms[ib]; n[2] = norms[ic]; }
                    else n[0] = n[1] = n[2] = g;
                    if (Mathf.Abs(g.y) > 0.85f)
                    {
                        // a cap (wall block top, inner box lid, ceiling): dropped above the floor inside the walls
                        Vector3 c = (p[0] + p[1] + p[2]) / 3f;
                        if (c.y > HousePeek.FloorKeepHeight && Inside(c, hx, hz, round)) continue;
                    }
                    int count = ClipBelow(p, n, 3, cut, cp, cn);
                    for (int k = 1; k + 1 < count; k++) AddTwoSided(outV, outN, list, cp[0], cp[k], cp[k + 1], cn[0], cn[k], cn[k + 1]);
                }
            }
            var mesh = new Mesh { name = src.name + "_Peek" };
            if (outV.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(outV);
            mesh.SetNormals(outN);
            mesh.subMeshCount = subs;
            for (int s = 0; s < subs; s++) mesh.SetTriangles(outT[s], s, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Inside the walls of the foundation shape (with a small margin for the wall thickness).</summary>
        static bool Inside(Vector3 c, float hx, float hz, bool round)
        {
            float m = 0.25f;
            if (round) return c.x * c.x + c.z * c.z < (hx + m) * (hx + m);
            return Mathf.Abs(c.x) < hx + m && Mathf.Abs(c.z) < hz + m;
        }

        /// <summary>Sutherland-Hodgman: keeps the part of the polygon at or below y = cut (normals interpolated).</summary>
        static int ClipBelow(Vector3[] p, Vector3[] n, int count, float cut, Vector3[] outP, Vector3[] outN)
        {
            int m = 0;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                Vector3 a = p[i], b = p[j];
                bool ina = a.y <= cut, inb = b.y <= cut;
                if (ina && m < outP.Length) { outP[m] = a; outN[m] = n[i]; m++; }
                if (ina != inb && m < outP.Length)
                {
                    float t = (cut - a.y) / (b.y - a.y);
                    outP[m] = Vector3.Lerp(a, b, t);
                    Vector3 nn = Vector3.Lerp(n[i], n[j], t);
                    outN[m] = nn.sqrMagnitude > 1e-12f ? nn.normalized : n[i];
                    m++;
                }
            }
            return m;
        }

        static void AddTwoSided(List<Vector3> v, List<Vector3> nrm, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            nrm.Add(na); nrm.Add(nb); nrm.Add(nc);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            // back face: the inner side of the walls is seen from above once the roof is off
            int j = v.Count;
            v.Add(a); v.Add(c); v.Add(b);
            nrm.Add(-na); nrm.Add(-nc); nrm.Add(-nb);
            tris.Add(j); tris.Add(j + 1); tris.Add(j + 2);
        }
    }
}

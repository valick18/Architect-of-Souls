using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 21: the water of lakes in the hills and of rivers. Every lake edit (TerrainEdit.KindLake) gets a
    /// curved disc of water at its level; the banks (higher ground) hide the disc beyond the shore, so the water
    /// shows exactly where the ground lies below the level. All discs are one mesh with the ocean's material,
    /// rebuilt whenever the terrain changes (edits, loading a save).
    /// </summary>
    public sealed class LakeWater : MonoBehaviour
    {
        Planet _planet;
        MeshFilter _mf;
        Mesh _mesh;
        int _builtVersion = int.MinValue;   // Stage 29: the lakes are rebuilt only when they changed
        readonly List<TerrainEdit> _lakes = new List<TerrainEdit>();

        public void Init(Planet planet)
        {
            _planet = planet;
            var go = new GameObject("LakeWater");
            go.transform.SetParent(planet.transform, false);
            _mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialFactory.Water();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            planet.TerrainChanged += (c, r) => { if (_planet != null && _planet.Data != null && _planet.Data.Store.LakeVersion != _builtVersion) Rebuild(); };
            Rebuild();
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        public void Rebuild()
        {
            if (_planet == null || _planet.Data == null) return;
            _planet.Data.CollectLakes(_lakes);   // Stage 29: committed and pending lakes
            _builtVersion = _planet.Data.Store.LakeVersion;
            var edits = _lakes;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var normals = new List<Vector3>();
            float R = _planet.Data.Radius;
            if (edits != null)
                for (int i = 0; i < edits.Count; i++)
                {
                    var e = edits[i];
                    if (e == null || e.Kind != TerrainEdit.KindLake || e.Amount <= 0.05f) continue;
                    AddDisc(e, R, verts, normals, tris);
                }
            if (_mesh == null) { _mesh = new Mesh { name = "LakeWater", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; }
            _mesh.Clear();
            int tc = tris.Count;
            for (int i = 0; i < tc; i += 3) { tris.Add(tris[i]); tris.Add(tris[i + 2]); tris.Add(tris[i + 1]); }   // seen from both sides
            _mesh.SetVertices(verts);
            _mesh.SetNormals(normals);
            _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateBounds();
            _mf.sharedMesh = _mesh;
        }

        static void AddDisc(TerrainEdit e, float R, List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            Vector3 c = e.Center.normalized;
            SphericalMath.TangentBasis(c, out var t1, out var t2);
            int rings = e.Radius > 10f ? 10 : 3, segs = e.Radius > 10f ? 40 : 12;
            float rad = R + e.Amount + 0.03f;
            int start = verts.Count;
            verts.Add(c * rad);
            normals.Add(c);
            for (int r = 1; r <= rings; r++)
            {
                float dist = e.Radius * r / rings;
                for (int s = 0; s < segs; s++)
                {
                    float a = s * Mathf.PI * 2f / segs;
                    Vector3 d = SphericalMath.Rotate(c, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / R);
                    verts.Add(d * rad);
                    normals.Add(d);
                }
            }
            // centre fan
            for (int s = 0; s < segs; s++)
            {
                int a = start + 1 + s, b = start + 1 + (s + 1) % segs;
                tris.Add(start); tris.Add(b); tris.Add(a);
            }
            for (int r = 1; r < rings; r++)
            {
                int inner = start + 1 + (r - 1) * segs, outer = start + 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int s1 = (s + 1) % segs;
                    tris.Add(inner + s); tris.Add(inner + s1); tris.Add(outer + s);
                    tris.Add(inner + s1); tris.Add(outer + s1); tris.Add(outer + s);
                }
            }
        }
    }
}

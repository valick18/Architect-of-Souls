using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 17: building a house piece by piece. A generated model is split into its pieces (every log, plank,
    /// stone, post or roof sheet the MeshBuilder added: consecutive triangles of one colour that touch each other).
    /// Pieces are ordered the way a builder would lay them: from the ground up in courses, going round the house
    /// inside each course. MeshUpTo(n) gives the model with only the first n pieces; PieceMesh(i) gives one piece
    /// centred on itself so it can be animated while it is put in place.
    /// </summary>
    public sealed class ConstructionMesh
    {
        struct Piece
        {
            public int Sub;
            public int Start, Count;   // index into the submesh triangle list (in indices)
            public Vector3 Center;
            public float MinY;
        }

        static readonly Dictionary<Mesh, ConstructionMesh> Cache = new Dictionary<Mesh, ConstructionMesh>();

        readonly Mesh _source;
        readonly Vector3[] _verts;
        readonly Vector3[] _normals;
        readonly int[][] _subTris;
        readonly List<Piece> _pieces = new List<Piece>();
        public int PieceCount => _pieces.Count;
        public float Top { get; private set; }
        public float Bottom { get; private set; }

        public static ConstructionMesh For(AssetMesh model)
        {
            if (model == null || model.Mesh == null) return null;
            if (Cache.TryGetValue(model.Mesh, out var c) && c != null) return c;
            if (!model.Mesh.isReadable) return null;
            c = new ConstructionMesh(model.Mesh);
            Cache[model.Mesh] = c;
            return c;
        }

        static Vector3Int Key(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 500f), Mathf.RoundToInt(v.y * 500f), Mathf.RoundToInt(v.z * 500f));

        ConstructionMesh(Mesh mesh)
        {
            _source = mesh;
            _verts = mesh.vertices;
            _normals = mesh.normals;
            _subTris = new int[mesh.subMeshCount][];
            Top = float.MinValue;
            Bottom = float.MaxValue;
            var keys = new HashSet<Vector3Int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var tris = mesh.GetTriangles(sub);
                _subTris[sub] = tris;
                int start = 0;
                keys.Clear();
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3Int a = Key(_verts[tris[t]]), b = Key(_verts[tris[t + 1]]), c = Key(_verts[tris[t + 2]]);
                    bool touches = keys.Count == 0 || keys.Contains(a) || keys.Contains(b) || keys.Contains(c);
                    // Pieces stay small enough to read as single logs / stones (a long run of touching faces is split)
                    if (!touches || t - start >= 3 * 48)
                    {
                        AddPiece(sub, start, t - start);
                        start = t;
                        keys.Clear();
                    }
                    keys.Add(a); keys.Add(b); keys.Add(c);
                }
                if (tris.Length - start >= 3) AddPiece(sub, start, tris.Length - start);
            }
            // From the ground up in courses of 0.35 units, round the house inside each course.
            _pieces.Sort((p, q) =>
            {
                int cp = Mathf.FloorToInt(p.MinY / 0.35f), cq = Mathf.FloorToInt(q.MinY / 0.35f);
                if (cp != cq) return cp.CompareTo(cq);
                float ap = Mathf.Atan2(p.Center.z, p.Center.x), aq = Mathf.Atan2(q.Center.z, q.Center.x);
                return ap.CompareTo(aq);
            });
        }

        void AddPiece(int sub, int start, int count)
        {
            if (count < 3) return;
            var tris = _subTris[sub];
            Vector3 sum = Vector3.zero;
            float minY = float.MaxValue;
            for (int i = start; i < start + count; i++)
            {
                Vector3 v = _verts[tris[i]];
                sum += v;
                if (v.y < minY) minY = v.y;
                if (v.y > Top) Top = v.y;
                if (v.y < Bottom) Bottom = v.y;
            }
            _pieces.Add(new Piece { Sub = sub, Start = start, Count = count, Center = sum / count, MinY = minY });
        }

        /// <summary>A new mesh holding the first n pieces (same submesh layout as the model, so its materials fit).</summary>
        public Mesh MeshUpTo(int n)
        {
            n = Mathf.Clamp(n, 0, _pieces.Count);
            var lists = new List<int>[_subTris.Length];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
            for (int i = 0; i < n; i++)
            {
                var p = _pieces[i];
                var tris = _subTris[p.Sub];
                for (int k = p.Start; k < p.Start + p.Count; k++) lists[p.Sub].Add(tris[k]);
            }
            var mesh = new Mesh { name = _source.name + "_Build" + n };
            if (_verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = _verts;
            if (_normals != null && _normals.Length == _verts.Length) mesh.normals = _normals;
            mesh.subMeshCount = _subTris.Length;
            for (int i = 0; i < lists.Length; i++) mesh.SetTriangles(lists[i], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>One piece as its own mesh, vertices relative to the piece centre. sub = its colour (material index).</summary>
        public Mesh PieceMesh(int index, out Vector3 center, out int sub)
        {
            center = Vector3.zero;
            sub = 0;
            if (index < 0 || index >= _pieces.Count) return null;
            var p = _pieces[index];
            center = p.Center;
            sub = p.Sub;
            var tris = _subTris[p.Sub];
            var v = new List<Vector3>(p.Count);
            var nrm = new List<Vector3>(p.Count);
            var idx = new List<int>(p.Count);
            bool hasN = _normals != null && _normals.Length == _verts.Length;
            for (int k = 0; k < p.Count; k++)
            {
                int src = tris[p.Start + k];
                v.Add(_verts[src] - p.Center);
                nrm.Add(hasN ? _normals[src] : Vector3.up);
                idx.Add(k);
            }
            var mesh = new Mesh { name = "Piece" };
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            mesh.SetTriangles(idx, 0, true);
            return mesh;
        }

        /// <summary>Height (model space) of the top of the n-th piece: where the scaffold plank goes.</summary>
        public float HeightAt(int n)
        {
            if (_pieces.Count == 0) return 0f;
            n = Mathf.Clamp(n, 1, _pieces.Count);
            return _pieces[n - 1].Center.y;
        }
    }
}

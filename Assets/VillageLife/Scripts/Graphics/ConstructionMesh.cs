using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 17: building a house piece by piece. A generated model is split into its pieces (every log, plank,
    /// stone, post or roof sheet the MeshBuilder added: consecutive triangles of one colour that touch each other).
    /// Pieces are ordered the way a builder would lay them: from the ground up in courses, going round the house
    /// inside each course. Fix pack: a piece is laid only when it rests on something already standing (it touches the
    /// ground or a laid piece), so upper parts never appear before the base that carries them and nothing hangs in the air. MeshUpTo(n) gives the model with only the first n pieces; PieceMesh(i) gives one piece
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
            public Vector3 Min, Max;   // bounds (model space)
        }

        const float Course = 0.35f;     // height of one course of logs / stones
        const float TouchGap = 0.06f;   // pieces closer than this rest on each other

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
            OrderBySupport();
        }

        /// <summary>
        /// Fix pack: building order with support. Start with the pieces on the ground; every next piece is the lowest
        /// (by course, then by its centre height, then round the house) among those that touch the ground or a piece
        /// already laid. So a roof waits for the walls under it, a beam for its posts, a cap for its tower.
        /// </summary>
        void OrderBySupport()
        {
            int n = _pieces.Count;
            if (n < 2) return;
            var adj = new List<int>[n];
            for (int i = 0; i < n; i++) adj[i] = new List<int>();
            for (int i = 0; i < n; i++)
            {
                var a = _pieces[i];
                for (int j = i + 1; j < n; j++)
                {
                    var b = _pieces[j];
                    if (a.Max.x + TouchGap < b.Min.x || b.Max.x + TouchGap < a.Min.x ||
                        a.Max.y + TouchGap < b.Min.y || b.Max.y + TouchGap < a.Min.y ||
                        a.Max.z + TouchGap < b.Min.z || b.Max.z + TouchGap < a.Min.z) continue;
                    adj[i].Add(j);
                    adj[j].Add(i);
                }
            }
            float ground = Bottom + 0.15f;
            var placed = new bool[n];
            var queued = new bool[n];
            var frontier = new List<int>();
            for (int i = 0; i < n; i++)
                if (_pieces[i].MinY <= ground) { frontier.Add(i); queued[i] = true; }
            var order = new List<Piece>(n);
            while (order.Count < n)
            {
                if (frontier.Count == 0)
                {
                    // a part that touches nothing (a separate ornament): the lowest one left comes next
                    int lo = -1;
                    for (int i = 0; i < n; i++) if (!placed[i] && (lo < 0 || Before(_pieces[i], _pieces[lo]))) lo = i;
                    frontier.Add(lo);
                    queued[lo] = true;
                }
                int bi = 0;
                for (int k = 1; k < frontier.Count; k++) if (Before(_pieces[frontier[k]], _pieces[frontier[bi]])) bi = k;
                int b = frontier[bi];
                frontier[bi] = frontier[frontier.Count - 1];
                frontier.RemoveAt(frontier.Count - 1);
                placed[b] = true;
                order.Add(_pieces[b]);
                foreach (int j in adj[b]) if (!placed[j] && !queued[j]) { queued[j] = true; frontier.Add(j); }
            }
            _pieces.Clear();
            _pieces.AddRange(order);
        }

        static bool Before(Piece p, Piece q)
        {
            int cp = Mathf.FloorToInt(p.MinY / Course), cq = Mathf.FloorToInt(q.MinY / Course);
            if (cp != cq) return cp < cq;
            int hp = Mathf.FloorToInt(p.Center.y / Course), hq = Mathf.FloorToInt(q.Center.y / Course);
            if (hp != hq) return hp < hq;
            return Mathf.Atan2(p.Center.z, p.Center.x) < Mathf.Atan2(q.Center.z, q.Center.x);
        }

        void AddPiece(int sub, int start, int count)
        {
            if (count < 3) return;
            var tris = _subTris[sub];
            Vector3 sum = Vector3.zero;
            float minY = float.MaxValue;
            Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), mx = -mn;
            for (int i = start; i < start + count; i++)
            {
                Vector3 v = _verts[tris[i]];
                sum += v;
                mn = Vector3.Min(mn, v);
                mx = Vector3.Max(mx, v);
                if (v.y < minY) minY = v.y;
                if (v.y > Top) Top = v.y;
                if (v.y < Bottom) Bottom = v.y;
            }
            _pieces.Add(new Piece { Sub = sub, Start = start, Count = count, Center = sum / count, MinY = minY, Min = mn, Max = mx });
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

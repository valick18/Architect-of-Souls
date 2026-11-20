using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 29: the saved state of the relief, kept PER AREA instead of as one endless list of brush strokes.
    ///
    /// Why: every stroke of «Розширити плато», every levelled village and every river point was one more TerrainEdit
    /// in a single list, and every terrain query (each vertex of a rebuilt chunk, every IsWater of the path finder)
    /// walked the WHOLE list. Rebuilds grew slower with every stroke and the list was capped at 3000 entries
    /// (PlanetEdits.MaxEdits): after that the planet refused all changes.
    ///
    /// How: the planet surface is cut into small tiles of an equal-angle cube-sphere grid (6 faces x 120 x 120 tiles,
    /// a tile is ~7.9 x 7.9 units, 32 x 32 cells of ~0.25 units). A query looks up its one tile, so its cost no longer
    /// depends on how much the planet was edited elsewhere.
    /// - Each tile keeps the edits that reach it, in the order they were made, and evaluates them exactly as before
    ///   (PlanetEdits.ApplyHeight / Sum / LakeLevel). Up to MaxOpsPerTile edits the result is bit-for-bit the old one.
    /// - A flatten edit whose flat top covers the whole tile makes its earlier height history irrelevant
    ///   (lerp(h, T, 1) = T): the history is replaced by that one level. Exact.
    /// - When a tile collects more than MaxOpsPerTile edits, its oldest MergeOps edits are merged into the tile's grid:
    ///   every grid point keeps the affine map h -> A*h + B that is the exact composition of those height / flatten
    ///   edits, and the summed temperature / moisture shift. Between grid points the maps are interpolated
    ///   (model check: below 0.07 units, only inside such heavily edited tiles; exact at the grid points).
    /// - Lakes (water levels) are kept as edits too (LakeWater draws them); a lake fully inside a higher one is dropped
    ///   (the water level there is the maximum of both, so nothing changes).
    /// Saved through TerrainTileRecord (SaveGame.TerrainTiles); old saves replay their list of edits into the store once.
    /// </summary>
    public sealed class TerrainTileStore
    {
        public const int TileCells = 32;
        public const int CellsPerFace = 3840;
        public const int TilesPerFace = CellsPerFace / TileCells;
        /// <summary>Edits a tile keeps exactly before its oldest ones are merged into its grid.</summary>
        public const int MaxOpsPerTile = 40;
        public const int MergeOps = 24;
        /// <summary>SaveGame.TerrainFormat written by this store (0 = the old plain list of edits).</summary>
        public const int SaveFormat = 2;

        const int Side = TileCells + 1;
        const float CellAngle = (Mathf.PI * 0.5f) / CellsPerFace;
        const int MaskHeight = 1, MaskTemperature = 2, MaskMoisture = 4;

        static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        static readonly Vector3[] FaceU = { Vector3.up, Vector3.forward, Vector3.forward, Vector3.right, Vector3.right, Vector3.up };
        static readonly Vector3[] FaceV = { Vector3.forward, Vector3.up, Vector3.right, Vector3.forward, Vector3.up, Vector3.right };
        static float[] s_tan;

        sealed class Tile
        {
            public int Face, X, Y;
            /// <summary>Merged height history per grid point (null: none, or the constant below).</summary>
            public float[] A, B;
            public bool HasConst;
            public float ConstA = 1f, ConstB;
            public float[] T, M;
            /// <summary>Height, flatten, temperature and moisture edits reaching the tile, oldest first (exact).</summary>
            public readonly List<TerrainEdit> Ops = new List<TerrainEdit>();
            public readonly List<TerrainEdit> Lakes = new List<TerrainEdit>();
            public bool Empty => A == null && !HasConst && T == null && M == null && Ops.Count == 0 && Lakes.Count == 0;
        }

        readonly Dictionary<int, Tile> _tiles = new Dictionary<int, Tile>();
        readonly List<TerrainEdit> _lakes = new List<TerrainEdit>();
        readonly HashSet<int> _scratch = new HashSet<int>();
        readonly List<int> _keys = new List<int>();
        static readonly Vector3[] s_points = new Vector3[Side * Side];

        /// <summary>Changes whenever the set of lakes changes (LakeWater rebuilds its water only then).</summary>
        public int LakeVersion { get; private set; }
        public int TileCount => _tiles.Count;
        public bool HasData => _tiles.Count > 0 || _lakes.Count > 0;
        public bool HasLakes => _lakes.Count > 0;
        public IReadOnlyList<TerrainEdit> Lakes => _lakes;

        /// <summary>Largest number of exact edits held by one tile (self-checks).</summary>
        public int MaxOpsInATile
        {
            get { int m = 0; foreach (var t in _tiles.Values) m = Mathf.Max(m, t.Ops.Count); return m; }
        }

        public void Clear()
        {
            _tiles.Clear();
            _lakes.Clear();
            LakeVersion++;
        }

        // ---------------------------------------------------------------- grid

        static float[] Tan
        {
            get
            {
                if (s_tan != null) return s_tan;
                var t = new float[CellsPerFace + 1];
                for (int i = 0; i <= CellsPerFace; i++) t[i] = (float)Math.Tan(-Math.PI * 0.25 + i * (Math.PI * 0.5 / CellsPerFace));
                s_tan = t;
                return t;
            }
        }

        static int Key(int face, int x, int y) => (face * TilesPerFace + x) * TilesPerFace + y;

        static int FaceOf(Vector3 d)
        {
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
            if (ax >= ay && ax >= az) return d.x > 0f ? 0 : 1;
            if (ay >= az) return d.y > 0f ? 2 : 3;
            return d.z > 0f ? 4 : 5;
        }

        static Vector3 GridDir(int face, int i, int j)
        {
            var tan = Tan;
            return (FaceN[face] + FaceU[face] * tan[i] + FaceV[face] * tan[j]).normalized;
        }

        /// <summary>Grid coordinates of a unit direction on its own cube face (0..CellsPerFace).</summary>
        static void Coords(Vector3 d, int face, out float fi, out float fj)
        {
            float major = Vector3.Dot(d, FaceN[face]);
            fi = (Mathf.Atan(Vector3.Dot(d, FaceU[face]) / major) + Mathf.PI * 0.25f) / CellAngle;
            fj = (Mathf.Atan(Vector3.Dot(d, FaceV[face]) / major) + Mathf.PI * 0.25f) / CellAngle;
        }

        bool Locate(Vector3 d, out Tile tile, out int idx, out float u, out float v)
        {
            int face = FaceOf(d);
            Coords(d, face, out float fi, out float fj);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(fi), 0, CellsPerFace - 1);
            int j0 = Mathf.Clamp(Mathf.FloorToInt(fj), 0, CellsPerFace - 1);
            int tx = i0 / TileCells, ty = j0 / TileCells;
            idx = (i0 - tx * TileCells) * Side + (j0 - ty * TileCells);
            u = Mathf.Clamp01(fi - i0);
            v = Mathf.Clamp01(fj - j0);
            return _tiles.TryGetValue(Key(face, tx, ty), out tile);
        }

        static float Bilinear(float[] g, int idx, float u, float v) =>
            g[idx] * (1f - u) * (1f - v) + g[idx + Side] * u * (1f - v) + g[idx + 1] * (1f - u) * v + g[idx + Side + 1] * u * v;

        // ---------------------------------------------------------------- queries

        /// <summary>Applies the edits of the tile under dir to h (order kept). False when no edit touches the point.</summary>
        public bool ApplyHeight(Vector3 unitDir, float planetRadius, ref float h)
        {
            if (_tiles.Count == 0 || !Locate(unitDir, out var t, out int idx, out float u, out float v)) return false;
            bool touched = false;
            if (t.A != null) { h = Bilinear(t.A, idx, u, v) * h + Bilinear(t.B, idx, u, v); touched = true; }
            else if (t.HasConst) { h = t.ConstA * h + t.ConstB; touched = true; }
            if (t.Ops.Count > 0 && PlanetEdits.ApplyHeight(t.Ops, unitDir, planetRadius, ref h)) touched = true;
            return touched;
        }

        public float Sum(int kind, Vector3 unitDir, float planetRadius)
        {
            if (_tiles.Count == 0 || !Locate(unitDir, out var t, out int idx, out float u, out float v)) return 0f;
            float s = 0f;
            var g = kind == TerrainEdit.KindTemperature ? t.T : kind == TerrainEdit.KindMoisture ? t.M : null;
            if (g != null) s += Bilinear(g, idx, u, v);
            if (t.Ops.Count > 0) s += PlanetEdits.Sum(t.Ops, kind, unitDir, planetRadius);
            return s;
        }

        /// <summary>The highest lake / river level covering dir (NegativeInfinity = none).</summary>
        public float LakeLevel(Vector3 unitDir, float planetRadius)
        {
            if (_lakes.Count == 0 || !Locate(unitDir, out var t, out _, out _, out _)) return float.NegativeInfinity;
            return t.Lakes.Count > 0 ? PlanetEdits.LakeLevel(t.Lakes, unitDir, planetRadius) : float.NegativeInfinity;
        }

        // ---------------------------------------------------------------- adding edits

        /// <summary>Adds one edit (made after every edit already stored).</summary>
        public void Add(TerrainEdit e, float planetRadius)
        {
            if (e == null) return;
            if (e.Kind == TerrainEdit.KindLake) { AddLake(e, planetRadius, true); return; }
            if (e.Kind != TerrainEdit.KindFlatten && e.Amount == 0f) return;   // no effect (the old evaluation skipped it too)
            CollectTiles(e.Center, e.Radius, planetRadius);
            float flat = e.Kind == TerrainEdit.KindFlatten ? FlatRadius(e) : 0f;
            for (int k = 0; k < _keys.Count; k++)
            {
                var t = GetOrCreate(_keys[k]);
                if (flat > 0f && Covers(t, e.Center.normalized, flat, planetRadius))
                {
                    // exact: whatever the ground was, it is now this level over the whole tile
                    t.Ops.RemoveAll(o => o.Kind == TerrainEdit.KindHeight || o.Kind == TerrainEdit.KindFlatten);
                    t.A = null; t.B = null;
                    t.HasConst = true; t.ConstA = 0f; t.ConstB = e.Amount;
                    continue;
                }
                t.Ops.Add(e);
                if (t.Ops.Count > MaxOpsPerTile) Merge(t, MergeOps, planetRadius);
            }
        }

        static float FlatRadius(TerrainEdit e)
        {
            float inner = e.Inner > 0.05f && e.Inner < 0.97f ? e.Inner : 0.55f;   // same rule as TerrainEdit.PlateauWeight
            return inner * e.Radius;
        }

        /// <summary>True when every corner of the tile lies on the flat top (the tile is a convex spherical quad).</summary>
        static bool Covers(Tile t, Vector3 c, float flatRadius, float planetRadius)
        {
            float lim = flatRadius / planetRadius - 1e-5f;   // chord distance, like TerrainEdit.Weight
            int i0 = t.X * TileCells, j0 = t.Y * TileCells;
            return (GridDir(t.Face, i0, j0) - c).magnitude < lim && (GridDir(t.Face, i0 + TileCells, j0) - c).magnitude < lim &&
                   (GridDir(t.Face, i0, j0 + TileCells) - c).magnitude < lim && (GridDir(t.Face, i0 + TileCells, j0 + TileCells) - c).magnitude < lim;
        }

        Tile GetOrCreate(int key)
        {
            if (_tiles.TryGetValue(key, out var t)) return t;
            int y = key % TilesPerFace, rest = key / TilesPerFace;
            t = new Tile { Face = rest / TilesPerFace, X = rest % TilesPerFace, Y = y };
            _tiles[key] = t;
            return t;
        }

        /// <summary>Merges the oldest n exact edits of the tile into its grid (exact at every grid point).</summary>
        void Merge(Tile t, int n, float planetRadius)
        {
            n = Mathf.Min(n, t.Ops.Count);
            if (n <= 0) return;
            int count = Side * Side;
            for (int i = 0; i < Side; i++)
                for (int j = 0; j < Side; j++) s_points[i * Side + j] = GridDir(t.Face, t.X * TileCells + i, t.Y * TileCells + j);
            for (int k = 0; k < n; k++)
            {
                var e = t.Ops[k];
                if (e.Kind == TerrainEdit.KindHeight || e.Kind == TerrainEdit.KindFlatten)
                {
                    if (t.A == null)
                    {
                        t.A = new float[count]; t.B = new float[count];
                        float a0 = t.HasConst ? t.ConstA : 1f, b0 = t.HasConst ? t.ConstB : 0f;
                        for (int p = 0; p < count; p++) { t.A[p] = a0; t.B[p] = b0; }
                        t.HasConst = false;
                    }
                    for (int p = 0; p < count; p++)
                    {
                        if (e.Kind == TerrainEdit.KindHeight)
                        {
                            float w = e.Weight(s_points[p], planetRadius);
                            if (w > 0f) t.B[p] += e.Amount * w;
                        }
                        else
                        {
                            float w = e.PlateauWeight(s_points[p], planetRadius);
                            if (w <= 0f) continue;
                            t.A[p] *= 1f - w;
                            t.B[p] = Mathf.Lerp(t.B[p], e.Amount, w);   // (1-w)*B + w*T, like Mathf.Lerp(h, T, w)
                        }
                    }
                }
                else
                {
                    bool temp = e.Kind == TerrainEdit.KindTemperature;
                    var g = temp ? t.T : t.M;
                    if (g == null) { g = new float[count]; if (temp) t.T = g; else t.M = g; }
                    for (int p = 0; p < count; p++)
                    {
                        float w = e.Weight(s_points[p], planetRadius);
                        if (w > 0f) g[p] += e.Amount * w;
                    }
                }
            }
            t.Ops.RemoveRange(0, n);
        }

        void AddLake(TerrainEdit e, float planetRadius, bool compact)
        {
            Vector3 c = e.Center.normalized;
            if (compact)
            {
                for (int i = 0; i < _lakes.Count; i++)   // already under a higher lake: the level there does not change
                {
                    var o = _lakes[i];
                    if (o.Amount >= e.Amount && (o.Center.normalized - c).magnitude * planetRadius + e.Radius <= o.Radius - 1e-3f) return;
                }
                for (int i = _lakes.Count - 1; i >= 0; i--)   // lower lakes inside this one are covered by it
                {
                    var o = _lakes[i];
                    if (o.Amount <= e.Amount && (o.Center.normalized - c).magnitude * planetRadius + o.Radius <= e.Radius - 1e-3f) RemoveLakeAt(i, planetRadius);
                }
            }
            _lakes.Add(e);
            CollectTiles(e.Center, e.Radius, planetRadius);
            for (int k = 0; k < _keys.Count; k++) GetOrCreate(_keys[k]).Lakes.Add(e);
            LakeVersion++;
        }

        void RemoveLakeAt(int index, float planetRadius)
        {
            var o = _lakes[index];
            _lakes.RemoveAt(index);
            CollectTiles(o.Center, o.Radius, planetRadius);
            for (int k = 0; k < _keys.Count; k++)
            {
                if (!_tiles.TryGetValue(_keys[k], out var t)) continue;
                t.Lakes.Remove(o);
                if (t.Empty) _tiles.Remove(_keys[k]);
            }
            LakeVersion++;
        }

        /// <summary>
        /// Every tile the cap (chord radius in world units) can reach, into _keys. Samples the cap every half tile,
        /// takes the tile of each sample on every cube face it is near (seams and corners) and its neighbours, then keeps
        /// the tiles whose circumcircle meets the cap (conservative: a tile too many costs nothing, one too few would).
        /// </summary>
        void CollectTiles(Vector3 center, float radius, float planetRadius)
        {
            _scratch.Clear();
            _keys.Clear();
            Vector3 c = center.normalized;
            SphericalMath.TangentBasis(c, out var t1, out var t2);
            float step = TileCells * CellAngle * planetRadius * 0.5f;
            float reach = radius + 0.5f;
            float margin = TileCells * CellAngle * 1.5f;
            int rings = Mathf.CeilToInt(reach / step);
            for (int r = 0; r <= rings; r++)
            {
                float rr = Mathf.Min(reach, r * step);
                int n = r == 0 ? 1 : Mathf.Max(6, Mathf.CeilToInt(2f * Mathf.PI * rr / step));
                float ang = rr / planetRadius;
                for (int m = 0; m < n; m++)
                {
                    float a = m * Mathf.PI * 2f / n;
                    Vector3 p = r == 0 ? c : (c * Mathf.Cos(ang) + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * Mathf.Sin(ang)).normalized;
                    for (int f = 0; f < 6; f++)
                    {
                        float major = Vector3.Dot(p, FaceN[f]);
                        if (major < 0.5f) continue;
                        float aa = Mathf.Atan(Vector3.Dot(p, FaceU[f]) / major), bb = Mathf.Atan(Vector3.Dot(p, FaceV[f]) / major);
                        if (Mathf.Abs(aa) > Mathf.PI * 0.25f + margin || Mathf.Abs(bb) > Mathf.PI * 0.25f + margin) continue;
                        int tx = Mathf.Clamp(Mathf.FloorToInt((aa + Mathf.PI * 0.25f) / CellAngle) / TileCells, 0, TilesPerFace - 1);
                        int ty = Mathf.Clamp(Mathf.FloorToInt((bb + Mathf.PI * 0.25f) / CellAngle) / TileCells, 0, TilesPerFace - 1);
                        for (int dx = -1; dx <= 1; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                int x = tx + dx, y = ty + dy;
                                if (x >= 0 && x < TilesPerFace && y >= 0 && y < TilesPerFace) _scratch.Add(Key(f, x, y));
                            }
                    }
                }
            }
            float cap = 2f * Mathf.Asin(Mathf.Min(1f, radius / (2f * planetRadius))) + 1e-4f;
            foreach (int key in _scratch)
            {
                int y = key % TilesPerFace, rest = key / TilesPerFace, x = rest % TilesPerFace, f = rest / TilesPerFace;
                int i0 = x * TileCells, j0 = y * TileCells;
                Vector3 mid = GridDir(f, i0 + TileCells / 2, j0 + TileCells / 2);
                float circ = Mathf.Max(Mathf.Max(SphericalMath.AngleRad(mid, GridDir(f, i0, j0)), SphericalMath.AngleRad(mid, GridDir(f, i0 + TileCells, j0))),
                                       Mathf.Max(SphericalMath.AngleRad(mid, GridDir(f, i0, j0 + TileCells)), SphericalMath.AngleRad(mid, GridDir(f, i0 + TileCells, j0 + TileCells))));
                if (SphericalMath.AngleRad(mid, c) <= cap + circ + 2e-3f) _keys.Add(key);   // Vector3.Angle is coarse for tiny angles: a wide margin
            }
        }

        // ---------------------------------------------------------------- saving

        /// <summary>Writes the store: every edit still kept exactly (and every lake) into edits, the tiles into tiles.</summary>
        public void Export(List<TerrainEdit> edits, List<TerrainTileRecord> tiles)
        {
            var index = new Dictionary<TerrainEdit, int>();
            int IndexOf(TerrainEdit e)
            {
                if (index.TryGetValue(e, out int i)) return i;
                i = edits.Count;
                edits.Add(e.Clone());
                index[e] = i;
                return i;
            }
            foreach (var l in _lakes) IndexOf(l);
            foreach (var t in _tiles.Values)
            {
                if (t.A == null && !t.HasConst && t.T == null && t.M == null && t.Ops.Count == 0) continue;   // lakes are re-indexed on load
                var rec = new TerrainTileRecord { Face = t.Face, X = t.X, Y = t.Y, Const = t.HasConst, ConstA = t.ConstA, ConstB = t.ConstB, Grid = EncodeGrid(t) };
                for (int i = 0; i < t.Ops.Count; i++) rec.Ops.Add(IndexOf(t.Ops[i]));
                tiles.Add(rec);
            }
        }

        /// <summary>Restores a store written by Export (edits: the saved list, cloned by the caller; null entries are skipped).</summary>
        public void Import(List<TerrainEdit> edits, List<TerrainTileRecord> tiles, float planetRadius)
        {
            Clear();
            if (edits != null)
                foreach (var e in edits)
                    if (e != null && e.Kind == TerrainEdit.KindLake) AddLake(e, planetRadius, false);
            if (tiles == null) return;
            foreach (var rec in tiles)
            {
                if (rec == null || rec.Face < 0 || rec.Face > 5 || rec.X < 0 || rec.X >= TilesPerFace || rec.Y < 0 || rec.Y >= TilesPerFace) continue;
                var t = GetOrCreate(Key(rec.Face, rec.X, rec.Y));
                t.HasConst = rec.Const;
                t.ConstA = rec.ConstA;
                t.ConstB = rec.ConstB;
                DecodeGrid(t, rec.Grid);
                if (rec.Ops == null || edits == null) continue;
                foreach (int i in rec.Ops)
                    if (i >= 0 && i < edits.Count && edits[i] != null && edits[i].Kind != TerrainEdit.KindLake) t.Ops.Add(edits[i]);
            }
        }

        static string EncodeGrid(Tile t)
        {
            int mask = (t.A != null ? MaskHeight : 0) | (t.T != null ? MaskTemperature : 0) | (t.M != null ? MaskMoisture : 0);
            if (mask == 0) return null;
            int count = Side * Side;
            int layers = (t.A != null ? 2 : 0) + (t.T != null ? 1 : 0) + (t.M != null ? 1 : 0);
            var bytes = new byte[4 + layers * count * 4];
            BitConverter.GetBytes(mask).CopyTo(bytes, 0);
            int at = 4;
            void Put(float[] g) { Buffer.BlockCopy(g, 0, bytes, at, count * 4); at += count * 4; }
            if (t.A != null) { Put(t.A); Put(t.B); }
            if (t.T != null) Put(t.T);
            if (t.M != null) Put(t.M);
            return Convert.ToBase64String(bytes);
        }

        static void DecodeGrid(Tile t, string grid)
        {
            if (string.IsNullOrEmpty(grid)) return;
            byte[] bytes;
            try { bytes = Convert.FromBase64String(grid); } catch (FormatException) { return; }
            if (bytes.Length < 4) return;
            int mask = BitConverter.ToInt32(bytes, 0);
            int count = Side * Side, at = 4;
            float[] Get()
            {
                if (at + count * 4 > bytes.Length) return null;
                var g = new float[count];
                Buffer.BlockCopy(bytes, at, g, 0, count * 4);
                at += count * 4;
                return g;
            }
            if ((mask & MaskHeight) != 0) { t.A = Get(); t.B = Get(); if (t.A == null || t.B == null) { t.A = null; t.B = null; } }
            if ((mask & MaskTemperature) != 0) t.T = Get();
            if ((mask & MaskMoisture) != 0) t.M = Get();
        }
    }

    /// <summary>Stage 29: one saved tile of the TerrainTileStore (JsonUtility).</summary>
    [Serializable]
    public sealed class TerrainTileRecord
    {
        public int Face, X, Y;
        public bool Const;
        public float ConstA = 1f, ConstB;
        /// <summary>Base64: int layer mask, then the float grids (A and B, temperature, moisture) of 33 x 33 points.</summary>
        public string Grid;
        /// <summary>Indices into SaveGame.TerrainEdits of the edits this tile keeps exactly, oldest first.</summary>
        public List<int> Ops = new List<int>();
    }
}

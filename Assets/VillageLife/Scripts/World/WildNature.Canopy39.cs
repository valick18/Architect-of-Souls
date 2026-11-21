using System.Collections.Generic;
using UnityEngine;
using VillageLife.Graphics;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 39 (owner: «щоб іншу природу теж було видно в деталях на планеті, і гра не глючила»): the CANOPY layer.
    ///
    /// Why the planet looked bare and why it was slow:
    /// - the wild nature had about one tree per 75 square units (20 trees in a 40 x 40 cell), far too thin to read as a
    ///   forest from the region view or from orbit;
    /// - every object was put on the ground with 4 physics raycasts, so a cell took ~1.5 ms and the visible side of the
    ///   planet (1 700 cells) filled in over half a minute, nearest to the camera first;
    /// - every frame every far tree got a new matrix (its size grows with distance): tens of thousands of matrix
    ///   products per frame from orbit.
    ///
    /// Now the planet has two layers:
    /// - NEAR (up to NearLimit39 = 450 units): the detailed WildNature cells, single trees with shadows, grass, flowers,
    ///   pebbles. Beyond 450 they are neither generated nor drawn any more.
    /// - CANOPY (every distance, the whole planet): dense groves made of CLUMPS, one instanced mesh holding 4-6 low-poly
    ///   trees (broadleaf, pine, snowy pine) or 3-5 boulders. Forests are near-continuous, meadows get groves (a
    ///   low-frequency patch noise), forest edges thin out with moisture, mountains get boulders and pines on their
    ///   lower slopes, cliffs stay bare rock.
    ///   * No physics: the exact height of the rendered terrain mesh is computed from the same icosahedron grid the
    ///     chunks are built from (SurfaceHeight39, vertex heights cached), so nothing floats or sinks and a cell costs
    ///     a fraction of a millisecond. While much of the visible side is missing and the frame is fast the budget rises.
    ///   * Matrices are cached per cell for a quantised size step (10 % steps), at most 300 cells rescaled per frame.
    ///   * Instances are sorted by mesh, so the per-frame work is a plain copy into the instanced batches.
    ///   * Beyond LiteDist39 a lighter version of each clump (octahedron crowns, no trunks) is drawn.
    ///   * Shadows only near the camera; frustum and horizon culling as for the wild nature.
    ///   * Same exclusions as the wild nature: villages (their own nature, drawn from afar by Stage 38), meteor
    ///     clearings, walkways, water, lakes.
    ///   * Density: PlayerPrefs "VL_CanopyDensity39" (0.4 .. 1.6, default 1; 0.6 on weak GPUs), SetCanopyDensity39.
    /// </summary>
    public sealed partial class WildNature
    {
        public const float NearLimit39 = 450f;
        const float LiteDist39 = 900f, BoostStep39 = 1.1f;
        const int MaxRescalePerFrame39 = 300;
        const double CanopyBudgetMs39 = 1.5, CanopyFastBudgetMs39 = 5.0;

        public static float CanopyDensity39 = 1f;

        sealed class Canopy39
        {
            public int[] Proto;
            public Matrix4x4[] Base, Scaled;
            public float[] Grow;
            public int Step = int.MinValue;
            public Bounds Bounds;
            public bool HasBounds, Dirty;
            public int Band;
        }

        Canopy39[] _canopy39;
        int[] _liteOf39;
        readonly int[] _cBroad39 = new int[4], _cPine39 = new int[4], _cSnowPine39 = new int[2], _cRock39 = new int[2], _cSand39 = new int[1];
        readonly List<KeyValuePair<float, int>> _canopyQueue39 = new List<KeyValuePair<float, int>>();
        readonly List<int> _sortScratch39 = new List<int>();
        int _rescaled39, _canopyMissing39;
        public int CanopyCells39 { get; private set; }
        public int CanopyDrawn39 { get; private set; }

        // ------------------------------------------------------------------ set-up

        void InitCanopy39()
        {
            float saved = PlayerPrefs.GetFloat("VL_CanopyDensity39", -1f);
            CanopyDensity39 = saved > 0f ? Mathf.Clamp(saved, 0.4f, 1.6f)
                            : (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 1500 ? 0.6f : 1f);
            _canopy39 = new Canopy39[_cellDir.Length];
            for (int v = 0; v < 4; v++)
            {
                _cBroad39[v] = AddProto(false, true, true, BroadClump39(v, false));
                _cPine39[v] = AddProto(false, true, true, PineClump39(v, false, false));
            }
            for (int v = 0; v < 2; v++)
            {
                _cSnowPine39[v] = AddProto(false, true, true, PineClump39(v, true, false));
                _cRock39[v] = AddProto(false, false, false, RockClump39(v, false, false));
            }
            _cSand39[0] = AddProto(false, false, false, RockClump39(0, true, false));
            var lite = new Dictionary<int, int>();
            for (int v = 0; v < 4; v++)
            {
                lite[_cBroad39[v]] = AddProto(false, true, true, BroadClump39(v, true));
                lite[_cPine39[v]] = AddProto(false, true, true, PineClump39(v, false, true));
            }
            for (int v = 0; v < 2; v++)
            {
                lite[_cSnowPine39[v]] = AddProto(false, true, true, PineClump39(v, true, true));
                lite[_cRock39[v]] = AddProto(false, false, false, RockClump39(v, false, true));
            }
            lite[_cSand39[0]] = AddProto(false, false, false, RockClump39(0, true, true));
            _liteOf39 = new int[_protos.Count];
            for (int i = 0; i < _liteOf39.Length; i++) _liteOf39[i] = i;
            foreach (var kv in lite) _liteOf39[kv.Key] = kv.Value;
            BuildSurface39();
        }

        static readonly Color[] LeafA39 = { new Color(0.34f, 0.64f, 0.22f), new Color(0.44f, 0.72f, 0.25f), new Color(0.28f, 0.56f, 0.22f), new Color(0.40f, 0.66f, 0.20f) };
        static readonly Color[] LeafB39 = { new Color(0.25f, 0.52f, 0.19f), new Color(0.33f, 0.60f, 0.21f), new Color(0.21f, 0.46f, 0.20f), new Color(0.30f, 0.55f, 0.18f) };
        static readonly Color PineA39 = new Color(0.15f, 0.42f, 0.26f), PineB39 = new Color(0.11f, 0.34f, 0.22f);
        static readonly Color Bark39 = new Color(0.36f, 0.24f, 0.15f), Snow39 = new Color(0.93f, 0.95f, 0.99f);
        static readonly Color RockA39 = new Color(0.55f, 0.53f, 0.50f), RockB39 = new Color(0.45f, 0.43f, 0.41f);
        static readonly Color SandA39 = new Color(0.78f, 0.67f, 0.48f), SandB39 = new Color(0.66f, 0.55f, 0.38f);

        /// <summary>Spots of a clump: the first near the middle, the others on a ring (local XZ, units).</summary>
        static Vector3[] ClumpSpots39(System.Random rng, int count, float ring0, float ring1)
        {
            var p = new Vector3[count];
            float a0 = (float)rng.NextDouble() * Mathf.PI * 2f;
            for (int k = 0; k < count; k++)
            {
                if (k == 0) { p[k] = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.6f, 0f, ((float)rng.NextDouble() - 0.5f) * 0.6f); continue; }
                float a = a0 + k * Mathf.PI * 2f / (count - 1) + ((float)rng.NextDouble() - 0.5f) * 0.6f;
                float r = Mathf.Lerp(ring0, ring1, (float)rng.NextDouble());
                p[k] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            return p;
        }

        static AssetMesh BroadClump39(int v, bool lite)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(7100 + v * 31);
            int a = b.Col(LeafA39[v]), c = b.Col(LeafB39[v]), bark = b.Col(Bark39);
            var spots = ClumpSpots39(rng, 4 + v % 3, 1.5f, 2.7f);
            for (int k = 0; k < spots.Length; k++)
            {
                float h = 2.1f + (float)rng.NextDouble() * 1.2f, cr = 1.15f + (float)rng.NextDouble() * 0.5f;
                Vector3 top = spots[k] + Vector3.up * (h + cr * 0.35f);
                if (lite)
                {
                    b.SetTRS(top, Quaternion.Euler(0f, (float)rng.NextDouble() * 90f, 0f), new Vector3(cr * 1.1f, cr * 0.95f, cr * 1.1f));
                    b.Octa(Vector3.zero, 1f, k % 2 == 0 ? a : c);
                    b.ResetTransform();
                    continue;
                }
                b.Cylinder(spots[k] - Vector3.up * 0.3f, 0.19f, 0.12f, h * 0.7f + 0.3f, 4, bark, bark, 0f, rng);
                b.Blob(top, new Vector3(cr, cr * 0.85f, cr), 0, 0.22f, 7300 + v * 17 + k, k % 2 == 0 ? a : c, k % 2 == 0 ? c : a, 0.35f, -0.65f);
            }
            return b.Build("Canopy39_Broad" + v + (lite ? "L" : ""));
        }

        static AssetMesh PineClump39(int v, bool snowy, bool lite)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(7700 + v * 37 + (snowy ? 500 : 0));
            int a = b.Col(PineA39), c = b.Col(PineB39), bark = b.Col(Bark39), s = b.Col(Snow39);
            var spots = ClumpSpots39(rng, 4 + (v + 1) % 3, 1.3f, 2.4f);
            for (int k = 0; k < spots.Length; k++)
            {
                float h = 2.8f + (float)rng.NextDouble() * 1.4f, r = 0.9f + (float)rng.NextDouble() * 0.35f;
                int col = k % 2 == 0 ? a : c;
                if (lite) { b.Cylinder(spots[k] + Vector3.up * 0.4f, r, 0f, h, 4, col, col, 0f, rng, snowy ? s : -1); continue; }
                b.Cylinder(spots[k] - Vector3.up * 0.3f, 0.16f, 0.1f, 1.0f, 4, bark, bark, 0f, rng);
                b.Cylinder(spots[k] + Vector3.up * 0.5f, r, 0f, h * 0.7f, 6, col, col, 0.08f, rng);
                b.Cylinder(spots[k] + Vector3.up * (0.5f + h * 0.38f), r * 0.72f, 0f, h * 0.62f, 6, col, snowy ? s : col, 0.08f, rng, snowy ? s : -1);
            }
            return b.Build("Canopy39_Pine" + v + (snowy ? "S" : "") + (lite ? "L" : ""));
        }

        static AssetMesh RockClump39(int v, bool sandy, bool lite)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(8100 + v * 41 + (sandy ? 300 : 0));
            int a = b.Col(sandy ? SandA39 : RockA39), c = b.Col(sandy ? SandB39 : RockB39);
            var spots = ClumpSpots39(rng, 3 + v, 1.0f, 2.0f);
            for (int k = 0; k < spots.Length; k++)
            {
                float r = (k == 0 ? 1.1f : 0.6f) + (float)rng.NextDouble() * 0.45f;
                if (lite)
                {
                    b.SetTRS(spots[k] + Vector3.up * r * 0.25f, Quaternion.Euler(0f, (float)rng.NextDouble() * 90f, 0f), new Vector3(r, r * 0.65f, r * 0.85f));
                    b.Octa(Vector3.zero, 1f, k % 2 == 0 ? a : c);
                    b.ResetTransform();
                    continue;
                }
                b.Blob(spots[k] + Vector3.up * r * 0.2f, new Vector3(r, r * 0.7f, r * 0.85f), 0, 0.3f, 8300 + v * 13 + k, a, c, 0.45f, -0.4f);
            }
            return b.Build("Canopy39_Rock" + v + (sandy ? "S" : "") + (lite ? "L" : ""));
        }

        // ------------------------------------------------------------------ the exact height of the terrain mesh

        Vector3[] _sA39, _sE1, _sE2, _sN39;
        float[] _sD11, _sD12, _sD22, _sInv;
        int[] _sRes39;
        float[][] _sRad39;
        int[][] _sStamp39;
        int _surfStamp39 = 1;

        static Vector3[] Icosahedron39()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
            return v;   // the same corners as PlanetBuilder.IcoVertices
        }

        /// <summary>Copies the face layout of the terrain chunks (corners and resolution of each icosahedron face).</summary>
        void BuildSurface39()
        {
            _sA39 = null;
            if (_planet == null || _planet.Chunks == null || _planet.Chunks.Count == 0 || _planet.Settings == null) return;
            var ico = Icosahedron39();
            int n = _planet.Chunks.Count;
            _sA39 = new Vector3[n]; _sE1 = new Vector3[n]; _sE2 = new Vector3[n]; _sN39 = new Vector3[n];
            _sD11 = new float[n]; _sD12 = new float[n]; _sD22 = new float[n]; _sInv = new float[n];
            _sRes39 = new int[n]; _sRad39 = new float[n][]; _sStamp39 = new int[n][];
            for (int f = 0; f < n; f++)
            {
                var ch = _planet.Chunks[f];
                if (ch == null || ch.CornerA < 0 || ch.CornerA >= 12 || ch.CornerB < 0 || ch.CornerB >= 12 || ch.CornerC < 0 || ch.CornerC >= 12) { _sRes39[f] = 0; continue; }
                Vector3 a = ico[ch.CornerA], e1 = ico[ch.CornerB] - a, e2 = ico[ch.CornerC] - a;
                _sA39[f] = a; _sE1[f] = e1; _sE2[f] = e2;
                var nrm = Vector3.Cross(e1, e2);
                if (Vector3.Dot(nrm, a) < 0f) nrm = -nrm;
                _sN39[f] = nrm;
                _sD11[f] = Vector3.Dot(e1, e1); _sD12[f] = Vector3.Dot(e1, e2); _sD22[f] = Vector3.Dot(e2, e2);
                _sInv[f] = 1f / (_sD11[f] * _sD22[f] - _sD12[f] * _sD12[f]);
                int res = ch.Resolution > 0 ? ch.Resolution : _planet.Settings.ChunkResolution;
                _sRes39[f] = res;
                _sRad39[f] = new float[(res + 1) * (res + 1)];
                _sStamp39[f] = new int[(res + 1) * (res + 1)];
            }
        }

        /// <summary>A vertex of the terrain mesh exactly as PlanetBuilder.BuildChunkMesh makes it (planet local space).</summary>
        Vector3 SurfVertex39(int f, int i, int j)
        {
            int n = _sRes39[f], idx = i * (n + 1) + j;
            Vector3 dir = (_sA39[f] + _sE1[f] * (i / (float)n) + _sE2[f] * (j / (float)n)).normalized;
            var stamp = _sStamp39[f];
            if (stamp[idx] != _surfStamp39)
            {
                _sRad39[f][idx] = _planet.Data.Radius + _planet.Data.ElevationAt(dir);
                stamp[idx] = _surfStamp39;
            }
            return dir * _sRad39[f][idx];
        }

        /// <summary>Distance from the planet centre to the rendered terrain mesh along dir, and the face normal there.</summary>
        bool SurfaceHeight39(Vector3 d, out float h, out Vector3 nrm)
        {
            h = 0f; nrm = d;
            if (_sA39 == null) return false;
            for (int f = 0; f < _sA39.Length; f++)
            {
                int n = _sRes39[f];
                if (n <= 0) continue;
                float dn = Vector3.Dot(d, _sN39[f]);
                if (dn <= 1e-6f) continue;
                Vector3 p = d * (Vector3.Dot(_sA39[f], _sN39[f]) / dn) - _sA39[f];
                float pu = Vector3.Dot(p, _sE1[f]), pw = Vector3.Dot(p, _sE2[f]);
                float u = (_sD22[f] * pu - _sD12[f] * pw) * _sInv[f], w = (_sD11[f] * pw - _sD12[f] * pu) * _sInv[f];
                if (u < -1e-4f || w < -1e-4f || u + w > 1f + 1e-4f) continue;
                float fi = Mathf.Clamp01(u) * n, fj = Mathf.Clamp01(w) * n;
                int i0 = Mathf.Clamp(Mathf.FloorToInt(fi), 0, n - 1);
                int j0 = Mathf.Clamp(Mathf.FloorToInt(fj), 0, n - 1 - i0);
                float fu = fi - i0, fw = fj - j0;
                Vector3 a, b, c;
                if (fu + fw <= 1f || i0 + j0 >= n - 1) { a = SurfVertex39(f, i0, j0); b = SurfVertex39(f, i0 + 1, j0); c = SurfVertex39(f, i0, j0 + 1); }
                else { a = SurfVertex39(f, i0 + 1, j0); b = SurfVertex39(f, i0 + 1, j0 + 1); c = SurfVertex39(f, i0, j0 + 1); }
                nrm = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(nrm, a) < 0f) nrm = -nrm;
                float dd = Vector3.Dot(d, nrm);
                if (dd <= 1e-8f) { nrm = d; return false; }
                h = Vector3.Dot(a, nrm) / dd;
                nrm.Normalize();
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ generation

        int PickCanopy39(TerrainSample s, Vector3 d, double roll, int v, PlanetData data)
        {
            switch (s.Biome)
            {
                case Biome.Forest:
                {
                    float forest = Mathf.Clamp01((s.Moisture - 0.5f) / 0.2f);
                    double t = 0.55 + 0.38 * forest;
                    if (roll < t)
                    {
                        if (s.TemperatureC < 7f) return _cPine39[v];
                        if (s.TemperatureC < 12f) return roll < t * 0.5 ? _cPine39[v] : _cBroad39[v];
                        return _cBroad39[v];
                    }
                    return roll < t + 0.03 ? _cRock39[v & 1] : -1;
                }
                case Biome.Grassland:
                {
                    // groves in the meadows (a low-frequency patch noise) and a belt where the meadow turns into forest
                    float grove = Mathf.Clamp01((Noise3D.Value(d * 16f, _seed + 7391) - 0.58f) / 0.12f);
                    float edge = Mathf.Clamp01((s.Moisture - 0.4f) / 0.15f);
                    double t = 0.02 + 0.3 * edge + 0.55 * grove;
                    if (roll < t) return s.TemperatureC < 7f ? _cPine39[v] : _cBroad39[v];
                    return roll < t + 0.02 ? _cRock39[v & 1] : -1;
                }
                case Biome.Tundra:
                    if (roll < 0.2) return _cSnowPine39[v & 1];
                    return roll < 0.26 ? _cRock39[v & 1] : -1;
                case Biome.Mountain:
                {
                    float e01 = s.Elevation / Mathf.Max(1f, data.Settings.LandHeight);
                    double pines = 0.3 * Mathf.Clamp01(1.4f - e01 * 1.6f);
                    if (roll < pines) return s.TemperatureC < 4f ? _cSnowPine39[v & 1] : _cPine39[v];
                    return roll < pines + 0.24 ? _cRock39[v & 1] : -1;
                }
                case Biome.Snow: return roll < 0.05 ? _cRock39[v & 1] : -1;
                case Biome.Desert: return roll < 0.07 ? _cSand39[0] : -1;
            }
            return -1;
        }

        Canopy39 GenerateCanopy39(int id)
        {
            var data = _planet.Data;
            float R = data.Radius;
            int seed = _planet.Settings != null ? _planet.Settings.Seed : _seed;
            var rng = new System.Random(Hash(seed + 1013, id));
            int f = id / (N * N), ci = (id / N) % N, cj = id % N;
            float u0 = -1f + 2f * ci / N, v0 = -1f + 2f * cj / N, du = 2f / N;
            int G = Mathf.Clamp(Mathf.RoundToInt(7f * Mathf.Sqrt(CanopyDensity39)), 4, 9);
            var protos = new List<int>(G * G);
            var mats = new List<Matrix4x4>(G * G);
            var grow = new List<float>(G * G);
            Vector3 c = _planet.Center;
            for (int gi = 0; gi < G; gi++)
                for (int gj = 0; gj < G; gj++)
                {
                    // every spot draws the same random numbers whatever happens to it: the result never shifts
                    float ju = (gi + 0.15f + 0.7f * (float)rng.NextDouble()) / G, jv = (gj + 0.15f + 0.7f * (float)rng.NextDouble()) / G;
                    double roll = rng.NextDouble();
                    int v = rng.Next(4);
                    float s01 = (float)rng.NextDouble(), yaw = (float)rng.NextDouble() * 360f;
                    Vector3 d = FaceDir(f, u0 + du * ju, v0 + du * jv);
                    if (Excluded(d, R)) continue;
                    var smp = data.Sample(d);
                    if (smp.IsWater) continue;   // sea and lakes (Sample carries the lake level)
                    int proto = PickCanopy39(smp, d, roll, v, data);
                    if (proto < 0) continue;
                    bool tree = _protos[proto].Tree;
                    if (!SurfaceHeight39(d, out float h, out var nrm)) { h = data.SurfaceRadius(d); nrm = d; }
                    float slope = Vector3.Dot(nrm, d);
                    if (tree && slope < 0.86f) continue;   // cliffs stay bare rock
                    float tan = Mathf.Sqrt(Mathf.Max(0f, 1f - slope * slope)) / Mathf.Max(0.2f, slope);
                    Vector3 up = Vector3.Slerp(d, nrm, tree ? 0.55f : 0.8f).normalized;
                    float scale = tree ? Mathf.Lerp(0.85f, 1.25f, s01) : Mathf.Lerp(0.7f, 1.3f, s01);
                    float sink = 0.12f + tan * 1.2f * scale;   // the clump rests in the slope, never on stilts
                    var rot = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yaw, 0f);
                    protos.Add(proto);
                    mats.Add(Matrix4x4.TRS(c + d * (h - sink), rot, Vector3.one * scale));
                    grow.Add(tree ? 1f : 0.7f);
                }
            // sorted by mesh: one dictionary lookup per run when the cell is drawn
            _sortScratch39.Clear();
            for (int i = 0; i < protos.Count; i++) _sortScratch39.Add(i);
            _sortScratch39.Sort((x, y) => protos[x] != protos[y] ? protos[x].CompareTo(protos[y]) : x.CompareTo(y));
            var cell = new Canopy39 { Proto = new int[protos.Count], Base = new Matrix4x4[protos.Count], Grow = new float[protos.Count] };
            for (int k = 0; k < _sortScratch39.Count; k++)
            {
                int i = _sortScratch39[k];
                cell.Proto[k] = protos[i]; cell.Base[k] = mats[i]; cell.Grow[k] = grow[i];
            }
            cell.Band = Mathf.RoundToInt(Mathf.Clamp01((Mathf.Abs(_cellDir[id].y) - 0.22f) / 0.35f) * 3f);
            if (cell.Base.Length > 0)
            {
                var b = new Bounds((Vector3)cell.Base[0].GetColumn(3), Vector3.one);
                for (int k = 1; k < cell.Base.Length; k++) b.Encapsulate((Vector3)cell.Base[k].GetColumn(3));
                b.Expand(30f);   // clumps up to ~6 units wide and ~5 tall, drawn up to 3.4x
                cell.Bounds = b;
                cell.HasBounds = true;
            }
            return cell;
        }

        // ------------------------------------------------------------------ per frame

        void CanopyBeginFrame39()
        {
            _canopyQueue39.Clear();
            _rescaled39 = 0;
            _canopyMissing39 = 0;
            CanopyDrawn39 = 0;
        }

        /// <summary>Clumps grow with distance so a forest reads as crowns, not as dust: x1 near, x3.4 from orbit.</summary>
        static float CanopyBoost39(float dist) => Mathf.Clamp(dist / 430f, 1f, 3.4f);

        /// <summary>Called for every cell on the visible side of the planet (WildNature.LateUpdate).</summary>
        void CanopyVisit39(int id, float dist, float cellR)
        {
            if (_canopy39 == null) return;
            var cell = _canopy39[id];
            if (cell == null || cell.Dirty)
            {
                _canopyQueue39.Add(new KeyValuePair<float, int>(dist, id));
                if (cell == null) { _canopyMissing39++; return; }   // a dirty cell keeps its old clumps until regrown
            }
            if (!cell.HasBounds || !GeometryUtility.TestPlanesAABB(_planes, cell.Bounds)) return;

            int step = Mathf.RoundToInt(Mathf.Log(CanopyBoost39(dist)) / Mathf.Log(BoostStep39));
            if (cell.Scaled == null || cell.Scaled.Length != cell.Base.Length || (cell.Step != step && _rescaled39 < MaxRescalePerFrame39))
            {
                float boost = Mathf.Pow(BoostStep39, step);
                if (cell.Scaled == null || cell.Scaled.Length != cell.Base.Length) cell.Scaled = new Matrix4x4[cell.Base.Length];
                for (int i = 0; i < cell.Base.Length; i++)
                {
                    float k = 1f + (boost - 1f) * cell.Grow[i];
                    cell.Scaled[i] = k > 1.001f ? cell.Base[i] * Matrix4x4.Scale(new Vector3(k, k, k)) : cell.Base[i];
                }
                cell.Step = step;
                _rescaled39++;
            }

            bool lite = dist > LiteDist39 + cellR * 0.5f;
            bool shadows = dist < NearDist + cellR * 0.5f;
            var items = cell.Scaled;
            int run = -1;
            List<Matrix4x4> list = null;
            for (int i = 0; i < items.Length; i++)
            {
                int proto = cell.Proto[i];
                if (proto != run)
                {
                    run = proto;
                    int drawn = lite ? _liteOf39[proto] : proto;
                    long key = ((((long)drawn * 4 + 0) * 8 + cell.Band) << 1) | (shadows ? 1L : 0L);
                    if (!_batches.TryGetValue(key, out list)) { list = new List<Matrix4x4>(1024); _batches[key] = list; }
                }
                list.Add(items[i]);
            }
            CanopyDrawn39 += items.Length;
            DrawnInstances += items.Length;
        }

        void GenerateCanopy39()
        {
            if (_canopy39 == null) return;
            if (_canopyQueue39.Count > 0)
            {
                _canopyQueue39.Sort((a, b) => a.Key.CompareTo(b.Key));
                // much of the visible side still missing (start, a new world) and the frame is fast: fill it in quicker
                double budget = _canopyMissing39 > 60 && Time.unscaledDeltaTime < 1f / 50f ? CanopyFastBudgetMs39 : CanopyBudgetMs39;
                _watch.Restart();
                for (int i = 0; i < _canopyQueue39.Count; i++)
                {
                    if (i > 0 && _watch.Elapsed.TotalMilliseconds > budget) break;
                    int id = _canopyQueue39[i].Value;
                    _canopy39[id] = GenerateCanopy39(id);   // replaces the old one at once: no gap
                }
                _watch.Stop();
            }
            if (_frame % 30 == 0)
            {
                int n = 0;
                for (int i = 0; i < _canopy39.Length; i++) if (_canopy39[i] != null) n++;
                CanopyCells39 = n;
            }
        }

        // ------------------------------------------------------------------ invalidation

        void CanopyInvalidateAll39()
        {
            _surfStamp39++;
            if (_canopy39 == null) return;
            for (int i = 0; i < _canopy39.Length; i++) if (_canopy39[i] != null) _canopy39[i].Dirty = true;
        }

        void CanopyInvalidateAround39(Vector3 dir, float radius)
        {
            if (_canopy39 == null || _planet == null || _planet.Data == null) return;
            float a = radius / _planet.Data.Radius;
            for (int i = 0; i < _canopy39.Length; i++)
                if (_canopy39[i] != null && Vector3.Angle(_cellDir[i], dir) * Mathf.Deg2Rad <= a + _cellAng[i]) _canopy39[i].Dirty = true;
        }

        /// <summary>Stage 39: forest density (0.4 .. 1.6), saved in PlayerPrefs; the canopy regrows.</summary>
        public void SetCanopyDensity39(float density)
        {
            CanopyDensity39 = Mathf.Clamp(density, 0.4f, 1.6f);
            PlayerPrefs.SetFloat("VL_CanopyDensity39", CanopyDensity39);
            if (_canopy39 != null) for (int i = 0; i < _canopy39.Length; i++) if (_canopy39[i] != null) _canopy39[i].Dirty = true;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.CameraSystem;
using VillageLife.Graphics;
using VillageLife.Saving;
using VillageLife.Settlements;

namespace VillageLife.World
{
    /// <summary>Stage 30: a place where a meteor burnt the wild nature away (saved, so a reload gives the same planet).</summary>
    [Serializable]
    public sealed class WildClearing30
    {
        public Vector3 Center;
        public float Radius;
        public double ClearedAtMinutes81;
        [NonSerialized] public float MinDot81; // cached cos(Radius / R) for O(1) dot-product check (zero Acos!)
    }

    /// <summary>
    /// Stage 30 (task part 10): natural detail over the WHOLE planet, not only around settlements.
    /// Cause: the only nature was WorldDecorator.Decorate, run per settlement on founding (radius x 3); every other place
    /// of the planet was bare ground coloured by its biome.
    /// Now the sphere is split into 6 x 24 x 24 cells (cube sphere, ~40 x 40 units). A cell is generated on demand, from
    /// the planet seed and its index only (the same trees in the same places after every reload, never duplicates):
    /// trees, pines, bushes, rocks and cacti by biome, with tree density blended by moisture so forests thin out into
    /// meadows; grass, flowers and pebbles close to the camera. Never on water, a deck, a cliff (trees) or inside the
    /// nature area of a settlement (it has its own, with resource nodes), never floating: every object stands on the
    /// lowest point of the real ground mesh under it.
    /// Performance: no GameObjects and no colliders; GPU instancing (DrawMeshInstanced) per mesh and season tint; LOD by
    /// distance (near: everything with shadows; middle: trees and rocks; far: every second tree; beyond 450 units and
    /// from orbit: nothing, the biome colours of the terrain carry the planet); horizon and frustum culling; a time budget
    /// for generation (2.5 ms per frame); far cells are dropped from memory. Terrain edits, meteors, founding or growing
    /// settlements regenerate only the cells they touch (the old objects stay drawn until the new ones are ready).
    /// Wild objects are scenery: villagers use the resource nodes of their own surroundings, as before.
    /// </summary>
    public sealed partial class WildNature : MonoBehaviour
    {
        public static WildNature Instance { get; private set; }
        /// <summary>Stage 71 (report 155148): when the planet is melted into lava &amp; ash, all wild vegetation vanishes.</summary>
        public bool PlanetAsh71;

        const int N = 24;
        // Stage 31 (bug report «світ не деталізований, немає дерев», a screenshot from the region view, camera 433 units up):
        // from that height every cell was at least 433 units away, so it got the far layers only (every second tree beyond
        // 300, one tree in seven beyond 450) at their real size of a few pixels: the land looked bare. Now the middle layer
        // reaches 380 and the far one 700 units, the far layer keeps more trees (60 % / 30 % instead of 50 % / 15 %) and
        // the trees of the farthest layer are drawn twice as big (a far forest reads as a forest, not as dust).
        const float NearDist = 160f, MidDist = 380f, FarDist = 700f;
        // Stage 36 (owner, again: «деталізувати планету, щоб було видно кругом дерева навіть поки немає людей»): the far layer
        // keeps 80 % of the trees, the orbit layer 55 % (was 60 / 30 %), and orbit trees are drawn three times bigger (was 2x)
        const float FarRank31 = 0.8f, OrbitRank31 = 0.55f, OrbitBoost31 = 3f;
        // Stage 30 (owner): from orbit the planet looked bare except round the villages (their nature is real objects,
        // seen from any height, while the wild nature ended 450 units from the camera). Now a sparse layer of the wild
        // forests (about one tree in seven) is drawn out to the horizon from any height, so the whole planet looks grown.
        const float OrbitDist = 3200f, EvictDist = 3600f;
        const int BigCandidates = 105, SmallCandidates = 46, MaxCached = 4200;
        const double GenBudgetMs = 3.8; // Stage 74 (report 140858): smooth camera rotation with zero frame hitches!

        sealed class Proto { public AssetMesh[] Parts; public bool Small, Tree, Foliage, Flower; }
        struct Inst { public int Proto; public Matrix4x4 M, MFar; public float Rank; }   // Stage 31: MFar = the enlarged far tree
        sealed class Cell { public Inst[] Items; public Bounds Bounds; public bool HasBounds, Dirty, Approx36; public int Band, LastSeen; }
        bool _approx36;
        struct Zone { public Vector3 Dir; public float Radius; }

        Planet _planet;
        PlanetCamera _camera;
        SettlementManager _settlements;
        int _seed, _frame, _seasonStep = -2;
        float _watchTimer;
        Vector3[] _cellDir;
        float[] _cellAng;
        readonly Dictionary<int, Cell> _cells = new Dictionary<int, Cell>();
        readonly List<Proto> _protos = new List<Proto>();
        readonly List<WildClearing30> _clearings = new List<WildClearing30>();
        readonly List<Zone> _zones = new List<Zone>();
        readonly Dictionary<int, float> _knownRadius = new Dictionary<int, float>();
        readonly List<KeyValuePair<float, int>> _queue = new List<KeyValuePair<float, int>>();
        readonly List<int> _scratch = new List<int>();
        readonly Plane[] _planes = new Plane[6];
        readonly Matrix4x4[] _buffer = new Matrix4x4[1023];
        readonly Dictionary<long, List<Matrix4x4>> _batches = new Dictionary<long, List<Matrix4x4>>();
        readonly Dictionary<long, Material[]> _seasonMats = new Dictionary<long, Material[]>();
        readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        readonly int[] _broadleaf = new int[4], _pine = new int[4], _pineSnow = new int[4], _bush = new int[4], _rock = new int[4], _sandRock = new int[4], _cactus = new int[4];
        readonly int[] _grass = new int[3], _dryGrass = new int[3], _flower = new int[3], _pebbles = new int[2];

        /// <summary>For the performance overlay / profiling: cells in memory and objects drawn last frame.</summary>
        public int CachedCells => _cells.Count;
        public int DrawnInstances { get; private set; }
        /// <summary>Stage 37: cells placed on the analytic surface (no ground colliders there yet), for the bug report.</summary>
        public int ApproxCells37 { get { int n = 0; foreach (var c in _cells.Values) if (c != null && c.Approx36) n++; return n; } }

        bool _needsInstantBurst85 = true;

        public void Init(Planet planet, PlanetCamera camera, SettlementManager settlements)
        {
            Instance = this;
            _planet = planet;
            _camera = camera;
            _settlements = settlements;
            _seed = planet != null && planet.Settings != null ? planet.Settings.Seed : 1;
            BuildCells();
            BuildProtos();
            InitCanopy39();   // Stage 39: dense groves over the whole planet
            if (_planet != null) _planet.TerrainChanged += HandleTerrainChanged;
            if (_settlements != null) _settlements.SettlementFounded += OnFounded;
            GameSession.SessionChanged += InvalidateAll;
            _needsInstantBurst85 = true;
        }

        void OnDestroy()
        {
            if (_planet != null) _planet.TerrainChanged -= HandleTerrainChanged;
            if (_settlements != null) _settlements.SettlementFounded -= OnFounded;
            GameSession.SessionChanged -= InvalidateAll;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ cells

        static Vector3 FaceDir(int face, float u, float v)
        {
            u = Mathf.Tan(u * Mathf.PI * 0.25f);   // near-equal cells
            v = Mathf.Tan(v * Mathf.PI * 0.25f);
            Vector3 p;
            switch (face)
            {
                case 0: p = new Vector3(1f, v, -u); break;
                case 1: p = new Vector3(-1f, v, u); break;
                case 2: p = new Vector3(u, 1f, -v); break;
                case 3: p = new Vector3(u, -1f, v); break;
                case 4: p = new Vector3(u, v, 1f); break;
                default: p = new Vector3(-u, v, -1f); break;
            }
            return p.normalized;
        }

        void BuildCells()
        {
            int n = 6 * N * N;
            _cellDir = new Vector3[n];
            _cellAng = new float[n];
            for (int f = 0; f < 6; f++)
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < N; j++)
                    {
                        int id = (f * N + i) * N + j;
                        float u0 = -1f + 2f * i / N, u1 = -1f + 2f * (i + 1) / N, v0 = -1f + 2f * j / N, v1 = -1f + 2f * (j + 1) / N;
                        Vector3 c = FaceDir(f, (u0 + u1) * 0.5f, (v0 + v1) * 0.5f);
                        float a = Mathf.Max(Mathf.Max(Vector3.Angle(c, FaceDir(f, u0, v0)), Vector3.Angle(c, FaceDir(f, u1, v0))),
                                            Mathf.Max(Vector3.Angle(c, FaceDir(f, u0, v1)), Vector3.Angle(c, FaceDir(f, u1, v1))));
                        _cellDir[id] = c;
                        _cellAng[id] = a * Mathf.Deg2Rad;
                    }
        }

        int AddProto(bool small, bool tree, bool foliage, params AssetMesh[] parts)
        {
            _protos.Add(new Proto { Parts = parts, Small = small, Tree = tree, Foliage = foliage });
            return _protos.Count - 1;
        }

        int AddFlowerProto71(params AssetMesh[] parts)
        {
            _protos.Add(new Proto { Parts = parts, Small = true, Tree = false, Foliage = true, Flower = true });
            return _protos.Count - 1;
        }

        static AssetMesh Cluster(string name, int seed, Action<MeshBuilder, System.Random> add, int count)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(9000 + seed * 17 + name.Length * 131);
            for (int k = 0; k < count; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = k == 0 ? 0f : 0.25f + (float)rng.NextDouble() * 0.45f;
                b.SetTRS(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                         Vector3.one * (0.8f + (float)rng.NextDouble() * 0.4f));
                add(b, rng);
            }
            b.ResetTransform();
            return b.Build(name);
        }

        void BuildProtos()
        {
            for (int v = 0; v < 4; v++)
            {
                _broadleaf[v] = AddProto(false, true, true, AssetLibrary.TreeTrunk(v), AssetLibrary.TreeCrown(v));
                _pine[v] = AddProto(false, true, true, AssetLibrary.PineTrunk(v), AssetLibrary.PineLeaves(v, false));
                _pineSnow[v] = AddProto(false, true, true, AssetLibrary.PineTrunk(v), AssetLibrary.PineLeaves(v, true));
                _bush[v] = AddProto(false, false, true, AssetLibrary.Bush(v));
                _rock[v] = AddProto(false, false, false, AssetLibrary.Rock(v, false));
                _sandRock[v] = AddProto(false, false, false, AssetLibrary.Rock(v, true));
                _cactus[v] = AddProto(false, false, false, AssetLibrary.Cactus(v));
            }
            for (int v = 0; v < 3; v++)
            {
                _grass[v] = AddProto(true, false, true, Cluster("WildGrass" + v, v, (b, r) => AssetLibrary.AddGrassTuft(b, r, false), 4));
                _dryGrass[v] = AddProto(true, false, true, Cluster("WildDryGrass" + v, v, (b, r) => AssetLibrary.AddGrassTuft(b, r, true), 3));
                _flower[v] = AddFlowerProto71(Cluster("WildFlowers" + v, v, (b, r) => AssetLibrary.AddFlower(b, r), 3));
            }
            _pebbles[0] = AddProto(true, false, false, Cluster("WildPebbles", 0, (b, r) => AssetLibrary.AddPebbles(b, r, false), 2));
            _pebbles[1] = AddProto(true, false, false, Cluster("WildSandPebbles", 1, (b, r) => AssetLibrary.AddPebbles(b, r, true), 2));
        }

        static int Hash(int a, int b)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return h & 0x7fffffff;
            }
        }

        // ------------------------------------------------------------------ generation

        void RefreshZones()
        {
            _zones.Clear();
            if (_settlements == null) return;
            foreach (var s in _settlements.Settlements)
            {
                if (s == null) continue;
                // Stage 69: Keep surrounding wild forest & plants intact when founding a settlement!
                // Only clear the immediate campfire clearing (8.5u) and each actual building's footprint.
                _zones.Add(new Zone { Dir = s.Center.normalized, Radius = 8.5f });
                if (s.Buildings != null)
                {
                    for (int bi = 0; bi < s.Buildings.Count; bi++)
                    {
                        var b = s.Buildings[bi];
                        if (b == null || b.Burned) continue;
                        float r = VillageLife.Buildings.BuildingCatalog.Footprint(b.Type) + 1.6f;
                        _zones.Add(new Zone { Dir = b.Position.normalized, Radius = r });
                    }
                }
                // Stage 70 (report 121217): clear wild trees & plants inside cemeteries (main, extra & inherited)
                if (s.HasCemetery)
                {
                    float cr = Mathf.Max(6.2f, s.CemeteryRadius) + 2.0f;
                    _zones.Add(new Zone { Dir = s.Cemetery.normalized, Radius = cr });
                }
                if (s.MoreCemeteries != null)
                {
                    for (int ci = 0; ci < s.MoreCemeteries.Count; ci++)
                        _zones.Add(new Zone { Dir = s.MoreCemeteries[ci].normalized, Radius = 8.2f });
                }
                if (s.InheritedYards != null)
                {
                    for (int ci = 0; ci < s.InheritedYards.Count; ci++)
                    {
                        var iy = s.InheritedYards[ci];
                        if (iy != null) _zones.Add(new Zone { Dir = iy.Center.normalized, Radius = Mathf.Max(6.2f, iy.Radius) + 2.0f });
                    }
                }
            }
        }

        bool Excluded(Vector3 d, float R)
        {
            for (int i = 0; i < _zones.Count; i++) if (SphericalMath.ArcDistance(d, _zones[i].Dir, R) < _zones[i].Radius) return true;
            for (int i = 0; i < _clearings.Count; i++)
            {
                var c = _clearings[i];
                if (c.MinDot81 == 0f) c.MinDot81 = Mathf.Cos(Mathf.Min(Mathf.PI, c.Radius / R));
                if (Vector3.Dot(d, c.Center) >= c.MinDot81) return true;
            }
            return Walkways.Covers(d, R);
        }

        /// <summary>Null when the ground was not ready (colliders still building): retried later instead of caching an empty cell.</summary>
        Cell Generate(int id)
        {
            var data = _planet.Data;
            float R = data.Radius;
            int seed = _planet.Settings != null ? _planet.Settings.Seed : _seed;   // a new world has a new seed
            var rng = new System.Random(Hash(seed + 7, id));
            var items = new List<Inst>(64);
            _approx36 = false;
            int f = id / (N * N), i = (id / N) % N, j = id % N;
            float u0 = -1f + 2f * i / N, v0 = -1f + 2f * j / N, du = 2f / N;
            int tried = 0, failed = 0;
            for (int k = 0; k < BigCandidates + SmallCandidates; k++)
            {
                bool small = k >= BigCandidates;
                // every candidate draws the same random numbers whatever happens to it: the result never shifts
                Vector3 d = FaceDir(f, u0 + du * (float)rng.NextDouble(), v0 + du * (float)rng.NextDouble());
                double roll = rng.NextDouble();
                int v = rng.Next(4);
                float s01 = (float)rng.NextDouble(), yaw = (float)rng.NextDouble() * 360f, rank = (float)rng.NextDouble();
                if (Excluded(d, R) || data.IsWater(d)) continue;
                var smp = data.Sample(d);
                int proto = small ? PickSmall(smp, roll, v) : PickBig(smp, d, roll, v, data);
                if (proto < 0) continue;
                var p = _protos[proto];
                float scale = p.Tree ? Mathf.Lerp(0.85f, 1.35f, s01) : p.Small ? Mathf.Lerp(0.75f, 1.3f, s01) : Mathf.Lerp(0.6f, 1.4f, s01);
                tried++;
                if (!Place(d, p, scale, yaw, R, out var m, out bool noGround)) { if (noGround) failed++; continue; }
                items.Add(new Inst { Proto = proto, M = m, MFar = m, Rank = rank });
            }
            if (tried > 4 && failed * 2 > tried) return null;
            var cell = new Cell { Items = items.ToArray(), Approx36 = _approx36 };
            cell.Band = Mathf.RoundToInt(Mathf.Clamp01((Mathf.Abs(_cellDir[id].y) - 0.22f) / 0.35f) * 3f);
            if (items.Count > 0)
            {
                var b = new Bounds((Vector3)items[0].M.GetColumn(3), Vector3.one);
                for (int k = 1; k < items.Count; k++) b.Encapsulate((Vector3)items[k].M.GetColumn(3));
                b.Expand(8f);
                cell.Bounds = b;
                cell.HasBounds = true;
            }
            return cell;
        }

        int PickBig(TerrainSample s, Vector3 d, double roll, int v, PlanetData data)
        {
            float forest = Mathf.Clamp01((s.Moisture - 0.45f) / 0.2f);   // smooth edge between meadow and forest
            if (s.Elevation < 0.45f || data.IsWaterRaw(d)) return -1;   // Stage 73 (report 222625): never spawn trees/rocks/bushes on shoreline water!
            switch (s.Biome)
            {
                case Biome.Forest:
                {
                    double t = 0.48 + 0.24 * forest;
                    if (roll < t) return s.TemperatureC < 9f ? _pine[v] : _broadleaf[v];
                    if (roll < t + 0.07) return _bush[v];
                    if (roll < t + 0.10) return _rock[v];
                    return -1;
                }
                case Biome.Grassland:
                {
                    float grove = Mathf.Clamp01((Noise3D.Value(d * 16f, _seed + 7391) - 0.56f) / 0.14f);
                    double t = 0.06 + 0.18 * forest + 0.38 * grove;
                    if (roll < t) return s.TemperatureC < 7f ? _pine[v] : _broadleaf[v];
                    if (roll < t + 0.05) return _bush[v];
                    if (roll < t + 0.075) return _rock[v];
                    return -1;
                }
                case Biome.Tundra:
                    if (roll < 0.18) return _pine[v]; // Stage 73 (report 183011): green spruce in warm seasons, snowy ONLY in Winter!
                    return roll < 0.25 ? _rock[v] : -1;
                case Biome.Mountain:
                {
                    float e01 = s.Elevation / Mathf.Max(1f, data.Settings.LandHeight);
                    if (roll < 0.16) return _rock[v];
                    return roll < 0.16 + 0.22 * Mathf.Clamp01(1.45f - e01 * 1.6f) ? _pine[v] : -1;
                }
                case Biome.Snow: return roll < 0.04 ? _rock[v] : -1;
                case Biome.Desert:
                    if (roll < 0.035) return _cactus[v];
                    return roll < 0.075 ? _sandRock[v] : -1;
                case Biome.Beach: return roll < 0.03 ? _sandRock[v] : -1;
            }
            return -1;
        }

        int PickSmall(TerrainSample s, double roll, int v)
        {
            int g = v % 3;
            if (s.Elevation < 0.45f) return -1;   // Stage 73 (report 222625): never spawn grass/flowers on water!
            switch (s.Biome)
            {
                case Biome.Forest:
                case Biome.Grassland:
                    if (roll < 0.62) return _grass[g];
                    if (roll < 0.78) return _flower[g];
                    return roll < 0.86 ? _pebbles[0] : -1;
                case Biome.Tundra:
                    if (roll < 0.3) return _dryGrass[g];
                    return roll < 0.45 ? _pebbles[0] : -1;
                case Biome.Desert:
                case Biome.Beach:
                    if (roll < 0.15) return _dryGrass[g];
                    return roll < 0.35 ? _pebbles[1] : -1;
                case Biome.Mountain: return roll < 0.3 ? _pebbles[0] : -1;
            }
            return -1;
        }

        bool Place(Vector3 d, Proto p, float scale, float yaw, float R, out Matrix4x4 m, out bool noGround)
        {
            m = Matrix4x4.identity;
            noGround = false;
            Vector3 c = _planet.Center;
            float h;
            Vector3 nrm;
            if (!SurfaceHeight39(d, out h, out nrm))
            {
                if (!_planet.TryGetGround(d, out var g, out nrm)) { g = _planet.ApproxSurfacePoint(d); nrm = d; _approx36 = true; }
                h = (g - c).magnitude;
            }
            if (h < R) { h = R; nrm = d; }
            if (p.Tree && Vector3.Dot(nrm, d) < 0.82f) return false;   // no tree on a cliff
            if (!p.Small)
            {
                // the object rests on the LOWEST ground round its base (never hangs over a dip)
                float fr = (p.Tree ? 0.45f : 0.6f) * scale;
                SphericalMath.TangentBasis(d, out var t1, out var t2);
                for (int k = 0; k < 3; k++)
                {
                    float a = k * Mathf.PI * 2f / 3f;
                    Vector3 d2 = SphericalMath.Rotate(d, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), fr / R);
                    if (_planet.Data.IsWater(d2)) return false;
                    if (!SurfaceHeight39(d2, out float h2, out _)) h2 = _planet.Data.SurfaceRadius(d2);
                    h = Mathf.Min(h, Mathf.Max(R, h2));
                }
            }
            Vector3 up = p.Tree ? d : Vector3.Slerp(d, nrm, p.Small ? 0.5f : 0.35f).normalized;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yaw, 0f);
            m = Matrix4x4.TRS(c + d * (h - (p.Small ? 0.05f : 0.1f)), rot, Vector3.one * scale);
            return true;
        }

        // ------------------------------------------------------------------ invalidation and clearings

        void HandleTerrainChanged(Vector3 center, float radius) { _surfStamp39++; InvalidateAround(center, radius + 2f); }   // Stage 39: the mesh heights changed

        void OnFounded(SettlementData s)
        {
            if (s == null) return;
            _knownRadius[s.Id] = s.Radius;
            InvalidateAround(s.Center, 14f);
        }

        public void InvalidateAll()
        {
            foreach (var c in _cells.Values) c.Dirty = true;
            _knownRadius.Clear();
            CanopyInvalidateAll39();   // Stage 39
            _needsInstantBurst85 = true;   // Stage 85: regenerate all visible cells at once on load (no wave!)
        }

        public void InvalidateAround(Vector3 dir, float radius)
        {
            if (_planet == null || _planet.Data == null) return;
            if (float.IsInfinity(radius) || float.IsNaN(radius)) { InvalidateAll(); return; }
            dir.Normalize();
            CanopyInvalidateAround39(dir, radius);   // Stage 39
            float a = radius / _planet.Data.Radius;
            foreach (var kv in _cells)
                if (Vector3.Angle(_cellDir[kv.Key], dir) * Mathf.Deg2Rad <= a + _cellAng[kv.Key]) kv.Value.Dirty = true;
        }

        /// <summary>A meteor burnt the wild nature inside the radius (kept in the save).</summary>
        public void AddClearing(Vector3 dir, float radius)
        {
            if (radius <= 0f) return;
            dir.Normalize();
            var root81 = VillageLife.Core.GameRoot.Instance;
            double nowMin = root81 != null && root81.Clock != null && root81.Clock.State != null
                ? root81.Clock.State.TotalMinutes : 0d;
            float R = _planet != null && _planet.Data != null ? _planet.Data.Radius : 120f;
            float mergeDot = Mathf.Cos(Mathf.Min(Mathf.PI, (radius * 0.42f) / R));
            for (int i = 0; i < _clearings.Count; i++)
            {
                var c = _clearings[i];
                if (c.Radius >= radius && Vector3.Dot(c.Center, dir) >= mergeDot)
                {
                    c.ClearedAtMinutes81 = nowMin;
                    InvalidateAround(dir, radius + 3.5f);
                    return;
                }
            }
            if (_clearings.Count >= 600) _clearings.RemoveAt(0);
            _clearings.Add(new WildClearing30
            {
                Center = dir,
                Radius = radius,
                ClearedAtMinutes81 = nowMin,
                MinDot81 = Mathf.Cos(Mathf.Min(Mathf.PI, radius / R))
            });
            InvalidateAround(dir, radius + 3.5f);
        }

        /// <summary>Stage 81: fast dot-product check (zero Acos) — true if dir falls inside any saved clearing.</summary>
        public bool IsCleared81(Vector3 dir)
        {
            int count = _clearings.Count;
            if (count == 0 || _planet == null || _planet.Data == null) return false;
            float R = _planet.Data.Radius;
            for (int i = 0; i < count; i++)
            {
                var c = _clearings[i];
                if (c == null || c.Radius <= 0f) continue;
                if (c.MinDot81 == 0f) c.MinDot81 = Mathf.Cos(Mathf.Min(Mathf.PI, c.Radius / R));
                if (Vector3.Dot(c.Center, dir) >= c.MinDot81) return true;
            }
            return false;
        }

        /// <summary>
        /// Stage 81: fast dot-product smooth 0..1 natural growth factor for grass &amp; flowers inside cleared areas:
        /// - 0.0 (bare soil) for the first 2.0 in-game days (or for legacy clearings with timestamp 0)
        /// - Staggered per-tuft organic sprout from 0.0 -> 1.0 over 3.0 in-game days across days 2..10
        /// - 1.0 when not in any clearing or fully regrown.
        /// </summary>
        public float GrassGrowth01_81(Vector3 dir, double nowMinutes, int tuftHash)
        {
            int count = _clearings.Count;
            if (count == 0 || _planet == null || _planet.Data == null) return 1f;
            float R = _planet.Data.Radius;
            double newestClear = -1d;
            bool inClearing = false;
            for (int i = 0; i < count; i++)
            {
                var c = _clearings[i];
                if (c == null || c.Radius <= 0f) continue;
                if (c.MinDot81 == 0f) c.MinDot81 = Mathf.Cos(Mathf.Min(Mathf.PI, c.Radius / R));
                if (Vector3.Dot(c.Center, dir) >= c.MinDot81)
                {
                    inClearing = true;
                    if (c.ClearedAtMinutes81 > newestClear) newestClear = c.ClearedAtMinutes81;
                }
            }
            if (!inClearing) return 1f;
            if (newestClear <= 0d) return 0f; // legacy saved clearing stays bare
            double ageDays = (nowMinutes - newestClear) / VillageLife.Core.SimulationTime.MinutesPerDay;
            if (ageDays < 2.0d) return 0f;
            uint h = (uint)(tuftHash * 747796405 + 2891336453);
            h = ((h >> ((int)(h >> 28) + 4)) ^ h) * 277803737u;
            double staggerDays = (((h ^ (h >> 22)) & 0xFFFFu) / 65535d) * 5.0d;
            double sproutStart = 2.0d + staggerDays;
            if (ageDays <= sproutStart) return 0f;
            return Mathf.Clamp01((float)((ageDays - sproutStart) / 3.0d));
        }

        public bool ShouldHideGrass81(Vector3 dir, double nowMinutes, int tuftHash)
        {
            return GrassGrowth01_81(dir, nowMinutes, tuftHash) < 0.02f;
        }

        public List<WildClearing30> CaptureClearings() => new List<WildClearing30>(_clearings);

        public void RestoreClearings(List<WildClearing30> list)
        {
            _clearings.Clear();
            if (list != null) foreach (var c in list) if (c != null && c.Radius > 0f) _clearings.Add(c);
            // Stage 90: synchronously refresh settlement exclusion zones & clear cached cells BEFORE the first frame
            // renders after planet load — eliminates wild trees/rocks flashing inside settlements and then vanishing!
            _knownRadius.Clear();
            _watchTimer = 0f;
            RefreshZones();
            _cells.Clear();
            InvalidateAll();
        }

        /// <summary>A grown village takes in more ground: the wild nature there gives way.</summary>
        void WatchSettlements()
        {
            _watchTimer -= Time.unscaledDeltaTime;
            if (_watchTimer > 0f || _settlements == null) return;
            _watchTimer = 5f;
            foreach (var s in _settlements.Settlements)
            {
                if (s == null) continue;
                // Stage 91 (report 115526): only invalidate surrounding wild trees when buildings/cemeteries actually change,
                // NOT when s.Radius drifts (RefreshZones only clears building footprints, never s.Radius!).
                float sig = (s.Buildings != null ? s.Buildings.Count : 0) + (s.HasCemetery ? 10000f : 0f);
                if (_knownRadius.TryGetValue(s.Id, out var r) && Mathf.Abs(r - sig) < 0.5f) continue;
                _knownRadius[s.Id] = sig;
                InvalidateAround(s.Center, Mathf.Max(16f, s.Radius + 10f));
            }
        }

        // ------------------------------------------------------------------ drawing

        /// <summary>Stage 90: suppresses wild trees/bushes/flowers on barren un-terraformed planets (&lt; 70%).</summary>
        public static bool SuppressVegetation90;

        void LateUpdate()
        {
            using var perf = new VillageLife.Core.PerfScope(VillageLife.Core.PerfProbe.Nature);
            if (_planet == null || _planet.Data == null || _camera == null || _camera.Cam == null) return;
            if (SuppressVegetation90) { DrawnInstances = 0; return; }
            if (PlanetAsh71) { DrawnInstances = 0; TickForestFires71(); return; }
            _frame++;
            var cam = _camera.Cam;
            Vector3 camPos = cam.transform.position, c = _planet.Center;
            float R = _planet.Data.Radius;
            DrawnInstances = 0;
            int step = SeasonSystem.CurrentStep;
            if (step != _seasonStep) { _seasonStep = step; _seasonMats.Clear(); }
            WatchSettlements();
            if (_frame % 45 == 1) RefreshZones();
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            foreach (var l in _batches.Values) l.Clear();
            _queue.Clear();
            CanopyBeginFrame39();
            float orbitDist = Mathf.Max(OrbitDist, R * 3.5f);   // the whole visible side of the planet, whatever its size
            for (int id = 0; id < _cellDir.Length; id++)
            {
                Vector3 dir = _cellDir[id];
                Vector3 sp = c + dir * R;
                float cellR = _cellAng[id] * R;
                Vector3 toCam = camPos - sp;
                float dist = toCam.magnitude;
                if (dist > orbitDist + cellR) continue;
                if (Vector3.Dot(toCam, dir) < -cellR) continue;   // beyond the horizon
                _cells.TryGetValue(id, out var cell);
                if (cell == null || cell.Dirty || (cell.Approx36 && dist < MidDist && (_frame + id) % 30 == 0)) _queue.Add(new KeyValuePair<float, int>(dist, id));
                if (cell == null) continue;
                cell.LastSeen = _frame;
                if (cell.HasBounds && !GeometryUtility.TestPlanesAABB(_planes, cell.Bounds)) continue;
                int level = dist < NearDist + cellR * 0.5f ? 0 : dist < MidDist + cellR * 0.5f ? 1 : dist < FarDist + cellR * 0.5f ? 2 : 3;
                var dnc91 = DayNightCycle.Instance;
                bool darkOrbitSide91 = dnc91 != null && dnc91.Space01 > 0.35f && Vector3.Dot(dir, dnc91.SunDirection) < 0.06f;
                AddToBatches(cell, level, dist, darkOrbitSide91);
            }
            GenerateQueued();
            Draw();
            TickForestFires71();
            if (_frame % 120 == 0) Evict(camPos);
        }

        void AddToBatches(Cell cell, int level, float dist = 0f, bool darkOrbitSide91 = false)
        {
            var items = cell.Items;
            var season = VillageLife.Core.GameRoot.Instance != null && VillageLife.Core.GameRoot.Instance.Clock != null
                ? VillageLife.Core.GameRoot.Instance.Clock.State.Season
                : VillageLife.Core.Season.Summer;
            for (int i = 0; i < items.Length; i++)
            {
                int protoIdx = items[i].Proto;
                // Stage 73 (report 183011): dynamically swap green spruce <-> snowy spruce based on Winter season!
                if (season == VillageLife.Core.Season.Winter)
                {
                    for (int v = 0; v < 4; v++)
                        if (protoIdx == _pine[v]) { protoIdx = _pineSnow[v]; break; }
                }
                else
                {
                    for (int v = 0; v < 4; v++)
                        if (protoIdx == _pineSnow[v]) { protoIdx = _pine[v]; break; }
                }
                var p = _protos[protoIdx];
                if (p.Small && level > 0) continue;
                // Stage 71 (report 145839): flowers vanish in Winter and bloom more abundantly in Spring!
                if (p.Flower)
                {
                    if (season == VillageLife.Core.Season.Winter) continue;
                    if (season != VillageLife.Core.Season.Spring && items[i].Rank > 0.58f) continue;
                }
                // Stage 91 (report 121104): NEVER toggle ShadowCastingMode per-cell distance (causes abrupt shadow blinking at 180m!).
                // Always keep ShadowCastingMode.On for trees and let URP's shadow cascade distance fade smoothly dissolve distant shadows!
                bool shadows = !p.Small && !darkOrbitSide91;
                Matrix4x4 m = items[i].M;
                if (p.Flower && season == VillageLife.Core.Season.Spring)
                    m = m * Matrix4x4.Scale(Vector3.one * 1.32f);
                for (int part = 0; part < p.Parts.Length; part++)
                {
                    long key = ((((long)protoIdx * 4 + part) * 8 + cell.Band) << 2) | (shadows ? 1L : 0L) | (darkOrbitSide91 ? 2L : 0L);
                    if (!_batches.TryGetValue(key, out var list)) { list = new List<Matrix4x4>(256); _batches[key] = list; }
                    list.Add(m);
                }
                DrawnInstances++;
            }
        }

        void GenerateQueued()
        {
            if (_queue.Count == 0) { _needsInstantBurst85 = false; return; }
            _queue.Sort((a, b) => a.Key.CompareTo(b.Key));
            // Stage 85: on initial startup / Main Menu / save load, finish ALL queued visible cells in one instant burst
            // so forests appear immediately instead of streaming across the planet in a visible wave!
            bool instant = _needsInstantBurst85;
            double budget = instant ? 600.0 : (VillageLife.Core.SimulationClock.FastMode ? 1.5 : (_queue.Count > 25 ? 16.0 : GenBudgetMs));
            _watch.Restart();
            for (int i = 0; i < _queue.Count; i++)
            {
                if (!instant && i > 0 && _watch.Elapsed.TotalMilliseconds > budget) break;
                int id = _queue[i].Value;
                var fresh = Generate(id);
                if (fresh == null) continue;   // ground not ready: the old objects (if any) stay until it is
                fresh.LastSeen = _frame;
                _cells[id] = fresh;
            }
            _watch.Stop();
            _needsInstantBurst85 = false;
        }

        void Draw()
        {
            foreach (var kv in _batches)
            {
                var list = kv.Value;
                if (list.Count == 0) continue;
                long key = kv.Key;
                bool shadows = (key & 1L) == 1L;
                bool darkOrbit = (key & 2L) != 0L;
                long rest = key >> 2;
                int band = (int)(rest % 8);
                rest /= 8;
                int part = (int)(rest % 4);
                int proto = (int)(rest / 4);
                var asset = _protos[proto].Parts[part];
                if (asset == null || asset.Mesh == null) continue;
                var mats = SeasonMaterials(proto, part, band, asset);
                Material darkMat = darkOrbit ? VillageLife.Core.MaterialFactory.GetLit(new Color(0.003f, 0.004f, 0.008f), 0f, 0f) : null;
                int subs = Mathf.Min(asset.Mesh.subMeshCount, mats.Length);
                for (int start = 0; start < list.Count; start += _buffer.Length)
                {
                    int n = Mathf.Min(_buffer.Length, list.Count - start);
                    list.CopyTo(start, _buffer, 0, n);
                    for (int sub = 0; sub < subs; sub++)
                    {
                        var matUse = darkOrbit ? darkMat : mats[sub];
                        if (matUse != null)
                            UnityEngine.Graphics.DrawMeshInstanced(asset.Mesh, sub, matUse, _buffer, n, null,
                                shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, true, 0, null);
                    }
                }
            }
        }

        /// <summary>The materials of a part tinted for the season (same tint as the settlements' nature, SeasonSystem).</summary>
        Material[] SeasonMaterials(int proto, int part, int band, AssetMesh asset)
        {
            long key = ((long)proto * 4 + part) * 8 + band;
            if (_seasonMats.TryGetValue(key, out var m)) return m;
            var p = _protos[proto];
            var src = asset.Materials ?? new Material[0];
            m = new Material[src.Length];
            for (int i = 0; i < m.Length; i++)
                m[i] = _seasonStep >= 0 && p.Foliage
                    ? SeasonSystem.Seasonal(src[i], SeasonSystem.YearOfStep(_seasonStep), true, band / 3f, proto * 31 + i * 7)
                    : src[i];
            _seasonMats[key] = m;
            return m;
        }

        void Evict(Vector3 camPos)
        {
            if (_cells.Count <= MaxCached) return;
            _scratch.Clear();
            Vector3 c = _planet.Center;
            float R = _planet.Data.Radius;
            foreach (var kv in _cells)
                if ((camPos - (c + _cellDir[kv.Key] * R)).magnitude > Mathf.Max(EvictDist, R * 4f) || _frame - kv.Value.LastSeen > 1800) _scratch.Add(kv.Key);
            foreach (int id in _scratch) _cells.Remove(id);
        }
    }
}

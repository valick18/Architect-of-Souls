using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 12, village works done by the villagers on their own (hourly):
    /// - clearing burnt ruins: once 30% of the rebuild is done the charred frame is gone and the house rises again;
    /// - a fenced pasture at the edge of the village as soon as it keeps animals (tame animals graze there by day
    ///   instead of wandering between the houses, and sleep in the pen or the pasture at night);
    /// - roads: paths from the campfire to every finished building, the well, the water, the fishing docks, the
    ///   cemetery and the pasture, and a long road to every ally or trade partner within reach. Dirt at first,
    ///   cobbles with masonry. Rebuilt when something new is connected or the terrain changes.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float PastureRadius = 7.5f;
        public const int MaxPastureLevel = 3;

        /// <summary>Stage 13: radius of the settlement's pasture (+30% per enlargement).</summary>
        public static float PastureRadiusOf(SettlementData s) =>
            PastureRadius * (1f + 0.3f * Mathf.Clamp(s != null ? s.PastureLevel : 0, 0, MaxPastureLevel));

        /// <summary>Stage 13: how many animals the pasture holds before the villagers enlarge it (a barn adds room).</summary>
        public static int PastureCapacity(SettlementData s) =>
            8 + 7 * (s != null ? s.PastureLevel : 0) + (s != null && TechTree.HasBuilding(s, BuildingType.Barn) ? 8 : 0);
        const float RoadWidth = 1.35f;
        const float InterVillageRoadMax = 230f;

        readonly Dictionary<int, GameObject> _pastureViews = new Dictionary<int, GameObject>();
        readonly Dictionary<int, GameObject> _roadViews = new Dictionary<int, GameObject>();
        readonly Dictionary<int, int> _roadSignature = new Dictionary<int, int>();
        bool _roadsDirty;
        bool _terrainHooked;

        int _clearGroundTick68;

        void HourlyVillageWorks(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (!_terrainHooked && _planet != null) { _planet.TerrainChanged += (c, r) => _roadsDirty = true; _terrainHooked = true; }
            // Stage 68: throttle ClearBuiltGround so large 100+ settlements don't spend 75ms every game hour rescanning all trees!
            if (_roadsDirty || ((_clearGroundTick68++ + s.Id) % 4 == 0)) ClearBuiltGround(rt);
            // ruins cleared
            foreach (var b in s.Buildings)
                if (b != null && b.Burned && b.Progress01 >= 0.3f)
                {
                    b.Burned = false;
                    Notifications.Post("«" + s.Name + "»: згарище розчищено, «" + b.Name + "» будують заново", b.Position);
                }
            // Stage 68 (report 224138): livestock pasture never pops out of thin air before a real Pen/Barn is built by builders!
            bool hasBuiltPen = TechTree.HasBuilding(s, BuildingType.Pen) || TechTree.HasBuilding(s, BuildingType.Barn);
            if (!s.HasPasture && hasBuiltPen && rt.TameAnimalCount > 0 && s.Stock.Wood >= 6f && !PastureRebuildWaits(s))
            {
                // Fix pack 5: first a place with a walkable lane to every cemetery fence, else as before
                if (FindFreeSpot(rt, rt.Radius * 0.9f, rt.Radius * 1.7f, PastureRadius + 1.5f, out var spot, d => PastureLaneFree(rt, d)) ||
                    FindFreeSpot(rt, rt.Radius * 0.9f, rt.Radius * 1.7f, PastureRadius + 1.5f, out spot))
                {
                    s.Stock.Wood = Mathf.Max(0f, s.Stock.Wood - 6f);
                    s.Pasture = spot;
                    s.HasPasture = true;
                    Notifications.Post("«" + s.Name + "»: після зведення загону люди обгородили пасовище для худоби", spot);
                }
            }
            // Stage 13: a big herd gets a bigger pasture (up to three times), the fence moves outwards
            if (s.HasPasture && s.PastureLevel < MaxPastureLevel)
            {
                int tame = rt.TameAnimalCount;
                if (tame > PastureCapacity(s) && CanGrowPasture(rt, PastureRadius * (1f + 0.3f * (s.PastureLevel + 1))))
                {
                    s.PastureLevel++;
                    SpawnPasture(s);
                    Notifications.Post("«" + s.Name + "»: худоби стало багато (" + tame + "), люди розширили пасовище й перенесли огорожу", s.Pasture);
                }
            }
            if (s.HasPasture && (!_pastureViews.TryGetValue(s.Id, out var pv) || pv == null)) SpawnPasture(s);
            RepairPastureIfDue(s);   // fix pack: a fence broken by a meteor is mended after a day
            EnsureQuarry(rt);   // Stage 14
            // roads & plaza (deferred during fast-forward so skipping stays silky smooth; rebuilt 1 per frame when done)
            int sig = RoadSignature(rt);
            if (_roadsDirty || !_roadSignature.TryGetValue(s.Id, out var old) || old != sig)
            {
                if (SimulationClock.FastMode)
                {
                    _roadsDirty = true;
                }
                else
                {
                    _roadSignature[s.Id] = sig;
                    BuildRoads(rt);
                }
            }
            if (!SimulationClock.FastMode && _roadsDirty && rt == _runtimes[_runtimes.Count - 1]) _roadsDirty = false;
        }

        /// <summary>Rebuilds at most one dirty settlement's roads/plaza per frame once fast-forward ends.</summary>
        void ProcessDeferredRoads()
        {
            if (!_roadsDirty || SimulationClock.FastMode || _runtimes.Count == 0) return;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                if (rt == null || rt.Data == null || rt.Data.Erased) continue;
                int sig = RoadSignature(rt);
                if (!_roadSignature.TryGetValue(rt.Data.Id, out var old) || old != sig)
                {
                    _roadSignature[rt.Data.Id] = sig;
                    BuildRoads(rt);
                    ClearGroundDetails(rt);
                    return;   // one per frame: zero stutter
                }
            }
            _roadsDirty = false;
        }

        /// <summary>Fast exact ground point on the terrain mesh (~100x faster than Physics.RaycastNonAlloc).</summary>
        Vector3 FastGroundPoint(Vector3 d)
        {
            d.Normalize();
            float R = _planet.Data.Radius;
            var wn = WildNature.Instance;
            if (wn != null && wn.TrySurfaceHeight(d, out float h, out _))
            {
                if (h < R) h = R;
                if (Walkways.TryHeight(d, R, out float deck) && h < R + deck) h = R + deck;
                if (Walkways.TryPlatformTop31(d, R, out float raised) && h < raised) h = raised;
                return _planet.Center + d * h;
            }
            _planet.TryGetGround(d, out var g, out _);
            return g;
        }

        /// <summary>Stage 14: every village with 4+ people has a stone outcrop to quarry within reach.</summary>
        void EnsureQuarry(SettlementRuntime rt)
        {
            if (rt.Population < 4) return;
            float R = _planet.Data.Radius;
            foreach (var n in rt.Nodes)
                if (n != null && n.Type == ResourceType.Stone && SphericalMath.ArcDistance(n.Position, rt.Camp, R) < rt.Radius * 4f) return;
            if (!_natureRoots.TryGetValue(rt.Data.Id, out var nature) || nature == null) return;
            if (!FindFreeSpot(rt, rt.Radius * 1.3f, rt.Radius * 3f, 3f, out var spot)) return;
            var node = CreateNode(rt, ResourceType.Stone, spot, 40f, 0.5f);
            WorldDecorator.SpawnStone(nature, _planet, spot, new System.Random(node.Id * 31 + 7), node);
            Notifications.Post("«" + rt.Data.Name + "»: люди знайшли вихід каменю й почали добувати камінь", spot);
        }

        void ClearVillageWorks()
        {
            _pastureViews.Clear();
            _roadViews.Clear();
            _roadSignature.Clear();
        }

        void RestoreVillageWorks()
        {
            foreach (var rt in _runtimes)
            {
                if (rt.Data.HasPasture) SpawnPasture(rt.Data);
                _roadSignature[rt.Data.Id] = RoadSignature(rt);
                BuildRoads(rt);
            }
        }

        // ---------------------------------------------------------------- pasture

        /// <summary>Fix pack 5: a new pasture at d leaves a walkable lane to the fence of every cemetery.</summary>
        bool PastureLaneFree(SettlementRuntime rt, Vector3 d)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            for (int y = 0; y < YardCount(s); y++)
                if (SphericalMath.ArcDistance(d, YardCenter(s, y), R) < PastureRadius + YardRadius(s, y) + FenceLane) return false;
            return true;
        }

        /// <summary>Stage 13: room for a pasture of the given radius around its current centre (no houses, cemetery, camp or water).</summary>
        bool CanGrowPasture(SettlementRuntime rt, float newR)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            Vector3 p = s.Pasture.normalized;
            if (SphericalMath.ArcDistance(p, s.Center, R) < newR + 3f) return false;
            foreach (var b in s.Buildings)
                if (b != null && SphericalMath.ArcDistance(p, b.Position, R) < newR + BuildingCatalog.Footprint(b.Type) + 0.5f) return false;
            for (int y = 0; y < YardCount(s); y++)
                if (SphericalMath.ArcDistance(p, YardCenter(s, y), R) < newR + YardRadius(s, y) + FenceLane) return false;   // Fix pack 5: a lane between the fences (was 0.5: nobody could pass)
            SphericalMath.TangentBasis(p, out var t1, out var t2);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                if (_planet.Data.IsWater(SphericalMath.Rotate(p, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), newR / R))) return false;
            }
            return true;
        }

        void SpawnPasture(SettlementData s)
        {
            if (!_roots.TryGetValue(s.Id, out var root) || root == null) return;
            if (_pastureViews.TryGetValue(s.Id, out var oldView) && oldView != null) Destroy(oldView);
            var go = new GameObject("Pasture");
            go.transform.SetParent(root.transform, false);
            Vector3 up = s.Pasture.normalized;
            _planet.TryGetGround(up, out var g, out _);
            SphericalMath.TangentBasis(up, out var t1, out _);
            Vector3 toCamp = SphericalMath.ProjectTangent(s.Center - up, up, t1);
            Quaternion pRot = Quaternion.LookRotation(toCamp, up);
            if (Mathf.Abs(s.PastureYaw81) > 0.01f) pRot = pRot * Quaternion.Euler(0f, s.PastureYaw81, 0f);
            go.transform.SetPositionAndRotation(g, pRot);
            var post = MaterialFactory.Get(new Color(0.42f, 0.29f, 0.18f));
            var rail = MaterialFactory.Get(new Color(0.55f, 0.41f, 0.26f));
            var hay = MaterialFactory.Get(new Color(0.86f, 0.74f, 0.38f));
            var water = MaterialFactory.GetLit(new Color(0.35f, 0.55f, 0.8f), 0.8f, 0f);
            float R = _planet.Data.Radius;
            float pr = PastureRadiusOf(s);
            int posts = 30 + 8 * Mathf.Clamp(s.PastureLevel, 0, MaxPastureLevel);
            for (int i = 0; i < posts; i++)
            {
                if (i == 0 || i == posts - 1) continue;   // the gate faces the village
                float a = i * Mathf.PI * 2f / posts;
                Vector3 local = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * pr;
                Vector3 wp = go.transform.TransformPoint(local);
                _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
                float dy = go.transform.InverseTransformPoint(gp).y;
                PrimitiveFactory.Create("Post", PrimitiveType.Cube, go.transform, new Vector3(local.x, dy + 0.5f, local.z), new Vector3(0.14f, 1.1f, 0.14f), post);
                if (i == posts - 2) continue;
                // Stage 32 (report: the fence of the pasture fell apart on a slope): every rail was level at the height of
                // its first post, so on a slope it hung in the air at one end and went into the ground at the other, with
                // steps between the spans. Now each rail runs from the post it starts at to the next post, at the ground
                // height of both.
                float a2 = (i + 1) * Mathf.PI * 2f / posts;
                Vector3 local2 = new Vector3(Mathf.Sin(a2), 0f, Mathf.Cos(a2)) * pr;
                Vector3 wp2 = go.transform.TransformPoint(local2);
                _planet.TryGetGround(_planet.DirectionOf(wp2), out var gp2, out _);
                float dy2 = go.transform.InverseTransformPoint(gp2).y;
                for (int k = 0; k < 2; k++)
                {
                    float hk = 0.4f + k * 0.42f;
                    Vector3 r0 = new Vector3(local.x, dy + hk, local.z), r1 = new Vector3(local2.x, dy2 + hk, local2.z);
                    Vector3 span = r1 - r0;
                    if (span.sqrMagnitude < 1e-6f) continue;
                    var r = PrimitiveFactory.Create("Rail", PrimitiveType.Cube, go.transform, (r0 + r1) * 0.5f, new Vector3(0.07f, 0.08f, span.magnitude + 0.06f), rail);
                    r.transform.localRotation = Quaternion.LookRotation(span, Vector3.up);
                }
            }
            // Fix pack: hay and troughs stand on the real ground under them (they hung in the air on a slope)
            float GroundY(float x, float z)
            {
                Vector3 wp = go.transform.TransformPoint(new Vector3(x, 0f, z));
                _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
                return go.transform.InverseTransformPoint(gp).y - 0.05f;
            }
            PrimitiveFactory.Create("Hay", PrimitiveType.Cylinder, go.transform, new Vector3(-2f, GroundY(-2f, -1.5f) + 0.45f, -1.5f), new Vector3(1.1f, 0.45f, 1.1f), hay);
            float ty = GroundY(2.2f, -0.8f);
            PrimitiveFactory.Create("Trough", PrimitiveType.Cube, go.transform, new Vector3(2.2f, ty + 0.25f, -0.8f), new Vector3(1.6f, 0.4f, 0.6f), post);
            PrimitiveFactory.Create("TroughWater", PrimitiveType.Cube, go.transform, new Vector3(2.2f, ty + 0.465f, -0.8f), new Vector3(1.4f, 0.05f, 0.45f), water);
            // Stage 13: a bigger pasture gets more hay and a second trough
            for (int k = 1; k <= Mathf.Clamp(s.PastureLevel, 0, MaxPastureLevel); k++)
            {
                float a = k * 2.1f;
                Vector3 h = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * pr * 0.55f;
                PrimitiveFactory.Create("Hay", PrimitiveType.Cylinder, go.transform, new Vector3(h.x, GroundY(h.x, h.z) + 0.45f, h.z), new Vector3(1.1f, 0.45f, 1.1f), hay);
            }
            if (s.PastureLevel >= 2)
            {
                float t2y = GroundY(-pr * 0.4f, pr * 0.2f);
                PrimitiveFactory.Create("Trough", PrimitiveType.Cube, go.transform, new Vector3(-pr * 0.4f, t2y + 0.25f, pr * 0.2f), new Vector3(1.6f, 0.4f, 0.6f), post);
                PrimitiveFactory.Create("TroughWater", PrimitiveType.Cube, go.transform, new Vector3(-pr * 0.4f, t2y + 0.465f, pr * 0.2f), new Vector3(1.4f, 0.05f, 0.45f), water);
            }
            _pastureViews[s.Id] = go;
        }

        // ---------------------------------------------------------------- roads

        struct RoadLeg { public Vector3 A, B; public bool Long; }

        int RoadSignature(SettlementRuntime rt)
        {
            var s = rt.Data;
            int h = 17 + (TechTree.Has(s, TechId.Masonry) ? 7 : 0) + (rt.Population >= 3 ? 1000 : 0) + PlazaLevelFor(rt) * 101;   // Stage 24: the square
            foreach (var b in s.Buildings) if (b != null && b.Usable) h = h * 31 + b.Id;
            h = h * 31 + YardCount(s) * 3 + Mathf.RoundToInt(YardRadius(s, 0) * 2f) * 13 + (s.HasPasture ? 5 + s.PastureLevel * 11 : 0);   // Stage 26: a grown fence moves the gate
            if (s.Allies != null) foreach (int a in s.Allies) h = h * 31 + a;
            h = h * 31 + s.TradesDone / 3;
            return h;
        }

        void CollectRoadLegs(SettlementRuntime rt, List<RoadLeg> legs)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            Vector3 c = s.Center.normalized;
            if (rt.Population < 3) return;
            var doors = new List<(BuildingData b, Vector3 door)>();
            foreach (var b in s.Buildings)
            {
                if (b == null || !b.Usable || b.Burned) continue;
                Vector3 door = b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition.normalized : SphericalMath.MoveTowards(b.Position, c, (BuildingCatalog.Footprint(b.Type) + 0.9f) / R);
                doors.Add((b, door));
                float dc = SphericalMath.ArcDistance(door, c, R);
                bool hub = b.Type == BuildingType.Storehouse || b.Type == BuildingType.Granary || b.Type == BuildingType.Well || b.Type == BuildingType.Tavern || b.Type == BuildingType.Shrine;
                if (dc < 18f || hub) legs.Add(new RoadLeg { A = c, B = door });
            }
            // Organic village street network: connect each building to its 2 nearest neighboring buildings
            for (int i = 0; i < doors.Count; i++)
            {
                var (bi, di) = doors[i];
                int best1 = -1, best2 = -1;
                float d1 = 15f, d2 = 15f;
                for (int j = 0; j < doors.Count; j++)
                {
                    if (i == j) continue;
                    float dist = SphericalMath.ArcDistance(di, doors[j].door, R);
                    if (dist < 2.2f) continue;
                    if (dist < d1) { d2 = d1; best2 = best1; d1 = dist; best1 = j; }
                    else if (dist < d2) { d2 = dist; best2 = j; }
                }
                if (best1 >= 0 && (bi.Id < doors[best1].b.Id || best1 < i))
                    legs.Add(new RoadLeg { A = di, B = doors[best1].door });
                if (best2 >= 0 && bi.Id < doors[best2].b.Id)
                    legs.Add(new RoadLeg { A = di, B = doors[best2].door });
            }
            if (s.Market34.sqrMagnitude > 0.5f)
                legs.Add(new RoadLeg { A = c, B = s.Market34.normalized });
            ResourceNode water = null, fish = null;
            float bw = float.MaxValue, bf = float.MaxValue;
            foreach (var n in rt.Nodes)
            {
                if (n == null) continue;
                float d = SphericalMath.ArcDistance(n.Position, c, R);
                if (n.Type == ResourceType.Water && d < bw) { bw = d; water = n; }
                if (n.Type == ResourceType.Fish && d < bf) { bf = d; fish = n; }
            }
            if (water != null && bw < s.Radius * 3f) legs.Add(new RoadLeg { A = c, B = SphericalMath.MoveTowards(water.Position, c, 1.5f / R) });
            if (fish != null && bf < s.Radius * 3f && (water == null || SphericalMath.ArcDistance(fish.Position, water.Position, R) > 6f))
                legs.Add(new RoadLeg { A = c, B = SphericalMath.MoveTowards(fish.Position, c, 1.2f / R) });
            for (int y = 0; y < YardCount(s); y++)   // Stage 13: to the gate of every cemetery
                legs.Add(new RoadLeg { A = c, B = SphericalMath.MoveTowards(YardCenter(s, y), YardToward(s, y), (YardRadius(s, y) + 0.6f) / R) });   // Stage 26: to its gate
            if (s.HasPasture) legs.Add(new RoadLeg { A = c, B = SphericalMath.MoveTowards(s.Pasture, c, (PastureRadiusOf(s) + 0.6f) / R) });
            // Inter-village roads: connect nearby settlements, allies and trade partners
            foreach (var o in _settlements)
            {
                if (o == null || o == s || o.Erased || o.Id < s.Id) continue;
                float dist = SphericalMath.ArcDistance(o.Center, c, R);
                if (dist > InterVillageRoadMax) continue;
                bool ally = s.Allies != null && s.Allies.Contains(o.Id);
                bool trade = s.TradesDone >= 1 && AreInContact(s, o);
                bool nearby = dist < 130f && AreInContact(s, o);
                if (!ally && !trade && !nearby) continue;
                legs.Add(new RoadLeg { A = SphericalMath.MoveTowards(c, o.Center, 2.5f / R), B = SphericalMath.MoveTowards(o.Center, c, 2.5f / R), Long = true });
            }
        }

        void BuildRoads(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (_roadViews.TryGetValue(s.Id, out var oldGo) && oldGo != null) Destroy(oldGo);
            _roadViews.Remove(s.Id);
            if (!_roots.TryGetValue(s.Id, out var root) || root == null) return;
            BuildPlaza(rt);   // Stage 24: keep the campfire square
            // Stage 67: settlement roads temporarily disabled because road strips rendered incorrectly on curved/uneven terrain
            return;
#pragma warning disable CS0162
            var legs = new List<RoadLeg>();
            CollectRoadLegs(rt, legs);
            if (legs.Count == 0) return;
            bool stone = s.PlazaLevel >= 2;   // Stage 24: stone paths with a stone square; fix pack 3: they follow the paving back down
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            foreach (var leg in legs) AddRoadStrip(rt, leg, verts, normals, tris);
            if (verts.Count < 4) return;
            var mesh = new Mesh { name = "Roads_" + s.Id };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("Roads");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            // Stage 43: bright, unmistakable cobblestone grey so stone roads stand out cleanly on every terrain
            mr.sharedMaterial = MaterialFactory.Get(new Color(0.76f, 0.77f, 0.78f), 0.28f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<RoadMeshOwner>().Mesh = mesh;
            _roadViews[s.Id] = go;
        }

        void AddRoadStrip(SettlementRuntime rt, RoadLeg leg, List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            float R = _planet.Data.Radius;
            float len = SphericalMath.ArcDistance(leg.A, leg.B, R);
            if (len < 1.5f) return;
            float step = leg.Long ? 1.6f : 0.8f;
            int n = Mathf.Max(2, Mathf.CeilToInt(len / step));
            float half = (leg.Long ? RoadWidth * 1.15f : RoadWidth * 0.92f) * 0.5f;
            int prev = -1;
            var s = rt.Data;
            float square = _plazaRadius.TryGetValue(s.Id, out var pr) ? Mathf.Max(2.0f, pr - 0.4f) : 2.0f;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                Vector3 d = Vector3.Slerp(leg.A.normalized, leg.B.normalized, f).normalized;
                bool skip = _planet.Data.IsWater(d) || SphericalMath.ArcDistance(d, s.Center, R) < square;   // Stage 25: long roads too start at the edge of the paving
                if (!skip && !leg.Long)
                    foreach (var b in s.Buildings)
                    {
                        if (b == null) continue;
                        float br = b.Type == BuildingType.Farm ? FieldHalf * 1.38f : BuildingCatalog.Footprint(b.Type) * 0.92f;
                        if (SphericalMath.ArcDistance(d, b.Position, R) < br) { skip = true; break; }
                    }
                if (skip) { prev = -1; continue; }
                Vector3 ahead = Vector3.Slerp(leg.A.normalized, leg.B.normalized, Mathf.Min(1f, f + 0.01f)).normalized;
                Vector3 fwd = SphericalMath.ProjectTangent(ahead - d, d, Vector3.forward);
                if (f >= 1f) fwd = SphericalMath.ProjectTangent(d - Vector3.Slerp(leg.A.normalized, leg.B.normalized, 0.99f), d, Vector3.forward);
                Vector3 side = Vector3.Cross(d, fwd).normalized;
                float wobble = leg.Long ? 0f : Mathf.Sin(f * 17f + leg.B.x * 40f) * 0.06f;
                Vector3 l = SphericalMath.Rotate(d, side, (half + wobble) / R);
                Vector3 r = SphericalMath.Rotate(d, -side, (half - wobble) / R);
                Vector3 gl = FastGroundPoint(l);
                Vector3 gr = FastGroundPoint(r);
                Vector3 gc = FastGroundPoint(d);
                Vector3 up = d;
                // Stage 43: higher lift + 3-point envelope so cobble roads never sink into uneven terrain triangles
                float lift = 0.11f;
                float hl = Vector3.Dot(gl - _planet.Center, up);
                float hr = Vector3.Dot(gr - _planet.Center, up);
                float hc = Vector3.Dot(gc - _planet.Center, up);
                float maxH = Mathf.Max(hc, Mathf.Max(hl, hr));
                gl += up * (lift + Mathf.Max(0f, maxH - hl) * 0.65f);
                gr += up * (lift + Mathf.Max(0f, maxH - hr) * 0.65f);
                int vi = verts.Count;
                verts.Add(gl); verts.Add(gr);
                normals.Add(up); normals.Add(up);
                if (prev >= 0)
                {
                    tris.Add(prev); tris.Add(vi); tris.Add(prev + 1);
                    tris.Add(prev + 1); tris.Add(vi); tris.Add(vi + 1);
                }
                prev = vi;
            }
        }
    }

    /// <summary>Destroys the procedural road mesh with its GameObject.</summary>
    public sealed class RoadMeshOwner : MonoBehaviour
    {
        public Mesh Mesh;
        void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
    }
}

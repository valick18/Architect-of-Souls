using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Individual decorative/renewable trees planted one by one beside houses inside a settlement,
    /// each framed by a neat ring of sculpted garden stones with rich soil inside.
    /// Never overlaps buildings, other tree rings, markets, pastures, cemeteries, or existing trees.
    /// Automatically cleans up legacy giant 7-hole circles from older Stage 40 saves.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float GroveRadius40 = 1.15f;
        const float TreeWellMinSpacing40 = 5.2f;
        const int MaxGroves40 = 16;

        sealed class GroveJob40 { public int VillagerId, NodeId, SettlementId; public double Started, LastOrder; }
        readonly List<GroveJob40> _groveJobs40 = new List<GroveJob40>();
        readonly Dictionary<long, GameObject> _groveViews40 = new Dictionary<long, GameObject>();
        readonly Dictionary<int, int> _groveTriedHour40 = new Dictionary<int, int>();
        int _groveViewFrame40;

        static List<Grove40> GrovesOf40(SettlementData s)
        {
            if (s.Groves40 == null) s.Groves40 = new List<Grove40>();
            return s.Groves40;
        }

        static long GroveKey40(int settlementId, int index) => (long)settlementId * 64 + index;

        /// <summary>True if this resource node belongs to a stone-ringed house tree (protected from plaza clearing).</summary>
        bool IsGrovePlot40(SettlementData s, int nodeId)
        {
            if (s == null || s.Groves40 == null) return false;
            for (int i = 0; i < s.Groves40.Count; i++)
            {
                var g = s.Groves40[i];
                if (g != null && g.Plots != null && g.Plots.Contains(nodeId)) return true;
            }
            return false;
        }

        int GrovesWanted40(SettlementRuntime rt)
        {
            if (rt == null || rt.Population < 4) return 0;
            int huts = 0;
            foreach (var b in rt.Data.Buildings)
                if (b != null && b.Usable && b.Type == BuildingType.Hut) huts++;
            if (huts < 2) return 0;
            return Mathf.Min(MaxGroves40, Mathf.Max(1, huts / 2));
        }

        /// <summary>True when a footprint of this size at d would cover a stone-ringed house tree.</summary>
        bool GroveBlocks40(SettlementRuntime rt, Vector3 d, float foot)
        {
            var gs = rt.Data.Groves40;
            if (gs == null || gs.Count == 0) return false;
            float R = _planet.Data.Radius;
            foreach (var g in gs)
                if (g != null && SphericalMath.ArcDistance(d, g.Center, R) < g.Radius + foot + 1.0f) return true;
            return false;
        }

        /// <summary>Removes legacy giant 7-hole groves (radius > 2.2) from older saves so neat house tree-wells replace them.</summary>
        void CleanupLegacyGroves40(SettlementRuntime rt)
        {
            var s = rt?.Data;
            if (s == null || s.Groves40 == null || s.Groves40.Count == 0) return;
            bool removedAny = false;
            for (int i = s.Groves40.Count - 1; i >= 0; i--)
            {
                var g = s.Groves40[i];
                if (g == null || g.Radius > 2.2f || (g.Plots != null && g.Plots.Count > 1))
                {
                    if (g != null && g.Plots != null)
                    {
                        foreach (int id in g.Plots)
                        {
                            var n = rt.GetNode(id);
                            if (n != null && n.Felled && n.Growth < 0.2f) rt.RemoveNode(n);
                        }
                    }
                    s.Groves40.RemoveAt(i);
                    removedAny = true;
                }
            }
            if (removedAny)
            {
                // Destroy all old grove views for this settlement; remaining valid ones will respawn cleanly
                for (int i = 0; i < 32; i++)
                {
                    long key = GroveKey40(s.Id, i);
                    if (_groveViews40.TryGetValue(key, out var go) && go != null) Destroy(go);
                    _groveViews40.Remove(key);
                }
            }
        }

        // ------------------------------------------------------------------ hourly

        void HourlyGroves40(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s == null || s.Erased || rt.Population == 0) return;
            CleanupLegacyGroves40(rt);
            var groves = GrovesOf40(s);
            // a felled tree whose logs were carried away: the stone ring waits for a new sapling
            foreach (var g in groves)
            {
                if (g == null || g.Plots == null) continue;
                foreach (int id in g.Plots)
                {
                    var n = rt.GetNode(id);
                    if (n != null && n.Felled && n.Amount < 1f && n.Growth >= 0f && n.Growth < 0.15f) n.Growth = -1f;
                }
            }
            int hourKey = (int)(_clock.State.TotalMinutes / 60.0);
            if (groves.Count < GrovesWanted40(rt) && (!_groveTriedHour40.TryGetValue(s.Id, out int tried) || hourKey - tried >= 4))
            {
                _groveTriedHour40[s.Id] = hourKey;
                TryFoundGrove40(rt);
            }
            if (rt.IsNightAt(s.Center) || _clock.State.Season == Season.Winter) return;
            int busy = 0;
            foreach (var j in _groveJobs40) if (j.SettlementId == s.Id) busy++;
            if (busy >= 2) return;
            ResourceNode plot = null;
            foreach (var g in groves)
            {
                if (g == null || g.Plots == null) continue;
                foreach (int id in g.Plots)
                {
                    var n = rt.GetNode(id);
                    if (n == null || n.Growth >= 0f) continue;
                    bool taken = false;
                    foreach (var j in _groveJobs40) if (j.NodeId == n.Id) { taken = true; break; }
                    if (!taken) { plot = n; break; }
                }
                if (plot != null) break;
            }
            if (plot == null) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            VillagerData best = null;
            float bestScore = float.MaxValue;
            foreach (var v in rt.Residents)
            {
                if (!CanPlant27(rt, v, now)) continue;
                bool already = false;
                foreach (var j in _groveJobs40) if (j.VillagerId == v.Id) { already = true; break; }
                foreach (var j in _planting27) if (j.VillagerId == v.Id) { already = true; break; }
                if (already) continue;
                float score = SphericalMath.ArcDistance(v.Position, plot.Position, R) - v.Traits.Diligence * 10f;
                if (score < bestScore) { bestScore = score; best = v; }
            }
            if (best == null) return;
            if (s.Detail != SimulationDetail.Full)
            {
                Plant40(rt, best, plot, false);   // nobody watches: the sapling is planted without the walk
                return;
            }
            if (!_brain.OrderMove(best, rt, plot.Position)) return;
            _groveJobs40.Add(new GroveJob40 { VillagerId = best.Id, NodeId = plot.Id, SettlementId = s.Id, Started = now, LastOrder = now });
        }

        void Plant40(SettlementRuntime rt, VillagerData v, ResourceNode n, bool seen)
        {
            n.Felled = true;
            n.Amount = 0f;
            n.Growth = 0.04f;   // Stage 90: planted as a tiny seed/sprout; emerges gradually after the planter walks away!
            if (v == null) return;
            Karma.Good(v, 1, "посадив(ла) дерево біля хати");
            AddHistory(v, _clock.State.Day, "посадил" + (v.Gender == Gender.Female ? "а" : "") + " дерево біля хати");
            if (!seen) return;
            HoldVillager(v, 40f, n.Position);
            VillagerView.Play(v.Id, Gesture.Dig, 3.5f);
            VillagerView.Queue(v.Id, Gesture.HerbPick, 3f);
            if (_planet.TryGetGround(n.Position, out var g, out _)) GestureFx.Dust(g, n.Position.normalized);
        }

        /// <summary>Every tick: a planter who reached the spot plants the sapling.</summary>
        void TickGroves40()
        {
            if (++_groveViewFrame40 % 180 == 0) EnsureGroveViews40();
            if (_groveJobs40.Count == 0) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            for (int i = _groveJobs40.Count - 1; i >= 0; i--)
            {
                var j = _groveJobs40[i];
                var rt = GetRuntime(j.SettlementId);
                var v = GetVillager(j.VillagerId);
                var n = rt != null ? rt.GetNode(j.NodeId) : null;
                if (rt == null || n == null || v == null || !v.Alive || n.Growth >= 0f || now - j.Started > 300.0 || v.Possessed || v.Undertaker || VillagerBrain.HasUrgentNeed(v))
                {
                    _groveJobs40.RemoveAt(i);
                    continue;
                }
                if (SphericalMath.ArcDistance(v.Position, n.Position, R) <= 1.9f)
                {
                    Plant40(rt, v, n, true);
                    _groveJobs40.RemoveAt(i);
                    continue;
                }
                if (v.Action != ActionType.MoveOrder && now - j.LastOrder > 30.0)
                {
                    if (!CanPlant27(rt, v, now)) { _groveJobs40.RemoveAt(i); continue; }
                    j.LastOrder = now;
                    _brain.OrderMove(v, rt, n.Position);
                }
            }
        }

        // ------------------------------------------------------------------ placing a single stone-ringed tree beside a house

        bool GroveSpotOk40(SettlementRuntime rt, Vector3 d)
        {
            var data = _planet.Data;
            float R = data.Radius;
            if (data.IsWater(d) || data.IsWaterRaw(d)) return false;
            if (Walkways.Covers(d, R)) return false;
            float e0 = data.ElevationAt(d);
            SphericalMath.TangentBasis(d, out var t1, out var t2);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                Vector3 q = SphericalMath.Rotate(d, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), (GroveRadius40 + 0.4f) / R);
                if (data.IsWaterRaw(q)) return false;
                if (Mathf.Abs(data.ElevationAt(q) - e0) > 1.1f) return false;
            }
            if (!IsGoodSpot(rt, d, GroveRadius40, BuildingType.Garden)) return false;   // clear of buildings, square, yards, gates, market
            var s = rt.Data;
            if (s.Market34.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(d, s.Market34, R) < GroveRadius40 + 7.5f) return false;
            // keep comfortable spacing between tree wells so crowns never collide
            var gs = s.Groves40;
            if (gs != null)
                foreach (var g in gs)
                    if (g != null && SphericalMath.ArcDistance(d, g.Center, R) < TreeWellMinSpacing40) return false;
            // never overlap existing trees, bushes or rocks
            foreach (var n in rt.Nodes)
                if (n != null && SphericalMath.ArcDistance(d, n.Position, R) < 3.2f) return false;
            return true;
        }

        void TryFoundGrove40(SettlementRuntime rt)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            var huts = new List<BuildingData>();
            foreach (var b in s.Buildings)
                if (b != null && b.Usable && b.Type == BuildingType.Hut) huts.Add(b);
            if (huts.Count == 0) return;

            // Shuffle houses so trees spread evenly around the settlement
            for (int i = huts.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                var tmp = huts[i]; huts[i] = huts[j]; huts[j] = tmp;
            }

            float hutFoot = BuildingCatalog.Footprint(BuildingType.Hut);
            Vector3? found = null;
            for (int hi = 0; hi < huts.Count && !found.HasValue; hi++)
            {
                var h = huts[hi];
                // Skip houses that already have a nearby stone-ringed tree
                bool hasTree = false;
                if (s.Groves40 != null)
                    foreach (var existing in s.Groves40)
                        if (existing != null && SphericalMath.ArcDistance(h.Position, existing.Center, R) < 7.2f) { hasTree = true; break; }
                if (hasTree) continue;

                Vector3 hp = h.Position.normalized;
                SphericalMath.TangentBasis(hp, out var t1, out var t2);
                float baseAng = (float)_rng.NextDouble() * Mathf.PI * 2f;
                for (float dist = hutFoot + GroveRadius40 + 2.2f; dist <= hutFoot + GroveRadius40 + 3.8f && !found.HasValue; dist += 0.8f)
                {
                    for (int k = 0; k < 10; k++)
                    {
                        float a = baseAng + k * Mathf.PI * 2f / 10f;
                        Vector3 d = SphericalMath.Rotate(hp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / R);
                        if (GroveSpotOk40(rt, d)) { found = d; break; }
                    }
                }
            }
            if (!found.HasValue) return;

            Vector3 c = found.Value.normalized;
            var g = new Grove40 { Center = c, Radius = GroveRadius40, FoundedDay = _clock.State.Day };
            var nature = NatureOf30(rt);
            var n = CreateNode(rt, ResourceType.Wood, c, 0f, 1f);
            n.MaxAmount = 20f;
            n.Felled = true;
            n.Growth = -1f;   // an empty stone tree-well: a villager plants a sapling here
            g.Plots.Add(n.Id);
            var biome = _planet.Data.Sample(c).Biome;
            if (biome == Biome.Desert || biome == Biome.Beach || biome == Biome.Seabed || biome == Biome.Snow) biome = Biome.Grassland;
            if (nature != null) WorldDecorator.SpawnTree(nature, _planet, c, new System.Random(n.Id * 31 + 7), n, biome);

            var groves = GrovesOf40(s);
            groves.Add(g);
            SpawnGroveView40(rt, g, groves.Count - 1);
            if (groves.Count == 1)
                Notifications.Post("«" + s.Name + "»: мешканці почали викладати камінчиками клумби біля хат і висаджувати дерева", c);
        }

        // ------------------------------------------------------------------ decorative stone ring + garden soil

        void EnsureGroveViews40()
        {
            foreach (var rt in _runtimes)
            {
                var s = rt?.Data;
                if (s == null || s.Groves40 == null || s.Groves40.Count == 0) continue;
                if (s.Erased) { s.Groves40.Clear(); continue; }
                CleanupLegacyGroves40(rt);
                for (int i = 0; i < s.Groves40.Count; i++)
                    if (s.Groves40[i] != null && (!_groveViews40.TryGetValue(GroveKey40(s.Id, i), out var go) || go == null))
                        SpawnGroveView40(rt, s.Groves40[i], i);
            }
        }

        static readonly Color GroveStoneA40 = new Color(0.64f, 0.61f, 0.56f), GroveStoneB40 = new Color(0.50f, 0.48f, 0.44f);
        static readonly Color GroveStoneWarm40 = new Color(0.66f, 0.59f, 0.50f);
        static readonly Color GroveMoss40 = new Color(0.38f, 0.52f, 0.28f), GroveSoil40 = new Color(0.32f, 0.22f, 0.14f);

        void SpawnGroveView40(SettlementRuntime rt, Grove40 g, int index)
        {
            var root = RootOf30(rt.Data.Id);
            if (root == null || g == null) return;
            long key = GroveKey40(rt.Data.Id, index);
            if (_groveViews40.TryGetValue(key, out var old) && old != null) Destroy(old);
            float R = _planet.Data.Radius;
            Vector3 c = g.Center.normalized;
            _planet.TryGetGround(c, out var cg, out var cnrm);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, c);
            Matrix4x4 toLocal = Matrix4x4.TRS(cg, rot, Vector3.one).inverse;
            var b = new MeshBuilder();
            int a = b.Col(GroveStoneA40), sb = b.Col(GroveStoneB40), warm = b.Col(GroveStoneWarm40);
            int moss = b.Col(GroveMoss40), soil = b.Col(GroveSoil40);
            var rng = new System.Random(rt.Data.Id * 7919 + index * 131 + 17);
            SphericalMath.TangentBasis(c, out var t1, out var t2);

            float ringR = Mathf.Clamp(g.Radius * 0.90f, 0.85f, 1.15f);
            int count = 12;
            for (int k = 0; k < count; k++)
            {
                float ang = (k + ((float)rng.NextDouble() - 0.5f) * 0.18f) * Mathf.PI * 2f / count;
                Vector3 d = SphericalMath.Rotate(c, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), ringR / R);
                _planet.TryGetGround(d, out var p, out var nrm);
                Vector3 lp = toLocal.MultiplyPoint3x4(p);
                Vector3 lup = toLocal.MultiplyVector(Vector3.Slerp(d, nrm, 0.5f)).normalized;
                float s = 0.20f + (float)rng.NextDouble() * 0.08f;
                int primary = k % 3 == 0 ? warm : a;
                // Align stone tangentially along the circle so it looks neatly hand-laid
                Quaternion stoneRot = Quaternion.FromToRotation(Vector3.up, lup) * Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + ((float)rng.NextDouble() - 0.5f) * 18f, 0f);
                b.SetTRS(lp + lup * (0.06f + s * 0.35f), stoneRot, new Vector3(s * 0.95f, s * 0.78f, s * 1.38f));
                b.Blob(Vector3.zero, Vector3.one, 0, 0.22f, 4000 + k + index * 97, primary, sb, 0.45f, -0.45f, k % 4 == 0 ? moss : -1);
            }
            // Rich dark garden soil neatly filling the inside of the stone ring (raised slightly above paving so no Z-fighting)
            Vector3 soilUp = toLocal.MultiplyVector(Vector3.Slerp(c, cnrm, 0.5f)).normalized;
            b.SetTRS(soilUp * 0.075f, Quaternion.FromToRotation(Vector3.up, soilUp), Vector3.one);
            b.Cylinder(Vector3.zero, ringR * 0.94f, ringR * 0.84f, 0.08f, 12, soil);

            b.ResetTransform();
            var asset = b.Build("Grove40");
            var go = new GameObject("Grove40_" + index);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(cg, rot);
            go.AddComponent<MeshFilter>().sharedMesh = asset.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = asset.Materials;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<RoadMeshOwner>().Mesh = asset.Mesh;
            _groveViews40[key] = go;
        }

        void ForgetGroves40(SettlementData s)
        {
            if (s == null) return;
            if (s.Groves40 != null)
                for (int i = 0; i < s.Groves40.Count; i++)
                {
                    long key = GroveKey40(s.Id, i);
                    if (_groveViews40.TryGetValue(key, out var go) && go != null) Destroy(go);
                    _groveViews40.Remove(key);
                }
            s.Groves40?.Clear();
            _groveJobs40.RemoveAll(j => j.SettlementId == s.Id);
        }
    }
}

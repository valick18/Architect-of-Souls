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
    /// Stage 40 (owner: «у поселеннях біля хатів люди саджали дерева, бо чим більше поселення розростається тим менше
    /// дерев; ділянки-зони, де ростуть дерева, обкладені камінням»): GROVES.
    ///
    /// Why the trees vanished: every new house, field or yard is laid out over the trees of the village (the builders
    /// clear them, IsGoodSpot ignores trees) and nothing gave them back except a rare sapling by a house (Stage 34, only
    /// while the camera watched the village).
    ///
    /// Now a village keeps groves: round plots ringed with stones (one per 20 people, up to four, from 6 people on).
    /// - A grove has seven planting spots (the middle one and six round it, 3.4 units apart, so the crowns do not
    ///   grow into each other). Each spot is a wood resource node.
    /// - Empty spots are planted by the villagers one by one (by day, not in winter): a free adult walks there, digs and
    ///   plants a sapling. A village the camera does not watch plants without the walk.
    /// - A sapling grows into a full tree in about a week (the usual growth of felled trees).
    /// - A grown grove tree is felled for wood like any other tree. When its logs are carried away the spot becomes
    ///   empty again and is replanted: the grove is a renewable wood lot.
    /// - Nothing is built on a grove (IsGoodSpot), and the grove is placed only on free, dry, fairly level land
    ///   outside the square, the market, yards and gates.
    /// - Groves are saved with the settlement (SettlementData.Groves40); the stones and soil pits are one mesh per grove.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float GroveRadius40 = 5.2f;
        const float GroveSpacing40 = 3.4f;
        const int MaxGroves40 = 4;

        sealed class GroveJob40 { public int VillagerId, NodeId, SettlementId; public double Started, LastOrder; }
        readonly List<GroveJob40> _groveJobs40 = new List<GroveJob40>();
        readonly Dictionary<long, GameObject> _groveViews40 = new Dictionary<long, GameObject>();
        readonly Dictionary<int, int> _groveTriedDay40 = new Dictionary<int, int>();
        int _groveViewFrame40;

        static List<Grove40> GrovesOf40(SettlementData s)
        {
            if (s.Groves40 == null) s.Groves40 = new List<Grove40>();
            return s.Groves40;
        }

        static long GroveKey40(int settlementId, int index) => (long)settlementId * 64 + index;

        int GrovesWanted40(SettlementRuntime rt) => rt.Population < 6 ? 0 : Mathf.Min(MaxGroves40, 1 + rt.Population / 20);

        /// <summary>True when a footprint of this size at d would cover a grove (nothing is built there).</summary>
        bool GroveBlocks40(SettlementRuntime rt, Vector3 d, float foot)
        {
            var gs = rt.Data.Groves40;
            if (gs == null || gs.Count == 0) return false;
            float R = _planet.Data.Radius;
            foreach (var g in gs)
                if (g != null && SphericalMath.ArcDistance(d, g.Center, R) < g.Radius + foot + 1.2f) return true;
            return false;
        }

        // ------------------------------------------------------------------ hourly

        void HourlyGroves40(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s == null || s.Erased || rt.Population == 0) return;
            var groves = GrovesOf40(s);
            // a felled grove tree whose logs were carried away: the spot is cleared and waits for a new sapling
            foreach (var g in groves)
            {
                if (g == null || g.Plots == null) continue;
                foreach (int id in g.Plots)
                {
                    var n = rt.GetNode(id);
                    if (n != null && n.Felled && n.Amount < 1f && n.Growth >= 0f && n.Growth < 0.15f) n.Growth = -1f;
                }
            }
            int day = _clock.State.Day;
            if (groves.Count < GrovesWanted40(rt) && (!_groveTriedDay40.TryGetValue(s.Id, out int tried) || tried != day))
            {
                _groveTriedDay40[s.Id] = day;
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
            n.Growth = 0.16f;   // a visible sapling at once (ResourceNodeView shows saplings from 0.15)
            if (v == null) return;
            Karma.Good(v, 1, "посадив(ла) дерево в гаю");
            AddHistory(v, _clock.State.Day, "посадил" + (v.Gender == Gender.Female ? "а" : "") + " дерево в гаю");
            if (!seen) return;
            HoldVillager(v, 40f, n.Position);
            VillagerView.Play(v.Id, Gesture.Dig, 3.5f);
            VillagerView.Queue(v.Id, Gesture.HerbPick, 3f);
            if (_planet.TryGetGround(n.Position, out var g, out _)) GestureFx.Dust(g, n.Position.normalized);
        }

        /// <summary>Every tick: a planter who reached the spot plants the sapling.</summary>
        void TickGroves40()
        {
            if (++_groveViewFrame40 % 240 == 0) EnsureGroveViews40();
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

        // ------------------------------------------------------------------ founding a grove

        bool GroveSpotOk40(SettlementRuntime rt, Vector3 d)
        {
            var data = _planet.Data;
            float R = data.Radius;
            if (data.IsWater(d) || data.IsWaterRaw(d)) return false;
            float e0 = data.ElevationAt(d);
            SphericalMath.TangentBasis(d, out var t1, out var t2);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 0.25f;
                Vector3 q = SphericalMath.Rotate(d, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), (GroveRadius40 + 0.6f) / R);
                if (data.IsWaterRaw(q)) return false;
                if (Mathf.Abs(data.ElevationAt(q) - e0) > 1.8f) return false;
            }
            if (!IsGoodSpot(rt, d, GroveRadius40, BuildingType.Garden)) return false;   // buildings, square, yards, gates, dangers
            var s = rt.Data;
            if (s.Market34.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(d, s.Market34, R) < GroveRadius40 + 8f) return false;
            int trees = 0;
            foreach (var n in rt.Nodes)
                if (n != null && (n.Type == ResourceType.Wood || n.Type == ResourceType.Berries) && SphericalMath.ArcDistance(d, n.Position, R) < GroveRadius40 + 0.5f) trees++;
            return trees <= 1;   // open ground: the grove gives back trees where there are none
        }

        void TryFoundGrove40(SettlementRuntime rt)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            float inner = Mathf.Max(12f, (s.PlazaLevel > 0 ? PlazaRadius(rt, s.PlazaLevel) : 0f) + GroveRadius40 + 3f);
            float outer = Mathf.Max(inner + 12f, 9f + BuildRings6B(rt) * 4.5f + 6f);
            SphericalMath.TangentBasis(rt.Camp, out var t1, out var t2);
            Vector3? found = null;
            for (float dist = inner; dist <= outer && !found.HasValue; dist += 4f)
            {
                int tries = 10 + Mathf.RoundToInt(dist / 3f);
                float offset = (float)_rng.NextDouble() * Mathf.PI * 2f;
                for (int k = 0; k < tries; k++)
                {
                    float a = offset + k * Mathf.PI * 2f / tries;
                    Vector3 d = SphericalMath.Rotate(rt.Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / R);
                    if (GroveSpotOk40(rt, d)) { found = d; break; }
                }
            }
            if (!found.HasValue) return;
            Vector3 c = found.Value.normalized;
            var g = new Grove40 { Center = c, Radius = GroveRadius40, FoundedDay = _clock.State.Day };
            var nature = NatureOf30(rt);
            SphericalMath.TangentBasis(c, out var u1, out var u2);
            for (int k = -1; k < 6; k++)
            {
                Vector3 d = k < 0 ? c : SphericalMath.Rotate(c, u1 * Mathf.Cos(k * Mathf.PI / 3f) + u2 * Mathf.Sin(k * Mathf.PI / 3f), GroveSpacing40 / R);
                if (_planet.Data.IsWater(d)) continue;
                var n = CreateNode(rt, ResourceType.Wood, d, 0f, 1f);
                n.MaxAmount = 20f;
                n.Felled = true;
                n.Growth = -1f;   // an empty spot: a villager plants it
                g.Plots.Add(n.Id);
                var biome = _planet.Data.Sample(d).Biome;
                if (biome == Biome.Desert || biome == Biome.Beach || biome == Biome.Seabed || biome == Biome.Snow) biome = Biome.Grassland;
                if (nature != null) WorldDecorator.SpawnTree(nature, _planet, d, new System.Random(n.Id * 31 + 7), n, biome);
            }
            if (g.Plots.Count == 0) return;
            var groves = GrovesOf40(s);
            groves.Add(g);
            SpawnGroveView40(rt, g, groves.Count - 1);
            Notifications.Post("«" + s.Name + "»: люди обклали камінням ділянку під гай. Тут садитимуть дерева, щоб у селі завжди були дрова", c);
        }

        // ------------------------------------------------------------------ the stones and the soil pits

        void EnsureGroveViews40()
        {
            foreach (var rt in _runtimes)
            {
                var s = rt?.Data;
                if (s == null || s.Groves40 == null || s.Groves40.Count == 0) continue;
                if (s.Erased) { s.Groves40.Clear(); continue; }
                for (int i = 0; i < s.Groves40.Count; i++)
                    if (s.Groves40[i] != null && (!_groveViews40.TryGetValue(GroveKey40(s.Id, i), out var go) || go == null))
                        SpawnGroveView40(rt, s.Groves40[i], i);
            }
        }

        static readonly Color GroveStoneA40 = new Color(0.58f, 0.56f, 0.53f), GroveStoneB40 = new Color(0.46f, 0.45f, 0.43f);
        static readonly Color GroveMoss40 = new Color(0.42f, 0.50f, 0.30f), GroveSoil40 = new Color(0.33f, 0.24f, 0.16f);

        void SpawnGroveView40(SettlementRuntime rt, Grove40 g, int index)
        {
            var root = RootOf30(rt.Data.Id);
            if (root == null || g == null) return;
            long key = GroveKey40(rt.Data.Id, index);
            if (_groveViews40.TryGetValue(key, out var old) && old != null) Destroy(old);
            float R = _planet.Data.Radius;
            Vector3 c = g.Center.normalized;
            _planet.TryGetGround(c, out var cg, out _);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, c);
            Matrix4x4 toLocal = Matrix4x4.TRS(cg, rot, Vector3.one).inverse;
            var b = new MeshBuilder();
            int a = b.Col(GroveStoneA40), sb = b.Col(GroveStoneB40), moss = b.Col(GroveMoss40), soil = b.Col(GroveSoil40);
            var rng = new System.Random(rt.Data.Id * 7919 + index * 131 + 17);
            SphericalMath.TangentBasis(c, out var t1, out var t2);
            int count = Mathf.Max(24, Mathf.RoundToInt(2f * Mathf.PI * g.Radius / 0.62f));
            for (int k = 0; k < count; k++)
            {
                float ang = (k + (float)rng.NextDouble() * 0.3f) * Mathf.PI * 2f / count;
                Vector3 d = SphericalMath.Rotate(c, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), g.Radius / R);
                _planet.TryGetGround(d, out var p, out var nrm);
                Vector3 lp = toLocal.MultiplyPoint3x4(p);
                Vector3 lup = toLocal.MultiplyVector(Vector3.Slerp(d, nrm, 0.6f)).normalized;
                float s = 0.26f + (float)rng.NextDouble() * 0.16f;
                b.SetTRS(lp + lup * (s * 0.12f), Quaternion.FromToRotation(Vector3.up, lup) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(s * 1.25f, s * 0.8f, s));
                b.Blob(Vector3.zero, Vector3.one, 0, 0.3f, 4000 + k + index * 97, a, sb, 0.45f, -0.45f, k % 3 == 0 ? moss : -1);
            }
            // a dark soil pit under every planting spot
            foreach (int id in g.Plots)
            {
                var n = rt.GetNode(id);
                if (n == null) continue;
                _planet.TryGetGround(n.Position, out var p, out var nrm);
                Vector3 lp = toLocal.MultiplyPoint3x4(p);
                Vector3 lup = toLocal.MultiplyVector(nrm).normalized;
                b.SetTRS(lp + lup * 0.015f, Quaternion.FromToRotation(Vector3.up, lup), Vector3.one);
                b.Cylinder(Vector3.zero, 0.75f, 0.68f, 0.05f, 10, soil);
            }
            b.ResetTransform();
            var asset = b.Build("Grove40");
            var go = new GameObject("Grove40_" + index);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(cg, rot);
            go.AddComponent<MeshFilter>().sharedMesh = asset.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = asset.Materials;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<RoadMeshOwner>().Mesh = asset.Mesh;   // the mesh is freed with the object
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

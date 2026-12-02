using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 34: buildings that live.
    /// <para>Short walking jobs (Job34), ticked every game minute: a villager walks to a place, does something there with
    /// a gesture and goes back to his life. Only free grown-ups are taken (not working, not resting by the shift, not
    /// needed by the funeral, the god or a workshop).</para>
    /// <para>The way of the bread: wheat is carried from the field to the mill, flour from the mill to the bakery, bread
    /// from the bakery to the store, each in a basket by a porter (VillagerData.VisualCarry34). Every third meal while there
    /// is bread is fetched at the bakery door (SettlementRuntime.EatSpot30).</para>
    /// <para>The market (ярмарок): a village of 12 people with «Гроші» (or of 20 without) chooses a free place near the
    /// square, two builders put up 3-4 stalls (5 hours of work), then every day a trader stands behind each stall and
    /// buyers come to the front: the trader offers and explains, the buyer takes the goods and shakes hands. Every
    /// purchase gives happiness and company and, with «Гроші», one coin of market fee to the village.</para>
    /// <para>Trees by the houses: every day one or two villagers plant a sapling near a house (never on a building, a
    /// door, a field, the market or the square; at most two trees per house). The sapling grows into a tree in about a
    /// week and can be felled like any other.</para>
    /// <para>Barns: by day a stockman tends the barn; every 16 tended hours a young animal (calf, lamb, kid, chick) is
    /// born there, up to 10 head per barn. Watchtowers: a sentry stands on the platform by day and night.</para>
    /// <para>The messiah: good miracles of the god's body seen by the people (sermon, peace, healing, blessing,
    /// resurrection, bread, rain, harvest) are remembered; after three of them seen by six people in all the village puts
    /// up a statue of that person as a messiah, its pose by the kind of the miracles, with a golden halo.</para>
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Stage 34 (report «не можу зрозуміти як заснувати поселення на воді»): the hint after a refused place.</summary>
        const string WaterHint34 = " Порада: село на палях ставлять на мілині біля самого берега; для глибокої води спершу насипте острів силою «Підняти землю» (вкладка «Планета»), а тоді створіть плем'я.";

        sealed class Job34
        {
            public int Kind;   // 0 carry A -> B, 1 buyer, 2 seller, 3 planter, 4 market builder
            public int VillagerId, SettlementId, Carry = -1, Stall = -1, Stage;
            public Vector3 A, B, Look;
            public double Started, LastOrder;
        }

        readonly List<Job34> _jobs34 = new List<Job34>();
        readonly List<SettlementRuntime> _loop34 = new List<SettlementRuntime>();
        readonly Dictionary<int, GameObject> _marketViews34 = new Dictionary<int, GameObject>();
        float _hour34;

        // ---------------------------------------------------------------- jobs

        void TickJobs34(float minutes)
        {
            _hour34 += minutes;
            if (_hour34 >= 60f)
            {
                _hour34 = 0f;
                _loop34.Clear();
                _loop34.AddRange(_runtimes);
                foreach (var rt in _loop34)
                    if (rt != null && rt.Data != null && !rt.Data.Erased && rt.Population >= 3 && rt.Data.Detail == SimulationDetail.Full) HourlyStage34(rt);
                CleanMarkets34();
            }
            if (_jobs34.Count == 0) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            for (int i = _jobs34.Count - 1; i >= 0; i--)
            {
                var j = _jobs34[i];
                var v = GetVillager(j.VillagerId);
                var rt = GetRuntime(j.SettlementId);
                if (v == null || rt == null || !v.Alive || v.Possessed || v.Carried || v.CampaignId != 0 || now - j.Started > (j.Kind == 2 && j.Stage >= 2 ? 720.0 : 300.0) ||   // Stage 40: a trader keeps the stall all day
                   
                    (j.Stage < 2 && !CanWork(v))) { EndJob34(i, v); continue; }
                if (j.Stage >= 2)
                {
                    // Stage 40 (report «Люди не стоять біля прилавків»): a trader left the stall after an hour and the next one
                    // came only with the next hourly round (often never: no free hands). Now he stays by day while nothing urgent calls.
                    if (j.Kind == 2 && now >= v.HoldUntil - 1.0 && !rt.IsNightAt(rt.Data.Center) && !VillagerBrain.HasUrgentNeed(v) && now - j.Started < 700.0)
                        HoldVillager(v, 30f, j.Look);
                    if (now >= v.HoldUntil) EndJob34(i, v);
                    else if (j.Kind == 2 && _rng.NextDouble() < 0.03) Gesture34(v, _rng.NextDouble() < 0.5 ? Gesture.Offer : Gesture.Explain);
                    continue;
                }
                Vector3 target = j.Stage == 0 ? j.A : j.B;
                if (SphericalMath.ArcDistance(v.Position, target, R) > (j.Kind == 2 ? 2.3f : 1.7f))   // Stage 40: behind a stall the path ends a little short
                {
                    if (v.Action != ActionType.MoveOrder || now - j.LastOrder > 45.0) { _brain.OrderMove(v, rt, target); j.LastOrder = now; }
                    continue;
                }
                ArriveJob34(j, v, rt);
            }
        }

        void EndJob34(int index, VillagerData v)
        {
            if (v != null) v.VisualCarry34 = -1;
            _jobs34.RemoveAt(index);
        }

        void ArriveJob34(Job34 j, VillagerData v, SettlementRuntime rt)
        {
            double now = _clock.State.TotalMinutes;
            switch (j.Kind)
            {
                case 0:   // a porter: takes the basket at A, puts it down at B
                    if (j.Stage == 0)
                    {
                        j.Stage = 1;
                        v.VisualCarry34 = j.Carry;
                        _brain.OrderMove(v, rt, j.B);
                        j.LastOrder = now;
                        return;
                    }
                    v.VisualCarry34 = -1;
                    HoldVillager(v, 6f, j.Look);
                    Gesture34(v, Gesture.Offer);
                    break;
                case 1:   // a buyer at a stall
                {
                    HoldVillager(v, 14f, j.Look);
                    Gesture34(v, _rng.NextDouble() < 0.5 ? Gesture.Receive : Gesture.Handshake);
                    v.Happiness = Mathf.Min(100f, v.Happiness + 3f);
                    v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + 10f);
                    if (TechTree.Has(rt.Data, TechId.Currency)) rt.Stock.Money += 1f;   // the market fee
                    var seller = SellerAt34(j.SettlementId, j.Stall);
                    if (seller != null) Gesture34(seller, Gesture.Offer);
                    break;
                }
                case 2:   // a trader behind the stall
                    HoldVillager(v, 58f, j.Look);
                    Gesture34(v, Gesture.Explain);
                    break;
                case 3:   // planting a tree by a house
                    HoldVillager(v, 20f, j.A);
                    Gesture34(v, Gesture.Dig);
                    PlantTree34(rt, j.A);
                    break;
                case 4:   // building the market
                {
                    HoldVillager(v, 55f, j.Look);
                    Gesture34(v, Gesture.Hammer);
                    var s = rt.Data;
                    if (s.MarketBuilt34 < 1f)
                    {
                        s.MarketBuilt34 += 0.2f;
                        if (s.MarketBuilt34 >= 1f)
                        {
                            s.MarketBuilt34 = 1f;
                            SpawnMarket34(rt);
                            Notifications.Post("«" + s.Name + "»: ярмарок збудовано! Тепер тут щодня торгують", s.Market34);
                        }
                    }
                    break;
                }
            }
            j.Stage = 2;
        }

        void Gesture34(VillagerData v, Gesture g)
        {
            var view = GetView(v.Id);
            if (view != null && view.CurrentGesture == Gesture.None) view.PlayGesture(g, 3f);
        }

        bool HasJob34(int villagerId)
        {
            foreach (var j in _jobs34) if (j.VillagerId == villagerId) return true;
            return false;
        }

        bool Free34(SettlementRuntime rt, VillagerData o)
        {
            if (o == null || !o.Alive || o.IsCaptive || !CanWork(o) || IsBusyElsewhere(rt, o) || HasJob34(o.Id)) return false;
            if (IsRoyalFamily42(o, rt.Data)) return false;   // Stage 47: royal family never assigned to workshops, markets or guard posts
            if (o.HoldUntil > _clock.State.TotalMinutes) return false;
            if (o.Action != ActionType.Idle && o.Action != ActionType.Wander && o.Action != ActionType.Rest && o.Action != ActionType.Socialize) return false;
            return !WorkShifts.IsRestTime(o, rt);
        }

        VillagerData FreeHand34(SettlementRuntime rt, Vector3 near, int prefer)
        {
            if (prefer >= 0)
            {
                var p = rt.GetVillager(prefer);
                if (p != null && Free34(rt, p)) return p;
            }
            float R = _planet.Data.Radius, best = float.MaxValue;
            VillagerData pick = null;
            foreach (var o in rt.Residents)
            {
                if (!Free34(rt, o)) continue;
                float d = SphericalMath.ArcDistance(o.Position, near, R);
                if (d < best) { best = d; pick = o; }
            }
            return pick;
        }

        Vector3 DoorSpot34(SettlementRuntime rt, BuildingData b) =>
            SphericalMath.MoveTowards(DoorOf(b, rt).normalized, b.Position.normalized, -0.7f / _planet.Data.Radius);

        // ---------------------------------------------------------------- hourly: bread, market

        void HourlyStage34(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (rt.IsNightAt(s.Center)) return;
            BuildingData mill = null, bakery = null, field = null, store = null;
            foreach (var b in s.Buildings)
            {
                if (b == null || !b.Usable || b.Burned || b.UnderConstruction) continue;
                if ((b.Type == BuildingType.Windmill || b.Type == BuildingType.Watermill) && mill == null) mill = b;
                else if (b.Type == BuildingType.Bakery && bakery == null) bakery = b;
                else if (b.Type == BuildingType.Farm && field == null && b.Crop >= 0) field = b;
                else if (b.Type == BuildingType.Storehouse && store == null) store = b;
            }
            var st = rt.Stock;
            int basket = (int)ResourceType.Berries;
            if (field != null && mill != null && st.GetFood(FoodKind.Wheat) >= 4f) Carry34(rt, field, mill, basket);
            if (mill != null && bakery != null && st.GetFood(FoodKind.Flour) >= 2f) Carry34(rt, mill, bakery, basket);
            if (bakery != null && store != null && st.GetFood(FoodKind.Bread) >= 4f) Carry34(rt, bakery, store, basket);
            HourlyMarket34(rt);
        }

        void Carry34(SettlementRuntime rt, BuildingData from, BuildingData to, int carry)
        {
            foreach (var j in _jobs34)
                if (j.Kind == 0 && j.SettlementId == rt.Data.Id && (j.Look - to.Position).sqrMagnitude < 1e-8f) return;   // one porter per road
            Vector3 a = DoorSpot34(rt, from), b = DoorSpot34(rt, to);
            var v = FreeHand34(rt, a, from.WorkerId);
            if (v == null) return;
            double now = _clock.State.TotalMinutes;
            _jobs34.Add(new Job34 { Kind = 0, VillagerId = v.Id, SettlementId = rt.Data.Id, A = a, B = b, Look = to.Position, Carry = carry, Started = now, LastOrder = now });
            _brain.OrderMove(v, rt, a);
        }

        // Stage 68: Fairs (ярмарки) strictly require the Currency/Trade technology — never spawn in primitive Tech-1 tribes!
        bool MarketWanted34(SettlementRuntime rt) => rt.Population >= 12 && TechTree.Has(rt.Data, TechId.Currency);

        Vector3 StallPoint34(SettlementRuntime rt, int i, float fwd, float side)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            Vector3 up = s.Market34.normalized;
            SphericalMath.TangentBasis(up, out var t1, out _);
            Vector3 f = Vector3.ProjectOnPlane(s.Center.normalized - up, up);
            if (f.sqrMagnitude < 1e-12f) f = t1;
            f.Normalize();
            Vector3 l = Vector3.Cross(up, f).normalized;
            float x = (i - (Mathf.Max(1, s.MarketStalls34) - 1) * 0.5f) * 2.6f + side;
            return (up + (f * fwd + l * x) * (1f / R)).normalized;
        }

        bool StallTaken34(int settlementId, int stall)
        {
            foreach (var j in _jobs34) if (j.Kind == 2 && j.SettlementId == settlementId && j.Stall == stall) return true;
            return false;
        }

        VillagerData SellerAt34(int settlementId, int stall)
        {
            foreach (var j in _jobs34)
                if (j.Kind == 2 && j.SettlementId == settlementId && j.Stall == stall && j.Stage >= 2) return GetVillager(j.VillagerId);
            return null;
        }

        void HourlyMarket34(SettlementRuntime rt)
        {
            var s = rt.Data;
            double now = _clock.State.TotalMinutes;
            if (s.Market34.sqrMagnitude < 0.5f)
            {
                if (!MarketWanted34(rt)) return;
                float inner = Mathf.Max(6f, (s.PlazaLevel > 0 ? PlazaRadius(rt, s.PlazaLevel) : 0f) + 3f);
                // Stage 68: never place the fair/market right beside or under a cemetery!
                float Rp = _planet.Data.Radius;
                bool AwayFromYards(Vector3 cand)
                {
                    for (int y = 0; y < YardCount(s); y++)
                        if (SphericalMath.ArcDistance(cand, YardCenter(s, y), Rp) < YardRadius(s, y) + 10f) return false;
                    return true;
                }
                if (!FindFreeSpot(rt, inner, Mathf.Max(inner + 5f, rt.Radius * 0.6f), 6.5f, out var spot, AwayFromYards)) return;   // Stage 40 + 68
                s.Market34 = spot.normalized;
                s.MarketStalls34 = rt.Population >= 30 ? 4 : 3;
                s.MarketBuilt34 = 0f;
                Notifications.Post("«" + s.Name + "» вирішило облаштувати ярмарок: люди ставлять торгові ряди", spot);
            }
            if (s.MarketBuilt34 < 1f)
            {
                int builders = 0;
                foreach (var j in _jobs34) if (j.Kind == 4 && j.SettlementId == s.Id) builders++;
                for (int k = builders; k < 2; k++)
                {
                    var v = FreeHand34(rt, s.Market34, -1);
                    if (v == null) break;
                    var spot = StallPoint34(rt, k, 1.3f, 0f);
                    _jobs34.Add(new Job34 { Kind = 4, VillagerId = v.Id, SettlementId = s.Id, A = spot, Look = StallPoint34(rt, k, 0f, 0f), Started = now, LastOrder = now });
                    _brain.OrderMove(v, rt, spot);
                }
                return;
            }
            if (!_marketViews34.TryGetValue(s.Id, out var view) || view == null) SpawnMarket34(rt);
            int budget = Mathf.Max(2, rt.Population / 5);
            for (int i = 0; i < s.MarketStalls34; i++)
            {
                if (!StallTaken34(s.Id, i))
                {
                    var v = FreeHand34(rt, s.Market34, -1);
                    // Stage 71 (report 150901): if no strictly idle villager, pick any awake adult not on urgent need so stalls ALWAYS have vendors behind them!
                    if (v == null)
                    {
                        for (int r = 0; r < rt.Residents.Count; r++)
                        {
                            var cand = rt.Residents[r];
                            if (cand == null || !cand.Alive || cand.Sick || cand.Possessed || cand.Carried || cand.CampaignId != 0 || cand.IsCaptive) continue;
                            if (SpeciesRegistry.Get(cand.SpeciesId).StageOf(cand.AgeYears) < LifeStage.Adult) continue;
                            if (cand.Action == ActionType.Sleep || cand.Action == ActionType.Eat || cand.Action == ActionType.Drink || cand.Action == ActionType.Flee) continue;
                            if (VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(cand)) continue;
                            if (HasJob34(cand.Id)) continue;
                            v = cand;
                            break;
                        }
                    }
                    if (v != null)
                    {
                        // Merchant stands cleanly right behind the counter (-0.75f), facing shoppers (+2.2f)
                        var spot = StallPoint34(rt, i, -0.75f, 0f);
                        _jobs34.Add(new Job34 { Kind = 2, VillagerId = v.Id, SettlementId = s.Id, Stall = i, A = spot, Look = StallPoint34(rt, i, 2.2f, 0f), Started = now, LastOrder = now });
                        _brain.OrderMove(v, rt, spot);
                    }
                }
                else
                {
                    var seller = SellerAt34(s.Id, i);
                    if (seller != null && seller.Alive && !VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(seller))
                        HoldVillager(seller, 95f, StallPoint34(rt, i, 2.2f, 0f));
                }
                int buyers = _rng.NextDouble() < 0.5 ? 2 : 1;
                for (int k = 0; k < buyers && budget > 0; k++)
                {
                    var b = FreeHand34(rt, s.Market34, -1);
                    if (b == null) return;
                    budget--;
                    var spot = StallPoint34(rt, i, 1.15f, (k - 0.5f) * 0.7f);
                    _jobs34.Add(new Job34 { Kind = 1, VillagerId = b.Id, SettlementId = s.Id, Stall = i, A = spot, Look = StallPoint34(rt, i, 0f, 0f), Started = now, LastOrder = now });
                    _brain.OrderMove(b, rt, spot);
                }
            }
        }

        void SpawnMarket34(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (_marketViews34.TryGetValue(s.Id, out var old) && old != null) return;
            var root = new GameObject("Market34_" + s.Name);
            root.transform.SetParent(transform, false);
            Vector3 mCenter = s.Market34.normalized;
            Quaternion mRot = Mathf.Abs(s.MarketYaw81) > 0.01f ? Quaternion.AngleAxis(s.MarketYaw81, mCenter) : Quaternion.identity;
            for (int i = 0; i < s.MarketStalls34; i++)
            {
                Vector3 d = StallPoint34(rt, i, 0f, 0f), front = StallPoint34(rt, i, 1f, 0f);
                if (Mathf.Abs(s.MarketYaw81) > 0.01f)
                {
                    d = (mCenter + mRot * (d - mCenter)).normalized;
                    front = (mCenter + mRot * (front - mCenter)).normalized;
                }
                Vector3 up = d.normalized;
                Vector3 fwd = SphericalMath.ProjectTangent(front - d, up, Vector3.forward);
                var go = AssetLibrary.MarketStall34(i + s.Id).Spawn("Stall", root.transform);
                go.transform.SetPositionAndRotation(_planet.ApproxSurfacePoint(d), Quaternion.LookRotation(fwd, up));
            }
            _marketViews34[s.Id] = root;
        }

        /// <summary>Stalls of villages that are gone (or of another world after a load) are taken down.</summary>
        void CleanMarkets34()
        {
            if (_marketViews34.Count == 0) return;
            var gone = new List<int>();
            foreach (var kv in _marketViews34)
            {
                var rt = GetRuntime(kv.Key);
                if (rt == null || rt.Data == null || rt.Data.Erased || rt.Data.MarketBuilt34 < 1f) gone.Add(kv.Key);
            }
            foreach (int id in gone)
            {
                if (_marketViews34[id] != null) Destroy(_marketViews34[id]);
                _marketViews34.Remove(id);
            }
        }

        // ---------------------------------------------------------------- daily: trees by the houses

        void DailyStage34(SettlementRuntime rt)
        {
            DailyMessiah36(rt);   // Stage 36
            if (rt == null || rt.Data == null || rt.Population < 4 || rt.Data.Detail != SimulationDetail.Full) return;
            int tries = rt.Population >= 15 ? 2 : 1;
            for (int k = 0; k < tries; k++)
            {
                if (_rng.NextDouble() > 0.6) continue;
                if (!TreeSpot34(rt, out var spot)) continue;
                var v = FreeHand34(rt, spot, -1);
                if (v == null) return;
                double now = _clock.State.TotalMinutes;
                _jobs34.Add(new Job34 { Kind = 3, VillagerId = v.Id, SettlementId = rt.Data.Id, A = spot, Look = spot, Started = now, LastOrder = now });
                _brain.OrderMove(v, rt, spot);
            }
        }

        bool TreeSpot34(SettlementRuntime rt, out Vector3 spot)
        {
            spot = Vector3.zero;
            var s = rt.Data;
            float R = _planet.Data.Radius;
            var homes = new List<BuildingData>();
            foreach (var b in s.Buildings) if (b != null && b.Type == BuildingType.Hut && b.Usable && !b.Burned) homes.Add(b);
            if (homes.Count == 0) return false;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                var h = homes[_rng.Next(homes.Count)];
                float foot = BuildingCatalog.Footprint(h.Type);
                Vector3 up = h.Position.normalized;
                SphericalMath.TangentBasis(up, out var t1, out var t2);
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f, r = foot + 1.6f + (float)_rng.NextDouble() * 1.4f;
                Vector3 d = (up + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * (r / R)).normalized;
                if (_planet.Data.IsWater(d) || rt.NearestNode(d, 1.8f) != null) continue;
                if (SphericalMath.ArcDistance(d, rt.Camp, R) < 5f) continue;
                if (s.PlazaLevel > 0 && SphericalMath.ArcDistance(d, s.Center, R) < PlazaRadius(rt, s.PlazaLevel) + 1.5f) continue;
                if (s.Market34.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(d, s.Market34, R) < 7f) continue;
                // Stage 68: never plant a tree inside or right next to a memorial statue!
                if (s.Statues != null)
                {
                    bool nearStatue = false;
                    for (int si = 0; si < s.Statues.Count; si++)
                        if (s.Statues[si] != null && SphericalMath.ArcDistance(d, s.Statues[si].Position, R) < 4.2f) { nearStatue = true; break; }
                    if (nearStatue) continue;
                }
                bool free = true;
                foreach (var b in s.Buildings)
                {
                    if (b == null) continue;
                    float keep = b.Type == BuildingType.Farm ? FieldHalf * 1.5f : BuildingCatalog.Footprint(b.Type) + 1.2f;
                    if (SphericalMath.ArcDistance(d, b.Position, R) < keep) { free = false; break; }
                    if (b.DoorPosition.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(d, b.DoorPosition, R) < 2.2f) { free = false; break; }
                }
                if (!free) continue;
                int near = 0;
                foreach (var n in rt.Nodes)
                    if (n != null && n.Type == ResourceType.Wood && SphericalMath.ArcDistance(n.Position, h.Position, R) < foot + 3.5f) near++;
                if (near >= 2) continue;
                spot = d;
                return true;
            }
            return false;
        }

        void PlantTree34(SettlementRuntime rt, Vector3 d)
        {
            if (rt.NearestNode(d, 1.4f) != null) return;
            if (WildNature.Instance != null && WildNature.Instance.IsCleared81(d)) return;
            var smp = _planet.Data.Sample(d);
            if (smp.IsWater) return;
            var biome = smp.Biome == Biome.Desert || smp.Biome == Biome.Beach ? Biome.Grassland : smp.Biome;
            var node = CreateNode(rt, ResourceType.Wood, d, 20f, 1f);
            node.Felled = true;      // a sapling: grows into a full tree in about a week (ResourceNode growth)
            node.Growth = 0.16f;   // Stage 40: a sapling is seen at once (from 0.15), not after a day of nothing
            node.Amount = 0f;
            WorldDecorator.SpawnTree(NatureOf30(rt), _planet, d, new System.Random(node.Id * 31 + 7), node, biome);
        }

        // ---------------------------------------------------------------- barns and towers (hourly, from HourlyFood)

        void TickTower34(SettlementRuntime rt, BuildingData b, ref int workers)
        {
            if (rt.Population < 5) { ReleaseWorker(b); return; }
            TendBuilding(rt, b, Gesture.None, ref workers);   // the view puts the sentry on the platform
        }

        void TickBarn34(SettlementRuntime rt, BuildingData b, ref int workers)
        {
            if (rt.IsNightAt(b.Position)) { ReleaseWorker(b); return; }
            var am = VillageLife.Animals.AnimalManager.Instance;
            if (am == null) return;
            // Stage 73 (reports 175236, 175507): strict max 6 animals per Barn & per Pen; slow breeding; never infinite-spawn!
            int barns = 0, pens = 0;
            foreach (var o in rt.Data.Buildings)
            {
                if (o == null || !o.Usable || o.Burned) continue;
                if (o.Type == BuildingType.Barn) barns++;
                else if (o.Type == BuildingType.Pen) pens++;
            }
            int maxHerd = Mathf.Max(6, (barns + pens) * 6);
            int totalTame = am.TameCount(rt.Data.Id);
            // Starter pair ONLY when the village has fewer than 2 tame animals total
            if (totalTame < 2)
            {
                var kinds0 = new[] { VillageLife.Animals.AnimalKind.Cow, VillageLife.Animals.AnimalKind.Sheep, VillageLife.Animals.AnimalKind.Goat };
                var k0 = kinds0[Mathf.Abs(b.Id + totalTame) % kinds0.Length];
                am.SpawnAnimals(DoorOf(b, rt), k0, 1, true, rt.Data.Id);
            }
            if (!TendBuilding(rt, b, Gesture.Pet, ref workers)) return;
            b.CropDays += 1f;   // tended hours (barns have no crop)
            if (b.CropDays < 36f) return;   // Stage 73: 3x slower breeding so herds never explode
            b.CropDays = 0f;
            if (am.TameCount(rt.Data.Id) >= maxHerd) return;
            var kinds = new[] { VillageLife.Animals.AnimalKind.Cow, VillageLife.Animals.AnimalKind.Sheep, VillageLife.Animals.AnimalKind.Goat };
            var kind = kinds[Mathf.Abs(b.Id + _clock.State.Day) % kinds.Length];
            // Also enforce max 6 of each species per Barn
            int kindCount = 0;
            foreach (var a in am.Animals)
                if (a != null && a.Alive && a.Tame && a.OwnerSettlementId == rt.Data.Id && a.Kind == kind) kindCount++;
            if (kindCount >= Mathf.Max(6, barns * 6)) return;
            if (am.SpawnAnimals(DoorOf(b, rt), kind, 1, true, rt.Data.Id) > 0)
                Notifications.Post("«" + rt.Data.Name + "»: у хліві підросло " + Young34(kind) + ", худоби більшає", b.Position);
        }

        static string Young34(VillageLife.Animals.AnimalKind k) =>
            k == VillageLife.Animals.AnimalKind.Cow ? "теля" : k == VillageLife.Animals.AnimalKind.Sheep ? "ягня" :
            k == VillageLife.Animals.AnimalKind.Goat ? "козеня" : "курча";

        // ---------------------------------------------------------------- the messiah

        public void MessiahDeed34(VillagerData me, string miracle)
        {
            int style = miracle == "Sermon" || miracle == "Calm" ? 0 : miracle == "Heal" || miracle == "Blessing" ? 1 :
                        miracle == "Resurrect" ? 2 : miracle == "Bread" || miracle == "Rain" || miracle == "Harvest" ? 3 : -1;
            if (me == null || !me.Alive || style < 0) return;
            var rt = GetRuntime(me.SettlementId);
            if (rt == null) return;
            float R = _planet.Data.Radius;
            int seen = 0;
            foreach (var o in rt.Residents)
                if (o != null && o != me && o.Alive && !o.IsCaptive && SphericalMath.ArcDistance(o.Position, me.Position, R) < 14f) seen++;
            if (seen == 0) return;
            me.MessiahDeeds34++;
            me.MessiahWitnesses34 += seen;
            me.MessiahStyle34 = style;
            if (me.MessiahDeeds34 < 3 || me.MessiahWitnesses34 < 6) return;
            // Stage 36 (owner: «пам'ятник не ставився моментально, а хоча б щоб пройшов день чи два»): the people first talk
            // about the miracles, gather stone and choose the place; the statue goes up 1-2 days later (DailyMessiah36)
            if (me.MessiahDueDay36 < 0)
            {
                me.MessiahDueDay36 = _clock.State.Day + 1 + _rng.Next(2);
                Notifications.Post("«" + rt.Data.Name + "»: люди переказують одне одному про дива " + me.FullName + " і збирають камінь на статую", me.Position);
            }
        }

        void DailyMessiah36(SettlementRuntime rt)
        {
            if (rt == null) return;
            int day = _clock.State.Day;
            foreach (var me in new List<VillagerData>(rt.Residents))
            {
                if (me == null || !me.Alive || me.MessiahDueDay36 < 0 || day < me.MessiahDueDay36) continue;
                me.MessiahDueDay36 = -1;
                int style = Mathf.Clamp(me.MessiahStyle34, 0, 3);
                RaiseMessiah36(rt, me, style);
            }
        }

        void RaiseMessiah36(SettlementRuntime rt, VillagerData me, int style)
        {
            string[] deeds =
            {
                "Месія: проповідував людям і приносив мир", "Месія: зцілював хворих", "Месія: повертав мертвих до життя",
                "Месія: дарував хліб, дощ і врожай"
            };
            bool first = !me.MessiahStatue34;
            var statue = ErectStatue(rt, me, 3 + style, deeds[style]);
            if (statue != null && first)
            {
                me.MessiahStatue34 = true;
                Notifications.Post("«" + rt.Data.Name + "»: люди бачили дива й шанують " + me.FullName + " як месію", me.Position);
            }
        }
    }
}

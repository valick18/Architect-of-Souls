using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// The settlement plans its own growth: when beds run short it lays out a hut, then a storehouse, later it
    /// upgrades huts to wooden houses. Villagers bring wood and build. Finished homes are given to families.
    /// The god may also order a building anywhere near the village.
    /// </summary>
    public sealed partial class SettlementManager
    {
        readonly Dictionary<int, BuildingView> _buildingViews = new Dictionary<int, BuildingView>();

        void PlanBuildings(SettlementRuntime rt)
        {
            NoteThirst6B(rt);   // Fix pack 6B
            AssignHomes(rt);
            PlanFamilyHomes(rt);   // Stage 23: every family builds its own home (with the parents' help)
            var s = rt.Data;
            GrowTerritory6B(rt);   // Fix pack 6B: the territory widens with the population
            PlanStage32(rt);       // Stage 32: fishing docks from wood, level ground that follows the territory
            if (TryPlanUrgentWell(rt)) return;   // Fix pack 6B: thirst first: a well even while another project is open
            foreach (var b in s.Buildings) if (b.UnderConstruction && !b.OrderedByGod && b.OwnerFamilyId < 0) return; // one own project at a time
            int pop = rt.Population;
            bool hasStore = false;
            BuildingData upgradable = null;
            foreach (var b in s.Buildings)
            {
                if (b.Type == BuildingType.Storehouse) hasStore = true;
                if (b.Type == BuildingType.Hut && b.Usable && b.Level < BuildingCatalog.MaxLevel(b.Type, s) &&
                    (upgradable == null || b.Level < upgradable.Level)) upgradable = b;
            }
            if (TryPlanTechBuilding(rt, pop)) { }   // Stage 23: homes are planned per family (PlanFamilyHomes)
            else if (!hasStore && pop >= 5 && Technologies.TechTree.Has(s, Technologies.TechId.Storage))
            {
                var spot = FindBuildingSpot(rt, BuildingType.Storehouse);
                if (spot.HasValue) PlaceBuilding(rt, BuildingType.Storehouse, spot.Value, false);
            }
            else if (upgradable != null && upgradable.Level == 1 && s.Stock.Wood >= 20f && pop >= 6 && Technologies.TechTree.Has(s, Technologies.TechId.Construction))
            {
                StartUpgrade(rt, upgradable);
                Notifications.Post("«" + s.Name + "»: мешканці перебудовують хатину на дерев'яний будинок");
            }
            else if (upgradable != null && upgradable.Level == 2 && s.Stock.Wood >= 30f && s.Stock.Stone >= 10f && pop >= 10 && Technologies.TechTree.Has(s, Technologies.TechId.Masonry))
            {
                if (StartUpgrade(rt, upgradable)) s.Stock.Stone -= 10f;   // Stage 14: stone from the quarry
                Notifications.Post("«" + s.Name + "»: мешканці зводять кам'яний будинок на місці дерев'яного");
            }
            else if (upgradable != null && upgradable.Level == 3 && s.Stock.Wood >= 35f && s.Stock.Stone >= 18f && pop >= 20 && Technologies.TechTree.Has(s, Technologies.TechId.GrandArchitecture))
            {
                if (StartUpgrade(rt, upgradable)) s.Stock.Stone -= 18f;   // Stage 41: grand manor upgrade
                Notifications.Post("«" + s.Name + "»: мешканці розбудовують кам'яний будинок у Фахверкову садибу");
            }
            else if (upgradable != null && upgradable.Level >= 4 && upgradable.Level < BuildingCatalog.MaxLevel(BuildingType.Hut, s) && pop >= 22)
            {
                int nextLv = upgradable.Level + 1;
                float woodNeed = Mathf.Min(55f, 22f + (upgradable.Level - 3) * 1.5f);
                if (s.Stock.Wood >= woodNeed && HasEraMaterials46(s, nextLv) && StartUpgrade(rt, upgradable))
                {
                    TryConsumeEraMaterials46(s, nextLv);
                    Notifications.Post("«" + s.Name + "»: мешканці модернізують «" + BuildingCatalog.Name(BuildingType.Hut, upgradable.Level) + "» у «" + BuildingCatalog.Name(BuildingType.Hut, nextLv) + "»");
                }
            }
        }

        /// <summary>
        /// Stage 30 + Stage 45 + Stage 46: a new home is built at the highest unlocked residential tier (1..21)
        /// for which the settlement has the era construction materials (Wood -> Stone -> Brick -> Glass/Steel -> Concrete).
        /// </summary>
        int HomeLevel30(SettlementRuntime rt)
        {
            var s = rt.Data;
            int pop = rt.Population;
            int maxLv = BuildingCatalog.MaxLevel(BuildingType.Hut, s);
            if (pop >= 20)
            {
                for (int lv = maxLv; lv >= 4; lv--)
                    if (TryConsumeEraMaterials46(s, lv)) return lv;
            }
            if (Technologies.TechTree.Has(s, Technologies.TechId.Masonry) && pop >= 10 && s.Stock.Stone >= 10f) { s.Stock.Stone -= 10f; return 3; }
            if (Technologies.TechTree.Has(s, Technologies.TechId.Construction) && pop >= 6) return 2;
            return 1;
        }

        /// <summary>Starts the next level of a building (respects technologies) and fixes its wood cost (wheel: -20%).</summary>
        public bool StartUpgrade(SettlementRuntime rt, BuildingData b)
        {
            if (rt == null || b == null || b.UnderConstruction || b.Level >= BuildingCatalog.MaxLevel(b.Type, rt.Data)) return false;
            b.StartUpgrade();
            b.CostFactor = Technologies.TechTree.BuildCostFactor(rt.Data);
            return b.UnderConstruction;
        }

        /// <summary>Free spot on the village ring: on land, away from water, dangers, trees and other buildings.</summary>
        public Vector3? FindBuildingSpot(SettlementRuntime rt, BuildingType type)
        {
            // Stage 40 (lags every game hour): a grown village with no free spot searched every ring again and again, every
            // hour and for every family (hundreds of tries, each over every node and building). A failed search is now
            // remembered for 6 game hours while the village has the same buildings.
            long failKey = (long)rt.Data.Id * 256 + (int)type;
            double nowMin = _clock.State.TotalMinutes;
            if (_spotFail40.TryGetValue(failKey, out var fail) && nowMin - fail.Key < 360.0 && fail.Value == rt.Data.Buildings.Count) return null;
            var found = FindBuildingSpotUncached40(rt, type);
            if (found.HasValue) _spotFail40.Remove(failKey); else _spotFail40[failKey] = new KeyValuePair<double, int>(nowMin, rt.Data.Buildings.Count);
            return found;
        }

        readonly Dictionary<long, KeyValuePair<double, int>> _spotFail40 = new Dictionary<long, KeyValuePair<double, int>>();

        Vector3? FindBuildingSpotUncached40(SettlementRuntime rt, BuildingType type)
        {
            var data = _planet.Data;
            float foot = BuildingCatalog.Footprint(type);
            SphericalMath.TangentBasis(rt.Camp, out var t1, out var t2);
            // Fix pack 6B: always 5 rings (9..27 units) before, so a grown village found no spot at all and stopped building
            // houses; the inner rings are still tried first, the outer ones (to 54 units) once the village has grown
            int rings = BuildRings6B(rt);
            for (int ring = 0; ring < rings; ring++)
            {
                float dist = 9f + ring * 4.5f;
                int tries = 10 + ring * 4;
                float offset = (float)_rng.NextDouble() * Mathf.PI * 2f;
                for (int k = 0; k < tries; k++)
                {
                    float a = offset + k * Mathf.PI * 2f / tries;
                    Vector3 d = SphericalMath.Rotate(rt.Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / data.Radius);
                    if (ring >= 5 && NeighbourSide6B(rt, d)) continue;   // Fix pack 6B: never towards another village
                    if (IsGoodSpot(rt, d, foot, type)) return d;
                }
            }
            return null;
        }

        bool IsGoodSpot(SettlementRuntime rt, Vector3 d, float foot, BuildingType type = BuildingType.Hut)
        {
            var data = _planet.Data;
            if (rt.DangerAt(d) > 0f) return false;
            // Stage 24: a village on the water also builds on stilts in the shallows
            bool stilts = rt.Data.OnWater && data.IsWaterRaw(d) && AllowedOnWater(type) && data.WaterDepth(d) <= MaxStiltDepth;
            if (data.IsWater(d) && !stilts) return false;
            float e0 = data.ElevationAt(d);
            SphericalMath.TangentBasis(d, out var t1, out var t2);
            for (int i = 0; i < (stilts ? 0 : 4); i++)
            {
                float a = i * Mathf.PI * 0.5f;
                Vector3 q = SphericalMath.Rotate(d, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), (foot + 1f) / data.Radius);
                float e = data.ElevationAt(q);
                if (e < 0.15f || Mathf.Abs(e - e0) > 2.2f) return false;
            }
            if (SphericalMath.ArcDistance(d, rt.Camp, data.Radius) < foot + 4.5f) return false;
            if (StatueBlocks27(rt, d, foot)) return false;   // Stage 27: memorial statues stay free
            if (GroveBlocks40(rt, d, foot)) return false;    // Stage 40: groves stay free
            // Stage 40 (report «деякі ярмарки залазять у інші конструкції»): nothing is built over the market rows
            if (rt.Data.Market34.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(d, rt.Data.Market34, data.Radius) < foot + 6.5f) return false;
            foreach (var b in rt.Data.Buildings)
                if (SphericalMath.ArcDistance(d, b.Position, data.Radius) < foot + BuildingCatalog.Footprint(b.Type) + 2f) return false;
            foreach (var n in rt.Nodes)
            {
                if (n.Type == ResourceType.Wood || n.Type == ResourceType.Berries) continue;   // Stage 24: trees and bushes are cleared by the builders
                if (SphericalMath.ArcDistance(d, n.Position, data.Radius) < foot + (n.Type == ResourceType.Water || n.Type == ResourceType.Fish ? 3f : 0.8f)) return false;
            }
            if (rt.Data.PlazaLevel > 0 && SphericalMath.ArcDistance(d, rt.Camp, data.Radius) < PlazaRadius(rt, rt.Data.PlazaLevel) + foot + 0.5f) return false;   // Stage 24: keep the square
            // Stage 12: keep the cemetery and the pasture free
            for (int y = 0; y < YardCount(rt.Data); y++)   // Stage 26: every cemetery (grown, inherited); the own one keeps room to grow
                if (SphericalMath.ArcDistance(d, YardCenter(rt.Data, y), data.Radius) < foot + YardRadius(rt.Data, y) + (y == 0 ? 2.5f : 1f)) return false;
            if (rt.Data.HasPasture && SphericalMath.ArcDistance(d, rt.Data.Pasture, data.Radius) < foot + PastureRadiusOf(rt.Data) + 1f) return false;
            // Fix pack 5: the ground in front of every gate (cemeteries, the pasture, pens) stays free, and a field (its
            // corners reach 5.5, its footprint is only 4.2) never covers a fence: a field in front of a cemetery gate shut
            // the people inside in
            float reach = type == BuildingType.Farm ? FieldHalf * 1.42f : foot;
            if (BlocksGate(rt, d, reach)) return false;
            if (type == BuildingType.Farm)
                foreach (var f in FencesOf(rt))
                    if (SphericalMath.ArcDistance(d, f.Dir, data.Radius) < f.Ring + reach + 1.2f) return false;
            return true;
        }

        public BuildingData PlaceBuilding(SettlementRuntime rt, BuildingType type, Vector3 dir, bool byGod)
        {
            dir.Normalize();
            float foot = BuildingCatalog.Footprint(type);
            ClearTreesNearBuilding48(rt, dir, foot);   // Stage 48: trees never clip into houses
            var b = new BuildingData
            {
                Id = _nextBuildingId++,
                SettlementId = rt.Data.Id,
                Type = type,
                Level = 0,
                TargetLevel = 1,
                Position = dir,
                OrderedByGod = byGod,
                CostFactor = Technologies.TechTree.BuildCostFactor(rt.Data),
                DoorPosition = SphericalMath.MoveTowards(dir, rt.Camp, (foot + 0.9f) / _planet.Data.Radius)
            };
            if (type == BuildingType.Hut) b.TargetLevel = HomeLevel30(rt);   // Stage 30: no hut first and a rebuild later
            rt.AddBuilding(b);
            if (rt.Data.OnWater && _planet.Data.IsWaterRaw(dir)) BuildWalkways(rt.Data);   // Stage 24: its deck first, then the house on it
            var go = new GameObject("Building_" + b.Id);
            go.transform.SetParent(RootOf30(rt.Data.Id), false);   // Stage 30: never throws
            var view = go.AddComponent<BuildingView>();
            view.Init(b, _planet, rt.Camp);
            _buildingViews[b.Id] = view;
            Notifications.Post("«" + rt.Data.Name + "»: " + (byGod ? "за божою волею " : "") + "закладено будівництво: " + b.Name +
                               " (потрібно " + b.WoodRequired.ToString("0") + " деревини)");
            return b;
        }

        /// <summary>God's order: build at the clicked point (must be near the village and on free land).</summary>
        public BuildingData OrderBuilding(Vector3 dir, BuildingType type, out string reason)
        {
            reason = null;
            var s = NearestSettlement(dir, 130f);   // Stage 52: generous radius so large cities' suburbs can always be built in
            if (s == null) { reason = "Будувати можна лише поруч із поселенням"; return null; }
            var rt = GetRuntime(s.Id);
            if (!BuildingCatalog.Unlocked(type, s))
            {
                reason = "«" + BuildingCatalog.Name(type, 1) + "» ще не відкрито: потрібна технологія " + BuildingCatalog.UnlockHint(type);
                return null;
            }
            if (!IsGoodSpot(rt, dir.normalized, BuildingCatalog.Footprint(type), type))
            {
                reason = "Тут не можна будувати (вода, схил, дерева або інша будівля поруч)";
                return null;
            }
            return PlaceBuilding(rt, type, dir, true);
        }

        void OnBuildingCompleted(BuildingData b, VillagerData builder)
        {
            var rt = GetRuntime(b.SettlementId);
            if (rt == null) return;
            Notifications.Post("«" + rt.Data.Name + "»: збудовано " + b.Name + "! Будівельник: " + builder.FirstName);
            Karma.Good(builder, 1, "добудував(ла) " + b.Name.ToLower());   // Stage 23
            if (b.Type == BuildingType.Hut) AssignHomes(rt);
            if (b.Type == BuildingType.Castle) MoveRulingFamilyToCastle41(rt, b, true);
            OnTechBuildingCompleted(rt, b);
        }

        void MoveHome(SettlementRuntime rt, VillagerData v, int buildingId)
        {
            var old = rt.GetBuilding(v.HomeBuildingId);
            if (old != null) old.Residents.Remove(v.Id);
            var b = rt.GetBuilding(buildingId);
            if (b == null) { v.HomeBuildingId = -1; return; }
            if (!b.Residents.Contains(v.Id)) b.Residents.Add(v.Id);
            v.HomeBuildingId = b.Id;
        }

        public BuildingView GetBuildingView(int id) => _buildingViews.TryGetValue(id, out var v) ? v : null;
    }
}

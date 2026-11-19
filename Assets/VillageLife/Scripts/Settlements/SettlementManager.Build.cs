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
            AssignHomes(rt);
            var s = rt.Data;
            foreach (var b in s.Buildings) if (b.UnderConstruction && !b.OrderedByGod) return; // one own project at a time
            int pop = rt.Population;
            bool hasStore = false;
            BuildingData upgradable = null;
            foreach (var b in s.Buildings)
            {
                if (b.Type == BuildingType.Storehouse) hasStore = true;
                if (b.Type == BuildingType.Hut && b.Usable && b.Level < BuildingCatalog.MaxLevel(b.Type, s) &&
                    (upgradable == null || b.Level < upgradable.Level)) upgradable = b;
            }
            if (s.Beds < pop + 1 && pop >= 1)
            {
                var spot = FindBuildingSpot(rt, BuildingType.Hut);
                if (spot.HasValue) PlaceBuilding(rt, BuildingType.Hut, spot.Value, false);
            }
            else if (TryPlanTechBuilding(rt, pop)) { }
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
            var data = _planet.Data;
            float foot = BuildingCatalog.Footprint(type);
            SphericalMath.TangentBasis(rt.Camp, out var t1, out var t2);
            for (int ring = 0; ring < 5; ring++)
            {
                float dist = 9f + ring * 4.5f;
                int tries = 10 + ring * 4;
                float offset = (float)_rng.NextDouble() * Mathf.PI * 2f;
                for (int k = 0; k < tries; k++)
                {
                    float a = offset + k * Mathf.PI * 2f / tries;
                    Vector3 d = SphericalMath.Rotate(rt.Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / data.Radius);
                    if (IsGoodSpot(rt, d, foot)) return d;
                }
            }
            return null;
        }

        bool IsGoodSpot(SettlementRuntime rt, Vector3 d, float foot)
        {
            var data = _planet.Data;
            if (data.IsWater(d) || rt.DangerAt(d) > 0f) return false;
            float e0 = data.ElevationAt(d);
            SphericalMath.TangentBasis(d, out var t1, out var t2);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                Vector3 q = SphericalMath.Rotate(d, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), (foot + 1f) / data.Radius);
                float e = data.ElevationAt(q);
                if (e < 0.15f || Mathf.Abs(e - e0) > 2.2f) return false;
            }
            if (SphericalMath.ArcDistance(d, rt.Camp, data.Radius) < foot + 4.5f) return false;
            foreach (var b in rt.Data.Buildings)
                if (SphericalMath.ArcDistance(d, b.Position, data.Radius) < foot + BuildingCatalog.Footprint(b.Type) + 2f) return false;
            foreach (var n in rt.Nodes)
                if (SphericalMath.ArcDistance(d, n.Position, data.Radius) < foot + (n.Type == ResourceType.Water || n.Type == ResourceType.Fish ? 3f : 0.8f)) return false;
            // Stage 12: keep the cemetery and the pasture free
            if (rt.Data.HasCemetery && SphericalMath.ArcDistance(d, rt.Data.Cemetery, data.Radius) < foot + CemeteryView.FenceRadius + 1f) return false;
            if (rt.Data.MoreCemeteries != null)
                foreach (var yc in rt.Data.MoreCemeteries)
                    if (SphericalMath.ArcDistance(d, yc, data.Radius) < foot + CemeteryView.FenceRadius + 1f) return false;
            if (rt.Data.HasPasture && SphericalMath.ArcDistance(d, rt.Data.Pasture, data.Radius) < foot + PastureRadiusOf(rt.Data) + 1f) return false;
            return true;
        }

        public BuildingData PlaceBuilding(SettlementRuntime rt, BuildingType type, Vector3 dir, bool byGod)
        {
            dir.Normalize();
            float foot = BuildingCatalog.Footprint(type);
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
            rt.AddBuilding(b);
            var go = new GameObject("Building_" + b.Id);
            go.transform.SetParent(_roots[rt.Data.Id].transform, false);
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
            var s = NearestSettlement(dir, 70f);
            if (s == null) { reason = "Будувати можна лише поруч із поселенням"; return null; }
            var rt = GetRuntime(s.Id);
            if (!BuildingCatalog.Unlocked(type, s))
            {
                reason = "«" + BuildingCatalog.Name(type, 1) + "» ще не відкрито: потрібна технологія " + BuildingCatalog.UnlockHint(type);
                return null;
            }
            if (!IsGoodSpot(rt, dir.normalized, BuildingCatalog.Footprint(type)))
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
            if (b.Type == BuildingType.Hut) AssignHomes(rt);
            OnTechBuildingCompleted(rt, b);
        }

        void AssignHomes(SettlementRuntime rt)
        {
            foreach (var home in rt.Data.Buildings)
            {
                if (home.Type != BuildingType.Hut || !home.Usable) continue;
                int free = home.Beds - home.Residents.Count;
                if (free <= 0) continue;
                foreach (var v in rt.Residents)
                {
                    if (free <= 0) break;
                    if (v.HomeBuildingId >= 0 && rt.GetBuilding(v.HomeBuildingId) != null) continue;
                    // Move the whole family: the villager, the spouse and their homeless children.
                    var family = new List<VillagerData> { v };
                    var spouse = rt.GetVillager(v.SpouseId);
                    if (spouse != null && spouse.HomeBuildingId < 0) family.Add(spouse);
                    foreach (int cid in v.ChildrenIds)
                    {
                        var ch = rt.GetVillager(cid);
                        if (ch != null && ch.HomeBuildingId < 0 && ch.AgeYears < 16f) family.Add(ch);
                    }
                    if (family.Count > free && rt.Data.Beds > rt.Population) continue; // wait for a bigger home
                    foreach (var m in family)
                    {
                        if (free <= 0) break;
                        MoveHome(rt, m, home.Id);
                        free--;
                    }
                    if (family.Count > 0 && v.SpouseId >= 0)
                        Notifications.Post("«" + rt.Data.Name + "»: сім'я " + v.FamilyName + " оселилася в новій домівці");
                }
            }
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

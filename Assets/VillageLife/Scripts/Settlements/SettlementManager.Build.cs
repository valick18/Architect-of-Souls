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
            int pop = rt.Population;
            int maxConcurrent = pop >= 16 ? 3 : pop >= 6 ? 2 : 1;
            int activeCivic = 0;
            foreach (var b in s.Buildings) if (b.UnderConstruction && !b.OrderedByGod && b.OwnerFamilyId < 0) activeCivic++;
            if (activeCivic >= maxConcurrent) return;
            bool hasStore = false;
            BuildingData upgradable = null;
            foreach (var b in s.Buildings)
            {
                if (b.Type == BuildingType.Storehouse) hasStore = true;
                if (b.Type == BuildingType.Hut && b.Usable && b.Level < BuildingCatalog.MaxLevel(b.Type, s) &&
                    (upgradable == null || b.Level < upgradable.Level)) upgradable = b;
            }
            if (TryPlanColonyBuilding90(rt, pop)) { }
            else if (TryPlanTechBuilding(rt, pop)) { }   // Stage 23: homes are planned per family (PlanFamilyHomes)
            else if (!hasStore && pop >= 5 && Technologies.TechTree.Has(s, Technologies.TechId.Storage))
            {
                var spot = FindBuildingSpot(rt, BuildingType.Storehouse);
                if (spot.HasValue) PlaceBuilding(rt, BuildingType.Storehouse, spot.Value, false);
            }
            else if (upgradable != null && upgradable.Level < BuildingCatalog.MaxLevel(BuildingType.Hut, s))
            {
                int nextLv = upgradable.Level + 1;
                int minPop = nextLv == 2 ? 6 : nextLv == 3 ? 10 : nextLv == 4 ? 20 : 22;
                float woodNeed = nextLv == 2 ? 20f : nextLv == 3 ? 30f : nextLv == 4 ? 35f : Mathf.Min(55f, 22f + (upgradable.Level - 3) * 1.5f);
                if (pop >= minPop && s.Stock.Wood >= woodNeed && HasBuildingEraMaterials77(s, BuildingType.Hut, nextLv) && StartUpgrade(rt, upgradable))
                {
                    TryConsumeBuildingEraMaterials77(s, BuildingType.Hut, nextLv);
                    Notifications.Post("«" + s.Name + "»: мешканці модернізують «" + BuildingCatalog.Name(BuildingType.Hut, upgradable.Level) + "» у «" + BuildingCatalog.Name(BuildingType.Hut, nextLv) + "»");
                }
            }
            else
            {
                // Stage 77: Autonomous infrastructure upgrades (Workshop, Hospital, School, Library) using real era materials!
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var ib = s.Buildings[i];
                    if (ib == null || ib.UnderConstruction || ib.Burned || ib.Type == BuildingType.Hut) continue;
                    int maxInfra = BuildingCatalog.MaxLevel(ib.Type, s);
                    if (ib.Level >= maxInfra) continue;
                    int nextLv = ib.Level + 1;
                    if (s.Stock.Wood >= 20f && HasBuildingEraMaterials77(s, ib.Type, nextLv) && StartUpgrade(rt, ib))
                    {
                        TryConsumeBuildingEraMaterials77(s, ib.Type, nextLv);
                        Notifications.Post("«" + s.Name + "»: мешканці покращують «" + BuildingCatalog.Name(ib.Type, ib.Level) + "» до «" + BuildingCatalog.Name(ib.Type, nextLv) + "»");
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Stage 30 + Stage 45 + Stage 46 + Stage 77: a new home is built at the highest unlocked residential tier (1..21)
        /// for which the settlement has ALL required era construction materials (Wood -> Stone/Clay -> Nails/Copper -> Brick/Glass/Iron -> Concrete/Steel/Batteries).
        /// </summary>
        int HomeLevel30(SettlementRuntime rt)
        {
            var s = rt.Data;
            int maxLv = BuildingCatalog.MaxLevel(BuildingType.Hut, s);
            for (int lv = maxLv; lv >= 2; lv--)
                if (TryConsumeBuildingEraMaterials77(s, BuildingType.Hut, lv)) return lv;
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
            int rings = BuildRings6B(rt);
            // Pass 1: prefer dry land (or water-village stilts if rt.Data.OnWater)
            for (int ring = 0; ring < rings; ring++)
            {
                float dist = 9f + ring * 4.5f;
                int tries = 10 + ring * 4;
                float offset = (float)_rng.NextDouble() * Mathf.PI * 2f;
                for (int k = 0; k < tries; k++)
                {
                    float a = offset + k * Mathf.PI * 2f / tries;
                    Vector3 d = SphericalMath.Rotate(rt.Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / data.Radius);
                    if (ring >= 5 && NeighbourSide6B(rt, d)) continue;
                    if (IsGoodSpot(rt, d, foot, type, false)) return d;
                }
            }
            // Pass 2 (Stage 71): when an island/peninsula runs low on dry land, allow coastal stilt houses on shallow water near shore (capped to 18 rings for speed)
            if (!rt.Data.OnWater && AllowedOnWater(type))
            {
                int waterRings = Mathf.Min(rings, 18);
                for (int ring = 0; ring < waterRings; ring++)
                {
                    float dist = 9f + ring * 4.5f;
                    int tries = 10 + ring * 3;
                    float offset = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    for (int k = 0; k < tries; k++)
                    {
                        float a = offset + k * Mathf.PI * 2f / tries;
                        Vector3 d = SphericalMath.Rotate(rt.Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / data.Radius);
                        if (ring >= 5 && NeighbourSide6B(rt, d)) continue;
                        if (IsGoodSpot(rt, d, foot, type, true)) return d;
                    }
                }
            }
            return null;
        }

        bool IsGoodSpot(SettlementRuntime rt, Vector3 d, float foot, BuildingType type = BuildingType.Hut, bool allowCoastalStilts = false)
        {
            var data = _planet.Data;
            if (rt.DangerAt(d) > 0f) return false;
            // Stage 24 + 71: water villages OR crowded coastal towns may build on wooden stilts in shallow water near shore
            bool stilts = data.IsWaterRaw(d) && AllowedOnWater(type) &&
                          ((rt.Data.OnWater && data.WaterDepth(d) <= MaxStiltDepth) ||
                           (allowCoastalStilts && data.WaterDepth(d) <= 4.8f && NearestRawLand(d, 14f, out _)));
            if (data.IsWater(d) && !stilts) return false;
            float e0 = data.ElevationAt(d);
            SphericalMath.TangentBasis(d, out var t1, out var t2);
            // Stage 82 (report 125032): check 8 perimeter points (using full Farm corner reach) against BOTH elevation AND IsWater
            // so fields and houses NEVER overhang highland rivers or lakes!
            float checkR = type == BuildingType.Farm ? FieldHalf * 1.38f : foot + 1.0f;
            for (int i = 0; i < (stilts ? 0 : 8); i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 q = SphericalMath.Rotate(d, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), checkR / data.Radius);
                if (data.IsWater(q)) return false;
                float e = data.ElevationAt(q);
                if (e < 0.15f || Mathf.Abs(e - e0) > 2.2f) return false;
            }
            if (SphericalMath.ArcDistance(d, rt.Camp, data.Radius) < foot + 4.5f) return false;
            if (StatueBlocks27(rt, d, foot)) return false;   // Stage 27: memorial statues stay free
            if (GroveBlocks40(rt, d, foot)) return false;    // Stage 40: groves stay free
            // Stage 40 (report «деякі ярмарки залазять у інші конструкції»): nothing is built over the market rows
            if (rt.Data.Market34.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(d, rt.Data.Market34, data.Radius) < foot + 6.5f) return false;
            // Stage 71 (reports 144009, 150153): generous spacing for water stilt buildings so decks never overlap or clump!
            float bGap = stilts ? 7.5f : 2.0f;
            foreach (var b in rt.Data.Buildings)
                if (SphericalMath.ArcDistance(d, b.Position, data.Radius) < foot + BuildingCatalog.Footprint(b.Type) + bGap) return false;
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

        // Stage 71 (report 143907): autonomous construction sites are staked out by a real villager walking to the spot!
        sealed class PendingSite71
        {
            public int SettlementId;
            public BuildingType Type;
            public Vector3 Position;
            public int OwnerFamilyId;
            public int SurveyorId;
            public double ExpiresAt;
        }
        readonly List<PendingSite71> _pendingSites71 = new List<PendingSite71>();
        float _pendingSiteTimer71;

        bool TryQueueSiteByVillager71(SettlementRuntime rt, BuildingType type, Vector3 dir, int ownerFamilyId, int preferredVillagerId)
        {
            if (rt == null || _planet == null || _clock == null) return false;
            dir.Normalize();
            float R = _planet.Data.Radius;
            float foot = BuildingCatalog.Footprint(type);
            int countForSettlement = 0;
            for (int i = 0; i < _pendingSites71.Count; i++)
            {
                var p = _pendingSites71[i];
                if (p.SettlementId != rt.Data.Id) continue;
                countForSettlement++;
                if (ownerFamilyId >= 0 && p.OwnerFamilyId == ownerFamilyId) return true;
                if (SphericalMath.ArcDistance(p.Position, dir, R) < foot + BuildingCatalog.Footprint(p.Type) + 2.5f) return true;
            }
            if (countForSettlement >= 3) return false;

            // Pick preferred villager (e.g. family head) or nearest available adult resident to walk & stake the site
            VillagerData surveyor = preferredVillagerId >= 0 ? rt.GetVillager(preferredVillagerId) : null;
            if (surveyor != null && (!surveyor.Alive || surveyor.Sick || surveyor.Possessed || surveyor.Carried || surveyor.CampaignId != 0))
                surveyor = null;
            if (surveyor == null)
            {
                float bestDist = float.MaxValue;
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v == null || !v.Alive || v.Sick || v.Possessed || v.Carried || v.CampaignId != 0 || v.IsCaptive) continue;
                    if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Adult) continue;
                    if (IsRoyalFamily42(v, rt.Data)) continue;
                    if (v.Action == ActionType.Sleep || v.Action == ActionType.Eat || v.Action == ActionType.Drink || v.Action == ActionType.Flee) continue;
                    float d = SphericalMath.ArcDistance(v.Position, dir, R);
                    if (v.Profession == Jobs.Profession.Builder) d *= 0.55f;
                    if (d < bestDist) { bestDist = d; surveyor = v; }
                }
            }
            if (surveyor == null) return false;

            // For coastal stilt sites, send the surveyor to the nearest shore edge; for land sites, directly to the spot
            Vector3 walkTarget = dir;
            if (_planet.Data.IsWaterRaw(dir) && NearestRawLand(dir, 16f, out var shorePt))
                walkTarget = shorePt;
            _brain.OrderMove(surveyor, rt, walkTarget);

            _pendingSites71.Add(new PendingSite71
            {
                SettlementId = rt.Data.Id,
                Type = type,
                Position = dir,
                OwnerFamilyId = ownerFamilyId,
                SurveyorId = surveyor.Id,
                ExpiresAt = _clock.State.TotalMinutes + 200.0
            });
            return true;
        }

        void TickPendingSites71()
        {
            if (_pendingSites71.Count == 0 || _planet == null || _clock == null) return;
            _pendingSiteTimer71 += Time.deltaTime;
            if (_pendingSiteTimer71 < 0.25f) return;
            _pendingSiteTimer71 = 0f;
            float R = _planet.Data.Radius;
            double now = _clock.State.TotalMinutes;
            for (int i = _pendingSites71.Count - 1; i >= 0; i--)
            {
                var ps = _pendingSites71[i];
                var rt = GetRuntime(ps.SettlementId);
                if (rt == null || rt.Data.Erased)
                {
                    _pendingSites71.RemoveAt(i);
                    continue;
                }
                var v = rt.GetVillager(ps.SurveyorId);
                bool timedOutOrBusy = now > ps.ExpiresAt - 110.0 || v == null || !v.Alive || v.Possessed || v.Carried;
                float arriveDist = _planet.Data.IsWaterRaw(ps.Position) ? 14f : 5.2f;
                if (timedOutOrBusy || SphericalMath.ArcDistance(v.Position, ps.Position, R) <= arriveDist)
                {
                    _pendingSites71.RemoveAt(i);
                    float foot = BuildingCatalog.Footprint(ps.Type);
                    bool coastalStilts = _planet.Data.IsWaterRaw(ps.Position);
                    if (IsGoodSpot(rt, ps.Position, foot, ps.Type, coastalStilts))
                    {
                        var b = PlaceBuildingImmediate71(rt, ps.Type, ps.Position, false);
                        if (b != null && ps.OwnerFamilyId >= 0) b.OwnerFamilyId = ps.OwnerFamilyId;
                        var view = v != null ? GetView(v.Id) : null;
                        if (view != null && b != null)
                            UI.FloatingText.Spawn(view.transform.position + view.transform.up * 2f, view.transform.up,
                                "Розмічено: " + b.Name, new Color(0.95f, 0.85f, 0.45f), 13, 0f, 1.4f);
                    }
                }
            }
        }

        public BuildingData PlaceBuilding(SettlementRuntime rt, BuildingType type, Vector3 dir, bool byGod)
        {
            // Stage 71 (report 143907): autonomous sites in visible settlements are staked out by a villager walking there!
            if (!byGod && rt != null && rt.Data != null && rt.Data.Detail == SimulationDetail.Full && _clock != null && rt.Population > 0)
            {
                if (TryQueueSiteByVillager71(rt, type, dir, -1, -1))
                    return null;
            }
            return PlaceBuildingImmediate71(rt, type, dir, byGod);
        }

        BuildingData PlaceBuildingImmediate71(SettlementRuntime rt, BuildingType type, Vector3 dir, bool byGod)
        {
            dir.Normalize();
            float foot = BuildingCatalog.Footprint(type);
            ClearTreesNearBuilding48(rt, dir, foot);   // Stage 48: trees never clip into houses
            Vector3 doorTarget = rt.Camp;
            if (!rt.Data.OnWater && _planet.Data.IsWaterRaw(dir) && NearestRawLand(dir, 18f, out var shoreTarget))
                doorTarget = shoreTarget;   // Stage 71 (report 144048): coastal stilt building doors face the shore bridge!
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
                DoorPosition = SphericalMath.MoveTowards(dir, doorTarget, (foot + 0.9f) / _planet.Data.Radius)
            };
            if (type == BuildingType.Hut)
            {
                b.TargetLevel = HomeLevel30(rt);   // Stage 30: no hut first and a rebuild later
                // Stage 90 (report 122731): space colonists on other planets build Modern Houses (Lv 5), NEVER primitive straw huts!
                if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && !VillageLife.Rocketry.MultiPlanetManager90.Instance.IsOnHomePlanet)
                    b.TargetLevel = Mathf.Max(b.TargetLevel, 5);
            }
            rt.AddBuilding(b);
            if (_planet.Data.IsWaterRaw(dir)) BuildWalkways(rt.Data);   // Stage 24 + 71: deck & footbridge first, then the stilt house on it
            var go = new GameObject("Building_" + b.Id);
            go.transform.SetParent(RootOf30(rt.Data.Id), false);   // Stage 30: never throws
            var view = go.AddComponent<BuildingView>();
            view.Init(b, _planet, doorTarget);
            _buildingViews[b.Id] = view;
            Notifications.Post("«" + rt.Data.Name + "»: " + (byGod ? "за божою волею " : "") + "закладено будівництво: " + b.Name +
                               " (потрібно " + b.WoodRequired.ToString("0") + " деревини)");
            return b;
        }

        /// <summary>Stage 90: Colonists on moons/other planets automatically plan &amp; build real clickable
        /// Solar Stations, Oxygen/Atmosphere/Water Generators, Greenhouses, Exotic Mines, and Spaceports!</summary>
        bool TryPlanColonyBuilding90(SettlementRuntime rt, int pop)
        {
            var mp = VillageLife.Rocketry.MultiPlanetManager90.Instance;
            if (mp == null || mp.IsOnHomePlanet || rt == null || rt.Data == null) return false;
            var s = rt.Data;
            BuildingType[] order =
            {
                BuildingType.SolarStation,
                BuildingType.OxygenGenerator,
                BuildingType.AtmosphereGenerator,
                BuildingType.Greenhouse,
                BuildingType.WaterGenerator,
                BuildingType.ExoticMine,
                BuildingType.Spaceport
            };
            for (int i = 0; i < order.Length; i++)
            {
                var bt = order[i];
                if (bt == BuildingType.Spaceport && pop < 6) continue;
                bool exists = false;
                for (int b = 0; b < s.Buildings.Count; b++)
                    if (s.Buildings[b] != null && s.Buildings[b].Type == bt && !s.Buildings[b].Burned) { exists = true; break; }
                if (exists) continue;
                if (!BuildingCatalog.Unlocked(bt, s)) continue;
                if (s.Stock.Wood < BuildingCatalog.WoodCost(bt, 1) * 0.6f) continue;
                var spot = FindBuildingSpot(rt, bt);
                if (spot.HasValue)
                {
                    PlaceBuilding(rt, bt, spot.Value, false);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Stage 90 (reports 122343, 122731): removes underwater rocks/trees after terraforming raises sea level,
        /// and ensures off-world colonies inherit space-age tech &amp; Modern Houses (never primitive straw huts).</summary>
        public void SyncColonyEnvironmentAndTech90(List<int> carriedTechs)
        {
            if (_planet == null || _planet.Data == null) return;
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s == null || s.Erased) continue;
                var rt = GetRuntime(s.Id);
                if (rt == null) continue;

                // 1. Remove any non-Fish resource nodes (rocks, logs, bushes) stranded underwater
                var toRemove = new List<ResourceNode>();
                var removedIds = new HashSet<int>();
                foreach (var n in rt.Nodes)
                    if (n != null && n.Type != ResourceType.Fish && _planet.Data.IsWater(n.Position))
                    {
                        toRemove.Add(n);
                        removedIds.Add(n.Id);
                    }
                for (int k = 0; k < toRemove.Count; k++) rt.RemoveNode(toRemove[k]);
                if (removedIds.Count > 0)
                {
                    var rootTr = RootOf30(s.Id);
                    if (rootTr != null)
                    {
                        for (int ci = rootTr.childCount - 1; ci >= 0; ci--)
                        {
                            var rnv = rootTr.GetChild(ci).GetComponent<VillageLife.Economy.ResourceNodeView>();
                            if (rnv != null && rnv.Node != null && removedIds.Contains(rnv.Node.Id))
                                Destroy(rnv.gameObject);
                        }
                    }
                }

                // 2. Ensure colony has modern/space techs (for legacy saves too) & upgrade any Level 1 straw huts to Modern House (Lv 5)!
                if (carriedTechs != null)
                {
                    for (int t = 0; t < carriedTechs.Count; t++)
                        if (!s.Techs.Contains(carriedTechs[t])) s.Techs.Add(carriedTechs[t]);
                }
                if (s.Techs.Count < 4)
                {
                    Technologies.TechId[] baseline =
                    {
                        Technologies.TechId.Masonry, Technologies.TechId.Electricity, Technologies.TechId.Rocketry,
                        Technologies.TechId.OxygenGenerator, Technologies.TechId.AtmosphericEngineering, Technologies.TechId.WaterGenerator
                    };
                    for (int t = 0; t < baseline.Length; t++)
                        if (!s.Techs.Contains((int)baseline[t])) s.Techs.Add((int)baseline[t]);
                }
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var b = s.Buildings[bi];
                    if (b == null || b.Type != BuildingType.Hut) continue;
                    if (b.Level < 5 && !b.UnderConstruction) b.Level = 5;
                    if (b.TargetLevel < 5) b.TargetLevel = 5;
                }
            }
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

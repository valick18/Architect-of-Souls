using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Fix pack 6B: wells where water is far or people were thirsty, schools for the children, and villages that keep
    /// growing outwards (more rings for new buildings, a territory that widens with the population).
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Fix pack 6B: water farther than this from the campfire or from most homes counts as far.</summary>
        public const float WellFarDistance = 40f;
        /// <summary>Fix pack 6B: runtime only (not saved): last day somebody of the settlement was badly thirsty or died of thirst.</summary>
        readonly Dictionary<int, int> _thirstDay6B = new Dictionary<int, int>();

        void NoteThirst6B(SettlementRuntime rt)
        {
            foreach (var v in rt.Residents)
                if (v != null && v.Alive && !v.IsCaptive && v.Need(NeedType.Water) < VillagerBrain.UrgentWater - 15f)
                {
                    _thirstDay6B[rt.Data.Id] = _clock.State.Day;
                    return;
                }
        }

        bool RecentlyThirsty6B(SettlementRuntime rt) => _thirstDay6B.TryGetValue(rt.Data.Id, out int d) && _clock.State.Day - d <= 3;

        float NearestWaterDistance6B(SettlementRuntime rt, Vector3 from)
        {
            float best = float.MaxValue;
            foreach (var n in rt.Nodes)
            {
                if (n == null || n.Type != ResourceType.Water) continue;
                float d = SphericalMath.ArcDistance(from, n.Position, _planet.Data.Radius);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>No water near the campfire, or at least half of the homes far from any water.</summary>
        bool WaterFar6B(SettlementRuntime rt)
        {
            if (NearestWaterDistance6B(rt, rt.Camp) > WellFarDistance) return true;
            int homes = 0, far = 0;
            foreach (var b in rt.Data.Buildings)
            {
                if (b == null || b.Type != BuildingType.Hut || !b.Usable) continue;
                homes++;
                if (NearestWaterDistance6B(rt, b.DoorPosition) > WellFarDistance) far++;
            }
            return homes >= 3 && far * 2 >= homes;
        }

        /// <summary>For the council: the village has a water problem (far water or thirst in the last days).</summary>
        bool WaterTrouble6B(SettlementData s)
        {
            var rt = GetRuntime(s.Id);
            return rt != null && rt.Population > 0 && (WaterFar6B(rt) || RecentlyThirsty6B(rt));
        }

        /// <summary>How many wells the village wants: far water or thirst 1 per 10 people (max 6); water close by 1 per 20
        /// people from 8 people on; none for a small village by the water.</summary>
        int WellsWanted6B(SettlementRuntime rt, int pop)
        {
            bool trouble = WaterFar6B(rt) || RecentlyThirsty6B(rt);
            if (!trouble && rt.Data.HasWater && pop < 8) return 0;
            int want = trouble ? 1 + pop / 10 : 1 + pop / 20;
            return Mathf.Clamp(want, 1, 6);
        }

        bool WellWanted(SettlementRuntime rt, int pop, int wells) => TechTree.Has(rt.Data, TechId.Wells) && wells < WellsWanted6B(rt, pop);

        /// <summary>
        /// Hourly, before the one-project-at-a-time rule: with far water or thirst a well is laid out at once (one well site
        /// at a time). Without the Wells technology only a first, desperate well after people suffered thirst.
        /// </summary>
        bool TryPlanUrgentWell(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (rt.Population == 0) return false;
            bool far = WaterFar6B(rt), thirsty = RecentlyThirsty6B(rt);
            if (!far && !thirsty) return false;
            int wells = 0;
            foreach (var b in s.Buildings)
            {
                if (b == null || b.Type != BuildingType.Well) continue;
                if (b.UnderConstruction) return false;
                wells++;
            }
            bool tech = TechTree.Has(s, TechId.Wells);
            if (!tech && !(far && thirsty && wells == 0)) return false;
            if (wells >= WellsWanted6B(rt, rt.Population)) return false;
            var spot = FindWellSpot6B(rt);
            if (!spot.HasValue) return false;
            PlaceBuilding(rt, BuildingType.Well, spot.Value, false);
            Notifications.Post("«" + s.Name + "»: вода далеко — громада першочергово копає колодязь", spot.Value);
            return true;
        }

        /// <summary>Of a few free spots the one farthest from the existing water (it serves the dry part of the village).</summary>
        Vector3? FindWellSpot6B(SettlementRuntime rt)
        {
            Vector3? best = null;
            float bestDry = -1f;
            for (int i = 0; i < 6; i++)
            {
                var spot = FindBuildingSpot(rt, BuildingType.Well);
                if (!spot.HasValue) break;
                float dry = NearestWaterDistance6B(rt, spot.Value);
                if (dry > bestDry) { bestDry = dry; best = spot; }
            }
            return best;
        }

        // ---------- school ----------

        int SchoolAgeChildren6B(SettlementRuntime rt)
        {
            int n = 0;
            foreach (var v in rt.Residents)
            {
                if (v == null || !v.Alive || v.IsCaptive) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                if (sp.IsInfant(v.AgeYears)) continue;
                var stage = sp.StageOf(v.AgeYears);
                if (stage == LifeStage.Child || stage == LifeStage.Teen) n++;
            }
            return n;
        }

        /// <summary>Stage 70: max 2 schools per settlement; existing schools upgrade (Lv1 → Lv2 Academy → Lv3 University) instead of spamming 10 schools!</summary>
        bool SchoolWanted(SettlementRuntime rt, int schools)
        {
            int kids = SchoolAgeChildren6B(rt);
            if (kids < 4) return false;
            var s = rt.Data;
            int totalCap = 0;
            BuildingData upgradeable = null;
            foreach (var b in s.Buildings)
            {
                if (b == null || b.Type != BuildingType.School || b.Burned) continue;
                int cap = b.Level >= 3 ? 45 : b.Level == 2 ? 24 : 12;
                totalCap += cap;
                if (b.Usable && b.Level < 3 && upgradeable == null)
                {
                    bool canUp = (b.Level == 1 && (kids > 10 || TechTree.Has(s, TechId.Mathematics))) ||
                                 (b.Level == 2 && (kids > 22 || TechTree.Has(s, TechId.Philosophy)));
                    if (canUp && s.Stock.Wood >= 14f) upgradeable = b;
                }
            }
            if (upgradeable != null && kids > totalCap - 2)
            {
                s.Stock.Wood = Mathf.Max(0f, s.Stock.Wood - 12f);
                upgradeable.Level++;
                string title = upgradeable.Level >= 3 ? "Університет" : "Академія";
                Notifications.Post("«" + s.Name + "»: школу покращено до рівня " + upgradeable.Level + " («" + title + "»)", upgradeable.Position);
                return false;
            }
            // Hard cap: at most 2 schools per settlement (2nd only when population >= 60 and kids exceed capacity)
            return schools == 0 || (schools < 2 && rt.Population >= 60 && kids > totalCap);
        }

        // ---------- growth ----------

        /// <summary>Stage 43 + 71: territory radius scales smoothly with population up to 115u so large island/peninsula cities keep expanding along the coast.</summary>
        void GrowTerritory6B(SettlementRuntime rt)
        {
            int pop = rt.Population;
            bool needSpace = pop > rt.Data.Beds;
            // Stage 90 (report 133423): keep settlement radius proportional to real population & buildings (max 64, never swallowing neighbors!)
            int bCnt = rt.Data.Buildings != null ? rt.Data.Buildings.Count : 0;
            float want = Mathf.Clamp(15f + pop * 0.55f + bCnt * 0.35f + (needSpace ? 6f : 0f), 15f, 64f);
            float R = _planet.Data.Radius;
            foreach (var o in _settlements)
            {
                if (o == null || o.Id == rt.Data.Id || o.Erased || (o.Population == 0 && o.Buildings.Count == 0)) continue;
                float d = SphericalMath.ArcDistance(rt.Data.Center, o.Center, R);
                want = Mathf.Min(want, Mathf.Max(14f, d * 0.46f));
            }
            float step = needSpace ? 1.2f : 0.5f;
            if (rt.Data.Radius < want) rt.Data.Radius = Mathf.Min(want, rt.Data.Radius + step);
            else if (rt.Data.Radius > want + 2f) rt.Data.Radius = Mathf.Max(want, rt.Data.Radius - Mathf.Max(2.5f, (rt.Data.Radius - want) * 0.30f));
        }

        /// <summary>Rings of FindBuildingSpot (9 + 4.5 per ring): 5 (27 units) for a small village, out to the territory
        /// radius x1.15 once it has 12 people or 12 buildings (up to 44 rings).</summary>
        int BuildRings6B(SettlementRuntime rt)
        {
            if (rt.Population < 12 && rt.Data.Buildings.Count < 12) return 5;
            float reach = Mathf.Max(27f, rt.Data.Radius * 1.15f);
            return Mathf.Clamp(1 + Mathf.FloorToInt((reach - 9f) / 4.5f), 5, 44);
        }

        /// <summary>True when the point lies on the side of another village (nearer to its fire than ours + 12 units).</summary>
        bool NeighbourSide6B(SettlementRuntime rt, Vector3 d)
        {
            float R = _planet.Data.Radius;
            float own = SphericalMath.ArcDistance(d, rt.Camp, R);
            foreach (var o in _settlements)
            {
                if (o == null || o.Id == rt.Data.Id || o.Erased || (o.Population == 0 && o.Buildings.Count == 0)) continue;
                if (SphericalMath.ArcDistance(d, o.Center, R) < own + 12f) return true;
            }
            return false;
        }
    }
}

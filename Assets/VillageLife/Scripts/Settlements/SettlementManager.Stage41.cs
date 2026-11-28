using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 41: Civilization eras, warrior armor forging in smithies/workshops,
    /// chicken coop auto-planning, and royal castle construction & ruling family residence.
    /// </summary>
    public sealed partial class SettlementManager
    {
        void HourlyStage41(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s == null || s.Erased || rt.Population <= 0) return;

            // 1. Armor forging in usable Smithies & Workshops once Armorsmithing is known
            if (TechTree.Has(s, TechId.Armorsmithing))
            {
                int forges = 0;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b != null && b.Usable && !b.Burned &&
                        (b.Type == BuildingType.Smithy || b.Type == BuildingType.Workshop))
                        forges++;
                }
                if (forges > 0)
                {
                    float cap = Mathf.Max(6f, rt.Population * 0.6f);
                    if (s.Armor41 < cap)
                        s.Armor41 = Mathf.Min(cap, s.Armor41 + 0.45f * forges);
                }
            }

            // Scan existing Stage 41 buildings & active village projects
            bool hasCoop = false;
            bool hasCastle = false;
            BuildingData usableCastle = null;
            bool busyProject = false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Burned) continue;
                if (b.Type == BuildingType.Coop) hasCoop = true;
                if (b.Type == BuildingType.Castle)
                {
                    hasCastle = true;
                    if (b.Usable) usableCastle = b;
                }
                if (b.UnderConstruction && !b.OrderedByGod && b.OwnerFamilyId < 0)
                    busyProject = true;
            }

            // 2. Keep the Chief and ruling family housed in the Castle once built
            if (usableCastle != null)
                MoveRulingFamilyToCastle41(rt, usableCastle, false);

            // Stage 44: ensure every finished Watchtower has a REAL villager assigned as sentry on its deck
            AssignRealWatchtowerGuards44(rt);

            // Stage 46: era construction material extraction, refining & plant auto-planning
            HourlyStage46(rt);

            // Stage 48: WoodYard/MaterialYard/Shipyard, stone mining guarantee, livestock feeding, carcass butchering, paths, merges, economy & ships
            HourlyStage48(rt);

            if (busyProject) return;

            // 3. Auto-build Coop when unlocked (Poultry) and population >= 6
            if (!hasCoop && rt.Population >= 6 && s.Stock.Wood >= 12f && BuildingCatalog.Unlocked(BuildingType.Coop, s))
            {
                var spot = FindBuildingSpot(rt, BuildingType.Coop);
                if (spot.HasValue)
                {
                    PlaceBuilding(rt, BuildingType.Coop, spot.Value, false);
                    return;
                }
            }

            // 4. Stage 74 (report 233840): Auto-build Castle right in Middle Ages (Era 3, pop >= 16) long before skyscrapers!
            if (!hasCastle && rt.Population >= 16 && TechTree.EraOf(s) >= 3 &&
                BuildingCatalog.Unlocked(BuildingType.Castle, s) &&
                s.Stock.Stone >= 12f && s.Stock.Wood >= 24f)
            {
                var spot = FindBuildingSpot(rt, BuildingType.Castle);
                if (spot.HasValue)
                {
                    s.Stock.Stone -= 12f;
                    PlaceBuilding(rt, BuildingType.Castle, spot.Value, false);
                    Notifications.Post("«" + s.Name + "»: розпочато будівництво Замку для правлячої родини!", spot.Value);
                }
            }
        }

        void MoveRulingFamilyToCastle41(SettlementRuntime rt, BuildingData castle, bool announce)
        {
            if (rt == null || castle == null || !castle.Usable || castle.Burned) return;
            var s = rt.Data;
            if (s.LeaderId < 0) return;
            var chief = GetVillager(s.LeaderId);
            if (chief == null || !chief.Alive || chief.SettlementId != s.Id) return;

            bool movedAny = false;
            if (chief.HomeBuildingId != castle.Id)
            {
                MoveHome(rt, chief, castle.Id);
                movedAny = true;
            }

            // Move spouse into the castle
            if (chief.SpouseId >= 0)
            {
                var spouse = GetVillager(chief.SpouseId);
                if (spouse != null && spouse.Alive && spouse.SettlementId == s.Id && spouse.HomeBuildingId != castle.Id)
                {
                    MoveHome(rt, spouse, castle.Id);
                    movedAny = true;
                }
            }

            // Move unmarried children of the chief into the castle (up to capacity)
            for (int i = 0; i < rt.Residents.Count && castle.Residents.Count < castle.Beds; i++)
            {
                var r = rt.Residents[i];
                if (r == null || !r.Alive || r.Id == chief.Id || r.Id == chief.SpouseId) continue;
                bool isChild = r.MotherId == chief.Id || r.FatherId == chief.Id ||
                               (chief.SpouseId >= 0 && (r.MotherId == chief.SpouseId || r.FatherId == chief.SpouseId));
                if (isChild && r.SpouseId < 0 && r.HomeBuildingId != castle.Id)
                {
                    MoveHome(rt, r, castle.Id);
                    movedAny = true;
                }
            }

            // Stage 68: Release the ruler's old Hut ownership so AssignHomes never pulls the royal family out of the Castle back into their old Hut!
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Type != BuildingType.Hut) continue;
                if (b.OwnerFamilyId == chief.Id || (chief.SpouseId >= 0 && b.OwnerFamilyId == chief.SpouseId))
                    b.OwnerFamilyId = PickOwner(rt, b);
            }

            if (announce && movedAny)
            {
                SyncRoyalTitles42(rt, chief);
                Notifications.Post("«" + s.Name + "»: збудовано Замок! " + chief.FullName + " коронований(а) і разом із родиною оселився в Замку!", castle.Position);
            }
        }

        /// <summary>Stage 44: assigns a real adult villager to each finished Watchtower so a real person stands guard on the deck (BuildingView.TryGuardSpot34).</summary>
        void AssignRealWatchtowerGuards44(SettlementRuntime rt)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Type != BuildingType.Watchtower || !b.Usable || b.Burned || b.UnderConstruction) continue;
                var guard = b.WorkerId >= 0 ? GetVillager(b.WorkerId) : null;
                if (guard != null && (!guard.Alive || guard.SettlementId != s.Id || guard.IsCaptive || guard.CampaignId != 0 ||
                    IsRoyalFamily42(guard, s) || VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(guard)))
                {
                    b.WorkerId = -1;
                    guard = null;
                }
                if (guard == null)
                {
                    guard = FreeHand34(rt, b.Position, -1);
                    if (guard != null) b.WorkerId = guard.Id;
                }
                if (guard != null)
                {
                    float dist = SphericalMath.ArcDistance(guard.Position, b.Position, R);
                    if (dist > 3.5f)
                    {
                        _brain.OrderMove(guard, rt, b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition : b.Position);
                    }
                    else
                    {
                        HoldVillager(guard, 55f, SphericalMath.MoveTowards(b.Position, s.Center, -6f / R));
                    }
                }
            }
        }
    }
}

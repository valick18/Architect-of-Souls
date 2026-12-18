using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 46: Era-based construction material production chains (Clay -> Brick, Sand -> Glass,
    /// Steel, Concrete), auto-planning of industrial plants, worker job assignments, and staged
    /// material requirements for residential tiers 5..21.
    /// </summary>
    public sealed partial class SettlementManager
    {
        void HourlyStage46(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s == null || s.Erased || rt.Population <= 0) return;

            bool hasClayPit = false, hasBrickworks = false;
            bool hasSandQuarry = false, hasGlassworks = false;
            bool hasSteelMill = false, hasConcretePlant = false;
            bool hasCopperMine = false, hasIronMine = false;
            bool hasGoldSilverMine = false;
            bool busyProject = false;

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Burned) continue;
                if (b.UnderConstruction && !b.OrderedByGod && b.OwnerFamilyId < 0) busyProject = true;
                switch (b.Type)
                {
                    case BuildingType.ClayPit: hasClayPit = true; break;
                    case BuildingType.Brickworks: hasBrickworks = true; break;
                    case BuildingType.SandQuarry: hasSandQuarry = true; break;
                    case BuildingType.Glassworks: hasGlassworks = true; break;
                    case BuildingType.SteelMill: hasSteelMill = true; break;
                    case BuildingType.ConcretePlant: hasConcretePlant = true; break;
                    case BuildingType.CopperMine: hasCopperMine = true; break;
                    case BuildingType.IronMine: hasIronMine = true; break;
                    case BuildingType.GoldSilverMine: hasGoldSilverMine = true; break;
                }
                if (b.Usable && IsStage46Plant(b.Type))
                    RunStage46Plant(rt, b);
                // Stage 53: automatically upgrade Workshops to the settlement's newly unlocked architectural era!
                if (b.Usable && b.Type == BuildingType.Workshop && !b.UnderConstruction && b.Level < BuildingCatalog.MaxLevel(BuildingType.Workshop, s) && s.Stock.Wood >= 14f)
                {
                    b.StartUpgrade();
                    Notifications.Post("«" + s.Name + "»: майстерню модернізують у «" + BuildingCatalog.Name(BuildingType.Workshop, b.TargetLevel) + "»!", b.Position);
                }
            }

            if (busyProject) return;

            // Stage 69: auto-plan metal mines and coin mint in historical progression order
            if (!hasCopperMine && rt.Population >= 10 && s.Stock.Wood >= 16f && BuildingCatalog.Unlocked(BuildingType.CopperMine, s))
            {
                TryAutoBuildStage46(rt, BuildingType.CopperMine, "закладено Мідну шахту для видобутку міді");
                return;
            }
            if (!hasIronMine && rt.Population >= 14 && s.Stock.Wood >= 22f && BuildingCatalog.Unlocked(BuildingType.IronMine, s))
            {
                TryAutoBuildStage46(rt, BuildingType.IronMine, "закладено Залізну шахту для видобутку залізної руди");
                return;
            }
            if (!hasGoldSilverMine && rt.Population >= 16 && s.Stock.Wood >= 26f && BuildingCatalog.Unlocked(BuildingType.GoldSilverMine, s))
            {
                TryAutoBuildStage46(rt, BuildingType.GoldSilverMine, "закладено Золото-срібну шахту для видобутку дорогоцінних металів");
                return;
            }

            // Auto-plan era construction material buildings in logical production-chain order
            if (!hasClayPit && rt.Population >= 12 && s.Stock.Wood >= 12f && BuildingCatalog.Unlocked(BuildingType.ClayPit, s))
            {
                TryAutoBuildStage46(rt, BuildingType.ClayPit, "закладено Глиняний кар'єр для видобутку глини");
                return;
            }
            if (hasClayPit && !hasBrickworks && rt.Population >= 14 && s.Stock.Wood >= 22f && BuildingCatalog.Unlocked(BuildingType.Brickworks, s))
            {
                TryAutoBuildStage46(rt, BuildingType.Brickworks, "закладено Цегельню для випалювання цегли");
                return;
            }
            if (!hasSandQuarry && rt.Population >= 16 && s.Stock.Wood >= 12f && BuildingCatalog.Unlocked(BuildingType.SandQuarry, s))
            {
                TryAutoBuildStage46(rt, BuildingType.SandQuarry, "закладено Піщаний кар'єр для видобутку кварцового піску");
                return;
            }
            if (hasSandQuarry && !hasGlassworks && rt.Population >= 18 && s.Stock.Wood >= 24f && BuildingCatalog.Unlocked(BuildingType.Glassworks, s))
            {
                TryAutoBuildStage46(rt, BuildingType.Glassworks, "закладено Склозавод для варіння скла");
                return;
            }
            if (!hasSteelMill && rt.Population >= 22 && s.Stock.Wood >= 32f && BuildingCatalog.Unlocked(BuildingType.SteelMill, s))
            {
                TryAutoBuildStage46(rt, BuildingType.SteelMill, "закладено Сталеварню для виплавки сталі");
                return;
            }
            if (!hasConcretePlant && rt.Population >= 24 && s.Stock.Wood >= 34f && BuildingCatalog.Unlocked(BuildingType.ConcretePlant, s))
            {
                TryAutoBuildStage46(rt, BuildingType.ConcretePlant, "закладено Бетонний завод для виробництва бетону");
            }
        }

        static bool IsStage46Plant(BuildingType t) =>
            t == BuildingType.ClayPit || t == BuildingType.Brickworks ||
            t == BuildingType.SandQuarry || t == BuildingType.Glassworks ||
            t == BuildingType.SteelMill || t == BuildingType.ConcretePlant ||
            t == BuildingType.CopperMine || t == BuildingType.IronMine ||
            t == BuildingType.GoldSilverMine || t == BuildingType.Smithy ||
            t == BuildingType.Mint;

        static Profession ProfessionForPlant46(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.ClayPit:
                case BuildingType.SandQuarry: return Profession.ClayDigger;
                case BuildingType.Brickworks: return Profession.Brickmaker;
                case BuildingType.Glassworks: return Profession.Glassmaker;
                case BuildingType.SteelMill:
                case BuildingType.Mint:
                case BuildingType.Smithy: return Profession.Steelworker;
                case BuildingType.ConcretePlant: return Profession.ConcreteWorker;
                case BuildingType.CopperMine:
                case BuildingType.IronMine:
                case BuildingType.GoldSilverMine: return Profession.Miner;
                default: return Profession.Builder;
            }
        }

        void TryAutoBuildStage46(SettlementRuntime rt, BuildingType type, string msg)
        {
            var spot = FindBuildingSpot(rt, type);
            if (!spot.HasValue) return;
            PlaceBuilding(rt, type, spot.Value, false);
            Notifications.Post("«" + rt.Data.Name + "»: " + msg, spot.Value);
        }

        void RunStage46Plant(SettlementRuntime rt, BuildingData b)
        {
            var s = rt.Data;
            var st = s.Stock;
            b.Producing = false;

            // Keep an adult worker assigned to this industrial plant
            VillagerData worker = b.WorkerId >= 0 ? GetVillager(b.WorkerId) : null;
            if (worker == null || !worker.Alive || worker.SettlementId != s.Id || worker.Possessed || worker.Carried || worker.CampaignId != 0)
            {
                worker = PickPlantWorker46(rt, b);
                b.WorkerId = worker != null ? worker.Id : -1;
            }
            if (worker == null) return;

            Profession prof = ProfessionForPlant46(b.Type);
            if (worker.Profession != prof) worker.Profession = prof;

            // Send idle/wandering plant worker visually near their plant during daytime
            float localH = SphericalMath.LocalSolarHour(_clock.State.HourOfDay, s.Center);
            bool workHours = localH >= 6f && localH <= 20f;
            if (workHours && (worker.Action == ActionType.Idle || worker.Action == ActionType.Wander) &&
                !worker.Brawling && !worker.Undertaker && worker.HoldUntil <= _clock.State.TotalMinutes)
            {
                float d = SphericalMath.ArcDistance(worker.Position, b.DoorPosition, _planet.Data.Radius);
                if (d > 2.2f)
                {
                    worker.Destination = b.DoorPosition;
                    worker.Action = ActionType.MoveOrder;
                    worker.Phase = ActionPhase.Moving;
                }
            }

            int yardBonus = 0;
            if (s.Buildings != null)
                for (int yi = 0; yi < s.Buildings.Count; yi++)
                    if (s.Buildings[yi] != null && s.Buildings[yi].Usable && !s.Buildings[yi].Burned &&
                        (s.Buildings[yi].Type == BuildingType.MaterialYard || s.Buildings[yi].Type == BuildingType.WoodYard))
                        yardBonus++;
            float cap = Mathf.Max(40f, rt.Population * 1.6f) * (1f + yardBonus * 0.5f);
            float craftMul = s.CraftPriority51 == TaskPriority.Low ? 0.65f : s.CraftPriority51 == TaskPriority.High ? 1.4f : (int)s.CraftPriority51 >= 3 ? 1.75f : 1f;
            float bonus = TechTree.GeneralWorkBonus(s) * craftMul * b.CosmicEfficiency89 * TechTree.PowerProductionBonus78(s);
            // Stage 52: StonePriority51 also boosts local stone quarrying output
            if (b.Type == BuildingType.ClayPit && s.StonePriority51 >= TaskPriority.High && st.Stone < cap)
                st.Stone += ((int)s.StonePriority51 >= 3 ? 1.4f : 0.8f) * TechTree.GeneralWorkBonus(s);

            switch (b.Type)
            {
                case BuildingType.ClayPit:
                    if (st.Clay < cap) { st.Clay = Mathf.Min(cap, st.Clay + 2.8f * bonus); b.Producing = true; }
                    break;
                case BuildingType.Brickworks:
                    if (st.Brick < cap && st.Clay >= 1.2f && st.Wood >= 0.4f)
                    {
                        st.Clay -= 1.2f; st.Wood -= 0.4f;
                        st.Brick = Mathf.Min(cap, st.Brick + 2.6f * bonus);
                        b.Producing = true;
                    }
                    break;
                case BuildingType.SandQuarry:
                    if (st.Sand < cap) { st.Sand = Mathf.Min(cap, st.Sand + 2.8f * bonus); b.Producing = true; }
                    break;
                case BuildingType.Glassworks:
                    if (st.Glass < cap && st.Sand >= 1.2f && st.Wood >= 0.4f)
                    {
                        st.Sand -= 1.2f; st.Wood -= 0.4f;
                        st.Glass = Mathf.Min(cap, st.Glass + 2.2f * bonus);
                        b.Producing = true;
                    }
                    break;
                case BuildingType.SteelMill:
                    if (st.Steel < cap && st.Iron >= 1.0f && st.Wood >= 0.4f)
                    {
                        st.Iron -= 1.0f; st.Wood -= 0.4f;
                        st.Steel = Mathf.Min(cap, st.Steel + 2.4f * bonus);
                        b.Producing = true;
                    }
                    else if (st.Steel < cap && st.Stone >= 1.0f && st.Wood >= 0.5f)
                    {
                        st.Stone -= 1.0f; st.Wood -= 0.5f;
                        st.Steel = Mathf.Min(cap, st.Steel + 1.8f * bonus);
                        b.Producing = true;
                    }
                    break;
                case BuildingType.ConcretePlant:
                    if (st.Concrete < cap && st.Stone >= 0.8f && st.Sand >= 0.8f && st.Clay >= 0.4f)
                    {
                        st.Stone -= 0.8f; st.Sand -= 0.8f; st.Clay -= 0.4f;
                        st.Concrete = Mathf.Min(cap, st.Concrete + 2.4f * bonus);
                        b.Producing = true;
                    }
                    break;
                case BuildingType.CopperMine:
                    if (st.Copper < cap) { st.Copper = Mathf.Min(cap, st.Copper + 2.4f * bonus); b.Producing = true; }
                    break;
                case BuildingType.Mint:
                    if (st.Gold >= 0.4f) { st.Gold -= 0.4f; st.Money += 24f * bonus; b.Producing = true; }
                    else if (st.Silver >= 0.6f) { st.Silver -= 0.6f; st.Money += 15f * bonus; b.Producing = true; }
                    else if (st.Copper >= 1.0f) { st.Copper -= 1.0f; st.Money += 8f * bonus; b.Producing = true; }
                    break;
                case BuildingType.IronMine:
                    if (st.Iron < cap) { st.Iron = Mathf.Min(cap, st.Iron + 2.2f * bonus); b.Producing = true; }
                    break;
                case BuildingType.GoldSilverMine:
                    if (st.Silver < cap || st.Gold < cap)
                    {
                        if (st.Silver < cap) st.Silver = Mathf.Min(cap, st.Silver + 1.4f * bonus);
                        if (st.Gold < cap) st.Gold = Mathf.Min(cap, st.Gold + 0.8f * bonus);
                        b.Producing = true;
                    }
                    break;
                case BuildingType.Smithy:
                    if ((TechTree.Has(s, TechId.IronTools) || TechTree.Has(s, TechId.Iron)) &&
                        st.Nails < cap && st.Iron >= 0.8f && st.Wood >= 0.2f)
                    {
                        st.Iron -= 0.8f; st.Wood -= 0.2f;
                        float nailRate = TechTree.Has(s, TechId.IronTools) ? 4.0f : 2.5f;
                        st.Nails = Mathf.Min(cap, st.Nails + nailRate * bonus);
                        b.Producing = true;
                    }
                    break;
            }
        }

        VillagerData PickPlantWorker46(SettlementRuntime rt, BuildingData b)
        {
            var s = rt.Data;
            VillagerData best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v.Possessed || v.Carried || v.CampaignId != 0) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                if (sp.StageOf(v.AgeYears) != LifeStage.Adult) continue;
                if (v.Id == s.LeaderId || IsRoyalFamily42(v, s)) continue;
                // Do not steal a worker already assigned to another plant or watchtower
                bool taken = false;
                for (int j = 0; j < s.Buildings.Count; j++)
                {
                    var ob = s.Buildings[j];
                    if (ob != null && ob.Id != b.Id && ob.WorkerId == v.Id) { taken = true; break; }
                }
                if (taken) continue;
                float d = SphericalMath.ArcDistance(v.Position, b.DoorPosition, _planet.Data.Radius);
                if (d < bestDist) { bestDist = d; best = v; }
            }
            return best;
        }

        /// <summary>Stage 46 + 69 + 77: strict era construction materials for houses (Lv 2..21) using all unlocked resources.</summary>
        public static bool HasEraMaterials46(SettlementData s, int level) => HasBuildingEraMaterials77(s, BuildingType.Hut, level);

        /// <summary>Stage 77: checks era materials for ANY building type (houses AND infrastructure upgrades).</summary>
        public static bool HasBuildingEraMaterials77(SettlementData s, BuildingType t, int level)
        {
            if (s == null) return false;
            var st = s.Stock;
            bool hasNailsTech = TechTree.Has(s, TechId.IronTools);
            bool hasClayTech = TechTree.Has(s, TechId.Pottery);
            bool hasCopperTech = TechTree.Has(s, TechId.CopperMining);
            bool hasIronTech = TechTree.Has(s, TechId.IronMining);
            bool hasPreciousTech = TechTree.Has(s, TechId.PreciousMining);
            bool hasBattTech = TechTree.Has(s, TechId.Batteries);

            if (t == BuildingType.Castle)
                return st.Stone >= 24f && (!hasIronTech || st.Iron >= 8f) && (!hasPreciousTech || st.Gold >= 3f);
            if (t == BuildingType.Greenhouse)
                return st.Glass >= 10f && (!hasIronTech || st.Iron >= 4f);
            if (t == BuildingType.Shipyard)
                return (!hasIronTech || st.Iron >= 6f) && (!hasNailsTech || st.Nails >= 8f) && (!hasCopperTech || st.Copper >= 2f);
            if (t == BuildingType.LandingPad || t == BuildingType.CarPad)
                return st.Concrete >= 12f && st.Steel >= 8f && (!hasBattTech || st.Batteries >= 2f);
            if (t == BuildingType.Spaceport)
                return st.Concrete >= 24f && st.Steel >= 20f && st.Glass >= 12f && (!hasCopperTech || st.Copper >= 8f) && (!hasBattTech || st.Batteries >= 6f);
            if (t == BuildingType.Workshop)
            {
                if (level == 2) return st.Stone >= 10f && (!hasNailsTech || st.Nails >= 4f);
                if (level == 3) return st.Brick >= 12f && (!hasIronTech || st.Iron >= 6f) && (!hasCopperTech || st.Copper >= 3f);
                if (level >= 4) return st.Concrete >= 14f && st.Steel >= 12f && st.Glass >= 8f && (!hasBattTech || st.Batteries >= 2f);
                return true;
            }
            if (t == BuildingType.Hospital)
            {
                if (level == 2) return st.Stone >= 10f && (!hasClayTech || st.Clay >= 4f);
                if (level == 3) return st.Brick >= 14f && st.Glass >= 8f && (!hasNailsTech || st.Nails >= 6f);
                if (level >= 4) return st.Concrete >= 16f && st.Steel >= 12f && st.Glass >= 14f && (!hasBattTech || st.Batteries >= 4f);
                return true;
            }
            if (t == BuildingType.School)
            {
                if (level == 2) return st.Brick >= 12f && st.Glass >= 6f && (!hasCopperTech || st.Copper >= 2f);
                if (level >= 3) return st.Concrete >= 14f && st.Steel >= 10f && st.Glass >= 14f && (!hasPreciousTech || st.Gold >= 2f);
                return true;
            }
            if (t == BuildingType.Library && level >= 2)
                return st.Concrete >= 12f && st.Steel >= 8f && st.Glass >= 12f && (!hasBattTech || st.Batteries >= 2f);

            if (t != BuildingType.Hut || level <= 1) return true;
            if (level == 2) return st.Stone >= 4f && (!hasClayTech || st.Clay >= 2f);
            if (level == 3) return st.Stone >= 12f && (!hasClayTech || st.Clay >= 4f) && (!hasNailsTech || st.Nails >= 3f);
            if (level == 4) return st.Stone >= 18f && (!hasNailsTech || st.Nails >= 5f) && (!hasCopperTech || st.Copper >= 2f);
            if (level <= 6) return st.Brick >= 10f + (level - 5) * 2f && st.Stone >= 6f && (!hasClayTech || st.Clay >= 4f) && (!hasNailsTech || st.Nails >= 5f + (level - 4));
            if (level <= 10) return st.Brick >= 12f + (level - 7) * 2f && st.Glass >= 4f + (level - 7) * 2f && (!hasNailsTech || st.Nails >= 8f) && (!hasCopperTech || st.Copper >= 3f) && (level < 9 || !hasPreciousTech || st.Silver >= 1f);
            if (level <= 15) return st.Brick >= 16f + (level - 11) * 2f && st.Glass >= 8f + (level - 11) * 2f && (!hasNailsTech || st.Nails >= 10f) && (!hasIronTech || st.Iron >= 5f) && (!hasCopperTech || st.Copper >= 4f) && (level < 14 || !hasPreciousTech || st.Gold >= 2f);
            if (level <= 18) return st.Concrete >= 12f + (level - 16) * 4f && st.Steel >= 10f + (level - 16) * 3f && st.Glass >= 14f && (!hasIronTech || st.Iron >= 6f) && (!hasCopperTech || st.Copper >= 5f) && (!hasBattTech || st.Batteries >= 2f);
            return st.Concrete >= 20f + (level - 19) * 5f && st.Steel >= 16f + (level - 19) * 4f && st.Glass >= 18f + (level - 19) * 4f && (!hasCopperTech || st.Copper >= 6f) && (!hasPreciousTech || (st.Silver >= 3f && st.Gold >= 4f)) && (!hasBattTech || st.Batteries >= 4f + (level - 19));
        }

        /// <summary>Stage 46 + 69 + 77: consumes era materials for houses (backward-compatible wrapper).</summary>
        public static bool TryConsumeEraMaterials46(SettlementData s, int level) => TryConsumeBuildingEraMaterials77(s, BuildingType.Hut, level);

        /// <summary>Stage 77: consumes all era-appropriate materials (Stone, Clay, Brick, Glass, Nails, Copper, Iron, Silver, Gold, Steel, Concrete, Batteries).</summary>
        public static bool TryConsumeBuildingEraMaterials77(SettlementData s, BuildingType t, int level)
        {
            if (!HasBuildingEraMaterials77(s, t, level)) return false;
            var st = s.Stock;
            void Take(ref float field, float amt) => field = Mathf.Max(0f, field - amt);

            if (t == BuildingType.Castle) { Take(ref st.Stone, 24f); Take(ref st.Iron, 8f); Take(ref st.Gold, 3f); return true; }
            if (t == BuildingType.Greenhouse) { Take(ref st.Glass, 10f); Take(ref st.Iron, 4f); return true; }
            if (t == BuildingType.Shipyard) { Take(ref st.Iron, 6f); Take(ref st.Nails, 8f); Take(ref st.Copper, 2f); return true; }
            if (t == BuildingType.LandingPad || t == BuildingType.CarPad) { Take(ref st.Concrete, 12f); Take(ref st.Steel, 8f); Take(ref st.Batteries, 2f); return true; }
            if (t == BuildingType.Spaceport) { Take(ref st.Concrete, 24f); Take(ref st.Steel, 20f); Take(ref st.Glass, 12f); Take(ref st.Copper, 8f); Take(ref st.Batteries, 6f); return true; }
            if (t == BuildingType.Workshop)
            {
                if (level == 2) { Take(ref st.Stone, 10f); Take(ref st.Nails, 4f); }
                else if (level == 3) { Take(ref st.Brick, 12f); Take(ref st.Iron, 6f); Take(ref st.Copper, 3f); }
                else if (level >= 4) { Take(ref st.Concrete, 14f); Take(ref st.Steel, 12f); Take(ref st.Glass, 8f); Take(ref st.Batteries, 2f); }
                return true;
            }
            if (t == BuildingType.Hospital)
            {
                if (level == 2) { Take(ref st.Stone, 10f); Take(ref st.Clay, 4f); }
                else if (level == 3) { Take(ref st.Brick, 14f); Take(ref st.Glass, 8f); Take(ref st.Nails, 6f); }
                else if (level >= 4) { Take(ref st.Concrete, 16f); Take(ref st.Steel, 12f); Take(ref st.Glass, 14f); Take(ref st.Batteries, 4f); }
                return true;
            }
            if (t == BuildingType.School)
            {
                if (level == 2) { Take(ref st.Brick, 12f); Take(ref st.Glass, 6f); Take(ref st.Copper, 2f); }
                else if (level >= 3) { Take(ref st.Concrete, 14f); Take(ref st.Steel, 10f); Take(ref st.Glass, 14f); Take(ref st.Gold, 2f); }
                return true;
            }
            if (t == BuildingType.Library && level >= 2)
            {
                Take(ref st.Concrete, 12f); Take(ref st.Steel, 8f); Take(ref st.Glass, 12f); Take(ref st.Batteries, 2f);
                return true;
            }

            if (t != BuildingType.Hut || level <= 1) return true;
            if (level == 2) { Take(ref st.Stone, 4f); Take(ref st.Clay, 2f); return true; }
            if (level == 3) { Take(ref st.Stone, 12f); Take(ref st.Clay, 4f); Take(ref st.Nails, 3f); return true; }
            if (level == 4) { Take(ref st.Stone, 18f); Take(ref st.Nails, 5f); Take(ref st.Copper, 2f); return true; }
            if (level <= 6) { Take(ref st.Brick, 10f + (level - 5) * 2f); Take(ref st.Stone, 6f); Take(ref st.Clay, 4f); Take(ref st.Nails, 5f + (level - 4)); return true; }
            if (level <= 10) { Take(ref st.Brick, 12f + (level - 7) * 2f); Take(ref st.Glass, 4f + (level - 7) * 2f); Take(ref st.Nails, 8f); Take(ref st.Copper, 3f); if (level >= 9) Take(ref st.Silver, 1f); return true; }
            if (level <= 15) { Take(ref st.Brick, 16f + (level - 11) * 2f); Take(ref st.Glass, 8f + (level - 11) * 2f); Take(ref st.Nails, 10f); Take(ref st.Iron, 5f); Take(ref st.Copper, 4f); if (level >= 14) Take(ref st.Gold, 2f); return true; }
            if (level <= 18) { Take(ref st.Concrete, 12f + (level - 16) * 4f); Take(ref st.Steel, 10f + (level - 16) * 3f); Take(ref st.Glass, 14f); Take(ref st.Iron, 6f); Take(ref st.Copper, 5f); Take(ref st.Batteries, 2f); return true; }
            Take(ref st.Concrete, 20f + (level - 19) * 5f); Take(ref st.Steel, 16f + (level - 19) * 4f); Take(ref st.Glass, 18f + (level - 19) * 4f); Take(ref st.Copper, 6f); Take(ref st.Silver, 3f); Take(ref st.Gold, 4f); Take(ref st.Batteries, 4f + (level - 19));
            return true;
        }

        /// <summary>Stage 48: God gifts of era construction materials (0 brick, 1 glass, 2 steel, 3 concrete).</summary>
        public bool GiftMaterial48(Vector3 dir, int kind, out string message)
        {
            var s = NearestSettlement(dir, 140f);
            if (s == null) { message = "Поруч немає поселення"; return false; }
            switch (kind)
            {
                case 0: s.Stock.Brick += 14f; message = "«" + s.Name + "» отримало божий дар: +14 цегли"; return true;
                case 1: s.Stock.Glass += 12f; message = "«" + s.Name + "» отримало божий дар: +12 скла"; return true;
                case 2: s.Stock.Steel += 12f; message = "«" + s.Name + "» отримало божий дар: +12 сталі"; return true;
                default: s.Stock.Concrete += 14f; message = "«" + s.Name + "» отримало божий дар: +14 бетону"; return true;
            }
        }
    }
}

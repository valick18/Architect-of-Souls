using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Combat;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Jobs;
using VillageLife.Rocketry;
using VillageLife.Saving;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    public enum DayPhase92
    {
        MorningShift,    // 06:00 - 12:00
        MiddayBreak,     // 12:00 - 13:30
        AfternoonShift,  // 13:30 - 18:30
        EveningLeisure,  // 18:30 - 22:00
        NightSleep       // 22:00 - 06:00
    }

    public struct WorkplaceSpec92
    {
        public int MaxWorkers;
        public Profession Job;
        public bool NightShift;
        public bool NeedsInputHaul;
        public int InputCargo;   // 1=grain/flour, 2=food, 3=wood, 4=stone/ore/brick, 5=barrel, 6=fuel/battery
        public int OutputCargo;
        public float CycleMinutes;
        public string WorkUk, WorkEn;
        public string HaulInUk, HaulInEn;
        public string HaulOutUk, HaulOutEn;
    }

    /// <summary>
    /// Stage 92: Living Workplaces, Daily Schedule, Full Physical Production Chains, Real Hunting Boost &amp; Honest Macro-Sim.
    /// Buildings produce resources ONLY when real villagers physically work their shifts (or via honest worker-slot formula for distant cities).
    /// </summary>
    public sealed class WorkplaceSystem92 : MonoBehaviour
    {
        public static WorkplaceSystem92 Instance { get; private set; }

        float _assignTimer;
        float _stepTimer;
        float _distantTimer;
        readonly Dictionary<int, float> _workHoldUntil = new Dictionary<int, float>();
        readonly List<BuildingData> _tmpWorkplaces = new List<BuildingData>(64);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("WorkplaceSystem92");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<WorkplaceSystem92>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static DayPhase92 GetDayPhase(float hour)
        {
            if (hour >= 6f && hour < 12f) return DayPhase92.MorningShift;
            if (hour >= 12f && hour < 13.5f) return DayPhase92.MiddayBreak;
            if (hour >= 13.5f && hour < 18.5f) return DayPhase92.AfternoonShift;
            if (hour >= 18.5f && hour < 22f) return DayPhase92.EveningLeisure;
            return DayPhase92.NightSleep;
        }

        public static string DayPhaseLabel(DayPhase92 p)
        {
            switch (p)
            {
                case DayPhase92.MorningShift: return Loc.T("Ранкова зміна", "Morning Shift");
                case DayPhase92.MiddayBreak: return Loc.T("Обідня перерва", "Midday Break");
                case DayPhase92.AfternoonShift: return Loc.T("Денна зміна", "Afternoon Shift");
                case DayPhase92.EveningLeisure: return Loc.T("Вечірнє дозвілля", "Evening Leisure");
                default: return Loc.T("Нічний відпочинок", "Night Rest");
            }
        }

        public static bool TryGetSpec(BuildingType t, out WorkplaceSpec92 spec)
        {
            spec = default;
            switch (t)
            {
                // --- Chain 1: Food & Drinks ---
                case BuildingType.Farm:
                    spec = Make(2, Profession.Farmer, false, false, 0, 1, 22f, "обробляє поле", "tending crops", "", "", "несе врожай на склад", "hauling harvest"); return true;
                case BuildingType.Greenhouse:
                    spec = Make(2, Profession.Farmer, false, false, 0, 2, 20f, "доглядає теплицю", "tending greenhouse", "", "", "несе овочі на склад", "hauling produce"); return true;
                case BuildingType.Garden:
                    spec = Make(1, Profession.Farmer, false, false, 0, 2, 24f, "доглядає сад", "tending orchard", "", "", "несе фрукти на склад", "hauling fruit"); return true;
                case BuildingType.Apiary:
                    spec = Make(1, Profession.Farmer, false, false, 0, 2, 26f, "збирає мед на пасіці", "harvesting honey", "", "", "несе мед на склад", "delivering honey"); return true;
                case BuildingType.Coop:
                case BuildingType.Barn:
                case BuildingType.Pen:
                    spec = Make(1, Profession.Herder, false, false, 0, 2, 24f, "доглядає худобу", "tending livestock", "", "", "несе молоко і яйця", "delivering dairy & eggs"); return true;
                case BuildingType.Windmill:
                case BuildingType.Watermill:
                    spec = Make(1, Profession.Baker, false, true, 1, 1, 20f, "меле зерно на борошно", "milling grain", "несе зерно на млин", "hauling grain to mill", "несе мішки борошна", "delivering flour sacks"); return true;
                case BuildingType.Bakery:
                    spec = Make(2, Profession.Baker, false, true, 1, 2, 18f, "випікає свіжий хліб", "baking fresh bread", "несе борошно в пекарню", "hauling flour to bakery", "несе хліб на склад", "delivering fresh bread"); return true;
                case BuildingType.Dairy:
                    spec = Make(1, Profession.Baker, false, true, 2, 2, 20f, "виготовляє сир і масло", "making cheese & butter", "несе молоко в сироварню", "hauling milk", "несе сир на склад", "delivering cheese"); return true;
                case BuildingType.Smokehouse:
                    spec = Make(1, Profession.Baker, false, true, 2, 2, 22f, "коптить м'ясо й рибу", "smoking meat & fish", "несе м'ясо в коптильню", "hauling meat", "несе копченості", "delivering smoked food"); return true;
                case BuildingType.Winery:
                    spec = Make(1, Profession.Innkeeper, false, true, 2, 5, 22f, "варить вино та ель", "brewing wine & ale", "несе фрукти у виноробню", "hauling fruit", "несе бочку в таверну", "delivering wine barrel"); return true;
                case BuildingType.Tavern:
                    spec = Make(1, Profession.Innkeeper, true, true, 5, 5, 24f, "обслуговує гостей таверни", "serving tavern guests", "несе бочку напоїв", "hauling ale barrel", "подає напої", "serving drinks"); return true;

                // --- Chain 2: Materials, Mining & Craft ---
                case BuildingType.ClayPit:
                case BuildingType.SandQuarry:
                    spec = Make(2, Profession.ClayDigger, false, false, 0, 4, 22f, "копає глину й пісок", "digging clay & sand", "", "", "несе глину на склад", "hauling clay & sand"); return true;
                case BuildingType.Brickworks:
                    spec = Make(2, Profession.Brickmaker, false, true, 4, 4, 22f, "випалює цеглу", "firing bricks", "несе глину в цегельню", "hauling clay", "несе цеглу на склад", "delivering bricks"); return true;
                case BuildingType.Glassworks:
                    spec = Make(2, Profession.Glassmaker, false, true, 4, 4, 22f, "варить скло", "smelting glass", "несе пісок у скловарню", "hauling sand", "несе скло на склад", "delivering glass"); return true;
                case BuildingType.CopperMine:
                case BuildingType.IronMine:
                case BuildingType.GoldSilverMine:
                    spec = Make(2, Profession.Miner, false, false, 0, 4, 24f, "видобуває руду в шахті", "mining ore", "", "", "несе руду на склад", "hauling ore"); return true;
                case BuildingType.Smithy:
                case BuildingType.Workshop:
                    spec = Make(2, Profession.Blacksmith, false, true, 4, 4, 20f, "кує інструменти й вироби", "forging tools & crafts", "несе руду в кузню", "hauling ore to smithy", "несе вироби на склад", "delivering forged goods"); return true;
                case BuildingType.SteelMill:
                    spec = Make(2, Profession.Steelworker, true, true, 4, 4, 22f, "плавить сталь", "smelting steel", "несе залізну руду", "hauling iron ore", "несе сталь на склад", "delivering steel"); return true;
                case BuildingType.ConcretePlant:
                    spec = Make(2, Profession.ConcreteWorker, false, true, 4, 4, 22f, "виробляє бетон", "mixing concrete", "несе камінь і пісок", "hauling stone & sand", "несе бетон на склад", "delivering concrete"); return true;
                case BuildingType.Mint:
                    spec = Make(1, Profession.Blacksmith, false, true, 4, 4, 24f, "карбує монети", "minting coins", "несе золото в монетний двір", "hauling gold", "несе скарбницю", "delivering coins"); return true;
                case BuildingType.WoodYard:
                case BuildingType.MaterialYard:
                case BuildingType.Storehouse:
                case BuildingType.Granary:
                    spec = Make(1, Profession.Hauler, false, false, 0, 3, 26f, "впорядковує склад", "organizing warehouse", "", "", "розвозить запаси по цехах", "distributing supplies"); return true;

                // --- Chain 3: Services, Faith, Science & Defense ---
                case BuildingType.Hospital:
                    spec = Make(2, Profession.Doctor, true, false, 0, 0, 24f, "лікує хворих у лікарні", "treating patients", "", "", "", ""); return true;
                case BuildingType.School:
                case BuildingType.Library:
                    spec = Make(2, Profession.Scholar, false, false, 0, 0, 24f, "навчає та досліджує", "teaching & researching", "", "", "", ""); return true;
                case BuildingType.Shrine:
                    spec = Make(1, Profession.Priest, false, false, 0, 0, 24f, "править службу у храмі", "leading prayer service", "", "", "", ""); return true;
                case BuildingType.Watchtower:
                case BuildingType.Castle:
                    spec = Make(2, Profession.Guard, true, false, 0, 0, 20f, "несе варту й патрулює", "patrolling & guarding", "", "", "", ""); return true;

                // --- Chain 4: Industry, Space & Colonies ---
                case BuildingType.OilRig:
                    spec = Make(2, Profession.Engineer, true, false, 0, 6, 22f, "видобуває нафту", "pumping crude oil", "", "", "несе бочку нафти", "hauling crude oil"); return true;
                case BuildingType.Refinery:
                    spec = Make(2, Profession.Engineer, true, true, 6, 6, 22f, "переробляє паливо", "refining rocket fuel", "несе нафту на НПЗ", "hauling oil to refinery", "несе паливо на космодром", "delivering rocket fuel"); return true;
                case BuildingType.BatteryFactory:
                    spec = Make(2, Profession.Engineer, true, true, 4, 6, 22f, "збирає акумулятори", "assembling batteries", "несе мідь і сталь", "hauling copper & steel", "несе акумулятори", "delivering batteries"); return true;
                case BuildingType.Spaceport:
                    spec = Make(2, Profession.Engineer, true, true, 6, 6, 20f, "готує та заправляє ракету", "fueling & prepping rocket", "несе паливо на космодром", "hauling fuel to spaceport", "завантажує ракету", "loading rocket cargo"); return true;
                case BuildingType.AtmosphereGenerator:
                case BuildingType.OxygenGenerator:
                case BuildingType.WaterGenerator:
                case BuildingType.SolarStation:
                case BuildingType.ExoticMine:
                    spec = Make(1, Profession.Engineer, true, false, 0, 4, 22f, "обслуговує колоніальну станцію", "operating colony station", "", "", "несе рідкісні мінерали", "hauling exotic ore"); return true;
                default:
                    return false;
            }
        }

        static WorkplaceSpec92 Make(int max, Profession job, bool night, bool needsIn, int inCargo, int outCargo, float mins,
            string wUk, string wEn, string hiUk, string hiEn, string hoUk, string hoEn)
        {
            return new WorkplaceSpec92
            {
                MaxWorkers = max, Job = job, NightShift = night, NeedsInputHaul = needsIn,
                InputCargo = inCargo, OutputCargo = outCargo, CycleMinutes = mins,
                WorkUk = wUk, WorkEn = wEn, HaulInUk = hiUk, HaulInEn = hiEn, HaulOutUk = hoUk, HaulOutEn = hoEn
            };
        }

        /// <summary>God manually drags/assigns a villager onto a workplace building.</summary>
        public bool AssignVillagerByGod92(SettlementRuntime rt, VillagerData v, BuildingData b, out string msg)
        {
            msg = null;
            if (rt == null || v == null || b == null || !b.Usable || b.Burned) return false;
            if (!TryGetSpec(b.Type, out var spec)) return false;
            v.AssignedBuildingId92 = b.Id;
            v.PinnedByGod92 = true;
            v.Profession = spec.Job;
            v.ProfessionAuto30 = false;
            v.WorkStage92 = spec.NeedsInputHaul ? 0 : 1;
            msg = Loc.T(
                $"{v.FirstName} призначено працювати в «{b.Name}» ({ProfessionCatalog.GetName(spec.Job)}).",
                $"{v.FirstName} assigned to work at «{b.Name}» ({ProfessionCatalog.GetName(spec.Job)}).");
            return true;
        }

        /// <summary>Collects the real villagers currently assigned to building b.</summary>
        public static void GetAssignedWorkers92(SettlementRuntime rt, BuildingData b, List<VillagerData> outList)
        {
            outList.Clear();
            if (rt == null || b == null) return;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v != null && v.Alive && v.AssignedBuildingId92 == b.Id) outList.Add(v);
            }
        }

        void Update()
        {
            if (!GameSession.Live30) return;
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.World == null || root.SettlementSystem == null) return;
            if (root.Clock.State.IsPaused) return;

            float dt = Time.deltaTime;
            _assignTimer -= dt;
            if (_assignTimer <= 0f)
            {
                _assignTimer = 3.5f;
                SyncAllAssignments(root.SettlementSystem);
            }

            _stepTimer -= dt;
            if (_stepTimer <= 0f)
            {
                _stepTimer = 0.45f;
                float hour = root.Clock.State.HourOfDay;
                var phase = GetDayPhase(hour);
                float simStepMin = Mathf.Clamp(root.Clock.EffectiveSpeed, 0.5f, 16f) * 1.8f;
                TickVisibleSettlements(root.World, root.SettlementSystem, phase, simStepMin);
            }

            _distantTimer -= dt;
            if (_distantTimer <= 0f)
            {
                _distantTimer = 6.0f;
                TickDistantSettlements(root.SettlementSystem);
            }
        }

        void SyncAllAssignments(SettlementManager sm)
        {
            var list = sm.Settlements;
            for (int si = 0; si < list.Count; si++)
            {
                var s = list[si];
                if (s == null || s.Erased || s.Population <= 0) continue;
                var rt = sm.GetRuntime(s.Id);
                if (rt == null) continue;
                SyncSettlementAssignments(rt);
            }
        }

        void SyncSettlementAssignments(SettlementRuntime rt)
        {
            var s = rt.Data;
            _tmpWorkplaces.Clear();
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || !b.Usable || b.Burned || b.UnderConstruction) continue;
                if (!TryGetSpec(b.Type, out _)) continue;
                b.AssignedWorkersCount92 = 0;
                _tmpWorkplaces.Add(b);
            }

            // 1. Validate existing assignments & count assigned workers per building
            var freeAdults = new List<VillagerData>();
            int totalAdults = 0;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v.IsCaptive || v.AgeYears < 16f) continue;
                totalAdults++;
                if (v.AssignedBuildingId92 >= 0)
                {
                    var b = rt.GetBuilding(v.AssignedBuildingId92);
                    if (b == null || !b.Usable || b.Burned || b.WorkPaused92 || !TryGetSpec(b.Type, out var sp))
                    {
                        v.AssignedBuildingId92 = -1;
                        v.PinnedByGod92 = false;
                        v.VisualCargo92 = 0;
                        v.WorkActivity92 = null;
                    }
                    else
                    {
                        b.AssignedWorkersCount92++;
                        continue;
                    }
                }
                if (!v.Possessed && !v.Carried && !v.InAirVehicle91 && v.CampaignId == 0 && v.CaravanId30 == 0 && !v.InArms)
                    freeAdults.Add(v);
            }

            // Small hamlets (< 6 people): keep 2 people free as universal survivalists; grown villages staff up to 88% of adults!
            int maxAssignable = totalAdults < 6 ? Mathf.Max(1, totalAdults - 2) : Mathf.RoundToInt(totalAdults * 0.88f);
            int alreadyAssigned = totalAdults - freeAdults.Count;
            int budget = Mathf.Max(0, maxAssignable - alreadyAssigned);
            if (budget <= 0 || freeAdults.Count == 0 || _tmpWorkplaces.Count == 0) return;

            // 2. Sort workplaces by urgency (Food if low -> Industry/Space -> Craft/Services)
            bool lowFood = s.Stock.Food < s.Population * 10f;
            _tmpWorkplaces.Sort((a, b) => PriorityScore(s, b, lowFood).CompareTo(PriorityScore(s, a, lowFood)));

            // Pass A: fill at least 1 worker into every open non-paused workplace first so the whole town comes alive!
            for (int pass = 0; pass < 2 && budget > 0 && freeAdults.Count > 0; pass++)
            {
                for (int bi = 0; bi < _tmpWorkplaces.Count && budget > 0 && freeAdults.Count > 0; bi++)
                {
                    var b = _tmpWorkplaces[bi];
                    if (b.WorkPaused92 || !TryGetSpec(b.Type, out var spec)) continue;
                    int want = pass == 0 ? 1 : spec.MaxWorkers;
                    while (b.AssignedWorkersCount92 < want && budget > 0 && freeAdults.Count > 0)
                    {
                        // Pick best free adult (prefer matching profession or non-royal)
                        int pick = -1;
                        for (int k = 0; k < freeAdults.Count; k++)
                        {
                            var cand = freeAdults[k];
                            if (cand.RoyalTitle42 != 0 && cand.RoyalTitle42 != (int)RoyalStatus42.DeceasedMonarch) continue;
                            if (pick < 0 || cand.Profession == spec.Job) { pick = k; if (cand.Profession == spec.Job) break; }
                        }
                        if (pick < 0) break;
                        var chosen = freeAdults[pick];
                        freeAdults.RemoveAt(pick);
                        chosen.AssignedBuildingId92 = b.Id;
                        chosen.PinnedByGod92 = false;
                        chosen.Profession = spec.Job;
                        chosen.ProfessionAuto30 = true;
                        chosen.WorkStage92 = spec.NeedsInputHaul ? 0 : 1;
                        b.AssignedWorkersCount92++;
                        budget--;
                    }
                }
            }
        }

        static float PriorityScore(SettlementData s, BuildingData b, bool lowFood)
        {
            switch (b.Type)
            {
                case BuildingType.Farm:
                case BuildingType.Greenhouse:
                case BuildingType.Bakery:
                case BuildingType.Windmill:
                case BuildingType.Watermill:
                    return lowFood ? 100f : 52f;
                case BuildingType.Hospital:
                case BuildingType.Spaceport:
                case BuildingType.Refinery:
                case BuildingType.OilRig:
                case BuildingType.BatteryFactory:
                    return 78f;
                case BuildingType.AtmosphereGenerator:
                case BuildingType.OxygenGenerator:
                case BuildingType.WaterGenerator:
                case BuildingType.SolarStation:
                case BuildingType.ExoticMine:
                    return 88f;
                case BuildingType.Smithy:
                case BuildingType.Workshop:
                case BuildingType.SteelMill:
                case BuildingType.Brickworks:
                case BuildingType.Glassworks:
                case BuildingType.ConcretePlant:
                case BuildingType.CopperMine:
                case BuildingType.IronMine:
                case BuildingType.GoldSilverMine:
                    return 68f;
                case BuildingType.Watchtower:
                case BuildingType.Castle:
                case BuildingType.Tavern:
                case BuildingType.Shrine:
                case BuildingType.School:
                case BuildingType.Library:
                    return 60f;
                default:
                    return 45f;
            }
        }

        void TickVisibleSettlements(Planet planet, SettlementManager sm, DayPhase92 phase, float simStepMin)
        {
            float R = planet.Data != null ? planet.Data.Radius : 220f;
            var list = sm.Settlements;
            for (int si = 0; si < list.Count; si++)
            {
                var s = list[si];
                if (s == null || s.Erased || s.Population <= 0 || s.Detail != SimulationDetail.Full) continue;
                var rt = sm.GetRuntime(s.Id);
                if (rt == null) continue;

                // Reset active counter for this tick
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var b = s.Buildings[bi];
                    if (b == null) continue;
                    b.ActiveWorkers92 = 0;
                    if (b.WorkPaused92) b.WorkStatus92 = Loc.T("На паузі", "Paused");
                    else if (b.AssignedWorkersCount92 <= 0 && TryGetSpec(b.Type, out _)) b.WorkStatus92 = Loc.T("Немає працівників", "No workers");
                }

                // Tick every living adult with an assigned workplace
                for (int vi = 0; vi < rt.Residents.Count; vi++)
                {
                    var v = rt.Residents[vi];
                    if (v == null || !v.Alive) continue;
                    if (v.Possessed || v.Carried || v.InAirVehicle91 || v.CampaignId != 0 || v.CaravanId30 != 0 || v.IsCaptive || v.Sick)
                    {
                        v.VisualCargo92 = 0;
                        v.WorkplaceControlled92 = false;
                        continue;
                    }

                    // Evening leisure: send free adults toward Tavern / Bonfire / Shrine so evening town life is visibly buzzing!
                    if (phase == DayPhase92.EveningLeisure && v.AgeYears >= 16f && v.Action == ActionType.Idle)
                    {
                        v.VisualCargo92 = 0;
                        v.WorkplaceControlled92 = false;
                        var tavern = FindUsableBuilding(s, BuildingType.Tavern);
                        Vector3 socialSpot = (tavern != null && (v.Id % 2 == 0)) ? tavern.DoorPosition : s.Center;
                        if (SphericalMath.ArcDistance(v.Position, socialSpot, R) > 4.5f)
                        {
                            v.Action = ActionType.Socialize;
                            v.Phase = ActionPhase.Moving;
                            v.Destination = socialSpot.normalized;
                            v.WorkActivity92 = tavern != null && (v.Id % 2 == 0)
                                ? Loc.T("Відпочиває у таверні", "Relaxing at the tavern")
                                : Loc.T("Спілкується біля вогнища", "Socializing at the square");
                        }
                        continue;
                    }

                    // Real Hunting Boost (user request): Hunters actively track & shoot/hunt nearby wild prey!
                    if (v.Profession == Profession.Hunter && (phase == DayPhase92.MorningShift || phase == DayPhase92.AfternoonShift))
                    {
                        TickRealHunter92(planet, rt, v, R);
                    }

                    if (v.AssignedBuildingId92 < 0) { v.WorkplaceControlled92 = false; continue; }
                    var b = rt.GetBuilding(v.AssignedBuildingId92);
                    if (b == null || !b.Usable || b.Burned || b.WorkPaused92 || !TryGetSpec(b.Type, out var spec))
                    {
                        v.VisualCargo92 = 0;
                        v.WorkActivity92 = null;
                        v.WorkplaceControlled92 = false;
                        continue;
                    }

                    // Respect biological survival needs (never starve/pass out on shift)
                    if (v.Need(NeedType.Food) < 28f || v.Need(NeedType.Water) < 28f || v.Need(NeedType.Sleep) < 20f || v.Action == ActionType.Flee || v.Action == ActionType.Fight)
                    {
                        v.VisualCargo92 = 0;
                        v.WorkplaceControlled92 = false;
                        continue;
                    }

                    bool onShift = phase == DayPhase92.MorningShift || phase == DayPhase92.AfternoonShift
                                || (spec.NightShift && (phase == DayPhase92.EveningLeisure || phase == DayPhase92.NightSleep));
                    if (!onShift)
                    {
                        v.VisualCargo92 = 0;
                        v.WorkplaceControlled92 = false;
                        v.WorkActivity92 = DayPhaseLabel(phase);
                        b.WorkStatus92 = DayPhaseLabel(phase);
                        continue;
                    }

                    // Execute 3-Stage Physical Production Cycle: 0=FetchInput -> 1=ProcessAtStation -> 2=DeliverOutput
                    v.WorkplaceControlled92 = true;
                    TickWorkerCycle92(planet, rt, v, b, spec, R, simStepMin);
                }
            }
        }

        void TickWorkerCycle92(Planet planet, SettlementRuntime rt, VillagerData v, BuildingData b, WorkplaceSpec92 spec, float R, float simStepMin)
        {
            var s = rt.Data;
            Vector3 stationDir = b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition.normalized : b.Position.normalized;
            Vector3 dropDir = FindDropoffPoint92(s, b);

            if (v.WorkStage92 == 0 && spec.NeedsInputHaul)
            {
                // Stage 0: Walk to Storehouse/Source to pick up raw input
                Vector3 srcDir = FindInputSourcePoint92(s, b);
                v.VisualCargo92 = 0;
                v.WorkActivity92 = Loc.T(spec.HaulInUk, spec.HaulInEn);
                b.WorkStatus92 = Loc.T("Доставка сировини", "Hauling input");
                float dSrc = SphericalMath.ArcDistance(v.Position, srcDir, R);
                if (dSrc > 3.2f)
                {
                    GuideVillagerTo92(v, srcDir, ActionType.Work);
                }
                else
                {
                    // Picked up raw cargo -> carry it back to the workshop!
                    v.VisualCargo92 = spec.InputCargo;
                    v.WorkStage92 = 1;
                    GuideVillagerTo92(v, stationDir, ActionType.Work);
                }
                return;
            }

            if (v.WorkStage92 == 1)
            {
                // Stage 1: Walk to workplace & actively work at the station!
                float dWork = SphericalMath.ArcDistance(v.Position, stationDir, R);
                if (dWork > 3.4f)
                {
                    v.VisualCargo92 = spec.NeedsInputHaul ? spec.InputCargo : 0;
                    v.WorkActivity92 = spec.NeedsInputHaul ? Loc.T(spec.HaulInUk, spec.HaulInEn) : Loc.T("Йде на роботу: " + b.Name, "Heading to " + b.Name);
                    GuideVillagerTo92(v, stationDir, ActionType.Work);
                    return;
                }

                // Physically AT the workplace!
                v.VisualCargo92 = 0;
                v.Action = ActionType.Work;
                v.Phase = ActionPhase.Performing;
                v.TargetBuildingId = b.Id;
                v.Destination = stationDir;
                v.WorkActivity92 = Loc.T(spec.WorkUk, spec.WorkEn);

                b.ActiveWorkers92++;
                b.Producing = true;
                b.WorkerId = v.Id;
                b.LastWorkedTime92 = Time.time;
                b.WorkStatus92 = Loc.T("Працює: " + spec.WorkUk, "Working: " + spec.WorkEn);

                // Patrol guards walk around the perimeter visibly!
                if (spec.Job == Profession.Guard && Time.time > GetHold(v.Id))
                {
                    _workHoldUntil[v.Id] = Time.time + 5.5f;
                    SphericalMath.TangentBasis(s.Center.normalized, out var t1, out var t2);
                    float ang = (Time.time * 0.18f + v.Id * 1.7f);
                    float rad = Mathf.Clamp(rt.Radius * 0.85f, 8f, 24f);
                    Vector3 patrolPt = SphericalMath.Rotate(s.Center.normalized, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), rad / R);
                    if (!planet.Data.IsWater(patrolPt)) GuideVillagerTo92(v, patrolPt, ActionType.Work);
                }

                // Advance real production progress
                float rate = (simStepMin / Mathf.Max(8f, spec.CycleMinutes)) * b.CosmicEfficiency89;
                b.WorkProgress92 += rate;
                if (b.WorkProgress92 >= 1f)
                {
                    b.WorkProgress92 = 0f;
                    ApplyProductionOutput92(rt, b, v, 1f);
                    if (spec.OutputCargo > 0 && SphericalMath.ArcDistance(stationDir, dropDir, R) > 4.0f)
                    {
                        v.VisualCargo92 = spec.OutputCargo;
                        v.WorkStage92 = 2;
                        GuideVillagerTo92(v, dropDir, ActionType.Work);
                    }
                    else
                    {
                        v.WorkStage92 = spec.NeedsInputHaul ? 0 : 1;
                    }
                }
                return;
            }

            // Stage 2: Physically carry finished product to Storehouse / Market / Tavern / Spaceport!
            v.VisualCargo92 = spec.OutputCargo;
            v.WorkActivity92 = Loc.T(spec.HaulOutUk, spec.HaulOutEn);
            b.WorkStatus92 = Loc.T("Доставка продукції", "Delivering output");
            float dDrop = SphericalMath.ArcDistance(v.Position, dropDir, R);
            if (dDrop > 3.4f)
            {
                GuideVillagerTo92(v, dropDir, ActionType.Work);
            }
            else
            {
                // Delivered! Start next cycle cleanly
                v.VisualCargo92 = 0;
                v.WorkStage92 = spec.NeedsInputHaul ? 0 : 1;
            }
        }

        void TickRealHunter92(Planet planet, SettlementRuntime rt, VillagerData v, float R)
        {
            if (v.Action == ActionType.Eat || v.Action == ActionType.Drink || v.Action == ActionType.Sleep || v.Action == ActionType.Flee) return;
            var am = AnimalManager.Instance;
            if (am == null || am.Animals == null) return;
            if (Time.time < GetHold(v.Id)) return;

            // Find nearest wild huntable animal within 36m
            AnimalData prey = null;
            float bestD = 36f;
            var list = am.Animals;
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a == null || !a.Alive || a.Tame) continue;
                float d = SphericalMath.ArcDistance(v.Position, a.Position, R);
                if (d < bestD) { bestD = d; prey = a; }
            }
            if (prey == null) return;

            v.WorkActivity92 = Loc.T($"Полює на {prey.Name}", $"Hunting {prey.Name}");
            if (bestD > 6.5f)
            {
                GuideVillagerTo92(v, prey.Position.normalized, ActionType.Hunt);
            }
            else
            {
                // Real visible strike / shot on the animal!
                _workHoldUntil[v.Id] = Time.time + 2.2f;
                v.Action = ActionType.Hunt;
                v.Phase = ActionPhase.Performing;
                Vector3 from = planet.ApproxSurfacePoint(v.Position) + v.Position.normalized * 1.1f;
                Vector3 to = planet.ApproxSurfacePoint(prey.Position) + prey.Position.normalized * 0.6f;
                if (ModernWeapons76.Instance != null && ModernWeapons76.HasFirearm(rt.Data))
                    ModernWeapons76.Instance.SpawnTracer(from, to);
                else
                    GestureFx.Sparkles(to, prey.Position.normalized, new Color(0.95f, 0.78f, 0.35f), 5, 0.45f, 0f);

                prey.Health -= 35f;
                if (prey.Health <= 0f)
                {
                    prey.Health = 0f;
                    prey.Alive = false;
                    rt.Data.Stock.Meat += 4f;
                    v.VisualCargo92 = 2;
                    v.SkillXp[(int)SkillType.Gathering] += 4f;
                    v.WorkActivity92 = Loc.T("Несе здобич на склад", "Carrying game to storage");
                    GuideVillagerTo92(v, rt.Data.Center.normalized, ActionType.Work);
                }
            }
        }

        void TickDistantSettlements(SettlementManager sm)
        {
            var list = sm.Settlements;
            for (int si = 0; si < list.Count; si++)
            {
                var s = list[si];
                if (s == null || s.Erased || s.Population <= 0 || s.Detail == SimulationDetail.Full) continue;
                var rt = sm.GetRuntime(s.Id);
                if (rt == null) continue;
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var b = s.Buildings[bi];
                    if (b == null || !b.Usable || b.Burned || b.WorkPaused92 || b.AssignedWorkersCount92 <= 0) continue;
                    ApplyProductionOutput92(rt, b, null, 0.35f * b.AssignedWorkersCount92);
                }
            }
        }

        /// <summary>Produces real economic output for one completed worker cycle (with smart overproduction conversion into Coins!).</summary>
        void ApplyProductionOutput92(SettlementRuntime rt, BuildingData b, VillagerData worker, float mult)
        {
            var s = rt.Data;
            if (s == null || s.Stock == null) return;
            var st = s.Stock;
            float eff = mult * b.CosmicEfficiency89;
            bool foodFull = st.Food > s.Population * 32f + 120f;

            switch (b.Type)
            {
                case BuildingType.Farm:
                case BuildingType.Greenhouse:
                case BuildingType.Garden:
                    if (foodFull) st.Money += 4f * eff;
                    else st.AddFood(b.Type == BuildingType.Garden ? FoodKind.Fruit : FoodKind.Potato, 4.5f * eff);
                    break;
                case BuildingType.Apiary:
                    if (foodFull) st.Money += 5f * eff; else st.AddFood(FoodKind.Honey, 3.5f * eff);
                    break;
                case BuildingType.Coop:
                case BuildingType.Barn:
                case BuildingType.Pen:
                    if (foodFull) st.Money += 4f * eff; else { st.Milk += 2.5f * eff; st.Eggs += 2.5f * eff; }
                    break;
                case BuildingType.Windmill:
                case BuildingType.Watermill:
                    if (foodFull) st.Money += 5f * eff; else st.AddFood(FoodKind.Bread, 4f * eff);
                    break;
                case BuildingType.Bakery:
                    if (foodFull) st.Money += 6f * eff; else st.AddFood(FoodKind.Bread, 6.5f * eff);
                    break;
                case BuildingType.Dairy:
                case BuildingType.Smokehouse:
                    if (foodFull) st.Money += 6f * eff; else st.AddFood(FoodKind.Meat, 5f * eff);
                    break;
                case BuildingType.Winery:
                    st.Alcohol = Mathf.Min(300f, st.Alcohol + 3.5f * eff);
                    st.Money += 4f * eff;
                    break;
                case BuildingType.Tavern:
                    st.Money += 5f * eff;
                    s.Morale = Mathf.Min(100f, s.Morale + 0.6f * eff);
                    break;
                case BuildingType.ClayPit:
                    st.Clay += 3.5f * eff; break;
                case BuildingType.SandQuarry:
                    st.Sand += 3.5f * eff; break;
                case BuildingType.Brickworks:
                    st.Brick += 3.0f * eff; break;
                case BuildingType.Glassworks:
                    st.Glass += 2.5f * eff; break;
                case BuildingType.CopperMine:
                    st.Copper += 2.5f * eff; break;
                case BuildingType.IronMine:
                    st.Iron += 2.5f * eff; break;
                case BuildingType.GoldSilverMine:
                    st.Gold += 1.5f * eff; st.Silver += 2.0f * eff; break;
                case BuildingType.Smithy:
                case BuildingType.Workshop:
                    st.Nails += 3.0f * eff; st.Money += 5f * eff; break;
                case BuildingType.SteelMill:
                    st.Steel += 2.5f * eff; break;
                case BuildingType.ConcretePlant:
                    st.Concrete += 3.0f * eff; break;
                case BuildingType.Mint:
                    st.Money += 14f * eff; break;
                case BuildingType.OilRig:
                    st.Oil = Mathf.Min(300f, st.Oil + 3.0f * eff); break;
                case BuildingType.Refinery:
                    if (st.Oil >= 1f) { st.Oil -= 1f; st.Fuel = Mathf.Min(300f, st.Fuel + 2.8f * eff); }
                    else st.Fuel = Mathf.Min(300f, st.Fuel + 1.2f * eff);
                    break;
                case BuildingType.BatteryFactory:
                    st.Batteries = Mathf.Min(200f, st.Batteries + 2.0f * eff); break;
                case BuildingType.Hospital:
                    for (int i = 0; i < rt.Residents.Count; i++)
                    {
                        var r = rt.Residents[i];
                        if (r != null && r.Alive && (r.Sick || r.Health < 85f)) { r.Sick = false; r.Health = Mathf.Min(100f, r.Health + 18f); break; }
                    }
                    break;
                case BuildingType.Shrine:
                    var gr = GameRoot.Instance;
                    if (gr != null && gr.Powers != null) gr.Powers.AddFaith(1.5f * eff);
                    break;
                case BuildingType.School:
                case BuildingType.Library:
                    s.ResearchPoints += 2.2f * eff;
                    break;
                case BuildingType.Watchtower:
                case BuildingType.Castle:
                    s.Morale = Mathf.Min(100f, s.Morale + 0.4f * eff);
                    break;
                case BuildingType.ExoticMine:
                    st.Titanium += 1.5f * eff;
                    st.Helium3 += 1.0f * eff;
                    break;
            }
            if (worker != null && worker.SkillXp != null)
                worker.SkillXp[(int)SkillType.Building] += 0.6f;
        }

        static void GuideVillagerTo92(VillagerData v, Vector3 destDir, ActionType act)
        {
            v.Action = act;
            v.Phase = ActionPhase.Moving;
            v.Destination = destDir.normalized;
        }

        float GetHold(int id) => _workHoldUntil.TryGetValue(id, out float t) ? t : 0f;

        static BuildingData FindUsableBuilding(SettlementData s, BuildingType bt)
        {
            if (s == null || s.Buildings == null) return null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b != null && b.Usable && !b.Burned && b.Type == bt) return b;
            }
            return null;
        }

        static Vector3 FindInputSourcePoint92(SettlementData s, BuildingData b)
        {
            BuildingData src = null;
            if (b.Type == BuildingType.Bakery) src = FindUsableBuilding(s, BuildingType.Windmill) ?? FindUsableBuilding(s, BuildingType.Watermill) ?? FindUsableBuilding(s, BuildingType.Granary);
            else if (b.Type == BuildingType.Windmill || b.Type == BuildingType.Watermill) src = FindUsableBuilding(s, BuildingType.Farm) ?? FindUsableBuilding(s, BuildingType.Greenhouse);
            else if (b.Type == BuildingType.Refinery) src = FindUsableBuilding(s, BuildingType.OilRig);
            else if (b.Type == BuildingType.Spaceport) src = FindUsableBuilding(s, BuildingType.Refinery) ?? FindUsableBuilding(s, BuildingType.BatteryFactory);
            else if (b.Type == BuildingType.Tavern) src = FindUsableBuilding(s, BuildingType.Winery);
            else if (b.Type == BuildingType.Smithy || b.Type == BuildingType.SteelMill) src = FindUsableBuilding(s, BuildingType.IronMine) ?? FindUsableBuilding(s, BuildingType.CopperMine);
            else if (b.Type == BuildingType.Brickworks) src = FindUsableBuilding(s, BuildingType.ClayPit);
            else if (b.Type == BuildingType.Glassworks) src = FindUsableBuilding(s, BuildingType.SandQuarry);
            if (src == null) src = FindUsableBuilding(s, BuildingType.Storehouse) ?? FindUsableBuilding(s, BuildingType.MaterialYard);
            return src != null ? (src.DoorPosition.sqrMagnitude > 0.5f ? src.DoorPosition.normalized : src.Position.normalized) : s.Center.normalized;
        }

        static Vector3 FindDropoffPoint92(SettlementData s, BuildingData b)
        {
            BuildingData dst = null;
            if (b.Type == BuildingType.Winery) dst = FindUsableBuilding(s, BuildingType.Tavern);
            else if (b.Type == BuildingType.Refinery || b.Type == BuildingType.BatteryFactory) dst = FindUsableBuilding(s, BuildingType.Spaceport);
            else if (b.Type == BuildingType.Farm || b.Type == BuildingType.Greenhouse) dst = FindUsableBuilding(s, BuildingType.Windmill) ?? FindUsableBuilding(s, BuildingType.Granary);
            if (dst == null) dst = FindUsableBuilding(s, BuildingType.Storehouse) ?? FindUsableBuilding(s, BuildingType.MaterialYard);
            return dst != null ? (dst.DoorPosition.sqrMagnitude > 0.5f ? dst.DoorPosition.normalized : dst.Position.normalized) : s.Center.normalized;
        }
    }
}

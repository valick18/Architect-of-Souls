using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Owns every settlement, villager and building on the planet. Simulates ALL villagers regardless of camera
    /// position: settlements near the camera every tick, far ones in cheaper coarse steps (multi-level simulation).
    /// Split in partial files: core (this), Life (families, births, ageing), Build (planner, homes), God (powers),
    /// Events (research, health, events), Save (save/load), Diplomacy (contacts, caravans, migration).
    /// </summary>
    public sealed partial class SettlementManager : MonoBehaviour
    {
        public const float FullDetailDistance = 950f;   // Stage 70 (report 122304): keep buildings & fields crisply visible from region and planet altitudes

        public event Action<SettlementData> SettlementFounded;
        public event Action<VillagerData> VillagerRemoved;

        readonly List<SettlementData> _settlements = new List<SettlementData>();
        readonly List<SettlementRuntime> _runtimes = new List<SettlementRuntime>();
        readonly Dictionary<int, SettlementRuntime> _runtimeById = new Dictionary<int, SettlementRuntime>();
        readonly Dictionary<int, VillagerData> _villagers = new Dictionary<int, VillagerData>();
        readonly List<VillagerData> _villagerList = new List<VillagerData>();
        readonly Dictionary<int, VillagerView> _views = new Dictionary<int, VillagerView>();
        readonly Dictionary<int, GameObject> _roots = new Dictionary<int, GameObject>();
        readonly Dictionary<int, Transform> _natureRoots = new Dictionary<int, Transform>();
        readonly Dictionary<int, GameObject> _dangerObjects = new Dictionary<int, GameObject>();
        readonly List<KeyValuePair<VillagerData, string>> _pendingDeaths = new List<KeyValuePair<VillagerData, string>>();
        readonly List<VillagerData> _scratch = new List<VillagerData>();

        Planet _planet;
        SimulationClock _clock;
        PlanetCamera _camera;
        VillagerBrain _brain;
        VillagerFactory _factory;
        NameGenerator _names;
        System.Random _rng;
        int _seed;
        int _nextSettlementId = 1;
        int _nextNodeId = 1;
        int _nextBuildingId = 1;
        int _nextDangerId = 1;
        float _hourTimer;
        int _lastDay = 1;
        long _lodTick;   // multi-level simulation: staggers the cheap ticks of far-away settlements

        public IReadOnlyList<SettlementData> Settlements => _settlements;
        public IReadOnlyList<VillagerData> Villagers => _villagerList;
        public NameGenerator Names => _names;
        public VillagerBrain Brain => _brain;
        public int TotalPopulation => _villagerList.Count;
        public Planet World => _planet;
        /// <summary>Stage 12: the nature roots of all settlements (trees, bushes, grass) for the seasons.</summary>
        public IEnumerable<Transform> NatureRoots => _natureRoots.Values;

        public void Init(Planet planet, SimulationClock clock, PlanetCamera camera, int seed)
        {
            _planet = planet;
            _clock = clock;
            _camera = camera;
            _seed = seed;
            _rng = new System.Random(seed);
            _names = new NameGenerator(seed + 1);
            _factory = new VillagerFactory(_names, seed + 2);
            _brain = new VillagerBrain(planet.Data, seed + 3);
            _brain.Died += (v, cause) => _pendingDeaths.Add(new KeyValuePair<VillagerData, string>(v, cause));
            _brain.TaskCompleted += v => Notifications.Post(v.FirstName + (v.Gender == Gender.Female ? " виконала" : " виконав") + " завдання");
            _brain.BuildingCompleted += OnBuildingCompleted;
            _clock.Tick += OnTick;
            InstallCrowdResolver();   // Stage 12
            HookTerrain29();          // Stage 29: docks, springs, animals and people after terrain / deck changes
            Notifications.Locator = LocateText;   // Stage 12: clickable events
        }

        void OnDestroy()
        {
            if (_clock != null) _clock.Tick -= OnTick;
        }

        public SettlementData GetSettlement(int id) => _runtimeById.TryGetValue(id, out var r) ? r.Data : null;
        public SettlementRuntime GetRuntime(int id) => _runtimeById.TryGetValue(id, out var r) ? r : null;
        public VillagerData GetVillager(int id) => _villagers.TryGetValue(id, out var v) ? v : null;
        public VillagerView GetView(int id) => _views.TryGetValue(id, out var v) ? v : null;

        public SettlementData NearestSettlement(Vector3 dir, float maxDistance)
        {
            SettlementData best = null;
            float bestDist = maxDistance;
            foreach (var s in _settlements)
            {
                if (s.Erased) continue;   // Stage 14: wiped off the planet
                float d = SphericalMath.ArcDistance(dir, s.Center, _planet.Data.Radius);
                if (d < bestDist) { best = s; bestDist = d; }
            }
            return best;
        }

        public bool IsRainingNear(Vector3 dir)
        {
            var s = NearestSettlement(dir, 160f);
            return s != null && s.IsRaining;
        }

        public bool CanFoundAt(Vector3 dir, out string reason)
        {
            dir.Normalize();
            if (!WaterSiteOk(dir, out reason)) return false;   // Stage 24: shallow water near a shore is fine (stilts)
            foreach (var s in _settlements)
            {
                if (s == null || s.Erased || s.Population <= 0) continue;
                float d = SphericalMath.ArcDistance(dir, s.Center, _planet.Data.Radius);
                float minDist = Mathf.Clamp(s.Radius * 2.8f, 36f, 52f);
                if (d < minDist)
                {
                    reason = "Занадто близько до поселення «" + s.Name + "» (" + d.ToString("0") + " од.)";
                    return false;
                }
            }
            reason = null;
            return true;
        }

        // ---------- founding ----------

        /// <summary>Founds a settlement with N founders. The first man and woman are a married couple.</summary>
        public SettlementData Found(Vector3 dir, int founders, string name, SpeciesDefinition species)
        {
            founders = Mathf.Clamp(founders, 0, species.MaxFounders);
            var rt = CreateSettlement(dir, name, species);
            var s = rt.Data;
            var root = _roots[s.Id].transform;
            VillagerData firstMan = null, firstWoman = null;
            for (int i = 0; i < founders; i++)
            {
                Gender g = i % 2 == 0 ? Gender.Male : Gender.Female;
                var v = _factory.Create(s.Id, species.Id, g, _factory.FounderAge(i, founders), FindLandNear(s.Center, 6f));
                v.CreatedByGod = true;
                if (i < 2) RaceBook.ApplyArchetype(v);   // Stage 27: the first pair of a god's race is exactly as he made it
                AddVillager(v, rt);
                if (i == 0) firstMan = v;
                if (i == 1) firstWoman = v;
            }
            if (firstMan != null && firstWoman != null) Marry(rt, firstMan, firstWoman, false);
            if (founders > 0) Notifications.Post("Засновано поселення «" + s.Name + "»: " + founders + " мешк. (" + species.DisplayName + ")");
            if (!s.HasWater) Notifications.Post("«" + s.Name + "»: поблизу немає води! Мешканцям загрожує спрага.");
            return s;
        }

        SettlementRuntime CreateSettlement(Vector3 dir, string name, SpeciesDefinition species)
        {
            dir.Normalize();
            float levelRadius = LevelFoundingSite28(dir, out float levelHeight);   // Stage 28: level building ground first
            var s = new SettlementData
            {
                Id = _nextSettlementId++,
                Name = string.IsNullOrWhiteSpace(name) ? _names.NextPlace() : name.Trim(),
                SpeciesId = species.Id,
                Center = dir,
                FoundedDay = _clock.State.Day,
                LevelRadius = levelRadius,
                LevelHeight = levelHeight,
                Banner = Color.HSVToRGB((float)_rng.NextDouble(), 0.65f, 0.95f)
            };
            _names.ReservePlace(s.Name);
            s.SurfacePoint = _planet.ApproxSurfacePoint(dir);
            var rt = new SettlementRuntime(s, _planet.Data);
            rt.Explored = OnExplored;
            _settlements.Add(s);
            _runtimes.Add(rt);
            _runtimeById[s.Id] = rt;

            var root = new GameObject("Settlement_" + s.Id + "_" + s.Name);
            root.transform.SetParent(transform, false);
            _roots[s.Id] = root;
            var rng = new System.Random(_seed + s.Id * 7919);
            WorldDecorator.Decorate(root.transform, _planet, s.Center, s.Radius, rng,
                (type, at, amount, regen) => CreateNode27(rt, type, at, amount, regen));   // Stage 27: new trees and wild plants
            _natureRoots[s.Id] = root.transform.Find("Nature");
            DecorateFlora27(rt, _natureRoots[s.Id], true);   // Stage 27: mushrooms, herbs, wild apples, fly agarics
            if (_planet.Data.IsWaterRaw(dir))   // Stage 24: a village on stilts over the water
            {
                s.OnWater = true;
                BuildWalkways(s);
                Notifications.Post("«" + s.Name + "» стоїть на воді: поміст на палях, місток до берега, хати ставитимуть на палях", dir);
            }
            var camp = WorldDecorator.CreateCampfire(root.transform, _planet, s.Center);
            camp.gameObject.AddComponent<StockpileView>().Init(s);

            var shore = SiteSurvey.FindShorePoints(_planet.Data, s.Center, s.Radius * 4f, 8);
            for (int i = 0; i < shore.Count; i++)
            {
                WorldDecorator.CreateWaterPoint(root.transform, _planet, CreateNode(rt, ResourceType.Water, shore[i], 0f, 0f));
                // Stage 32 (report «рибальські місця повинні будуватись поселенцями за ресурси»): no free fishing docks at
                // the founding any more; the villagers build them from wood (SettlementManager.Stage32.PlanFishingDocks32)
            }
            s.HasWater = shore.Count > 0;
            foreach (var z in SiteSurvey.PlaceDangers(_planet.Data, s.Center, rng, shore))
            {
                z.Id = _nextDangerId++;
                s.Dangers.Add(z);
                _dangerObjects[z.Id] = WorldDecorator.CreateDen(root.transform, _planet, z.Center, rng);
            }
            SettlementFounded?.Invoke(s);
            return rt;
        }

        ResourceNode CreateNode(SettlementRuntime rt, ResourceType type, Vector3 dir, float amount, float regen)
        {
            var n = new ResourceNode
            {
                Id = _nextNodeId++, SettlementId = rt.Data.Id, Type = type, Position = dir.normalized,
                Amount = amount, MaxAmount = amount, RegenPerDay = regen
            };
            rt.AddNode(n);
            return n;
        }

        Vector3 FindLandNear(Vector3 center, float radius)
        {
            for (int i = 0; i < 30; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(center, radius / _planet.Data.Radius, _rng);
                if (!_planet.Data.IsWater(d)) return d;
            }
            return center;
        }

        void AddVillager(VillagerData v, SettlementRuntime rt)
        {
            v.DecisionCounter = v.Id % VillagerBrain.DecisionInterval;
            if (v.BornDay == 0) v.BornDay = _clock.State.Day;
            _villagers[v.Id] = v;
            _villagerList.Add(v);
            rt.AddResident(v);
            var go = new GameObject("Villager");
            go.transform.SetParent(RootOf30(rt.Data.Id), false);   // Stage 30: never throws
            var view = go.AddComponent<VillagerView>();
            view.Init(v, _planet, _clock, SpeciesRegistry.Get(v.SpeciesId));
            _views[v.Id] = view;
            go.AddComponent<VillagerSounds>().Init(view);
            RegisterPerson28(v, rt);   // Stage 28: the family tree knows everybody who appears
        }

        // ---------- player commands ----------

        public bool OrderMove(VillagerData v, Vector3 dir)
        {
            var rt = GetRuntime(v.SettlementId);
            return rt != null && _brain.OrderMove(v, rt, dir);
        }

        /// <summary>Stage 15: the god's own move order (right click): obeyed before any need.</summary>
        public bool GodOrderMove(VillagerData v, Vector3 dir)
        {
            var rt = v != null ? GetRuntime(v.SettlementId) : null;
            return rt != null && _brain.GodMove(v, rt, dir);
        }

        public bool AssignTask(VillagerData v, ResourceNode node, TaskPriority priority, out string reason)
        {
            reason = null;
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || node == null) { reason = "Немає цілі"; return false; }
            if (node.SettlementId != v.SettlementId) { reason = "Цей ресурс належить території іншого поселення"; return false; }
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            if (sp.StageOf(v.AgeYears) == LifeStage.Child) { reason = v.FirstName + " ще дитина і не може працювати"; return false; }
            if (!node.Available) { reason = "Ресурс вичерпано, чекайте відновлення"; return false; }
            if (node.Type == ResourceType.Water) return OrderMove(v, node.Position);
            return _brain.AssignTask(v, rt, sp, node, priority);
        }

        public bool AssignBuild(VillagerData v, BuildingData site, out string reason)
        {
            reason = null;
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || site == null || site.SettlementId != v.SettlementId) { reason = "Це будівництво іншого поселення"; return false; }
            if (!site.UnderConstruction) { reason = site.Name + " вже збудовано"; return false; }
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            if (sp.StageOf(v.AgeYears) == LifeStage.Child) { reason = v.FirstName + " ще дитина і не може будувати"; return false; }
            if (site.WoodNeeded > 0.01f && rt.Stock.Wood < 1f) { reason = "На складі немає деревини для будівництва"; return false; }
            return _brain.AssignBuild(v, rt, sp, site, TaskPriority.High);
        }

        public void Stop(VillagerData v)
        {
            var rt = GetRuntime(v.SettlementId);
            if (rt != null) _brain.StopCurrent(v, rt);
        }

        public void SetProfession(VillagerData v, Profession p)
        {
            v.ProfessionAuto30 = false;   // Stage 30: the player's choice is kept; the village does not change it
            if (v.Profession == p) return;
            v.Profession = p;
            AddHistory(v, _clock.State.Day, "нова справа: " + Jobs.ProfessionCatalog.GetName(p).ToLowerInvariant());   // Stage 18
            if (!v.Task.Active && (v.Action == ActionType.Work || v.Action == ActionType.Build)) Stop(v);
        }

        public void SetCarried(VillagerData v, bool carried)
        {
            var rt = GetRuntime(v.SettlementId);
            if (carried && rt != null) _brain.StopCurrent(v, rt);
            v.Carried = carried;
        }

        /// <summary>Drops a carried villager at a land point near its settlement.</summary>
        public bool PlaceVillager(VillagerData v, Vector3 dir, out string reason)
        {
            reason = null;
            var rt = GetRuntime(v.SettlementId);
            dir.Normalize();
            if (rt == null) { v.Carried = false; return false; }
            if (_planet.Data.IsWater(dir)) { reason = "Не можна опустити у воду"; v.Carried = false; return false; }
            if (SphericalMath.ArcDistance(dir, rt.Camp, _planet.Data.Radius) > rt.Radius * 3.5f)
            {
                reason = v.FirstName + ": занадто далеко від поселення";
                v.Carried = false;
                return false;
            }
            _brain.PlaceAt(v, rt, dir);
            return true;
        }

        // ---------- simulation ----------

        readonly List<SettlementRuntime> _loop32 = new List<SettlementRuntime>();
        readonly Queue<SettlementRuntime> _hourlyQueue68 = new Queue<SettlementRuntime>();
        int _hourlyDay68;
        bool _hourlyGlobalPending68;

        void OnTick(float minutes)
        {
            using var perf = new PerfScope(PerfProbe.Simulation);   // Stage 30: profiling
            var time = _clock.State;
            _lodTick++;
            for (int r = 0; r < _runtimes.Count; r++)
            {
                var rt = _runtimes[r];
                rt.UtcHour = time.HourOfDay;
                rt.Now = time.TotalMinutes;
                if (rt.Data.RainMinutesLeft > 0f) rt.Data.RainMinutesLeft = Mathf.Max(0f, rt.Data.RainMinutesLeft - minutes);
                if (rt.Data.FestivalMinutesLeft > 0f) rt.Data.FestivalMinutesLeft = Mathf.Max(0f, rt.Data.FestivalMinutesLeft - minutes);
                rt.Regenerate(minutes, time.Season);
                float step = VillagerStepMinutes(rt.Data, minutes);
                if (step > 0f)
                {
                    const float maxSlice = 15f;
                    int slices = step > maxSlice ? Mathf.Min(6, Mathf.CeilToInt(step / maxSlice)) : 1;
                    float sliceStep = Mathf.Min(step / slices, 20f);
                    for (int sl = 0; sl < slices; sl++)
                    {
                        for (int i = 0; i < rt.Residents.Count; i++)
                        {
                            var who = rt.Residents[i];
                            if (who.CaravanId30 != 0) continue;   // Stage 30: away with a caravan (walks with the carts)
                            if (who.InAirVehicle91) continue;     // Stage 91 (report 124750): aboard a Helicopter or Flying Car!
                            if (who.CampaignId != 0)              // Stage 68 (report 225716): TickCampaigns owns PreviousPosition/Position for warband warriors!
                            {
                                var sp = SpeciesRegistry.Get(who.SpeciesId);
                                float ageYears = sp.AgeDeltaYears(who.AgeYears, sliceStep);
                                float adultYears = sliceStep / sp.MinutesPerYear;
                                who.AgeYears += ageYears;
                                if (who.Pregnant) who.PregnancyYears += adultYears;
                                if (who.BirthCooldownYears > 0f) who.BirthCooldownYears -= adultYears;
                                NeedsModel.Update(who, rt, sp, sliceStep, _planet.Data.Radius);
                                continue;
                            }
                            _brain.Tick(who, rt, SpeciesRegistry.Get(who.SpeciesId), sliceStep);
                        }
                    }
                }
                CheckBirths(rt);
            }
            ProcessDeaths();
            TickFunerals(minutes);    // Stage 12: undertakers, burials, mourners
            TickStage27(minutes);     // Stage 27: gardeners planting saplings
            TickGroves40();           // Stage 40: planters in the groves
            TickSelfCare(minutes);    // Stage 26: the sick pick herbs, brew and drink remedies
            TickBurning(minutes);     // Stage 14: people on fire
            TickFirefight(minutes);   // Stage 14: villagers put out house fires
            TickHearths(minutes);     // Stage 25: the campfire, small fires, arson
            TickCaravans(minutes);
            TickJobs34(minutes);   // Stage 34: porters, the market, planting trees
            TickCampaigns(minutes);   // Stage 10: warbands, battles, fistfights
            TickCaptives(minutes);    // prisoners at the stake, freed prisoners walking home
            if ((_lodTick % 3) == 0) SeparateCrowds();   // Stage 68: every 3rd tick cuts crowd CPU by 67% at 8x speed!
            _hourTimer += minutes;
            if (_hourTimer >= 60f)
            {
                _hourTimer = 0f;
                // Stage 68: enqueue settlements and process at most 2 per tick so 9+ settlements never cause a 300ms hourly spike!
                _hourlyDay68 = time.Day;
                _hourlyQueue68.Clear();
                for (int ri = 0; ri < _runtimes.Count; ri++)
                    if (_runtimes[ri] != null) _hourlyQueue68.Enqueue(_runtimes[ri]);
                _hourlyGlobalPending68 = true;
            }
            if (_hourlyQueue68.Count > 0 || _hourlyGlobalPending68)
            {
                int done = 0;
                while (_hourlyQueue68.Count > 0 && done < 2)
                {
                    var rt = _hourlyQueue68.Dequeue();
                    if (rt == null || rt.Data == null || rt.Data.Erased) continue;
                    done++;
                    if (rt.Population == 0) { CheckWarnings(rt, _hourlyDay68); continue; }
                    HourlyLife(rt);
                    HourlySociety(rt);
                    HourlyResearch(rt);
                    HourlyHealth(rt);
                    HourlyInjuries61(rt);
                    HourlySelfCare(rt);
                    HourlyFunerals(rt);
                    HourlyVillageWorks(rt);
                    HourlyFood(rt);
                    HourlyJustice(rt);
                    HourlyHearth(rt);
                    HourlyPersonalFires(rt);
                    HourlyArson(rt);
                    PlanBuildings(rt);
                    HourlyGroves40(rt);
                    HourlyStage41(rt);
                    CheckWarnings(rt, _hourlyDay68);
                }
                if (_hourlyQueue68.Count == 0 && _hourlyGlobalPending68)
                {
                    _hourlyGlobalPending68 = false;
                    HourlyDiplomacy();
                    HourlyWar();
                    HourlyCaptives();
                    HourlyStage27();
                    GroundDetails.TickGradualRegrow81(NowMinutes);
                }
            }
            if (time.Day != _lastDay)
            {
                _lastDay = time.Day;
                _loop32.Clear();
                _loop32.AddRange(_runtimes);   // Stage 32: the same for the daily events
                BeginSlow40();   // Stage 40: the daily work is timed too
                int day40 = time.Day;
                var season40 = time.Season;
                T40("Погода й події дня", null, () => { foreach (var rt in _loop32) { DailyWeather(rt, season40); if (rt.Population > 0) { DailyEvents(rt, season40); DailyFood(rt); } } });
                T40("Дипломатія (день)", null, () => DailyDiplomacy(day40)); // may found settlements: must stay outside the loop over _runtimes
                T40("Війни (день)", null, () => DailyWars(day40));       // Stage 8: peace, tribute, conquest (may move villagers)
                T40("Рада", null, () => DailyCouncil(day40));    // Stage 8: chiefs, policy, research, alliances, declarations of war
                T40("Полонені (день)", null, () => DailyCaptives(day40));   // ransoms, forced labour, escapes; the council's war draft
                T40("Суспільство (день)", null, () => { for (int i = 0; i < _runtimes.Count; i++) DailySociety(_runtimes[i]); });
                T40("Союзи", null, DailyAllies);             // Stage 10: dynastic marriages and feasts
                T40("Об'єднання сіл", null, () => DailyUnions6B(day40));   // Fix pack 6B: long-allied close neighbours may unite into one settlement
                T40("Весілля сусідів", null, () => DailyNeighbourWeddings(day40));   // Fix pack 5: lonely singles marry into friendly neighbour villages
                T40("Покинуті села", null, () => DailyAbandoned(day40));  // Stage 14: plundered, resettled or vanishing empty villages
                T40("Сади (день)", null, () => DailyStage27(day40));    // Stage 27: garden trees grow, statues for valour
                T40("Родовід", null, () => DailyGenealogy28(day40));
                T40("Знання", null, () => DailyKnowledge30(day40));   // Stage 30: newcomers teach a grown village what they know
                EndSlow40("день гри " + day40);
            }
        }

        /// <summary>
        /// Multi-level simulation (design doc 25.10). Full detail: the villagers get every tick (unchanged).
        /// Simplified: every 4th tick with the 4 ticks of minutes; Aggregated (far side of the planet): every 8th
        /// tick with 8x minutes. Owed minutes are accumulated per settlement and paid out when it becomes Full again.
        /// Returns 0 when the villagers skip this tick.
        /// </summary>
        float VillagerStepMinutes(SettlementData s, float minutes)
        {
            if (s.Detail == SimulationDetail.Full)
            {
                if (s.LodPendingMinutes <= 0f) return minutes;
                float flush = Mathf.Min(minutes + s.LodPendingMinutes, 30f);
                s.LodPendingMinutes = 0f;
                return flush;
            }
            int every = s.Detail == SimulationDetail.Simplified ? 4 : 8;
            s.LodPendingMinutes += minutes;
            if ((_lodTick + s.Id) % every != 0) return 0f;   // staggered per settlement
            float step = s.LodPendingMinutes;
            s.LodPendingMinutes = 0f;
            return step;
        }

        void DailyWeather(SettlementRuntime rt, Season season)
        {
            double chance = season == Season.Autumn ? 0.45 : season == Season.Spring ? 0.35 : season == Season.Summer ? 0.2 : 0.28;
            if (rt.Data.RainMinutesLeft <= 0f && _rng.NextDouble() < chance)
            {
                rt.Data.RainMinutesLeft = 90f + (float)_rng.NextDouble() * 240f;
                if (rt.Population > 0)
                {
                    if (season == Season.Winter)
                        Notifications.Post("«" + rt.Data.Name + "»: пішов сніг. Тварини ховаються у хлівах, люди гріються біля вогнища.");
                    else
                        Notifications.Post("«" + rt.Data.Name + "»: почався дощ. Ягоди ростуть швидше, роботи на вулиці повільніші.");
                }
            }
        }

        void ProcessDeaths()
        {
            if (_pendingDeaths.Count == 0) return;
            foreach (var pair in _pendingDeaths)
            {
                var v = pair.Key;
                GenealogyBook.Died(v, _clock.State.Day, pair.Value);   // Stage 28: before the spouse is widowed
                AudioManager.PlayAt(AudioManager.Sfx.Death, _planet.ApproxSurfacePoint(v.Position));
                var rt = GetRuntime(v.SettlementId);
                if (rt != null)
                {
                    OnDeathOfRelative(rt, v);
                    if (pair.Value == "спраги") _thirstDay6B[rt.Data.Id] = _clock.State.Day;   // Fix pack 6B: the village AI remembers it
                    rt.RemoveResident(v);
                    rt.Data.Deaths++;
                    OnVillagerDiedMonarchy42(rt, v, pair.Value);   // Stage 42: automatic royal succession on monarch death
                }
                SpawnCorpse(v, pair.Value);   // Stage 12: the body stays until it is buried
                _villagers.Remove(v.Id);
                _villagerList.Remove(v);
                if (_views.TryGetValue(v.Id, out var view)) { if (view != null) Destroy(view.gameObject); _views.Remove(v.Id); }
                Notifications.Post(v.FullName + " (" + Mathf.FloorToInt(v.AgeYears) + ") " + (v.Gender == Gender.Female ? "померла" : "помер") + " від " + pair.Value, v.Position);
                VillagerRemoved?.Invoke(v);
            }
            _pendingDeaths.Clear();
        }

        /// <summary>Stage 90: cleanly removes a living villager who boarded an interplanetary colonist rocket (no death/corpse).</summary>
        public void RemoveDepartedColonist90(VillagerData v)
        {
            if (v == null) return;
            var rt = GetRuntime(v.SettlementId);
            if (rt != null) rt.RemoveResident(v);
            _villagers.Remove(v.Id);
            _villagerList.Remove(v);
            if (_views.TryGetValue(v.Id, out var view)) { if (view != null) Destroy(view.gameObject); _views.Remove(v.Id); }
            VillagerRemoved?.Invoke(v);
        }

        void CheckWarnings(SettlementRuntime rt, int day)
        {
            var s = rt.Data;
            if (rt.Population == 0)
            {
                if (!s.ExtinctReported && (s.Deaths > 0 || s.Births > 0)) { s.ExtinctReported = true; Notifications.Post("Поселення «" + s.Name + "» вимерло"); }
                // Stage 90 (report_20261210_111250): abandoned settlements gradually crumble over time (one building per 2 days)
                // unless new settlers move in; once empty ruins remain, the settlement is archived.
                if (!s.Erased && s.LastHungerWarningDay != day)
                {
                    s.LastHungerWarningDay = day;
                    if (day % 2 == 0)
                    {
                        BuildingData toCollapse = null;
                        for (int bi = s.Buildings.Count - 1; bi >= 0; bi--)
                        {
                            var bb = s.Buildings[bi];
                            if (bb != null && !bb.Burned) { toCollapse = bb; break; }
                        }
                        if (toCollapse != null)
                        {
                            GodDemolish(toCollapse, out _);
                        }
                        else if (s.Buildings.Count == 0 && (s.Deaths > 0 || s.Births > 0))
                        {
                            s.Erased = true;
                        }
                    }
                }
                return;
            }
            if (rt.Stock.Food < rt.Population && rt.AverageNeed(NeedType.Food) < 40f && s.LastHungerWarningDay != day)
            {
                s.LastHungerWarningDay = day;
                Notifications.Post("«" + s.Name + "»: люди голодують і моляться про їжу. Допоможіть «Даром їжі» або «Благословенням врожаю».");
            }
            if (!s.HasWater && rt.AverageNeed(NeedType.Water) < 35f && s.LastThirstWarningDay != day)
            {
                s.LastThirstWarningDay = day;
                Notifications.Post("«" + s.Name + "»: спрага! Пошліть дощ або переселіть людей ближче до води.");
            }
        }

        void Update()
        {
            using (new PerfScope(PerfProbe.Terrain)) ProcessTerrainChanges29();   // Stage 29 (Stage 30: profiled)
            ProcessDeferredRoads();
            TickShips48(Time.deltaTime);
            TickPendingSites71();
            TickDisasters71();
            if (_camera == null) return;
            Vector3 camPos = _camera.transform.position;
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s == null) continue;
                float d = (camPos - s.SurfacePoint).magnitude;
                s.Detail = d < FullDetailDistance ? SimulationDetail.Full :
                           d < _planet.Data.Radius * 1.5f ? SimulationDetail.Simplified : SimulationDetail.Aggregated;
                // Stage 30: an erased settlement used to have no root here: _roots[s.Id] threw every frame, so every settlement
                // after it in the list stopped switching its detail and stayed hidden (its people, houses and card gone)
                if (!_roots.TryGetValue(s.Id, out var root) || root == null) continue;
                bool active = s.Detail == SimulationDetail.Full;
                if (root.activeSelf != active)
                {
                    if (!active) FarSnapshot38(s, root);   // Stage 38: the far view keeps the village and its nature on screen
                    root.SetActive(active);
                }
            }
            DrawFarSettlements38(camPos);   // Stage 38: villages beyond the full detail distance, from any height
            UpdateCaravanViews(camPos);
        }
    }
}

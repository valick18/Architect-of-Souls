using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.God
{
    /// <summary>Trials a settlement must survive (stage 7).</summary>
    public enum TrialKind { WolfRaid, HarshWinter, Drought, Epidemic, Storm, Flood, Wildfire }

    /// <summary>A running trial of one settlement (runtime only: lost on load, by design).</summary>
    public sealed class ActiveTrial
    {
        public int SettlementId;
        public TrialKind Kind;
        public double StartMinutes;
        public double EndMinutes;      // the "survive until" moment (timeout for a raid)
        public int StartPopulation;
        public int Deaths;
        public int Spawned;            // wolves of a raid
        public int WolvesLeft;         // last count (raid)
        public bool ByGod;
        public Vector3 Point;          // forest fire / flood centre
    }

    public static class TrialInfo
    {
        public static string Name(TrialKind k)
        {
            switch (k)
            {
                case TrialKind.WolfRaid: return "Напад вовків";
                case TrialKind.HarshWinter: return "Люта зима";
                case TrialKind.Drought: return "Посуха";
                case TrialKind.Epidemic: return "Пошесть";
                case TrialKind.Storm: return "Буря";
                case TrialKind.Flood: return "Повінь";
                case TrialKind.Wildfire: return "Лісова пожежа";
                default: return "";
            }
        }

        public static float Days(TrialKind k)
        {
            switch (k)
            {
                case TrialKind.WolfRaid: return 2f;      // timeout
                case TrialKind.HarshWinter: return 5f;
                case TrialKind.Drought: return 3f;
                case TrialKind.Epidemic: return 3f;
                case TrialKind.Storm: return 1f;
                case TrialKind.Flood: return 2f;
                case TrialKind.Wildfire: return 2f;
                default: return 2f;
            }
        }

        public static string Announcement(TrialKind k)
        {
            switch (k)
            {
                case TrialKind.WolfRaid: return "з лісу вийшла голодна зграя вовків!";
                case TrialKind.HarshWinter: return "прийшли люті морози: їжі треба вдвічі більше, ягоди не ростуть.";
                case TrialKind.Drought: return "небо висохло: настала посуха, джерела міліють.";
                case TrialKind.Epidemic: return "почалася пошесть, хвороба переходить від людини до людини.";
                case TrialKind.Storm: return "налетіла буря: вітер зриває дахи, ллє злива.";
                case TrialKind.Flood: return "вода вийшла з берегів! Люди тікають від повені.";
                case TrialKind.Wildfire: return "у лісі спалахнула пожежа, дерева горять!";
                default: return "";
            }
        }

        public static string DaysText(float days)
        {
            int d = Mathf.RoundToInt(days);
            return d + (d == 1 ? " день" : d < 5 ? " дні" : " днів");
        }

        public static string Objective(TrialKind k) =>
            k == TrialKind.WolfRaid ? "Відбийте напад: усі вовки мають загинути або втекти" : "Переживіть " + DaysText(Days(k));
    }

    /// <summary>
    /// Trials (events the settlement must survive): every few days a settlement may face a random trial, or the
    /// god sends one (power "Випробування"). Each has an announcement, an objective, progress and an outcome:
    /// if most people survive, the settlement gets faith, happiness and knowledge (research points).
    /// </summary>
    public sealed class Trials : MonoBehaviour
    {
        public static Trials Instance { get; private set; }
        /// <summary>Stage 48: optional player-chosen trial kind (-1 = random).</summary>
        public static int PreferredKind48 = -1;

        const int MinDaysBetween = 4;
        const double DailyChance = 0.2;

        SettlementManager _settlements;
        GodPowers _god;
        SimulationClock _clock;
        float _minutes;
        int _lastDay = -1;
        readonly List<ActiveTrial> _active = new List<ActiveTrial>();
        readonly Dictionary<int, int> _lastTrialDay = new Dictionary<int, int>();
        readonly System.Random _rng = new System.Random(5531);

        public IReadOnlyList<ActiveTrial> Active => _active;

        public void Init(SettlementManager settlements, GodPowers god, SimulationClock clock)
        {
            Instance = this;
            _settlements = settlements;
            _god = god;
            _clock = clock;
            _clock.Tick += OnTick;
            _settlements.VillagerRemoved += OnVillagerRemoved;
        }

        void OnDestroy()
        {
            if (_clock != null) _clock.Tick -= OnTick;
            if (_settlements != null) _settlements.VillagerRemoved -= OnVillagerRemoved;
            if (Instance == this) Instance = null;
        }

        /// <summary>Drops every running trial (new game / load).</summary>
        public void ClearAll()
        {
            _active.Clear();
            _lastTrialDay.Clear();
            _lastDay = -1;
        }

        public ActiveTrial ActiveFor(int settlementId)
        {
            for (int i = 0; i < _active.Count; i++) if (_active[i].SettlementId == settlementId) return _active[i];
            return null;
        }

        void OnVillagerRemoved(VillagerData v)
        {
            var t = v != null ? ActiveFor(v.SettlementId) : null;
            if (t != null && !v.Alive) t.Deaths++;
        }

        void OnTick(float minutes)
        {
            int day = _clock.State.Day;
            if (_lastDay < 0) _lastDay = day;
            if (day != _lastDay) { _lastDay = day; Daily(day); }
            _minutes += minutes;
            if (_minutes < 60f) return;
            _minutes = 0f;
            Hourly();
        }

        // ---------------------------------------------------------------- starting

        /// <summary>The god sends a trial at the settlement nearest to dir.</summary>
        public bool StartAt(Vector3 dir, out string message)
        {
            var s = _settlements.NearestSettlement(dir.normalized, 160f);
            if (s == null) { message = "Поруч немає поселення"; return false; }
            if (PreferredKind48 >= 0 && PreferredKind48 <= (int)TrialKind.Wildfire)
            {
                var chosen = (TrialKind)PreferredKind48;
                PreferredKind48 = -1;
                if (ActiveFor(s.Id) != null) { message = "«" + s.Name + "» вже проходить випробування"; return false; }
                return StartTrial(s, chosen, true, out message);
            }
            return StartRandom(s, true, out message);
        }

        public bool StartRandom(SettlementData s, bool byGod, out string message)
        {
            message = null;
            if (s == null) return false;
            if (ActiveFor(s.Id) != null) { message = "«" + s.Name + "» вже проходить випробування"; return false; }
            var options = Candidates(s);
            if (options.Count == 0) { message = "«" + s.Name + "»: зараз немає випробування, яке можна послати"; return false; }
            for (int tries = 0; tries < 4 && options.Count > 0; tries++)
            {
                int k = _rng.Next(options.Count);
                if (StartTrial(s, options[k], byGod, out message)) return true;
                options.RemoveAt(k);
            }
            return false;
        }

        List<TrialKind> Candidates(SettlementData s)
        {
            var list = new List<TrialKind>();
            var rt = _settlements.GetRuntime(s.Id);
            if (rt == null || rt.Population == 0) return list;
            var season = _clock.State.Season;
            if (VillageLife.Animals.AnimalManager.Instance != null && rt.Population >= 8) list.Add(TrialKind.WolfRaid);
            if (season == Season.Winter || season == Season.Autumn) list.Add(TrialKind.HarshWinter);
            if (season != Season.Winter) list.Add(TrialKind.Drought);
            if (rt.Population >= 4) list.Add(TrialKind.Epidemic);
            if (s.Buildings.Count > 0) list.Add(TrialKind.Storm);
            if (s.HasWater && WaterNode(rt) != null) list.Add(TrialKind.Flood);
            if (season != Season.Winter && ForestNode(rt) != null) list.Add(TrialKind.Wildfire);
            return list;
        }

        static ResourceNode WaterNode(SettlementRuntime rt)
        {
            foreach (var n in rt.Nodes) if (n.Type == ResourceType.Water) return n;
            return null;
        }

        ResourceNode ForestNode(SettlementRuntime rt)
        {
            ResourceNode pick = null;
            int seen = 0;
            foreach (var n in rt.Nodes)
                if (n.Type == ResourceType.Wood && n.Amount > 3f && _rng.Next(++seen) == 0) pick = n;
            return pick;
        }

        public bool StartTrial(SettlementData s, TrialKind kind, bool byGod, out string message)
        {
            message = null;
            var rt = _settlements.GetRuntime(s.Id);
            if (rt == null || rt.Population == 0) { message = "Тут нікому проходити випробування"; return false; }
            double now = _clock.State.TotalMinutes;
            var t = new ActiveTrial
            {
                SettlementId = s.Id, Kind = kind, StartMinutes = now, ByGod = byGod, StartPopulation = rt.Population,
                EndMinutes = now + TrialInfo.Days(kind) * SimulationTime.MinutesPerDay, Point = s.Center
            };
            switch (kind)
            {
                case TrialKind.WolfRaid:
                    {
                        var am = VillageLife.Animals.AnimalManager.Instance;
                        int want = Mathf.Clamp(1 + rt.Population / 7, 2, 5);
                        t.Spawned = am != null ? am.StartPackAttack(s, VillageLife.Animals.AnimalKind.Wolf, want) : 0;
                        if (t.Spawned <= 0) { message = "Вовки не прийшли"; return false; }
                        t.WolvesLeft = t.Spawned;
                        foreach (var v in rt.Residents) v.SetNeed(NeedType.Safety, Mathf.Min(v.Need(NeedType.Safety), 25f));
                        break;
                    }
                case TrialKind.HarshWinter:
                    _settlements.WrathStartColdSpell(rt, TrialInfo.Days(kind));
                    break;
                case TrialKind.Drought:
                    _settlements.WrathStartDrought(rt, TrialInfo.Days(kind));
                    break;
                case TrialKind.Epidemic:
                    if (_settlements.WrathSicken(rt, 0.35f) == 0) _settlements.WrathSicken(rt, 1f);
                    break;
                case TrialKind.Storm:
                    s.RainMinutesLeft = Mathf.Max(s.RainMinutesLeft, 600f);
                    StormDamage(rt, 2);
                    foreach (var v in rt.Residents) v.SetNeed(NeedType.Safety, Mathf.Min(v.Need(NeedType.Safety), 30f));
                    break;
                case TrialKind.Flood:
                    {
                        var w = WaterNode(rt);
                        if (w == null) { message = "Поруч немає води"; return false; }
                        t.Point = w.Position;
                        Flood(rt, t, true);
                        break;
                    }
                case TrialKind.Wildfire:
                    {
                        var f = ForestNode(rt);
                        if (f == null) { message = "Поруч немає лісу"; return false; }
                        t.Point = f.Position;
                        int burnt = _settlements.WrathBurnForest(rt, f.Position, 18f);
                        if (burnt == 0) { message = "Ліс не загорівся"; return false; }
                        _settlements.WrathFrighten(f.Position, 25f, 8f);
                        BuildingData near = null;
                        float best = 14f;
                        foreach (var b in s.Buildings)
                        {
                            float d = SphericalMath.ArcDistance(b.Position, f.Position, _settlements.World.Data.Radius);
                            if (d < best) { best = d; near = b; }
                        }
                        if (near != null) _settlements.WrathIgnite(rt, near, 180f);
                        break;
                    }
            }
            _active.Add(t);
            _lastTrialDay[s.Id] = _clock.State.Day;
            message = "Випробування «" + TrialInfo.Name(kind) + "» для «" + s.Name + "»: " + TrialInfo.Announcement(kind) +
                      " Мета: " + TrialInfo.Objective(kind) + ".";
            Notifications.Post(message);
            if (byGod) message = null;   // already posted (GodPowers would post it again)
            return true;
        }

        // ---------------------------------------------------------------- progress

        void Daily(int day)
        {
            if (day < 5) return;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s.Population < 4 || ActiveFor(s.Id) != null) continue;
                int last = _lastTrialDay.TryGetValue(s.Id, out var d) ? d : s.FoundedDay;
                if (day - last < MinDaysBetween || _rng.NextDouble() > DailyChance) continue;
                StartRandom(s, false, out _);
            }
        }

        void Hourly()
        {
            double now = _clock.State.TotalMinutes;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var t = _active[i];
                var rt = _settlements.GetRuntime(t.SettlementId);
                if (rt == null || rt.Population == 0) { _active.RemoveAt(i); continue; }
                double hours = (now - t.StartMinutes) / 60.0;
                switch (t.Kind)
                {
                    case TrialKind.WolfRaid:
                        t.WolvesLeft = WolvesNear(rt);
                        if (t.WolvesLeft == 0 && hours >= 1.0) { Finish(i, rt, true); continue; }
                        break;
                    case TrialKind.Epidemic:
                        if (_rng.NextDouble() < 0.25) _settlements.WrathSicken(rt, 0.05f);
                        break;
                    case TrialKind.Storm:
                        if (hours < 8.0 && _rng.NextDouble() < 0.2) StormDamage(rt, 1);
                        rt.Data.RainMinutesLeft = Mathf.Max(rt.Data.RainMinutesLeft, 90f);
                        break;
                    case TrialKind.Flood:
                        if (hours < 12.0) Flood(rt, t, false);
                        break;
                    case TrialKind.HarshWinter:
                    case TrialKind.Drought:
                        if (hours > 2.0 && rt.Population > 0 && rt.Stock.Food < 1f && _rng.NextDouble() < 0.1)
                            Notifications.Post("«" + rt.Data.Name + "»: " + TrialInfo.Name(t.Kind).ToLowerInvariant() + " виснажує людей. Допоможіть їм!");
                        break;
                }
                if (now >= t.EndMinutes) Finish(i, rt, t.Kind != TrialKind.WolfRaid || t.WolvesLeft == 0);
            }
        }

        int WolvesNear(SettlementRuntime rt)
        {
            var am = VillageLife.Animals.AnimalManager.Instance;
            if (am == null) return 0;
            int n = 0;
            float pr = _settlements.World.Data.Radius;
            var list = am.Animals;
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a == null || !a.Alive || a.Tame || a.Kind != VillageLife.Animals.AnimalKind.Wolf) continue;
                if (SphericalMath.ArcDistance(a.Position.normalized, rt.Camp, pr) < rt.Radius * 5f) n++;
            }
            return n;
        }

        void StormDamage(SettlementRuntime rt, int count)
        {
            var b = rt.Data.Buildings;
            for (int i = 0; i < count && b.Count > 0; i++)
            {
                string text = _settlements.WrathDamageBuilding(b[_rng.Next(b.Count)], 0.3f + (float)_rng.NextDouble() * 0.3f);
                if (text != null) Notifications.Post("«" + rt.Data.Name + "»: буря — " + text);
            }
        }

        void Flood(SettlementRuntime rt, ActiveTrial t, bool first)
        {
            float pr = _settlements.World.Data.Radius;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || SphericalMath.ArcDistance(v.Position, t.Point, pr) > 16f) continue;
                v.SetNeed(NeedType.Safety, 0f);
                if (first) _settlements.OrderMove(v, rt.Camp);
                if (_rng.NextDouble() < (first ? 0.08 : 0.01)) _settlements.WrathHurt(v, 0.3f, "повені");
            }
            if (!first) return;
            foreach (var b in rt.Data.Buildings)
                if (SphericalMath.ArcDistance(b.Position, t.Point, pr) < 14f)
                {
                    string text = _settlements.WrathDamageBuilding(b, 0.5f);
                    if (text != null) Notifications.Post("«" + rt.Data.Name + "»: повінь — " + text);
                }
            foreach (var n in rt.Nodes)
                if ((n.Type == ResourceType.Berries || n.Type == ResourceType.Fish) && SphericalMath.ArcDistance(n.Position, t.Point, pr) < 16f)
                    n.Amount *= 0.3f;
        }

        void Finish(int index, SettlementRuntime rt, bool objectiveMet)
        {
            var t = _active[index];
            _active.RemoveAt(index);
            var s = rt.Data;
            int allowed = Mathf.Max(1, Mathf.FloorToInt(t.StartPopulation * 0.25f));
            bool success = objectiveMet && rt.Population > 0 && t.Deaths <= allowed;
            string name = TrialInfo.Name(t.Kind);
            if (success)
            {
                float faith = 25f + TrialInfo.Days(t.Kind) * 8f;
                float knowledge = 30f + rt.Population * 2f;
                _god.AddFaith(faith);
                rt.AddResearch(knowledge);
                foreach (var v in rt.Residents) v.Happiness = Mathf.Min(100f, v.Happiness + 15f);
                Notifications.Post("«" + s.Name + "» пережило випробування «" + name + "»! Втрати: " + t.Deaths +
                                   ". Люди стали сильнішими: +" + faith.ToString("0") + " віри, +" + knowledge.ToString("0") + " знань.");
            }
            else
            {
                foreach (var v in rt.Residents) v.Happiness = Mathf.Max(0f, v.Happiness - 10f);
                Notifications.Post("«" + s.Name + "» не витримало випробування «" + name + "»" +
                                   (t.Deaths > 0 ? ": загинуло " + t.Deaths + " людей." : ".") + " Люди пригнічені.");
            }
        }

        /// <summary>Progress 0..1 of a trial and a short text ("1.5 / 3 дні", "вовків: 2").</summary>
        public float Progress(ActiveTrial t, out string text)
        {
            double now = _clock.State.TotalMinutes;
            if (t.Kind == TrialKind.WolfRaid)
            {
                text = "вовків: " + t.WolvesLeft + " / " + t.Spawned;
                return t.Spawned > 0 ? 1f - Mathf.Clamp01(t.WolvesLeft / (float)t.Spawned) : 1f;
            }
            float days = TrialInfo.Days(t.Kind);
            float passed = (float)((now - t.StartMinutes) / SimulationTime.MinutesPerDay);
            text = Mathf.Min(passed, days).ToString("0.0") + " / " + days.ToString("0") + " дн.";
            return Mathf.Clamp01(passed / days);
        }
    }
}

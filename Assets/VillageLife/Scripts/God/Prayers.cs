using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.God
{
    /// <summary>What people ask the god for. Stored as int in SettlementData.PrayerType (0 = no prayer).</summary>
    public enum PrayerType { None, Food, Rain, Healing, Child, Protection, Knowledge, Home }

    public static class PrayerInfo
    {
        public const int Count = 8;

        public static PrayerType Of(SettlementData s) =>
            s == null || s.PrayerType <= 0 || s.PrayerType >= Count ? PrayerType.None : (PrayerType)s.PrayerType;

        public static string Title(PrayerType t)
        {
            switch (t)
            {
                case PrayerType.Food: return "про їжу";
                case PrayerType.Rain: return "про дощ";
                case PrayerType.Healing: return "про зцілення";
                case PrayerType.Child: return "про дитину";
                case PrayerType.Protection: return "про захист від вовків";
                case PrayerType.Knowledge: return "про мудрість";
                case PrayerType.Home: return "про домівку";
                default: return "";
            }
        }

        /// <summary>The words of the prayer.</summary>
        public static string Plea(PrayerType t)
        {
            switch (t)
            {
                case PrayerType.Food: return "Творце, запаси порожніють. Пошли нам їжі!";
                case PrayerType.Rain: return "Земля спрагла, джерела мілішають. Пошли дощ!";
                case PrayerType.Healing: return "Наші рідні хворіють. Зціли їх!";
                case PrayerType.Child: return "Подружжя давно чекає на дитину. Благослови їх!";
                case PrayerType.Protection: return "Вовки нападають на нас. Захисти!";
                case PrayerType.Knowledge: return "Ми не знаємо, як жити далі. Дай нам мудрості!";
                case PrayerType.Home: return "Нам ніде спати. Допоможи звести домівку!";
                default: return "";
            }
        }

        /// <summary>Short line shown over the heads of praying villagers.</summary>
        public static string Bubble(PrayerType t)
        {
            switch (t)
            {
                case PrayerType.Food: return "Молюся про їжу...";
                case PrayerType.Rain: return "Молюся про дощ...";
                case PrayerType.Healing: return "Молюся за хворих...";
                case PrayerType.Child: return "Молюся про дитину...";
                case PrayerType.Protection: return "Захисти нас від вовків...";
                case PrayerType.Knowledge: return "Молюся про мудрість...";
                case PrayerType.Home: return "Молюся про домівку...";
                default: return "Молюся...";
            }
        }

        static readonly GodPower[] FoodAnswers = { GodPower.FoodGift, GodPower.Harvest };
        static readonly GodPower[] RainAnswers = { GodPower.Rain };
        static readonly GodPower[] HealAnswers = { GodPower.Heal };
        static readonly GodPower[] ChildAnswers = { GodPower.Fertility };
        static readonly GodPower[] ProtectAnswers = { GodPower.Lightning };
        static readonly GodPower[] KnowledgeAnswers = { GodPower.Enlighten };
        static readonly GodPower[] HomeAnswers = { GodPower.BuildHut, GodPower.WoodGift };
        static readonly GodPower[] NoAnswers = { };

        /// <summary>Powers that answer the prayer when used in (or, for lightning, near) the praying settlement.</summary>
        public static GodPower[] Answers(PrayerType t)
        {
            switch (t)
            {
                case PrayerType.Food: return FoodAnswers;
                case PrayerType.Rain: return RainAnswers;
                case PrayerType.Healing: return HealAnswers;
                case PrayerType.Child: return ChildAnswers;
                case PrayerType.Protection: return ProtectAnswers;
                case PrayerType.Knowledge: return KnowledgeAnswers;
                case PrayerType.Home: return HomeAnswers;
                default: return NoAnswers;
            }
        }

        public static bool IsAnswer(PrayerType t, GodPower p)
        {
            var list = Answers(t);
            for (int i = 0; i < list.Length; i++) if (list[i] == p) return true;
            return false;
        }

        /// <summary>"Дар їжі або Врожай".</summary>
        public static string AnswerHint(PrayerType t)
        {
            var list = Answers(t);
            string s = "";
            for (int i = 0; i < list.Length; i++) s += (i > 0 ? " або " : "") + GodPowerInfo.Name(list[i]);
            if (t == PrayerType.Healing) s += " (або «Зцілити» в панелі людини)";
            return s;
        }
    }

    /// <summary>
    /// Requests to the god (Virtual Villagers / Black &amp; White style). Every game hour each settlement may raise
    /// ONE prayer when a need appears (food, rain, healing, a child, protection, knowledge, a home). The god answers
    /// by using a matching power in that settlement before the deadline: +20..40 faith and happier people.
    /// An ignored prayer saddens the people a little. State lives in SettlementData (saved with the settlement).
    /// </summary>
    public sealed class PrayerSystem : MonoBehaviour
    {
        /// <summary>A prayer waits one game day for the answer.</summary>
        public const double PrayerMinutes = SimulationTime.MinutesPerDay;
        const double CooldownAnswered = 8 * 60, CooldownIgnored = 6 * 60, CooldownResolved = 4 * 60;
        const float MatchDistance = 200f, LightningMatchDistance = 260f;

        public static PrayerSystem Instance { get; private set; }

        SettlementManager _settlements;
        GodPowers _god;
        SimulationClock _clock;
        float _minutes;
        readonly System.Random _rng = new System.Random(7741);

        public void Init(SettlementManager settlements, GodPowers god, SimulationClock clock)
        {
            Instance = this;
            _settlements = settlements;
            _god = god;
            _clock = clock;
            _clock.Tick += OnTick;
            _god.PowerApplied += OnPowerApplied;
            _god.VillagerPowerApplied += OnVillagerPowerApplied;
            _settlements.VillagerRemoved += OnVillagerRemoved;
        }

        void OnDestroy()
        {
            if (_clock != null) _clock.Tick -= OnTick;
            if (_god != null)
            {
                _god.PowerApplied -= OnPowerApplied;
                _god.VillagerPowerApplied -= OnVillagerPowerApplied;
            }
            if (_settlements != null) _settlements.VillagerRemoved -= OnVillagerRemoved;
            if (Instance == this) Instance = null;
        }

        /// <summary>Game minutes until the open prayer of s expires (0 if none).</summary>
        public double MinutesLeft(SettlementData s) =>
            s == null || PrayerInfo.Of(s) == PrayerType.None ? 0.0 : System.Math.Max(0.0, s.PrayerDeadlineMinutes - _clock.State.TotalMinutes);

        public int OpenCount
        {
            get
            {
                int n = 0;
                var list = _settlements.Settlements;
                for (int i = 0; i < list.Count; i++) if (PrayerInfo.Of(list[i]) != PrayerType.None) n++;
                return n;
            }
        }

        void OnTick(float minutes)
        {
            _minutes += minutes;
            if (_minutes < 60f) return;
            _minutes = 0f;
            Hourly();
        }

        void Hourly()
        {
            double now = _clock.State.TotalMinutes;
            int day = _clock.State.Day;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                var rt = _settlements.GetRuntime(s.Id);
                if (rt == null) continue;
                Track(s, rt, day);
                var open = PrayerInfo.Of(s);
                if (rt.Population == 0) { s.PrayerType = 0; continue; }
                if (open != PrayerType.None)
                {
                    if (now >= s.PrayerDeadlineMinutes) Ignore(s, rt, open, now);
                    else if (!Applies(open, s, rt, day) && now - (s.PrayerDeadlineMinutes - PrayerMinutes) > 120.0) Resolved(s, open, now);
                    continue;
                }
                if (now < s.PrayerCooldownUntil || rt.Population < 2) continue;
                var need = PickNeed(s, rt, day);
                if (need == PrayerType.None || _rng.NextDouble() > 0.4) continue;
                Raise(s, need, now);
            }
        }

        /// <summary>Bookkeeping for the drought, childlessness and research-stagnation conditions.</summary>
        static void Track(SettlementData s, SettlementRuntime rt, int day)
        {
            if (s.IsRaining || s.LastRainDay < 0) s.LastRainDay = day;
            int techs = s.Techs != null ? s.Techs.Count : 0;
            if (s.PrayerTechDay < 0 || techs != s.PrayerTechCount) { s.PrayerTechCount = techs; s.PrayerTechDay = day; }
            bool waiting = false;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || v.Gender != Gender.Female || !v.IsMarried || v.Pregnant || v.ChildrenIds.Count > 0) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                if (v.AgeYears < sp.AdultAge || v.AgeYears > sp.FertileMaxAge) continue;
                var husband = rt.GetVillager(v.SpouseId);
                if (husband != null && husband.Alive) { waiting = true; break; }
            }
            if (!waiting) s.ChildlessSinceDay = -1;
            else if (s.ChildlessSinceDay < 0) s.ChildlessSinceDay = day;
        }

        static readonly PrayerType[] Order =
            { PrayerType.Healing, PrayerType.Food, PrayerType.Rain, PrayerType.Protection, PrayerType.Home, PrayerType.Child, PrayerType.Knowledge };

        PrayerType PickNeed(SettlementData s, SettlementRuntime rt, int day)
        {
            for (int i = 0; i < Order.Length; i++) if (Applies(Order[i], s, rt, day)) return Order[i];
            return PrayerType.None;
        }

        bool Applies(PrayerType t, SettlementData s, SettlementRuntime rt, int day)
        {
            int pop = rt.Population;
            switch (t)
            {
                case PrayerType.Healing:
                    foreach (var v in rt.Residents) if (v.Alive && v.Sick) return true;
                    return false;
                case PrayerType.Food:
                    return rt.Stock.Food < pop * 1.5f && rt.AverageNeed(NeedType.Food) < 60f;
                case PrayerType.Rain:
                    if (!s.HasWater && rt.AverageNeed(NeedType.Water) < 60f) return true;
                    if (s.IsRaining || _clock.State.Season != Season.Summer || day - s.LastRainDay < 3) return false;
                    var data = _settlements.World.Data;
                    return data.TemperatureAt(s.Center, data.ElevationAt(s.Center)) > 22f;
                case PrayerType.Protection:
                    if (s.Dangers.Count == 0) return false;
                    foreach (var v in rt.Residents) if (v.Alive && v.Need(NeedType.Safety) < 20f) return true;
                    return false;
                case PrayerType.Home:
                    return pop >= 4 && s.Beds < pop;
                case PrayerType.Child:
                    return s.ChildlessSinceDay >= 0 && day - s.ChildlessSinceDay >= 2;
                case PrayerType.Knowledge:
                    return pop >= 3 && TechTree.Cheapest(s) != null && day - s.PrayerTechDay >= 3;
                default:
                    return false;
            }
        }

        void Raise(SettlementData s, PrayerType t, double now)
        {
            s.PrayerType = (int)t;
            s.PrayerDeadlineMinutes = now + PrayerMinutes;
            int dDay = (int)(s.PrayerDeadlineMinutes / SimulationTime.MinutesPerDay) + 1;
            int dHour = (int)(s.PrayerDeadlineMinutes % SimulationTime.MinutesPerDay / 60.0);
            Notifications.Post("«" + s.Name + "» молиться: «" + PrayerInfo.Plea(t) + "» Відповідь: " + PrayerInfo.AnswerHint(t) +
                               " (до дня " + dDay + ", " + dHour.ToString("00") + ":00)");
        }

        void Answer(SettlementData s, PrayerType t)
        {
            var rt = _settlements.GetRuntime(s.Id);
            float reward = 20f + _rng.Next(21);
            _god.AddFaith(reward);
            if (rt != null) foreach (var v in rt.Residents) v.Happiness = Mathf.Min(100f, v.Happiness + 12f);
            s.PrayersAnswered++;
            s.PrayerType = 0;
            s.PrayerCooldownUntil = _clock.State.TotalMinutes + CooldownAnswered;
            Notifications.Post("«" + s.Name + "»: Творець почув молитву " + PrayerInfo.Title(t) + "! Люди радіють і славлять бога (+" + reward.ToString("0") + " віри)");
        }

        void Ignore(SettlementData s, SettlementRuntime rt, PrayerType t, double now)
        {
            foreach (var v in rt.Residents) v.Happiness = Mathf.Max(0f, v.Happiness - 6f);
            s.PrayersIgnored++;
            s.PrayerType = 0;
            s.PrayerCooldownUntil = now + CooldownIgnored;
            Notifications.Post("«" + s.Name + "»: молитва " + PrayerInfo.Title(t) + " лишилася без відповіді. Люди засмучені.");
        }

        void Resolved(SettlementData s, PrayerType t, double now)
        {
            s.PrayerType = 0;
            s.PrayerCooldownUntil = now + CooldownResolved;
            Notifications.Post("«" + s.Name + "»: люди впоралися самі, молитва " + PrayerInfo.Title(t) + " вже не потрібна");
        }

        // ---------------------------------------------------------------- personal prayers (stage 7, PrayersPanel)

        readonly Dictionary<int, double> _griefUntil = new Dictionary<int, double>();
        readonly Dictionary<int, double> _answeredUntil = new Dictionary<int, double>();

        /// <summary>Stage 31: the personal cooldowns are keyed by villager / settlement id and by the game minute. A new
        /// game starts again at id 1 and minute 480, so the cooldowns of the old world (minute ~26 000) silenced the
        /// prayers of the new people with the same ids for days. Cleared with every new or loaded game.</summary>
        public void ClearPersonal31()
        {
            _griefUntil.Clear();
            _answeredUntil.Clear();
        }
        const double GriefMinutes = 2 * SimulationTime.MinutesPerDay, PersonalCooldown = 8 * 60;

        void OnVillagerRemoved(VillagerData dead)
        {
            if (dead == null || dead.Alive) return;
            var rt = _settlements.GetRuntime(dead.SettlementId);
            if (rt == null) return;
            double until = _clock.State.TotalMinutes + GriefMinutes;
            foreach (var o in rt.Residents)
            {
                if (o == dead || !o.Alive) continue;
                bool close = o.Id == dead.SpouseId || o.SpouseId == dead.Id || o.MotherId == dead.Id || o.FatherId == dead.Id ||
                             dead.MotherId == o.Id || dead.FatherId == o.Id || SocialUtil.ValueOf(o, dead.Id) >= 60f;
                if (close) _griefUntil[o.Id] = until;
            }
        }

        /// <summary>True if v mourns a relative or friend who died recently.</summary>
        public bool IsGrieving(VillagerData v) =>
            v != null && _griefUntil.TryGetValue(v.Id, out var until) && until > _clock.State.TotalMinutes;

        /// <summary>
        /// Every villager who prays right now and what for (their most urgent need), computed live from their state.
        /// Sorted by urgency (most urgent first). onlyDetailed: only settlements near the camera (in frame).
        /// </summary>
        public void CollectPersonal(List<PersonalPrayer> into, bool onlyDetailed)
        {
            into.Clear();
            double now = _clock.State.TotalMinutes;
            int day = _clock.State.Day;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (onlyDetailed && s.Detail != SimulationDetail.Full) continue;
                var rt = _settlements.GetRuntime(s.Id);
                if (rt == null || rt.Population == 0) continue;
                bool knowledge = TechTree.Cheapest(s) != null;
                foreach (var v in rt.Residents)
                {
                    if (!v.Alive || v.Carried) continue;
                    if (_answeredUntil.TryGetValue(v.Id, out var cd) && cd > now) continue;
                    if (PersonalNeedOf(v, s, rt, day, knowledge, out var need, out float urgency))
                        into.Add(new PersonalPrayer { Villager = v, Settlement = s, Need = need, Urgency = urgency });
                }
            }
            into.Sort((a, b) => b.Urgency.CompareTo(a.Urgency));
        }

        bool PersonalNeedOf(VillagerData v, SettlementData s, SettlementRuntime rt, int day, bool knowledge, out PersonalNeed need, out float urgency)
        {
            need = PersonalNeed.Food;
            urgency = 0f;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            bool adult = stage >= LifeStage.Adult;
            void Consider(PersonalNeed n, float u, ref PersonalNeed bestNeed, ref float best)
            {
                if (u > best) { best = u; bestNeed = n; }
            }
            if (v.Sick) Consider(PersonalNeed.Healing, 0.6f + (100f - v.Health) / 250f, ref need, ref urgency);
            float water = v.Need(NeedType.Water), food = v.Need(NeedType.Food), safety = v.Need(NeedType.Safety);
            if (water < 30f) Consider(PersonalNeed.Water, 0.5f + (30f - water) / 60f, ref need, ref urgency);
            if (food < 30f) Consider(PersonalNeed.Food, 0.45f + (30f - food) / 60f, ref need, ref urgency);
            if (safety < 30f) Consider(PersonalNeed.Protection, 0.5f + (30f - safety) / 60f, ref need, ref urgency);
            if (IsGrieving(v)) Consider(PersonalNeed.Comfort, 0.4f + Mathf.Max(0f, 50f - v.Happiness) / 200f, ref need, ref urgency);
            if (adult && v.HomeBuildingId < 0 && s.Beds < rt.Population) Consider(PersonalNeed.Home, 0.35f, ref need, ref urgency);
            if (adult && v.Gender == Gender.Female && v.IsMarried && !v.Pregnant && v.ChildrenIds.Count == 0 &&
                v.AgeYears <= sp.FertileMaxAge && s.ChildlessSinceDay >= 0 && day - s.ChildlessSinceDay >= 1)
                Consider(PersonalNeed.Child, 0.25f, ref need, ref urgency);
            // Fix pack 5: people find partners themselves (courtship, weddings with friendly neighbours). A single prays for
            // one only after two days with nobody suitable at home, or now and then (1 day in 16) after 24; it used to be
            // every unmarried adult from 20 on, so the god had to pair almost everybody
            if (adult && !v.IsMarried && v.AgeYears >= sp.AdultAge + 4f && v.AgeYears <= sp.FertileMaxAge &&
                (_settlements.LonelyDays(v) >= 2 || (v.AgeYears >= sp.AdultAge + 8f && RarePartnerPrayer(v, day))))
                Consider(PersonalNeed.Partner, 0.2f, ref need, ref urgency);
            if (stage == LifeStage.Elder && knowledge && v.Traits != null && v.Traits.Curiosity > 0.55f)
                Consider(PersonalNeed.Knowledge, 0.15f, ref need, ref urgency);
            return urgency > 0f;
        }

        /// <summary>Fix pack 5: a stable roll per villager and day (1 in 16), so the prayer does not flicker in the list.</summary>
        static bool RarePartnerPrayer(VillagerData v, int day)
        {
            unchecked
            {
                uint h = (uint)v.Id * 2654435761u ^ (uint)day * 40503u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 15u) == 0u;
            }
        }

        /// <summary>Answers one villager's prayer directly (costs faith). Grants prayer faith and happiness.</summary>
        public bool AnswerPersonal(PersonalPrayer p, out string message)
        {
            message = null;
            var v = p.Villager;
            var s = p.Settlement;
            if (v == null || !v.Alive || s == null) { message = "Ця людина вже не молиться"; return false; }
            bool ok = false;
            string what = null;
            switch (p.Need)
            {
                case PersonalNeed.Food: ok = _god.Apply(GodPower.FoodGift, s.Center, null, out what); break;
                case PersonalNeed.Water: ok = _god.Apply(GodPower.Rain, s.Center, null, out what); break;
                case PersonalNeed.Healing: ok = _god.ApplyToVillager(VillagerPower.Heal, v, out what); break;
                case PersonalNeed.Child: ok = _god.Apply(GodPower.Fertility, v.Position, null, out what); break;
                case PersonalNeed.Partner: ok = _god.ApplyToVillager(VillagerPower.Matchmake, v, out what); break;
                case PersonalNeed.Home: ok = _god.Apply(GodPower.WoodGift, s.Center, null, out what); break;
                case PersonalNeed.Knowledge: ok = _god.ApplyToVillager(VillagerPower.Inspire, v, out what); break;
                case PersonalNeed.Comfort:
                    if (!_god.TrySpend(PersonalPrayerInfo.Cost(p.Need))) { what = "Недостатньо віри"; break; }
                    v.Happiness = Mathf.Min(100f, v.Happiness + 30f);
                    v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + 30f);
                    _griefUntil.Remove(v.Id);
                    what = v.FirstName + " відчу" + (v.Gender == Gender.Female ? "ла" : "в") + " божу втіху, біль трохи вщух";
                    ok = true;
                    break;
                case PersonalNeed.Protection: ok = Protect(v, s, out what); break;
            }
            if (!ok) { message = what; return false; }
            float reward = 3f + p.Urgency * 6f;
            _god.AddFaith(reward);
            v.Happiness = Mathf.Min(100f, v.Happiness + 10f);
            _answeredUntil[v.Id] = _clock.State.TotalMinutes + PersonalCooldown;
            message = (what != null ? what + ". " : "") + v.FirstName + " дякує Творцеві (+" + reward.ToString("0") + " віри)";
            return true;
        }

        bool Protect(VillagerData v, SettlementData s, out string what)
        {
            float pr = _settlements.World.Data.Radius;
            float cost = PersonalPrayerInfo.Cost(PersonalNeed.Protection);
            var am = VillageLife.Animals.AnimalManager.Instance;
            var beasts = new List<VillageLife.Animals.AnimalData>();
            if (am != null)
            {
                var list = am.Animals;
                for (int i = 0; i < list.Count; i++)
                {
                    var a = list[i];
                    if (a == null || !a.Alive || a.Tame) continue;
                    if (a.Kind != VillageLife.Animals.AnimalKind.Wolf && a.Kind != VillageLife.Animals.AnimalKind.Bear) continue;
                    if (SphericalMath.ArcDistance(a.Position.normalized, v.Position, pr) < 35f) beasts.Add(a);
                }
            }
            if (beasts.Count == 0 && s.Dangers.Count > 0)
            {
                DangerZone best = null;
                float bd = float.MaxValue;
                foreach (var z in s.Dangers)
                {
                    float d = SphericalMath.ArcDistance(z.Center, v.Position, pr);
                    if (d < bd) { bd = d; best = z; }
                }
                bool ok = _god.Apply(GodPower.Lightning, best.Center, null, out what);
                return ok;
            }
            if (!_god.TrySpend(cost)) { what = "Недостатньо віри (потрібно " + cost.ToString("0") + ")"; return false; }
            foreach (var a in beasts) am.Kill(a, "божого гніву");
            var rt = _settlements.GetRuntime(s.Id);
            if (rt != null)
                foreach (var o in rt.Residents)
                    if (SphericalMath.ArcDistance(o.Position, v.Position, pr) < 25f) o.SetNeed(NeedType.Safety, 100f);
            what = beasts.Count > 0 ? "Творець покарав хижаків: " + beasts.Count : "Творець заспокоїв людей: страх минув";
            if (PrayerInfo.Of(s) == PrayerType.Protection) Answer(s, PrayerType.Protection);
            return true;
        }

        void OnPowerApplied(GodPower p, Vector3 dir, bool tookEffect)
        {
            if (!tookEffect) return;
            float max = p == GodPower.Lightning ? LightningMatchDistance : MatchDistance;
            float radius = _settlements.World.Data.Radius;
            SettlementData best = null;
            float bestDist = max;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                var t = PrayerInfo.Of(s);
                if (t == PrayerType.None || !PrayerInfo.IsAnswer(t, p)) continue;
                float d = SphericalMath.ArcDistance(dir, s.Center, radius);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            // Ordinary powers act on the settlement nearest to the point: it must be the praying one.
            if (best != null && p != GodPower.Lightning && _settlements.NearestSettlement(dir, max) != best) best = null;
            if (best != null) Answer(best, PrayerInfo.Of(best));
        }

        void OnVillagerPowerApplied(VillagerPower p, VillagerData v)
        {
            if (p != VillagerPower.Heal || v == null) return;
            var s = _settlements.GetSettlement(v.SettlementId);
            if (PrayerInfo.Of(s) == PrayerType.Healing) Answer(s, PrayerType.Healing);
        }
    }

    /// <summary>What one villager asks the god for (PrayersPanel).</summary>
    public enum PersonalNeed { Food, Water, Healing, Child, Partner, Home, Comfort, Protection, Knowledge }

    public struct PersonalPrayer
    {
        public VillagerData Villager;
        public SettlementData Settlement;
        public PersonalNeed Need;
        public float Urgency;   // 0..~1.1, higher = more urgent
    }

    public static class PersonalPrayerInfo
    {
        public static string Title(PersonalNeed n)
        {
            switch (n)
            {
                case PersonalNeed.Food: return "їжа";
                case PersonalNeed.Water: return "вода";
                case PersonalNeed.Healing: return "зцілення";
                case PersonalNeed.Child: return "дитина";
                case PersonalNeed.Partner: return "пара";
                case PersonalNeed.Home: return "житло";
                case PersonalNeed.Comfort: return "втіха";
                case PersonalNeed.Protection: return "захист";
                default: return "знання";
            }
        }

        static readonly string[][] Quotes =
        {
            new[] { "Боже, дай нам їжі насущної…", "Творце, діти голодні, пошли їжі…", "Живіт зводить, змилуйся…" },
            new[] { "Боже, дай нам дощу…", "Спрага пече, пошли води…", "Джерела висохли, змилуйся…" },
            new[] { "Боже, зціли мене…", "Хвороба точить мене, допоможи…", "Не дай мені згаснути…" },
            new[] { "Боже, пошли нам дитятко…", "Наша хата тиха без дитячого сміху…", "Благослови наш рід…" },
            new[] { "Боже, пошли мені пару…", "Самотньо мені, Творце…", "Дай мені вірне серце поруч…" },
            new[] { "Боже, дай нам дах над головою…", "Нам ніде спати, допоможи…", "Холодно під зорями…" },
            new[] { "Боже, втіш мене в горі…", "Серце розривається від втрати…", "Дай сили пережити біль…" },
            new[] { "Боже, захисти нас!", "Звірі довкола, вбережи дітей!", "Страшно, Творце, порятуй!" },
            new[] { "Боже, відкрий мені таємниці світу…", "Хочу пізнати більше, просвіти…", "Дай мудрості нашому роду…" }
        };

        public static string Quote(PersonalNeed n, int seed)
        {
            var q = Quotes[Mathf.Clamp((int)n, 0, Quotes.Length - 1)];
            return q[Mathf.Abs(seed) % q.Length];
        }

        /// <summary>Caption of the answer button.</summary>
        public static string AnswerLabel(PersonalNeed n)
        {
            switch (n)
            {
                case PersonalNeed.Food: return GodPowerInfo.Name(GodPower.FoodGift);
                case PersonalNeed.Water: return GodPowerInfo.Name(GodPower.Rain);
                case PersonalNeed.Healing: return GodPowers.VillagerPowerName(VillagerPower.Heal);
                case PersonalNeed.Child: return GodPowerInfo.Name(GodPower.Fertility);
                case PersonalNeed.Partner: return GodPowers.VillagerPowerName(VillagerPower.Matchmake);
                case PersonalNeed.Home: return GodPowerInfo.Name(GodPower.WoodGift);
                case PersonalNeed.Comfort: return "Утішити";
                case PersonalNeed.Protection: return "Захистити";
                default: return GodPowers.VillagerPowerName(VillagerPower.Inspire);
            }
        }

        /// <summary>Faith cost of the direct answer (protection may use lightning when a den threatens).</summary>
        public static float Cost(PersonalNeed n)
        {
            switch (n)
            {
                case PersonalNeed.Food: return GodPowerInfo.Cost(GodPower.FoodGift);
                case PersonalNeed.Water: return GodPowerInfo.Cost(GodPower.Rain);
                case PersonalNeed.Healing: return GodPowers.VillagerCost(VillagerPower.Heal);
                case PersonalNeed.Child: return GodPowerInfo.Cost(GodPower.Fertility);
                case PersonalNeed.Partner: return GodPowers.VillagerCost(VillagerPower.Matchmake);
                case PersonalNeed.Home: return GodPowerInfo.Cost(GodPower.WoodGift);
                case PersonalNeed.Comfort: return 5f;
                case PersonalNeed.Protection: return 15f;
                default: return GodPowers.VillagerCost(VillagerPower.Inspire);
            }
        }

        public static Color Tint(PersonalNeed n)
        {
            switch (n)
            {
                case PersonalNeed.Healing:
                case PersonalNeed.Water:
                case PersonalNeed.Food:
                case PersonalNeed.Protection: return new Color(1f, 0.55f, 0.45f);
                case PersonalNeed.Comfort:
                case PersonalNeed.Home: return new Color(1f, 0.85f, 0.5f);
                default: return new Color(0.7f, 0.85f, 1f);
            }
        }
    }
}

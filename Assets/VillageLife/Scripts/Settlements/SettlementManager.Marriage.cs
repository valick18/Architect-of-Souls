using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Fix pack 6: marriage is not for ever. Once a day every couple drifts a little: happy spouses who share a home grow
    /// closer (up to +1.5 a day), unhappy, quarrelsome (both aggressive), unfaithful or long separated ones (living in
    /// different villages) drift apart (down to -5 a day). When the affection of either falls under
    /// MarriageCrisisRelationship the marriage is in crisis (one notice); after MarriageCrisisDays of crisis the couple
    /// separates with SeparationPerDay a day (half with a pregnancy or a small child). The husband moves out, the children
    /// stay with the mother, both are single again and court through the Fix pack 5 courtship. Runtime-only state (the crisis
    /// start and the god's blessing): after loading a game it simply starts again, the saves are unchanged.
    /// The god: GodPair (power «Звести пару»), GodBlessMarriage («Благословити шлюб»), GodDivorce («Розлучити»).
    /// Also: the pregnancy / nursing texts of the villager card and gradual integration of prisoners at forced labour.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Fix pack 6: affection under which a marriage is in crisis.</summary>
        public const float MarriageCrisisRelationship = 10f;
        /// <summary>Fix pack 6: days of crisis before the couple may separate.</summary>
        const int MarriageCrisisDays = 3;
        /// <summary>Fix pack 6: chance per day of a separation after the crisis days.</summary>
        const double SeparationPerDay = 0.2;
        const float MarriageDriftUp = 1.5f, MarriageDriftDown = 5f;
        /// <summary>Fix pack 6: days a marriage blessed by the god cannot weaken.</summary>
        const int MarriageBlessingDays = 5;
        /// <summary>Fix pack 6: days at forced labour before a prisoner may settle in among the captors.</summary>
        const int CaptiveIntegrationDays = 6;

        /// <summary>Fix pack 6: wife id -&gt; game day the crisis began / the last day of the god's blessing (runtime only).</summary>
        readonly Dictionary<int, int> _marriageCrisisSince = new Dictionary<int, int>();
        readonly Dictionary<int, int> _marriageBlessedUntil = new Dictionary<int, int>();
        readonly List<VillagerData> _marriageScratch = new List<VillagerData>();

        // ---------------------------------------------------------------- daily drift and separation

        void DailyMarriages(SettlementRuntime rt)
        {
            if (_clock == null || rt == null) return;
            int day = _clock.State.Day;
            _marriageScratch.Clear();
            var res = rt.Residents;
            for (int i = 0; i < res.Count; i++)
            {
                var v = res[i];
                if (v == null || !v.Alive) continue;
                if (v.IsMarried)
                {
                    // a spouse who died in another village (OnDeathOfRelative only clears the dead one's own village)
                    var mate = GetVillager(v.SpouseId);
                    if (mate == null || !mate.Alive) { v.SpouseId = -1; _marriageCrisisSince.Remove(v.Id); _marriageBlessedUntil.Remove(v.Id); continue; }
                }
                if (v.Gender != Gender.Female) continue;   // each couple once, through the wife
                if (!v.IsMarried) { _marriageCrisisSince.Remove(v.Id); _marriageBlessedUntil.Remove(v.Id); continue; }
                var h = GetVillager(v.SpouseId);
                if (h == null || h.SpouseId != v.Id) continue;
                if (v.IsCaptive || h.IsCaptive || v.Possessed || h.Possessed || v.CampaignId != 0 || h.CampaignId != 0) continue;
                bool blessed = _marriageBlessedUntil.TryGetValue(v.Id, out int until) && day <= until;
                bool apart = h.SettlementId != v.SettlementId;
                float drift = ((v.Happiness + h.Happiness) * 0.5f - 50f) / 12f;
                if (v.Traits != null && h.Traits != null) drift -= v.Traits.Aggression * h.Traits.Aggression * 4f;   // quarrels
                if (v.LoverId >= 0 || h.LoverId >= 0) drift -= 3f;
                drift += v.HomeBuildingId >= 0 && v.HomeBuildingId == h.HomeBuildingId ? 1f : -1f;
                if (apart) drift = -4f;   // long separation
                if (blessed) drift = Mathf.Max(drift, 1f);
                drift = Mathf.Clamp(drift, -MarriageDriftDown, MarriageDriftUp);
                if (drift > 0f && SocialUtil.ValueOf(v, h.Id) >= 90f) drift = 0f;
                if (drift != 0f) SocialUtil.Change(v, h, drift);
                float love = Mathf.Min(SocialUtil.ValueOf(v, h.Id), SocialUtil.ValueOf(h, v.Id));
                if (blessed || love >= MarriageCrisisRelationship) { _marriageCrisisSince.Remove(v.Id); continue; }
                if (!_marriageCrisisSince.TryGetValue(v.Id, out int since))
                {
                    _marriageCrisisSince[v.Id] = day;
                    if (!apart && CanPostSocial(rt.Data))
                        Notifications.Post("«" + rt.Data.Name + "»: у родині " + h.FirstName + " і " + v.FirstName + " розлад — вони сваряться й віддаляються одне від одного.", v.Position);
                    continue;
                }
                if (day - since < MarriageCrisisDays) continue;
                double chance = SeparationPerDay;
                if (v.Pregnant) chance *= 0.5;
                if (HasYoungChildren(v, rt, SpeciesRegistry.Get(v.SpeciesId))) chance *= 0.5;
                if (_rng.NextDouble() < chance) _marriageScratch.Add(v);
            }
            for (int i = 0; i < _marriageScratch.Count; i++) Separate(rt, _marriageScratch[i], day);
            _marriageScratch.Clear();
        }

        /// <summary>Fix pack 6: the couple of this wife separates on its own (love is gone).</summary>
        void Separate(SettlementRuntime rt, VillagerData wife, int day)
        {
            var h = GetVillager(wife.SpouseId);
            _marriageCrisisSince.Remove(wife.Id);
            _marriageBlessedUntil.Remove(wife.Id);
            if (h == null) return;
            bool apart = h.SettlementId != wife.SettlementId;
            Divorce(rt, wife, h, false);   // the husband moves out of a shared home: the children stay with the mother
            SocialUtil.Change(wife, h, -10f);
            wife.Happiness = Mathf.Max(0f, wife.Happiness - 10f);
            h.Happiness = Mathf.Max(0f, h.Happiness - 10f);
            AddHistory(wife, day, "розлучилася з " + h.FirstName + ": кохання згасло");
            AddHistory(h, day, "розлучився з " + wife.FirstName + ": кохання згасло");
            Notifications.Post("«" + rt.Data.Name + "»: " + h.FirstName + " і " + wife.FirstName + " розлучилися — " +
                               (apart ? "довга розлука вбила кохання" : "кохання згасло") + ". Діти лишаються з матір'ю; кожен може знайти нове кохання.", wife.Position);
        }

        // ---------------------------------------------------------------- the god: pair, bless, divorce

        /// <summary>Fix pack 6: a single adult free to be paired by the god (not a prisoner, not the god's body, not at war).</summary>
        public static bool CanBePaired(VillagerData v)
        {
            if (v == null || !v.Alive || v.IsMarried || v.IsCaptive || v.Possessed || v.CampaignId != 0) return false;
            return SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) >= LifeStage.Adult;
        }

        /// <summary>Fix pack 6: the living person nearest the point within radius that passes the test (null = nobody).</summary>
        public VillagerData PersonNear(Vector3 dir, float radius, System.Predicate<VillagerData> test)
        {
            dir.Normalize();
            float rp = _planet.Data.Radius;
            VillagerData best = null;
            float bestD = radius;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v == null || !v.Alive || v.Carried) continue;
                if (test != null && !test(v)) continue;
                float d = SphericalMath.ArcDistance(v.Position, dir, rp);
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        /// <summary>Fix pack 6: «Звести пару»: the two fall in love and marry. From different villages the bride moves to the
        /// groom (the groom to her when she raises small children or her village would be left with 3 people or fewer).</summary>
        public bool GodPair(VillagerData a, VillagerData b, out string message)
        {
            message = null;
            if (!CanBePaired(a) || !CanBePaired(b)) { message = "Звести можна лише самотніх дорослих людей (не в полоні)"; return false; }
            if (a == b || !SocialUtil.GodMayPair(a, b)) { message = a.FirstName + " і " + b.FirstName + " не можуть стати парою (та сама стать, у шлюбі або ще діти)"; return false; }   // Stage 28: relatives always may
            var man = a.Gender == Gender.Male ? a : b;
            var woman = man == a ? b : a;
            var manRt = GetRuntime(man.SettlementId);
            var womanRt = GetRuntime(woman.SettlementId);
            if (manRt == null || womanRt == null) return false;
            var home = manRt;
            string moved = "";
            if (manRt != womanRt)
            {
                bool brideMoves = !HasYoungChildren(woman, womanRt, SpeciesRegistry.Get(woman.SpeciesId)) && (womanRt.Population > 3 || manRt.Population <= 3);
                if (brideMoves) { MoveVillagerTo(woman, womanRt, manRt); home = manRt; moved = " " + woman.FirstName + " переїжджає до «" + manRt.Data.Name + "»."; }
                else { MoveVillagerTo(man, manRt, womanRt); home = womanRt; moved = " " + man.FirstName + " переїжджає до «" + womanRt.Data.Name + "»."; }
            }
            float like = SocialUtil.ValueOf(man, woman.Id);
            if (like < MarriageRelationship + 15f) SocialUtil.Change(man, woman, MarriageRelationship + 15f - like);
            Marry(home, man, woman, false);
            if (man.SpouseId != woman.Id) { message = "Цей шлюб неможливий"; return false; }
            man.Happiness = Mathf.Min(100f, man.Happiness + 10f);
            woman.Happiness = Mathf.Min(100f, woman.Happiness + 10f);
            message = "Бог звів долі: " + man.FullName + " і " + woman.FirstName + " закохалися й створили сім'ю " + man.FamilyName + "." + moved +
                      (SocialUtil.Related(man, woman) ? " Вони рідні, але на те воля бога." : "");
            return true;
        }

        /// <summary>Fix pack 6: «Розлучити»: the marriage ends at once (the husband moves out, the children stay with the mother).</summary>
        public bool GodDivorce(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) return false;
            if (!v.IsMarried) { message = v.FirstName + " не має пари"; return false; }
            var rt = GetRuntime(v.SettlementId);
            if (rt == null) return false;
            var mate = GetVillager(v.SpouseId);
            var wife = v.Gender == Gender.Female ? v : mate;
            if (wife != null) { _marriageCrisisSince.Remove(wife.Id); _marriageBlessedUntil.Remove(wife.Id); }
            var wifeRt = wife != null ? GetRuntime(wife.SettlementId) : null;
            Divorce(wifeRt ?? rt, v, mate, false);
            v.Happiness = Mathf.Max(0f, v.Happiness - 8f);
            int day = _clock != null ? _clock.State.Day : 0;
            if (mate == null)
            {
                message = v.FirstName + " більше не вважається одружен" + (v.Gender == Gender.Female ? "ою" : "им");
                return true;
            }
            SocialUtil.Change(v, mate, -25f);   // no instant courting again
            mate.Happiness = Mathf.Max(0f, mate.Happiness - 8f);
            AddHistory(v, day, "з волі бога розлучен" + (v.Gender == Gender.Female ? "а" : "ий") + " з " + mate.FirstName);
            AddHistory(mate, day, "з волі бога розлучен" + (mate.Gender == Gender.Female ? "а" : "ий") + " з " + v.FirstName);
            message = "З волі бога " + v.FirstName + " і " + mate.FirstName + " розлучилися. Діти лишаються з матір'ю; кожен може знайти нове кохання.";
            return true;
        }

        /// <summary>Fix pack 6: «Благословити шлюб»: +30 affection, both happier, secret affairs end, no crisis and no weakening
        /// for MarriageBlessingDays.</summary>
        public bool GodBlessMarriage(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) return false;
            if (!v.IsMarried) { message = v.FirstName + " не має пари"; return false; }
            var mate = GetVillager(v.SpouseId);
            if (mate == null || !mate.Alive) { message = v.FirstName + ": пари вже немає серед живих"; return false; }
            SocialUtil.Change(v, mate, 30f);
            v.Happiness = Mathf.Min(100f, v.Happiness + 12f);
            mate.Happiness = Mathf.Min(100f, mate.Happiness + 12f);
            bool affair = EndAffairOf(v) | EndAffairOf(mate);
            var wife = v.Gender == Gender.Female ? v : mate;
            int day = _clock != null ? _clock.State.Day : 0;
            _marriageCrisisSince.Remove(wife.Id);
            _marriageBlessedUntil[wife.Id] = day + MarriageBlessingDays;
            AddHistory(v, day, "бог благословив шлюб з " + mate.FirstName);
            AddHistory(mate, day, "бог благословив шлюб з " + v.FirstName);
            message = "Бог благословив шлюб " + v.FirstName + " і " + mate.FirstName + ": їхня любов міцніє" + (affair ? ", таємні романи забуто" : "") + ".";
            return true;
        }

        /// <summary>Fix pack 6: ends the secret affair of v (both sides). True when there was one.</summary>
        bool EndAffairOf(VillagerData v)
        {
            if (v == null || v.LoverId < 0) return false;
            var lover = GetVillager(v.LoverId);
            if (lover != null && lover.LoverId == v.Id) lover.LoverId = -1;
            v.LoverId = -1;
            return true;
        }

        // ---------------------------------------------------------------- the villager card: pregnancy, nursing

        /// <summary>Fix pack 6: "~5 год." or "~3 дн." for a span of game hours.</summary>
        static string ShortSpan(float hours) =>
            hours >= 48f ? "~" + Mathf.CeilToInt(hours / 24f) + " дн." : "~" + Mathf.Max(1, Mathf.CeilToInt(hours)) + " год.";

        /// <summary>Fix pack 6: who the expected child's father is: the full name, «благословення бога» (-1) or a dead father.</summary>
        public string PregnancyFatherText(VillagerData v)
        {
            if (v == null) return null;
            if (v.PregnancyFatherId < 0) return "батька немає — благословення бога";
            var f = GetVillager(v.PregnancyFatherId);
            return f != null ? "батько: " + f.FullName : "батько помер";
        }

        /// <summary>Fix pack 6: "Вагітна: 45% · до пологів ~8 год. · батько: …" (null when not pregnant).</summary>
        public string PregnancyStatus(VillagerData v)
        {
            if (v == null || !v.Pregnant) return null;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            float total = Mathf.Max(0.01f, sp.PregnancyYears);
            float hours = Mathf.Max(0f, sp.PregnancyYears - v.PregnancyYears) * sp.GameDaysPerYear * 24f;
            return "Вагітна: " + Mathf.RoundToInt(Mathf.Clamp01(v.PregnancyYears / total) * 100f) + "% · до пологів " + ShortSpan(hours) + " · " + PregnancyFatherText(v);
        }

        /// <summary>Fix pack 6: a mother nursing her baby and / or resting after a birth (BirthCooldownYears), else null.</summary>
        public string MotherhoodStatus(VillagerData v)
        {
            if (v == null || !v.Alive || v.Gender != Gender.Female) return null;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            string baby = null;
            var rt = GetRuntime(v.SettlementId);
            if (rt != null)
                foreach (var o in rt.Residents)
                    if (o.Alive && o.MotherId == v.Id && SpeciesRegistry.Get(o.SpeciesId).IsInfant(o.AgeYears)) { baby = o.FirstName; break; }
            string rest = v.BirthCooldownYears > 0f ? "відпочиває після пологів, ще " + ShortSpan(v.BirthCooldownYears * sp.GameDaysPerYear * 24f) : null;
            if (baby == null && rest == null) return null;
            if (baby == null) return "Після пологів: " + rest;
            return "Годує немовля (" + baby + ")" + (rest != null ? " · " + rest : "");
        }

        // ---------------------------------------------------------------- prisoners settle in

        /// <summary>
        /// Fix pack 6: daily for a prisoner at forced labour (after CaptiveIntegrationDays): with time and decent treatment
        /// (fed, friends among the captors, nobody hated) he / she may settle in and become a free member of the captors'
        /// village. From then on the usual consensual courtship and marriage rules apply (SocialUtil.CanCourt, Fix pack 5).
        /// 4% a day + 5% per friend (affection 30+, up to 3) + 1% per extra day (up to 10) + 3% when fed; half with kin at home.
        /// </summary>
        bool TryIntegrateCaptive(VillagerData v, SettlementRuntime captor, SettlementRuntime home, int day)
        {
            if (v == null || !v.Alive || !v.IsCaptive || v.CaptiveMode != CaptiveLabour || v.Possessed || v.Carried || v.Brawling) return false;
            int held = day - v.CaptiveSinceDay;
            if (held < CaptiveIntegrationDays) return false;
            int friends = 0, n = 0;
            float sum = 0f;
            foreach (var o in captor.Residents)
            {
                if (o == v || !o.Alive || o.IsCaptive) continue;
                float r = SocialUtil.ValueOf(v, o.Id);
                if (r >= 30f) friends++;
                sum += r;
                n++;
            }
            if (n > 0 && sum / n <= -20f) return false;   // hated or hating: no home among them
            double chance = 0.04 + 0.05 * Mathf.Min(friends, 3) + 0.01 * Mathf.Min(held - CaptiveIntegrationDays, 10);
            if (v.Need(NeedType.Food) >= 40f) chance += 0.03;
            if (home != null && HasKinIn(v, home)) chance *= 0.5;   // a spouse or children at home pull back
            if (_rng.NextDouble() >= chance) return false;
            string cn = captor.Data.Name;
            bool f = v.Gender == Gender.Female;
            FreeCaptive(v, false);   // stays as a free resident
            v.Happiness = Mathf.Max(v.Happiness, 50f);
            AddHistory(v, day, "прижил" + (f ? "ася" : "ся") + " в «" + cn + "» і стал" + (f ? "а" : "") + " вільн" + (f ? "ою" : "им") + " членом громади");
            Notifications.Post("«" + cn + "»: полонен" + (f ? "а " : "ий ") + v.FullName + " прижил" + (f ? "ася" : "ся") + " і тепер — вільн" + (f ? "а" : "ий") + " член громади.", v.Position);
            return true;
        }
    }
}
